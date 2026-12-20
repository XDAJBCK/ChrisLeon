using System.Runtime.InteropServices;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Data.Files;
using Lumina.Excel.Sheets;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using TerraFX.Interop.DirectX;

namespace PortraitStudio;

internal sealed class DutyPortraitCaptureService
{
    private readonly IPluginLog log;
    private readonly IGameGui gameGui;
    private readonly IDataManager dataManager;
    private readonly ITextureProvider textureProvider;
    private readonly nint deviceHandle;
    private readonly object captureLock = new();

    public DutyPortraitCaptureService(
        IPluginLog log,
        IDalamudPluginInterface pluginInterface,
        IGameGui gameGui,
        IDataManager dataManager,
        ITextureProvider textureProvider)
    {
        this.log = log;
        this.gameGui = gameGui;
        this.dataManager = dataManager;
        this.textureProvider = textureProvider;
        deviceHandle = pluginInterface.UiBuilder.DeviceHandle;
        if (deviceHandle == nint.Zero)
            log.Error("Failed to get D3D11 device handle. Duty portrait capture will not work.");
    }

    public unsafe Image<Bgra32>? GetDutyPortraitImage(int partySlotIndex)
    {
        if (deviceHandle == nint.Zero) return null;
        if (partySlotIndex < 0 || partySlotIndex > 7) return null;

        var agentInterface = gameGui.GetAgentById((int)AgentId.BannerParty);
        if (agentInterface.IsNull || !agentInterface.IsAgentActive) return null;
        var agentBannerInterface = (AgentBannerInterface*)agentInterface.Address;
        var storage = agentBannerInterface->Data;
        if (storage == null) return null;

        ref var characterData = ref storage->Characters[partySlotIndex];
        if (characterData.CharaView.ClientObjectId == 0 || characterData.CharaView.ClientObjectId == 0xE0000000)
            return null;

        var renderTargetManager = RenderTargetManager.Instance();
        if (renderTargetManager == null) return null;

        var charaViewTexture = renderTargetManager->GetCharaViewTexture(characterData.CharaView.ClientObjectIndex);
        if (charaViewTexture == null || charaViewTexture->D3D11Texture2D == null) return null;

        var texture = (ID3D11Texture2D*)charaViewTexture->D3D11Texture2D;
        lock (captureLock)
        {
            return ReadTextureToImage(texture, $"Duty Portrait (Slot {partySlotIndex + 1})");
        }
    }

    private unsafe Image<Bgra32>? ReadTextureToImage(ID3D11Texture2D* texture, string captureContext)
    {
        if (deviceHandle == nint.Zero || texture == null) return null;

        var device = (ID3D11Device*)deviceHandle;
        if (device == null)
        {
            log.Error($"ReadTextureToImage: Device is null for {captureContext}.");
            return null;
        }

        D3D11_TEXTURE2D_DESC desc;
        texture->GetDesc(&desc);

        if (desc.SampleDesc.Count != 1)
        {
            log.Warning($"ReadTextureToImage: {captureContext} texture is multisampled (SampleDesc.Count = {desc.SampleDesc.Count}); not supported.");
            return null;
        }

        if (desc.Format == DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM)
        {
            log.Warning($"Unsupported compressed format for {captureContext}: {desc.Format}");
            return null;
        }

        if (desc.Format != DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM && desc.Format != DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM)
        {
            log.Warning($"ReadTextureToImage: {captureContext} texture has unsupported format ({desc.Format})");
            return null;
        }

        var stagingDesc = new D3D11_TEXTURE2D_DESC
        {
            ArraySize = 1,
            BindFlags = 0,
            CPUAccessFlags = (uint)D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_READ,
            Format = desc.Format,
            Height = desc.Height,
            Width = desc.Width,
            MipLevels = 1,
            MiscFlags = desc.MiscFlags,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            Usage = D3D11_USAGE.D3D11_USAGE_STAGING
        };

        ID3D11Texture2D* stagingTexture;
        var hr = device->CreateTexture2D(&stagingDesc, null, &stagingTexture);
        if (hr < 0 || stagingTexture == null)
        {
            log.Warning($"ReadTextureToImage: Failed to create staging texture for {captureContext}. HRESULT: 0x{(int)hr:X8}");
            return null;
        }

        ID3D11DeviceContext* deviceContext = null;
        device->GetImmediateContext(&deviceContext);
        if (deviceContext == null)
        {
            stagingTexture->Release();
            return null;
        }

        deviceContext->CopyResource((ID3D11Resource*)stagingTexture, (ID3D11Resource*)texture);

        D3D11_MAPPED_SUBRESOURCE mapped;
        hr = deviceContext->Map((ID3D11Resource*)stagingTexture, 0, D3D11_MAP.D3D11_MAP_READ, 0, &mapped);
        if (hr < 0 || mapped.pData == null)
        {
            deviceContext->Release();
            stagingTexture->Release();
            return null;
        }

        try
        {
            var rowPitch = (int)mapped.RowPitch;
            var height = (int)desc.Height;
            var width = (int)desc.Width;
            const int bytesPerPixel = 4;

            var result = new byte[width * height * bytesPerPixel];
            var srcPtr = (byte*)mapped.pData;

            for (var y = 0; y < height; y++)
            {
                Marshal.Copy((nint)(srcPtr + y * rowPitch), result, y * width * bytesPerPixel, width * bytesPerPixel);
            }

            if (desc.Format == DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM)
            {
                using var rgbaImage = Image.LoadPixelData<Rgba32>(result, width, height);
                return rgbaImage.CloneAs<Bgra32>();
            }

            return Image.LoadPixelData<Bgra32>(result, width, height);
        }
        finally
        {
            deviceContext->Unmap((ID3D11Resource*)stagingTexture, 0);
            deviceContext->Release();
            stagingTexture->Release();
        }
    }

    public Image<Bgra32>? CreateCompositedDutyPortraitImage(int partySlotIndex, ushort bannerFrame, ushort bannerDecoration)
    {
        try
        {
            var portraitImage = GetDutyPortraitImage(partySlotIndex);
            if (portraitImage == null)
            {
                log.Warning($"CreateCompositedDutyPortraitImage: Failed to get base portrait for slot {partySlotIndex + 1}");
                return null;
            }

            Image<Bgra32>? borderImage = null;
            if (bannerFrame != 0)
            {
                var bannerFrameSheet = dataManager.GetExcelSheet<BannerFrame>();
                if (bannerFrameSheet != null && bannerFrameSheet.TryGetRow(bannerFrame, out var bannerFrameRow) && bannerFrameRow.Image != 0)
                {
                    borderImage = LoadIconAsImage((uint)bannerFrameRow.Image, "Border");
                }
            }

            Image<Bgra32>? decorationImage = null;
            if (bannerDecoration != 0)
            {
                var bannerDecorationSheet = dataManager.GetExcelSheet<BannerDecoration>();
                if (bannerDecorationSheet != null && bannerDecorationSheet.TryGetRow(bannerDecoration, out var bannerDecorationRow) && bannerDecorationRow.Image != 0)
                {
                    decorationImage = LoadIconAsImage((uint)bannerDecorationRow.Image, "Decoration");
                }
            }

            var compositedImage = new Image<Bgra32>(portraitImage.Width, portraitImage.Height);
            compositedImage.Mutate(ctx => ctx.DrawImage(portraitImage, new Point(0, 0), 1f));

            if (borderImage != null)
            {
                borderImage.Mutate(x => x.Resize(portraitImage.Width, portraitImage.Height));
                compositedImage.Mutate(ctx => ctx.DrawImage(borderImage, new Point(0, 0), 1f));
                borderImage.Dispose();
            }

            if (decorationImage != null)
            {
                decorationImage.Mutate(x => x.Resize(portraitImage.Width, portraitImage.Height));
                compositedImage.Mutate(ctx => ctx.DrawImage(decorationImage, new Point(0, 0), 1f));
                decorationImage.Dispose();
            }

            portraitImage.Dispose();
            return compositedImage;
        }
        catch (Exception ex)
        {
            log.Error(ex, $"CreateCompositedDutyPortraitImage: Exception during compositing for slot {partySlotIndex + 1}");
            return null;
        }
    }

    private Image<Bgra32>? LoadIconAsImage(uint iconId, string context)
    {
        try
        {
            if (textureProvider.TryGetIconPath(iconId, out var iconPath))
            {
                var texFile = dataManager.GetFile<TexFile>(iconPath);
                if (texFile != null)
                {
                    var imageData = texFile.ImageData;
                    return Image.LoadPixelData<Bgra32>(imageData, texFile.Header.Width, texFile.Header.Height);
                }
            }

            log.Warning($"LoadIconAsImage: Failed to load {context} icon {iconId}");
            return null;
        }
        catch (Exception ex)
        {
            log.Error(ex, $"LoadIconAsImage: Exception loading {context} icon {iconId}");
            return null;
        }
    }

    public static async Task SaveImageInBackgroundAsync(
        IPluginLog log,
        string imagePath,
        byte[] pixelData,
        int width,
        int height,
        SemaphoreSlim semaphore,
        CancellationToken cancellationToken)
    {
        bool acquired = false;
        string tempPath = imagePath + ".tmp";
        try
        {
            await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            if (cancellationToken.IsCancellationRequested) return;

            var directory = Path.GetDirectoryName(imagePath);
            if (directory != null && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            using var bgImage = Image.LoadPixelData<Bgra32>(pixelData, width, height);
            bgImage.SaveAsPng(tempPath, new PngEncoder { CompressionLevel = PngCompressionLevel.BestSpeed });
            if (cancellationToken.IsCancellationRequested) return;
            File.Move(tempPath, imagePath, overwrite: true);
        }
        catch (OperationCanceledException)
        {
            TryDeleteFile(tempPath);
        }
        catch (Exception ex)
        {
            log.Error(ex, $"Failed to save temporary duty portrait image: {imagePath}");
            TryDeleteFile(tempPath);
            TryDeleteFile(imagePath);
        }
        finally
        {
            TryDeleteFile(tempPath);
            if (acquired) semaphore.Release();
        }
    }

    private static void TryDeleteFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        try { File.Delete(path); } catch { }
    }
}
