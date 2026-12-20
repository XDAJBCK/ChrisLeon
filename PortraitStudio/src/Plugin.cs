using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace PortraitStudio;

[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public int Language;
    public string LibraryFolder = "";
    public bool CacheParty = true;
    public bool Grid;
    public bool PlateButton = true;
    public bool Thumbnails = true;
}

public sealed partial class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IGameGui gui;
    private readonly ITextureProvider textures;
    private readonly ITextureReadbackProvider readback;
    private readonly IPluginLog log;
    private readonly Settings config;
    private CollectionStore library;
    private readonly IDataManager data;
    private readonly DutyPortraitDataService dutyData;
    private readonly DutyPortraitCaptureService dutyCapture;
    private readonly DutySlotCacheService dutyCache;
    private readonly CachedPortraitDisplay dutyDisplay;
    private readonly Dalamud.Interface.ImGuiFileDialog.FileDialogManager dialogs = new();
    private readonly List<(PortraitPreset Preset, bool Dirty)> history = [];
    private string? gesture;
    private bool folderReady => !string.IsNullOrWhiteSpace(config.LibraryFolder);
    private void Remember(PortraitPreset p, bool dirty)
    {
        if (history.Count == 32) history.RemoveAt(0);
        history.Add((p,dirty));
    }
    private readonly CommandInfo command;
    private bool open, alias, selectEditor, compact;
    private string status = "";
    private (nint State, int Gear, int Type, int Banner) session;
    private PortraitPreset? start;
    private string? editing;
    private bool originalDirty;
    private long nextDuty;
    private readonly CancellationTokenSource stop = new();
    private readonly Dictionary<string, Task<byte[]>> previews = new();

    private readonly IPlayerState player;
    private ulong owner;
    private bool CheckOwner()
    {
        var id = player.IsLoaded ? player.ContentId : 0;
        if (owner != id)
        {
            if (owner != 0) dutyCache.ClearCache();
            owner=id;
            selectedDutyObjectId = 0;
            dutyDisplay.SetData(null);
        }
        return id != 0;
    }

    public Plugin(IPlayerState player, IDalamudPluginInterface pi, ICommandManager commands, IGameGui gui,
        IDataManager data, ITextureProvider textures, ITextureReadbackProvider readback, IFramework framework, IClientState client, IPluginLog log)
    {
        this.player = player; this.pi = pi; this.data = data;
        this.commands = commands;
        this.gui = gui;
        this.textures = textures;
        this.readback = readback;
        this.log = log;
        config = pi.GetPluginConfig() as Settings ?? new();
        library = new(folderReady && Directory.Exists(config.LibraryFolder) ? config.LibraryFolder : pi.ConfigDirectory.FullName);
        if (folderReady && !Directory.Exists(config.LibraryFolder)) config.LibraryFolder = "";
        dutyData = new DutyPortraitDataService(data, log, gui);
        dutyCapture = new DutyPortraitCaptureService(log, pi, gui, data, textures);
        dutyCache = new DutySlotCacheService(log, framework, gui, client, dutyData, dutyCapture, pi, () => config.CacheParty);
        dutyDisplay = new CachedPortraitDisplay(log, textures);
        command = new((_, _) => Toggle()) { HelpMessage = "Open Portrait Studio" };
        commands.AddHandler("/portraitstudio", command);
        UpdateAlias();
        pi.UiBuilder.Draw += Draw;
        pi.UiBuilder.OpenMainUi += Toggle;
        pi.UiBuilder.OpenConfigUi += OpenSettings;
    }

    private void UpdateAlias()
    {
        var original = pi.InstalledPlugins.Any(x => x.InternalName == "PortraitStealer");
        if (alias && original) ReleaseAlias();
        if (!original && !alias && !commands.Commands.ContainsKey("/psteal"))
            alias = commands.AddHandler("/psteal", command);
    }

    private void ReleaseAlias()
    {
        if (alias && commands.Commands.TryGetValue("/psteal", out var owner) && ReferenceEquals(owner, command))
            commands.RemoveHandler("/psteal");
        alias = false;
    }

    private void Toggle() { compact = false; open = minimized || !open; minimized = false; if (open) library.Refresh(); }
    private bool selectSettings;
    private void OpenSettings() { minimized = false; compact = false; open = true; selectSettings = true; }
    private string T(string zh, string en, string ja) => config.Language switch { 1 => en, 2 => ja, _ => zh };
    private void Save() => pi.SavePluginConfig(config);
    private unsafe bool Editor(out AgentBannerEditorState* s, out AddonBannerEditor* a)
    {
        var addon = gui.GetAddonByName("BannerEditor");
        s = null; a = null;
        if (addon.IsNull || !addon.IsReady || !addon.IsVisible) return false;
        var ed = AgentBannerEditor.Instance();
        if (ed == null || !ed->IsAgentActive() || ed->EditorState == null) return false;
        s = ed->EditorState;
        a = (AddonBannerEditor*)addon.Address;
        return a->CameraZoomSlider != null && a->ImageRotation != null && a->PlayAnimationCheckbox != null &&
            a->NumBlockingAddons == 0 && s->CharaView != null && s->CharaView->CharaViewPortraitCharacterLoaded &&
            s->CharaView->GetCharacter() != null && s->FrameCountdown <= 0 && s->CloseDialogAddonId == 0;
    }

    private (PortraitPreset Preset,bool Dirty)? nativeGesture;
    private unsafe void TrackNativeEdit()
    {
        if (start == null || !Editor(out var s,out var a)) { nativeGesture=null; return; }
        var mouse = ImGui.GetMousePos();
        bool inside = mouse.X >= a->X && mouse.Y >= a->Y && mouse.X < a->X+a->GetScaledWidth(true) &&
            mouse.Y < a->Y+a->GetScaledHeight(true) && !ImGui.GetIO().WantCaptureMouse;
        if (nativeGesture is { } g && !ImGui.IsMouseDown(ImGuiMouseButton.Left) && !ImGui.IsMouseDown(ImGuiMouseButton.Right))
        {
            nativeGesture=null;
            var now=PortraitPreset.FromState();
            if ((now with { AnimationProgress=g.Preset.AnimationProgress }) != g.Preset)
                Remember(g.Preset,g.Dirty);
        }
        if (inside && nativeGesture==null && (ImGui.IsMouseClicked(ImGuiMouseButton.Left) ||
            ImGui.IsMouseClicked(ImGuiMouseButton.Right) || ImGui.GetIO().MouseWheel != 0))
            nativeGesture=(PortraitPreset.FromState(),s->HasDataChanged);
    }

    private unsafe void TrackSession()
    {
        if (!Editor(out var s, out _))
        {
            var addon = gui.GetAddonByName("BannerEditor");
            if (addon.IsNull || !addon.IsVisible) { compact = false; scrub.Reset(); start = null; history.Clear(); gesture=null; session = default; }
            return;
        }
        var current = ((nint)s, s->OpenerEnabledGearsetIndex, (int)s->OpenType, (int)s->BannerEntry.BannerIndex);
        if (session == current && start != null) return;
        if (start == null)
        {
            compact = !open;
            selectEditor = open;
            selectSettings = false;
        }
        scrub.Reset(); nativeGesture=null; editing = null; session = current; start = PortraitPreset.FromState(); history.Clear(); gesture=null;
        originalDirty = s->HasDataChanged;
        ReadDefaults(s->CharaView);
    }

    private unsafe bool Apply(PortraitPreset p, ImportFlags flags, bool remember = true)
    {
        TrackSession();
        if (start == null || !Editor(out var state, out var addon)) return false;
        var before = PortraitPreset.FromState();
        var dirty = state->HasDataChanged;
        var skipped = EditorImport.Apply(state, addon, p, flags);
        if (remember && (flags & ~skipped) != 0) Remember(before,dirty);
        status = (flags & ~skipped) == 0 ? "" : AppliedText;
        if (skipped != ImportFlags.None)
            status += T(" 保留目前設定："," Kept current: "," 現在の設定を維持：") +
                string.Join("、", Enum.GetValues<ImportFlags>().Where(f => f != ImportFlags.None &&
                    f != ImportFlags.All && skipped.HasFlag(f)).Select(f => FieldName(f) + (f == ImportFlags.BannerBg ? $" #{p.BannerBg}" : "")));
        if (skipped.HasFlag(ImportFlags.BannerTimeline))
            status+=" · "+PoseName(p.BannerTimeline)+" · "+PoseReason(p.BannerTimeline,state->CharaView->PortraitCharacterData.ClassJobId);
        return (flags & ~skipped) != 0;
    }

    private unsafe void Capture(CharaViewPortrait* view, ushort frame, ushort accent, string name,
        string source, Texture* texture, bool copy = false)
    {
        ExportedPortraitData data = default;
        view->ExportPortraitData(&data);
        var p = new PortraitPreset { BannerFrame = frame, BannerDecoration = accent };
        p.ReadExportedPortraitData(&data);
        var e = new Entry(p.ToExportedString(), name, DateTimeOffset.UtcNow, source, Job: view->PortraitCharacterData.ClassJobId, Race: view->PortraitCharacterData.CustomizeData.Data[0]);
        if (copy) { ImGui.SetClipboardText(e.Code); return; }
        SaveEntry(e);
        if (texture != null && texture->D3D11ShaderResourceView != null &&
            !previews.ContainsKey(e.Id) && library.Items.First(x => x.Id == e.Id).ImageKey == null)
            previews[e.Id] = Snapshot(texture);
    }

    private unsafe Task<byte[]> Snapshot(Texture* texture)
    {
        Dalamud.Interface.Textures.TextureWraps.IDalamudTextureWrap borrowed = new BorrowedTexture(
            (nint)texture->D3D11ShaderResourceView, (int)texture->ActualWidth, (int)texture->ActualHeight);
        return EncodePreview(borrowed.CreateWrapSharingLowLevelResource(), stop.Token);
    }

    private void SaveEntry(Entry e)
    {
        status = library.Capture(e) ? T("已收藏","Saved","保存済み") : T("已收藏過","Already saved","登録済み");
    }

    private sealed record BorrowedTexture(nint Address, int Width, int Height) : Dalamud.Interface.Textures.TextureWraps.IDalamudTextureWrap
    {
        public ImTextureID Handle => new(Address);
        public void Dispose() { }
    }
    private async Task<byte[]> EncodePreview(Dalamud.Interface.Textures.TextureWraps.IDalamudTextureWrap wrap, CancellationToken token)
    {
        using (wrap)
        using (var stream = new MemoryStream())
        {
            await readback.SaveToStreamAsync(wrap, new Guid("1b7cfaf4-713f-473c-bbcd-6137425faeaf"),
                stream, leaveWrapOpen: true, leaveStreamOpen: true, cancellationToken: token).ConfigureAwait(false);
            return stream.ToArray();
        }
    }
    private void FinishPreviews()
    {
        if (previews.Count == 0) return;
        foreach (var (id, task) in previews.Where(x => x.Value.IsCompleted).ToArray())
        {
            previews.Remove(id);
            if (task.IsCompletedSuccessfully) library.Edit(id, e => e with { Preview = task.Result });
            else if (task.Exception != null) log.Warning(task.Exception, "Could not save portrait thumbnail");
        }
    }

    private unsafe void Plate(bool copy = false)
    {
        var agent = AgentCharaCard.Instance();
        if (agent == null || !agent->IsAgentActive() || agent->Data == null ||
            !agent->Data->CharaView.CharaViewPortraitCharacterLoaded)
        { status = T("請先開啟冒險者銘牌。","Open an adventurer plate first.","先にポートレートを表示してください。"); return; }
        var d = agent->Data;
        Capture(&d->CharaView, d->BannerFrame, d->BannerDecoration, d->Name.ToString(), "Plate", d->PortraitTexture, copy);
    }

    public void Dispose()
    {
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenMainUi -= Toggle;
        pi.UiBuilder.OpenConfigUi -= OpenSettings;
        ReleaseAlias();
        commands.RemoveHandler("/portraitstudio");
        FinishPreviews();
        dutyDisplay.Dispose();
        dutyCache.Dispose();
        stop.Cancel();
        stop.Dispose();
    }
}
