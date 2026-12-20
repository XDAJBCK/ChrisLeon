using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using static FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentBannerInterface;

namespace PortraitStudio;

internal sealed unsafe class DutySlotCacheService : IDisposable
{
    private readonly IPluginLog log;
    private readonly IFramework? framework;
    private readonly IGameGui gameGui;
    private readonly DutyPortraitDataService portraitDataService;
    private readonly DutyPortraitCaptureService portraitCaptureService;
    private readonly Func<bool> isAutoCacheEnabled;

    private readonly CachedPortraitData?[] cache = new CachedPortraitData?[8];
    private readonly ReaderWriterLockSlim cacheLock = new(LockRecursionPolicy.NoRecursion);
    private int nextSlot, nextImageSlot;
    private readonly PortraitRenderWait[] renderWait = new PortraitRenderWait[8];
    private bool manualRefresh, wasBannerActive;
    private uint? cachedTerritory;
    private readonly IClientState client;
    private readonly SemaphoreSlim imageSaveSemaphore = new(2, 2);
    private readonly CancellationTokenSource disposeCts = new();
    private readonly string tempPortraitFolder;

    private bool subscribed;

    public DutySlotCacheService(
        IPluginLog log,
        IFramework? framework,
        IGameGui gameGui,
        IClientState client,
        DutyPortraitDataService portraitDataService,
        DutyPortraitCaptureService portraitCaptureService,
        IDalamudPluginInterface pluginInterface,
        Func<bool> isAutoCacheEnabled)
    {
        this.log = log;
        this.framework = framework;
        this.gameGui = gameGui;
        this.client = client;
        this.portraitDataService = portraitDataService;
        this.portraitCaptureService = portraitCaptureService;
        this.isAutoCacheEnabled = isAutoCacheEnabled;

        tempPortraitFolder = Path.Combine(pluginInterface.ConfigDirectory.FullName, "CachedPortraits");
        SafeCreateDirectory(tempPortraitFolder);
        SafeDeleteFilesInDirectory(tempPortraitFolder, "*.png");
        SafeDeleteFilesInDirectory(tempPortraitFolder, "*.tmp");

        if (this.framework != null)
        {
            this.framework.Update += OnFrameworkUpdate;
            subscribed = true;
        }
        else
        {
            this.log.Error("Framework service is null, DutySlotCacheService disabled.");
        }
    }

    public void Dispose()
    {
        if (framework != null && subscribed)
        {
            framework.Update -= OnFrameworkUpdate;
            subscribed = false;
        }
        disposeCts.Cancel();
        ClearCache();
        cacheLock.Dispose();
        disposeCts.Dispose();
    }

    public CachedPortraitData?[] GetCurrentCacheState()
    {
        cacheLock.EnterReadLock();
        try
        {
            var copy = new CachedPortraitData?[8];
            Array.Copy(cache, copy, 8);
            return copy;
        }
        finally
        {
            cacheLock.ExitReadLock();
        }
    }

    public void ClearCache()
    {
        cacheLock.EnterWriteLock();
        try
        {
            for (int i = 0; i < 8; i++)
            {
                SafeDeleteFile(cache[i]?.TemporaryImagePath);
                cache[i] = null;
            }
        }
        finally
        {
            cacheLock.ExitWriteLock();
        }

        Array.Clear(renderWait);
        manualRefresh = false;
        SafeDeleteFilesInDirectory(tempPortraitFolder, "*.png");
        SafeDeleteFilesInDirectory(tempPortraitFolder, "*.tmp");
    }

    public void RefreshActiveSlots()
    {
        Storage* storage = null;
        try
        {
            var agentInterface = gameGui.GetAgentById((int)AgentId.BannerParty);
            if (!agentInterface.IsNull && agentInterface.IsAgentActive)
            {
                var agent = (AgentBannerInterface*)agentInterface.Address;
                storage = agent->Data;
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "Exception checking BannerParty agent during manual refresh.");
            return;
        }

        if (storage == null) return;

        manualRefresh = true;
        cacheLock.EnterWriteLock();
        try
        {
            for (int i = 0; i < cache.Length; i++)
                if (cache[i] is { } entry) cache[i] = entry.RequestRefresh();
        }
        finally { cacheLock.ExitWriteLock(); }
    }

    private void OnFrameworkUpdate(IFramework sender)
    {
        if (cachedTerritory != client.TerritoryType) cachedTerritory = null;
        if ((!manualRefresh && !isAutoCacheEnabled()) || disposeCts.IsCancellationRequested) return;

        Storage* storage = null;
        bool isAgentValidNow = false;
        try
        {
            var agentInterface = gameGui.GetAgentById((int)AgentId.BannerParty);
            if (!agentInterface.IsNull && agentInterface.IsAgentActive)
            {
                var agent = (AgentBannerInterface*)agentInterface.Address;
                if (agent->Data != null)
                {
                    storage = agent->Data;
                    isAgentValidNow = true;
                }
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "Exception checking agent validity in framework update.");
            isAgentValidNow = false;
        }

        if (!isAgentValidNow || storage == null)
        {
            if (manualRefresh || wasBannerActive) Array.Clear(renderWait);
            wasBannerActive = false;
            manualRefresh = false;
            return;
        }
        wasBannerActive = true;
        if (cachedTerritory != client.TerritoryType)
        {
            bool requested = manualRefresh;
            ClearCache();
            manualRefresh = requested;
            cachedTerritory = client.TerritoryType;
        }

        // Rotate the first slot checked so later members also get an export attempt.
        int selected = -1;
        var now = DateTime.Now;
        cacheLock.EnterWriteLock();
        try
        {
            for (int offset = 0; offset < cache.Length; offset++)
            {
                int index = (nextSlot + offset) % cache.Length;
                ref var character = ref storage->Characters[index];
                uint id = character.CharaView.ClientObjectId;
                byte job = character.CharaView.PortraitCharacterData.ClassJobId;
                if (id == 0 || id == 0xE0000000 || job == 0) continue;
                string name = character.Name1.ToString();
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (cache[index] is not { } entry || entry.ClientObjectId != id ||
                    entry.ClassJobId != job || entry.PlayerName != name)
                {
                    SafeDeleteFile(cache[index]?.TemporaryImagePath);
                    entry = new(name, id, index, job, portraitDataService.GetClassJobAbbreviation(job), now);
                    cache[index] = entry;
                    renderWait[index] = default;
                }
                if (selected < 0 && entry.NeedsFullDataFetchAttempt && now >= entry.LastBasicUpdateTimestamp &&
                    character.CharaView.CharaViewPortraitCharacterLoaded && character.CharaView.GetCharacter() != null)
                    selected = index;
            }
        }
        finally { cacheLock.ExitWriteLock(); }
        if (selected < 0) return;
        nextSlot = (selected + 1) % cache.Length;
        var result = portraitDataService.TryGetDutyPortraitData(selected, out _);
        cacheLock.EnterWriteLock();
        try
        {
            if (cache[selected] is { } entry)
            {
                if (result.HasValue) SafeDeleteFile(entry.TemporaryImagePath);
                cache[selected] = entry.WithFullData(result, result.HasValue ? null : entry.TemporaryImagePath);
            }
        }
        finally { cacheLock.ExitWriteLock(); }
    }

    // Texture readback stays on the same draw callback as the original implementation.
    public void ProcessPendingImages()
    {
        if (disposeCts.IsCancellationRequested || (!isAutoCacheEnabled() && !manualRefresh)) return;
        var agent = gameGui.GetAgentById((int)AgentId.BannerParty);
        if (agent.IsNull || !agent.IsAgentActive || cachedTerritory != client.TerritoryType) return;
        var storage = ((AgentBannerInterface*)agent.Address)->Data;
        if (storage == null) return;
        for (int offset = 0; offset < cache.Length; offset++)
        {
            int index = (nextImageSlot + offset) % cache.Length;
            if (cache[index] is not { FullPortraitData: { } data, TemporaryImagePath: null } entry ||
                DateTime.Now < entry.NextImageAttempt) continue;
            ref var character = ref storage->Characters[index];
            if (!character.CharaView.CharaViewPortraitCharacterLoaded ||
                character.CharaView.ClientObjectId != entry.ClientObjectId ||
                character.CharaView.PortraitCharacterData.ClassJobId != entry.ClassJobId ||
                character.Name1.ToString() != entry.PlayerName)
            {
                renderWait[index] = default;
                continue;
            }
            var actor = character.CharaView.GetCharacter();
            var model = actor == null ? null : actor->GameObject.DrawObject;
            bool drawable = character.CharaView.State == 6 && character.CharaView.CharacterVisible &&
                model != null && model->IsVisible && actor->GameObject.IsReadyToDraw();
            if (!renderWait[index].Observe(drawable ? (nint)model : 0, Environment.TickCount64)) continue;
            nextImageSlot = (index + 1) % cache.Length;
            CaptureImage(index, entry.ClientObjectId, data);
            break;
        }
    }

    private void CaptureImage(int slotIndex, uint cachedObjectId, StolenPortraitInfo fetchedData)
    {
        string? intendedImagePath = null;
        bool shouldAttemptSave = false;
        byte[]? pixelDataForSave = null;
        int imageWidth = 0, imageHeight = 0;

        using var image = portraitCaptureService.CreateCompositedDutyPortraitImage(
            slotIndex,
            fetchedData.BannerFrame,
            fetchedData.BannerDecoration);
        if (image != null)
        {
            shouldAttemptSave = true;
            var timestamp = DateTime.UtcNow.Ticks;
            var filename = $"{cachedObjectId}_{timestamp}.png";
            intendedImagePath = Path.Combine(tempPortraitFolder, filename);

            try
            {
                imageWidth = image.Width;
                imageHeight = image.Height;
                pixelDataForSave = new byte[4 * imageWidth * imageHeight];
                image.CopyPixelDataTo(pixelDataForSave);
            }
            catch (Exception ex)
            {
                log.Error(ex, $"Failed during pixel copy for image: {intendedImagePath}");
                intendedImagePath = null;
                shouldAttemptSave = false;
                pixelDataForSave = null;
            }
        }

        if (shouldAttemptSave && pixelDataForSave != null && !string.IsNullOrEmpty(intendedImagePath))
        {
            var capturedLog = log;
            var capturedPath = intendedImagePath;
            var capturedPixelData = pixelDataForSave;
            var capturedWidth = imageWidth;
            var capturedHeight = imageHeight;
            var capturedSemaphore = imageSaveSemaphore;
            var capturedToken = disposeCts.Token;

            Task.Run(() => DutyPortraitCaptureService.SaveImageInBackgroundAsync(
                capturedLog,
                capturedPath,
                capturedPixelData,
                capturedWidth,
                capturedHeight,
                capturedSemaphore,
                capturedToken));
        }

        {
            cacheLock.EnterWriteLock();
            try
            {
                var currentCacheEntry = cache[slotIndex];
                if (currentCacheEntry.HasValue && currentCacheEntry.Value.ClientObjectId == cachedObjectId)
                {
                    cache[slotIndex] = currentCacheEntry.Value.WithImage(intendedImagePath);
                }
            }
            finally
            {
                cacheLock.ExitWriteLock();
            }
        }
    }

    private void SafeCreateDirectory(string directoryPath)
    {
        try { Directory.CreateDirectory(directoryPath); }
        catch (Exception ex) { log.Error(ex, $"Failed to create Duty Portrait Cache directory: {directoryPath}"); }
    }

    private void SafeDeleteFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        try { File.Delete(path); }
        catch (Exception ex) { log.Warning(ex, $"Failed to delete cached portrait file: {Path.GetFileName(path)}"); }
    }

    private void SafeDeleteFilesInDirectory(string directoryPath, string searchPattern)
    {
        if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath)) return;
        try
        {
            foreach (var file in Directory.GetFiles(directoryPath, searchPattern))
                SafeDeleteFile(file);
        }
        catch (Exception ex)
        {
            log.Warning(ex, $"Failed to enumerate files in directory: {directoryPath}");
        }
    }
}
