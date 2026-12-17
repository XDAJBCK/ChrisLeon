using System.Buffers;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Plugin.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace PortraitStudio;

internal sealed class CachedPortraitDisplay : IDisposable
{
    public static readonly Vector2 PortraitSize = new(576, 960);
    private const int TextureCacheLimit = 10;

    private readonly IPluginLog log;
    private readonly ITextureProvider textureProvider;

    private CachedPortraitData? currentDataForDisplay;
    private string? requestedImagePathForLoad;

    private bool isLoading;
    private bool loadFailed;
    private IDalamudTextureWrap? activeTextureWrap;

    private CancellationTokenSource? currentLoadOperationCts;

    private sealed record TextureCacheEntry(
        IDalamudTextureWrap TextureWrap,
        LinkedListNode<string> LruNode);

    private readonly Dictionary<string, TextureCacheEntry> textureCache = new();
    private readonly LinkedList<string> lruList = new();
    private readonly object textureCacheLock = new();

    public CachedPortraitDisplay(IPluginLog log, ITextureProvider textureProvider)
    {
        this.log = log;
        this.textureProvider = textureProvider;
    }

    public void Dispose()
    {
        CancelCurrentLoadOperation(true);
        ClearTextureLruCache();
        activeTextureWrap = null;
        currentDataForDisplay = null;
        requestedImagePathForLoad = null;
    }

    private void ClearTextureLruCache()
    {
        lock (textureCacheLock)
        {
            foreach (var kvp in textureCache)
                kvp.Value.TextureWrap?.Dispose();
            textureCache.Clear();
            lruList.Clear();
        }
    }

    private void CancelCurrentLoadOperation(bool disposeCts = false)
    {
        if (currentLoadOperationCts != null)
        {
            if (!currentLoadOperationCts.IsCancellationRequested)
                currentLoadOperationCts.Cancel();
            if (disposeCts)
            {
                currentLoadOperationCts.Dispose();
                currentLoadOperationCts = null;
            }
        }
    }

    private void SetActiveTexture(IDalamudTextureWrap? newTexture, CachedPortraitData? associatedData)
    {
        activeTextureWrap = newTexture;
        currentDataForDisplay = associatedData;
    }

    private bool TryGetFromLruCache(string imagePath, out IDalamudTextureWrap? textureWrap)
    {
        lock (textureCacheLock)
        {
            if (textureCache.TryGetValue(imagePath, out var entry))
            {
                lruList.Remove(entry.LruNode);
                lruList.AddFirst(entry.LruNode);
                textureWrap = entry.TextureWrap;
                return true;
            }
        }
        textureWrap = null;
        return false;
    }

    private void AddToLruCache(string imagePath, IDalamudTextureWrap textureWrap)
    {
        lock (textureCacheLock)
        {
            if (textureCache.TryGetValue(imagePath, out var existingEntry))
            {
                lruList.Remove(existingEntry.LruNode);
                textureCache.Remove(imagePath);
                existingEntry.TextureWrap?.Dispose();
            }

            if (textureCache.Count >= TextureCacheLimit && activeTextureWrap != textureWrap)
            {
                var lruNodeToRemove = lruList.Last;
                if (lruNodeToRemove != null)
                {
                    string lruPath = lruNodeToRemove.Value;
                    if (textureCache.Remove(lruPath, out var evictedEntry))
                    {
                        if (evictedEntry.TextureWrap != activeTextureWrap)
                        {
                            evictedEntry.TextureWrap?.Dispose();
                            lruList.RemoveLast();
                        }
                        else
                        {
                            lruList.Remove(evictedEntry.LruNode);
                            lruList.AddFirst(evictedEntry.LruNode);
                        }
                    }
                }
            }

            var newNode = new LinkedListNode<string>(imagePath);
            lruList.AddFirst(newNode);
            textureCache[imagePath] = new TextureCacheEntry(textureWrap, newNode);
        }
    }

    public void SetData(CachedPortraitData? data)
    {
        var newImagePath = data?.TemporaryImagePath;

        if (newImagePath == requestedImagePathForLoad
            && data?.Timestamp == currentDataForDisplay?.Timestamp
            && (isLoading || loadFailed || activeTextureWrap != null))
        {
            return;
        }

        CancelCurrentLoadOperation();

        requestedImagePathForLoad = newImagePath;
        currentDataForDisplay = data;
        loadFailed = false;

        if (string.IsNullOrEmpty(newImagePath))
        {
            SetActiveTexture(null, null);
            isLoading = false;
            return;
        }

        if (TryGetFromLruCache(newImagePath, out var cachedWrap))
        {
            SetActiveTexture(cachedWrap, data);
            isLoading = false;
            loadFailed = false;
            requestedImagePathForLoad = newImagePath;
            return;
        }

        isLoading = true;
        var newCts = new CancellationTokenSource();
        currentLoadOperationCts = newCts;

        var pathForThisLoad = newImagePath;
        var dataForThisLoad = data;

        Task.Run(async () =>
        {
            try
            {
                if (newCts.Token.IsCancellationRequested || requestedImagePathForLoad != pathForThisLoad)
                    return;
                await LoadImageInternal(pathForThisLoad, dataForThisLoad, newCts.Token).ConfigureAwait(false);
            }
            finally
            {
                newCts.Dispose();
                Interlocked.CompareExchange(ref currentLoadOperationCts, null, newCts);
            }
        });
    }

    private async Task LoadImageInternal(string imagePath, CachedPortraitData? associatedData, CancellationToken token)
    {
        bool success = false;
        IDalamudTextureWrap? loadedTexture = null;

        try
        {
            token.ThrowIfCancellationRequested();

            if (TryGetFromLruCache(imagePath, out var cachedWrapOnEntry))
            {
                loadedTexture = cachedWrapOnEntry;
                success = true;
            }
            else
            {
                // Wait briefly if background PNG write is still finishing its atomic move.
                for (int attempt = 0; attempt < 20 && !File.Exists(imagePath); attempt++)
                {
                    token.ThrowIfCancellationRequested();
                    await Task.Delay(50, token).ConfigureAwait(false);
                }

                if (File.Exists(imagePath))
                {
                    byte[]? rentedPixelData = null;
                    try
                    {
                        using var image = await Image.LoadAsync<Bgra32>(imagePath, token).ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();

                        int pixelDataSize = 4 * image.Width * image.Height;
                        rentedPixelData = ArrayPool<byte>.Shared.Rent(pixelDataSize);
                        image.CopyPixelDataTo(rentedPixelData.AsSpan(0, pixelDataSize));
                        token.ThrowIfCancellationRequested();

                        loadedTexture = textureProvider.CreateFromRaw(
                            RawImageSpecification.Bgra32(image.Width, image.Height),
                            rentedPixelData.AsSpan(0, pixelDataSize));
                        token.ThrowIfCancellationRequested();

                        if (loadedTexture == null)
                            throw new Exception("TextureProvider failed to create texture wrap.");

                        AddToLruCache(imagePath, loadedTexture);
                        success = true;
                    }
                    finally
                    {
                        if (rentedPixelData != null)
                            ArrayPool<byte>.Shared.Return(rentedPixelData);
                    }
                }
                else
                {
                    log.Warning($"File not found in LoadImageInternal: {imagePath}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            loadedTexture?.Dispose();
            return;
        }
        catch (Exception ex)
        {
            log.Error(ex, $"LoadImageInternal: Failed to load/create texture: {imagePath}");
            loadedTexture?.Dispose();
            loadedTexture = null;
            success = false;
        }

        if (requestedImagePathForLoad == imagePath && !token.IsCancellationRequested)
        {
            if (success && loadedTexture != null)
            {
                SetActiveTexture(loadedTexture, associatedData);
                loadFailed = false;
            }
            else
            {
                SetActiveTexture(null, associatedData);
                loadFailed = true;
            }
            isLoading = false;
        }
        else if (loadedTexture != null && !success)
        {
            loadedTexture.Dispose();
        }
    }

    public void Draw(Vector2 availableSize)
    {
        if (activeTextureWrap != null)
        {
            lock (textureCacheLock)
            {
                var kvp = textureCache.FirstOrDefault(x => x.Value.TextureWrap == activeTextureWrap);
                if (kvp.Value != null)
                {
                    lruList.Remove(kvp.Value.LruNode);
                    lruList.AddFirst(kvp.Value.LruNode);
                }
            }
        }

        if (availableSize.X <= 0 || availableSize.Y <= 0)
            return;

        float aspectRatio = PortraitSize.X / PortraitSize.Y;
        float targetWidth = availableSize.X;
        float targetHeight = targetWidth / aspectRatio;
        if (targetHeight > availableSize.Y)
        {
            targetHeight = availableSize.Y;
            targetWidth = targetHeight * aspectRatio;
        }

        Vector2 displaySize = new(targetWidth, targetHeight);
        Vector2 currentCursorPos = ImGui.GetCursorPos();
        Vector2 imageTopLeft = currentCursorPos + (availableSize - displaySize) / 2f;
        ImGui.SetCursorPos(imageTopLeft);

        var textureToDraw = activeTextureWrap;
        if (isLoading && (textureToDraw == null || textureToDraw.Handle == IntPtr.Zero))
        {
            DrawLoadingSpinner(
                ImGui.GetWindowPos()
                    - new Vector2(ImGui.GetScrollX(), ImGui.GetScrollY())
                    + imageTopLeft
                    + displaySize / 2f,
                Math.Min(displaySize.X, displaySize.Y) * 0.08f);
        }
        else if (loadFailed)
        {
            using var font = ImRaii.PushFont(UiBuilder.IconFont);
            using var color = ImRaii.PushColor(ImGuiCol.Text, ImGuiColors.DalamudRed);
            var icon = FontAwesomeIcon.TimesCircle.ToIconString();
            var iconSize = ImGui.CalcTextSize(icon);
            ImGui.SetCursorPos(imageTopLeft + (displaySize - iconSize) / 2f);
            ImGui.TextUnformatted(icon);
        }
        else if (textureToDraw != null && textureToDraw.Handle != IntPtr.Zero)
        {
            try
            {
                ImGui.Image(textureToDraw.Handle, displaySize);
            }
            catch (ObjectDisposedException odEx)
            {
                log.Error(odEx, $"Attempted to draw a disposed texture. Path: {requestedImagePathForLoad}");
                activeTextureWrap = null;
                if (requestedImagePathForLoad != null)
                {
                    lock (textureCacheLock)
                    {
                        if (textureCache.Remove(requestedImagePathForLoad, out var badEntry))
                            lruList.Remove(badEntry.LruNode);
                    }
                }
            }
        }
        else
        {
            using var color = ImRaii.PushColor(ImGuiCol.Text, ImGuiColors.DalamudGrey);
            var text = requestedImagePathForLoad != null && !isLoading && !loadFailed ? "Image Error" : "No Portrait";
            var textSize = ImGui.CalcTextSize(text);
            ImGui.SetCursorPos(imageTopLeft + (displaySize - textSize) / 2f);
            ImGui.TextUnformatted(text);
        }

        ImGui.SetCursorPos(currentCursorPos + new Vector2(0, availableSize.Y));
        ImGui.Dummy(Vector2.Zero);
    }

    private static void DrawLoadingSpinner(Vector2 center, float radius = 10f)
    {
        float thickness = Math.Max(2f, radius * 0.2f) * ImGuiHelpers.GlobalScale;
        radius *= ImGuiHelpers.GlobalScale;
        const int numSegments = 12;
        var time = (float)ImGui.GetTime();
        var drawList = ImGui.GetWindowDrawList();
        float startAngle = time * 4f;
        for (int i = 0; i < numSegments; i++)
        {
            float segmentAngle = (float)(2.0 * Math.PI / numSegments);
            float angle1 = startAngle + i * segmentAngle;
            float angle2 = startAngle + (i + 0.7f) * segmentAngle;
            float alpha = (float)Math.Sin((i / (float)numSegments) * Math.PI);
            alpha = Math.Max(0.1f, alpha * alpha);
            var color = ImGui.GetColorU32(new Vector4(0.8f, 0.8f, 0.8f, alpha));
            drawList.PathArcTo(center, radius, angle1, angle2, numSegments / 2);
            drawList.PathStroke(color, ImDrawFlags.None, thickness);
        }
    }
}
