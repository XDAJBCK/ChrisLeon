using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace PortraitStudio;

internal static class MemoryOffsets
{
    internal static class BannerCharacterData
    {
        // Based on BannerData in FFXIVClientStructs/FFXIV/Client/Game/UI/CharaCard.cs
        // reused inside AgentBannerInterface (Party/Duty Portraits):
        // Title is at 0x750, BannerData starts 0x40 bytes before at 0x710.
        // 0x710 + 0x2E = 0x73E (BannerFrame), 0x710 + 0x2A = 0x73A (BannerDecoration).
        public const int BannerFrame = 0x73E;
        public const int BannerDecoration = 0x73A;
    }
}

internal enum FetchState
{
    WaitingDelay,
    Queued,
    InFlight,
    Succeeded,
    Failed
}

internal readonly struct StolenPortraitInfo
{
    public readonly ExportedPortraitData PortraitData;
    public readonly ushort BannerFrame;
    public readonly ushort BannerDecoration;
    public readonly byte ClassJobId;
    public readonly string ClassJobAbbreviation;
    public readonly byte Race;
    public readonly DateTime Timestamp;
    public readonly string? PlayerName;

    public StolenPortraitInfo(
        ExportedPortraitData data,
        ushort frame,
        ushort decoration,
        byte jobId,
        string jobAbbr,
        byte race = 0,
        string? playerName = null)
    {
        PortraitData = data;
        BannerFrame = frame;
        BannerDecoration = decoration;
        ClassJobId = jobId;
        ClassJobAbbreviation = jobAbbr;
        Race = race;
        Timestamp = DateTime.Now;
        PlayerName = playerName;
    }

    public unsafe PortraitPreset ToPortraitPreset()
    {
        var data = PortraitData;
        var preset = new PortraitPreset
        {
            BannerFrame = BannerFrame,
            BannerDecoration = BannerDecoration
        };
        preset.ReadExportedPortraitData(&data);
        return preset;
    }
}

internal struct CachedPortraitData
{
    public readonly string PlayerName;
    public readonly uint ClientObjectId;
    public readonly int SlotIndex;
    public readonly byte ClassJobId;
    public readonly string ClassJobAbbreviation;
    public readonly DateTime Timestamp;

    public FetchState State { get; private set; }
    public DateTime LastBasicUpdateTimestamp { get; private set; }
    public bool NeedsFullDataFetchAttempt { get; private set; }

    public StolenPortraitInfo? FullPortraitData { get; private set; }
    public string? TemporaryImagePath { get; private set; }

    public CachedPortraitData(
        string playerName,
        uint clientObjectId,
        int slotIndex,
        byte classJobId,
        string classJobAbbreviation,
        DateTime timestamp)
    {
        PlayerName = playerName ?? string.Empty;
        ClientObjectId = clientObjectId;
        SlotIndex = slotIndex;
        ClassJobId = classJobId;
        ClassJobAbbreviation = classJobAbbreviation ?? "?";
        Timestamp = timestamp;
        LastBasicUpdateTimestamp = timestamp;
        State = FetchState.WaitingDelay;
        NeedsFullDataFetchAttempt = true;
        FullPortraitData = null;
        TemporaryImagePath = null;
    }

    private CachedPortraitData(
        CachedPortraitData original,
        StolenPortraitInfo? fullData,
        string? imagePath,
        bool needsFetch,
        FetchState state,
        DateTime timestamp,
        DateTime basicTimestamp)
    {
        PlayerName = original.PlayerName;
        ClientObjectId = original.ClientObjectId;
        SlotIndex = original.SlotIndex;
        ClassJobId = original.ClassJobId;
        ClassJobAbbreviation = original.ClassJobAbbreviation;
        FullPortraitData = fullData;
        TemporaryImagePath = imagePath;
        NeedsFullDataFetchAttempt = needsFetch;
        State = state;
        Timestamp = timestamp;
        LastBasicUpdateTimestamp = basicTimestamp;
    }

    public CachedPortraitData WithFullData(StolenPortraitInfo? fetchedData, string? imagePath)
    {
        var newState = fetchedData != null ? FetchState.Succeeded : FetchState.Failed;
        return new CachedPortraitData(
            original: this,
            fullData: fetchedData,
            imagePath: imagePath,
            needsFetch: false,
            state: newState,
            timestamp: DateTime.Now,
            basicTimestamp: LastBasicUpdateTimestamp);
    }

    public CachedPortraitData WithFetchQueued()
    {
        return new CachedPortraitData(
            original: this,
            fullData: FullPortraitData,
            imagePath: TemporaryImagePath,
            needsFetch: false,
            state: FetchState.Queued,
            timestamp: Timestamp,
            basicTimestamp: LastBasicUpdateTimestamp);
    }
}
