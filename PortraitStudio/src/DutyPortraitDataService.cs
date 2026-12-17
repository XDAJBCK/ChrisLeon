using System.Collections.Concurrent;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using static FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentBannerInterface;

namespace PortraitStudio;

internal sealed unsafe class DutyPortraitDataService
{
    private readonly IPluginLog log;
    private readonly IGameGui gameGui;
    private readonly ConcurrentDictionary<byte, string> classJobAbbrCache = new();
    private readonly ExcelSheet<ClassJob>? classJobSheet;

    public DutyPortraitDataService(IDataManager dataManager, IPluginLog log, IGameGui gameGui)
    {
        this.log = log;
        this.gameGui = gameGui;
        try
        {
            classJobSheet = dataManager.GetExcelSheet<ClassJob>();
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to load ClassJob sheet during DutyPortraitDataService initialization.");
        }
    }

    public StolenPortraitInfo? TryGetDutyPortraitData(int partySlotIndex, out string? errorMessage)
    {
        errorMessage = null;
        if (partySlotIndex < 0 || partySlotIndex > 7)
        {
            errorMessage = $"Invalid party slot index: {partySlotIndex}. Must be 0-7.";
            return null;
        }

        try
        {
            var agentInterface = gameGui.GetAgentById((int)AgentId.BannerParty);
            if (agentInterface.IsNull || !agentInterface.IsAgentActive)
            {
                errorMessage = "Duty/Party list portrait UI not detected.";
                return null;
            }

            var agentBannerInterface = (AgentBannerInterface*)agentInterface.Address;
            Storage* storage = agentBannerInterface->Data;
            if (storage == null)
            {
                errorMessage = "Party Members UI could not be found.";
                return null;
            }

            ref Storage.CharacterData characterData = ref storage->Characters[partySlotIndex];
            ExportedPortraitData exportedData;

            fixed (CharaViewPortrait* targetCharaViewPortrait = &characterData.CharaView)
            {
                try
                {
                    targetCharaViewPortrait->ExportPortraitData(&exportedData);
                }
                catch (AccessViolationException ex)
                {
                    errorMessage = $"Memory access violation calling ExportPortraitData for slot {partySlotIndex + 1}.";
                    log.Error(ex, errorMessage);
                    return null;
                }
                catch (Exception ex)
                {
                    errorMessage = $"Exception calling ExportPortraitData for slot {partySlotIndex + 1}: {ex.Message}";
                    log.Error(ex, errorMessage);
                    return null;
                }

                byte portraitClassJobId = targetCharaViewPortrait->PortraitCharacterData.ClassJobId;
                if (portraitClassJobId == 0)
                {
                    errorMessage = $"Party slot {partySlotIndex + 1} appears to be empty or has invalid data (ClassJob ID is 0).";
                    return null;
                }

                byte race = targetCharaViewPortrait->PortraitCharacterData.CustomizeData.Data[0];
                string jobAbbr = GetClassJobAbbreviation(portraitClassJobId);
                string playerName = characterData.Name1.ToString();
                ushort bannerFrame;
                ushort bannerDecoration;

                fixed (Storage.CharacterData* characterDataPtr = &characterData)
                {
                    byte* baseAddress = (byte*)characterDataPtr;
                    bannerFrame = *(ushort*)(baseAddress + MemoryOffsets.BannerCharacterData.BannerFrame);
                    bannerDecoration = *(ushort*)(baseAddress + MemoryOffsets.BannerCharacterData.BannerDecoration);
                }

                return new StolenPortraitInfo(
                    exportedData,
                    bannerFrame,
                    bannerDecoration,
                    portraitClassJobId,
                    jobAbbr,
                    race,
                    string.IsNullOrWhiteSpace(playerName) ? null : playerName);
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error accessing duty data for slot {partySlotIndex + 1}: {ex.Message}";
            log.Error(ex, $"Unexpected error in TryGetDutyPortraitData for slot {partySlotIndex + 1}");
            return null;
        }
    }

    public string GetClassJobAbbreviation(byte classJobId)
    {
        if (classJobAbbrCache.TryGetValue(classJobId, out var cachedAbbr))
            return cachedAbbr;

        const string fallbackAbbr = "?";
        if (classJobSheet == null)
            return fallbackAbbr;

        try
        {
            if (classJobSheet.TryGetRow(classJobId, out var jobRow))
            {
                string abbrString = jobRow.Abbreviation.ToString();
                if (!string.IsNullOrEmpty(abbrString))
                {
                    classJobAbbrCache[classJobId] = abbrString;
                    return abbrString;
                }
            }
            classJobAbbrCache[classJobId] = fallbackAbbr;
            return fallbackAbbr;
        }
        catch (Exception ex)
        {
            log.Error(ex, $"Failed to get ClassJob abbreviation for ID {classJobId}");
            classJobAbbrCache[classJobId] = fallbackAbbr;
            return fallbackAbbr;
        }
    }
}
