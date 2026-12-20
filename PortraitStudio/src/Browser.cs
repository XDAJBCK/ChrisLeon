using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace PortraitStudio;

public sealed partial class Plugin
{
    private static readonly string[] Jobs = "- GLA PGL MRD LNC ARC CNJ THM CRP BSM ARM GSM LTW WVR ALC CUL MIN BTN FSH PLD MNK WAR DRG BRD WHM BLM ACN SMN SCH ROG NIN MCH DRK AST SAM RDM BLU GNB DNC RPR SGE VPR PCT".Split(' ');
    private uint selectedDutyObjectId;

    private unsafe void ShowPlate()
    {
        ImGui.TextWrapped(T("開啟路人的冒險者銘牌，按「儲存至收藏庫」即可永久保存。","Open an adventurer plate and save it directly.","プレートを開いてコレクションに保存してください。"));
        if (ImGui.Checkbox(T("銘牌旁顯示按鈕","Show button on plate","プレートにボタンを表示"),ref config.PlateButton)) Save();
        var agent = AgentCharaCard.Instance();
        if (agent == null || !agent->IsAgentActive() || agent->Data == null ||
            !agent->Data->CharaView.CharaViewPortraitCharacterLoaded) return;
        var d=agent->Data;
        ImGui.Separator();
        ImGui.TextUnformatted(d->Name.ToString());
        if (d->CharaView.GetCharacter()!=null) ShowPose(d->CharaView.GetCharacter()->Timeline.BannerTimelineRowId);
        if (ImGui.Button(T("儲存至收藏庫","Save to collection","コレクションに保存"))) Plate();
        ImGui.SameLine();
        if (ImGui.Button(T("複製代碼","Copy code","コードをコピー"))) Plate(true);
        var tex=d->PortraitTexture;
        if (tex != null && tex->D3D11ShaderResourceView != null)
        {
            var area=ImGui.GetContentRegionAvail();
            var w=Math.Clamp(Math.Min(area.X,(area.Y-50)*.6f),40,320);
            ImGui.Image(new ImTextureID((nint)tex->D3D11ShaderResourceView),new Vector2(w,w/.6f));
        }
    }

    private (FontAwesomeIcon Icon, Vector4 Color, string Tooltip) DutyEntryStatus(CachedPortraitData entry) => entry.State switch
    {
        FetchState.WaitingDelay => (FontAwesomeIcon.HourglassHalf, ImGuiColors.DalamudGrey, T("等待肖像載入中…","Waiting for portrait to settle...","読み込み待機中…")),
        FetchState.Queued or FetchState.InFlight => (FontAwesomeIcon.Sync, ImGuiColors.DalamudYellow, T("正在讀取肖像資料…","Fetching portrait data...","ポートレート取得中…")),
        FetchState.Succeeded when entry.TemporaryImagePath == null => (FontAwesomeIcon.HourglassHalf, ImGuiColors.DalamudYellow, T("已取得肖像設定，等待預覽圖","Portrait data ready; waiting for preview","設定取得済み・画像待機中")),
        FetchState.Succeeded => (FontAwesomeIcon.CheckCircle, ImGuiColors.ParsedGreen, T("已暫存肖像設定及預覽圖","Portrait settings and preview cached","設定とプレビューを取得済み")),
        _ => (FontAwesomeIcon.TimesCircle, ImGuiColors.DalamudRed, T("讀取失敗","Failed to fetch portrait","取得失敗"))
    };

    private void Browse()
    {
        var currentState = dutyCache.GetCurrentCacheState();
        var populated = currentState
            .Where(c => c.HasValue)
            .Select(c => c!.Value)
            .OrderBy(c => c.SlotIndex)
            .ToList();

        if (selectedDutyObjectId != 0 && !populated.Any(c => c.ClientObjectId == selectedDutyObjectId))
        {
            selectedDutyObjectId = 0;
            dutyDisplay.SetData(null);
        }

        CachedPortraitData? selected = selectedDutyObjectId == 0
            ? null
            : populated.Cast<CachedPortraitData?>().FirstOrDefault(c => c!.Value.ClientObjectId == selectedDutyObjectId);

        dutyDisplay.SetData(selected);

        ImGui.TextWrapped(T(
            "副本開啟隊伍肖像介面時會自動暫存各隊員肖像。選取後按「儲存至收藏庫」即可永久保存。",
            "Caches party member portraits when the Party Members UI is open or updated. Select one to save or copy.",
            "コンテンツ内でパーティメンバーのポートレート表示時に自動一時保管します。選択して保存してください。"));

        if (ImGui.Button(T("清除暫存","Clear Cache","キャッシュ削除")))
        {
            dutyCache.ClearCache();
            selectedDutyObjectId = 0;
            dutyDisplay.SetData(null);
        }
        ImGui.SameLine();
        if (ImGui.Button(T("重新讀取","Refresh","再取得")))
            dutyCache.RefreshActiveSlots();

        ImGui.Separator();
        var area = ImGui.GetContentRegionAvail();
        float h = Math.Max(140, area.Y - 42);
        bool left = ImGui.BeginChild("list", new Vector2(area.X * .4f, h));
        try
        {
            if (left)
            {
                if (populated.Count == 0)
                {
                    ImGui.TextWrapped(T(
                        "尚無暫存肖像。進入副本開啟隊伍肖像介面後會自動讀取。",
                        "Cache is empty. Open the Party Members UI in a duty to populate.",
                        "キャッシュが空です。コンテンツ内でパーティ肖像を表示すると自動取得します。"));
                }
                else
                {
                    foreach (var entry in populated)
                    {
                        var (icon, color, tooltip) = DutyEntryStatus(entry);
                        var label = $" Slot {entry.SlotIndex + 1}: {entry.PlayerName.Replace("#", "＃")} ({entry.ClassJobAbbreviation})";
                        bool isSelected = entry.ClientObjectId == selectedDutyObjectId;

                        using var id = ImRaii.PushId((int)entry.ClientObjectId);
                        using (var font = ImRaii.PushFont(UiBuilder.IconFont))
                        using (var col = ImRaii.PushColor(ImGuiCol.Text, color))
                            ImGui.TextUnformatted(icon.ToIconString());

                        ImGui.SameLine();
                        if (ImGui.Selectable(label + "###duty_" + entry.SlotIndex, isSelected))
                        {
                            selectedDutyObjectId = isSelected ? 0 : entry.ClientObjectId;
                            dutyDisplay.SetData(isSelected ? null : entry);
                        }
                        if (ImGui.IsItemHovered())
                            ImGui.SetTooltip(tooltip);
                    }
                }
            }
        }
        finally { ImGui.EndChild(); }

        ImGui.SameLine();
        bool right = ImGui.BeginChild("details", new Vector2(0, h));
        try
        {
            if (!right) return;
            if (selected is not { } current)
            {
                ImGui.TextWrapped(T("請從左側選擇肖像。","Select a portrait from the list.","左の一覧から選択してください。"));
                return;
            }

            ImGui.TextUnformatted($"Slot {current.SlotIndex + 1} - {current.PlayerName} ({current.ClassJobAbbreviation})");
            if (current.FullPortraitData is not { } info)
            {
                ImGui.TextUnformatted($"{current.Timestamp:G}");
                ImGui.Separator();
                var (_, color, tooltip) = DutyEntryStatus(current);
                using var col = ImRaii.PushColor(ImGuiCol.Text, color);
                ImGui.TextWrapped(tooltip);
                return;
            }

            var preset = info.ToPortraitPreset();
            var codeStr = preset.ToExportedString();
            ShowPose(preset.BannerTimeline);
            ImGui.TextUnformatted($"{current.Timestamp:G}");
            ImGui.Separator();

            var space = ImGui.GetContentRegionAvail();
            float imageHeight = Math.Max(140, space.Y - 90);
            dutyDisplay.Draw(new Vector2(space.X, imageHeight));

            if (ImGui.Button(T("儲存至收藏庫","Save to collection","コレクションに保存")))
            {
                byte[]? previewBytes = null;
                if (!string.IsNullOrEmpty(current.TemporaryImagePath) && File.Exists(current.TemporaryImagePath))
                {
                    try { previewBytes = File.ReadAllBytes(current.TemporaryImagePath); }
                    catch (Exception ex) { log.Warning(ex, "Could not read cached duty portrait image for collection."); }
                }
                var entry = new Entry(
                    codeStr,
                    current.PlayerName,
                    new DateTimeOffset(current.Timestamp.ToUniversalTime()),
                    "Duty",
                    Preview: previewBytes,
                    Job: info.ClassJobId,
                    Race: info.Race);
                SaveEntry(entry);
            }
            ImGui.SameLine();
            if (ImGui.Button(T("複製代碼","Copy PortraitHelper String","コードをコピー")))
                ImGui.SetClipboardText(codeStr);

            ImGui.BeginDisabled(start == null);
            try
            {
                if (ImGui.Button(T("直接套用","Apply","適用")))
                    Apply(preset, ImportFlags.All);
            }
            finally { ImGui.EndDisabled(); }
            if (start == null) EditorHint();
        }
        finally { ImGui.EndChild(); }
    }
}
