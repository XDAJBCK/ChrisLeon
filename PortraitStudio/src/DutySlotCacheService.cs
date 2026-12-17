using System.Collections.Concurrent;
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
    private readonly ConcurrentQueue<int> pendingFullDataQueue = new();
    private readonly SemaphoreSlim imageSaveSemaphore = new(2, 2);
    private readonly CancellationTokenSource disposeCts = new();
    private readonly string tempPortraitFolder;

    private static readonly TimeSpan FetchDelay = TimeSpan.FromMilliseconds(750);
    private bool subscribed;

    public DutySlotCacheService(
        IPluginLog log,
        IFramework? framework,
        IGameGui gameGui,
        DutyPortraitDataService portraitDataService,
        DutyPortraitCaptureService portraitCaptureService,
        IDalamudPluginInterface pluginInterface,
        Func<bool> isAutoCacheEnabled)
    {
        this.log = log;
        this.framework = framework;
        this.gameGui = gameGui;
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

        while (pendingFullDataQueue.TryDequeue(out _)) { }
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

        var now = DateTime.Now;
        for (int i = 0; i < 8; i++)
        {
            cacheLock.EnterWriteLock();
            try
            {
                ref var characterData = ref storage->Characters[i];
                var objectId = characterData.CharaView.ClientObjectId;
                byte classJobId = characterData.CharaView.PortraitCharacterData.ClassJobId;
                bool isPopulated = objectId != 0 && objectId != 0xE0000000 && classJobId > 0;
                if (!isPopulated) continue;

                SafeDeleteFile(cache[i]?.TemporaryImagePath);
                string name = characterData.Name1.ToString();
                name = string.IsNullOrEmpty(name) ? "???" : name;
                string jobAbbr = portraitDataService.GetClassJobAbbreviation(classJobId);
                var entry = new CachedPortraitData(name, objectId, i, classJobId, jobAbbr, now).WithFetchQueued();
                cache[i] = entry;
                pendingFullDataQueue.Enqueue(i);
            }
            catch (Exception ex)
            {
                log.Warning(ex, $"Error during manual refresh for duty slot {i + 1}.");
            }
            finally
            {
                cacheLock.ExitWriteLock();
            }
        }
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        if (!isAutoCacheEnabled() || disposeCts.IsCancellationRequested) return;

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

        if (!isAgentValidNow || storage == null) return;

        DateTime currentTime = DateTime.Now;
        for (int i = 0; i < 8; i++)
        {
            cacheLock.EnterWriteLock();
            try
            {
                ProcessSlotBasicCheckAndQueue(i, storage, currentTime);
            }
            finally
            {
                cacheLock.ExitWriteLock();
            }
        }
    }

    private void ProcessSlotBasicCheckAndQueue(int index, Storage* storage, DateTime currentTime)
    {
        try
        {
            ref var characterData = ref storage->Characters[index];
            var objectId = characterData.CharaView.ClientObjectId;
            byte classJobId = characterData.CharaView.PortraitCharacterData.ClassJobId;
            bool isPopulated = objectId != 0 && objectId != 0xE0000000 && classJobId > 0;

            var currentCacheEntry = cache[index];

            if (isPopulated)
            {
                bool needsBasicUpdate =
                    currentCacheEntry == null
                    || currentCacheEntry.Value.ClientObjectId != objectId
                    || currentCacheEntry.Value.ClassJobId != classJobId;
                bool justUpdatedBasic = false;

                if (needsBasicUpdate)
                {
                    SafeDeleteFile(currentCacheEntry?.TemporaryImagePath);
                    string name = characterData.Name1.ToString();
                    name = string.IsNullOrEmpty(name) ? "???" : name;

                    string jobAbbr = portraitDataService.GetClassJobAbbreviation(classJobId);
                    var newBasicEntry = new CachedPortraitData(
                        name,
                        objectId,
                        index,
                        classJobId,
                        jobAbbr,
                        currentTime);
                    cache[index] = newBasicEntry;
                    justUpdatedBasic = true;
                    currentCacheEntry = newBasicEntry;
                }

                if (!justUpdatedBasic && currentCacheEntry.HasValue && currentCacheEntry.Value.NeedsFullDataFetchAttempt)
                {
                    if (currentTime - currentCacheEntry.Value.LastBasicUpdateTimestamp > FetchDelay)
                    {
                        if (pendingFullDataQueue.Count < 16)
                        {
                            pendingFullDataQueue.Enqueue(index);
                            cache[index] = currentCacheEntry.Value.WithFetchQueued();
                        }
                    }
                }
            }
            else if (currentCacheEntry != null)
            {
                SafeDeleteFile(currentCacheEntry?.TemporaryImagePath);
                cache[index] = null;
            }
        }
        catch (AccessViolationException avEx)
        {
            log.Warning(avEx, $"Access Violation during basic check/queue for slot {index + 1}. Clearing cache entry.");
            SafeDeleteFile(cache[index]?.TemporaryImagePath);
            cache[index] = null;
        }
        catch (Exception ex)
        {
            log.Error(ex, $"Unexpected error during basic check/queue for slot {index + 1}. Clearing cache entry.");
            SafeDeleteFile(cache[index]?.TemporaryImagePath);
            cache[index] = null;
        }
    }

    public void ProcessPendingFullDataRequests()
    {
        if (disposeCts.IsCancellationRequested) return;

        int processedCount = 0;
        const int maxPerFrame = 1;
        Storage* currentStorage = null;
        bool isAgentValidNow = false;

        try
        {
            var agentInterface = gameGui.GetAgentById((int)AgentId.BannerParty);
            if (!agentInterface.IsNull && agentInterface.IsAgentActive)
            {
                var agentBannerInterface = (AgentBannerInterface*)agentInterface.Address;
                if (agentBannerInterface->Data != null)
                {
                    currentStorage = agentBannerInterface->Data;
                    isAgentValidNow = true;
                }
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "Exception checking agent validity on UI thread.");
            isAgentValidNow = false;
            currentStorage = null;
        }

        if (!isAgentValidNow)
        {
            while (pendingFullDataQueue.TryDequeue(out _)) { }
            return;
        }

        while (processedCount < maxPerFrame && pendingFullDataQueue.TryDequeue(out int slotIndex))
        {
            processedCount++;
            if (slotIndex < 0 || slotIndex >= 8) continue;

            uint currentObjectIdInSlot = 0;
            bool slotStillPopulatedAndValid = false;
            try
            {
                if (currentStorage != null)
                {
                    ref var characterDataNow = ref currentStorage->Characters[slotIndex];
                    currentObjectIdInSlot = characterDataNow.CharaView.ClientObjectId;
                    byte classJobIdNow = characterDataNow.CharaView.PortraitCharacterData.ClassJobId;
                    slotStillPopulatedAndValid =
                        currentObjectIdInSlot != 0
                        && currentObjectIdInSlot != 0xE0000000
                        && classJobIdNow > 0;
                }
            }
            catch (Exception ex)
            {
                log.Error(ex, $"Exception re-validating slot {slotIndex + 1} context on UI thread.");
                slotStillPopulatedAndValid = false;
                currentObjectIdInSlot = 0;
            }

            StolenPortraitInfo? fetchedData = null;
            string? fetchErrorMessage = null;
            bool performFetch = false;
            uint cachedObjectId = 0;

            cacheLock.EnterReadLock();
            try
            {
                var cacheEntry = cache[slotIndex];
                if (cacheEntry.HasValue
                    && slotStillPopulatedAndValid
                    && cacheEntry.Value.ClientObjectId == currentObjectIdInSlot)
                {
                    performFetch = true;
                    cachedObjectId = cacheEntry.Value.ClientObjectId;
                }
            }
            finally
            {
                cacheLock.ExitReadLock();
            }

            string? intendedImagePath = null;
            bool shouldAttemptSave = false;
            byte[]? pixelDataForSave = null;
            int imageWidth = 0, imageHeight = 0;

            if (performFetch && cachedObjectId != 0)
            {
                fetchedData = portraitDataService.TryGetDutyPortraitData(slotIndex, out fetchErrorMessage);

                if (fetchedData != null || string.IsNullOrEmpty(fetchErrorMessage))
                {
                    using var image = portraitCaptureService.CreateCompositedDutyPortraitImage(
                        slotIndex,
                        fetchedData?.BannerFrame ?? 0,
                        fetchedData?.BannerDecoration ?? 0);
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

            if (performFetch)
            {
                cacheLock.EnterWriteLock();
                try
                {
                    var currentCacheEntry = cache[slotIndex];
                    if (currentCacheEntry.HasValue && currentCacheEntry.Value.ClientObjectId == cachedObjectId)
                    {
                        cache[slotIndex] = currentCacheEntry.Value.WithFullData(fetchedData, intendedImagePath);
                    }
                }
                finally
                {
                    cacheLock.ExitWriteLock();
                }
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
