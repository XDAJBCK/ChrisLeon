using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace PortraitStudio;

public sealed partial class Plugin
{
    private string search = "", code = "", name = "", tags = "", picked = "", deleting = "";
    private int sort;
    private bool favorites;
    private ImportFlags mask = ImportFlags.All;
    private static string SafeText(string s) => s.Replace("%", "%%");
    private void Draw()
    {
        try
        {
            dutyCache.ProcessPendingFullDataRequests();
            FinishPreviews();
            dialogs.Draw();
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Left)) gesture = null;
            TrackSession();
            TrackNativeEdit();
            if (Environment.TickCount64 >= nextDuty)
            {
                nextDuty = Environment.TickCount64 + 400;
                UpdateAlias();
                CheckOwner();
            }
            Overlay();
            if (config.Grid) Guides();
            if (!open) return;
            ImGui.SetNextWindowSize(new Vector2(760, 590), ImGuiCond.FirstUseEver);
            var show = ImGui.Begin("Portrait Studio###ChrisLeonPortraitStudio", ref open);
            try { if (show) Tabs(); }
            finally { ImGui.End(); }
        }
        catch (Exception ex)
        {
            if (status != ex.Message) log.Error(ex, "Portrait Studio");
            status = ex.Message;
        }
    }

    private unsafe void Overlay()
    {
        var card = gui.GetAddonByName("CharaCard");
        if (!config.PlateButton || card.IsNull || !card.IsReady || !card.IsVisible) return;
        var native = (FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase*)card.Address;
        ImGui.SetNextWindowPos(new Vector2(native->X, native->Y + native->GetScaledHeight(true)));
        ImGui.Begin("###PortraitStudioPlate", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing);
        try
        {
            if (ImGui.Button(T("儲存至收藏庫","Save to collection","コレクションに保存"))) Plate();
            ImGui.SameLine();
            if (ImGui.Button(T("複製代碼","Copy code","コードをコピー"))) Plate(true);
            ImGui.SameLine();
            if (ImGui.Button("Portrait Studio")) Toggle();
        }
        finally { ImGui.End(); }
    }

    private void Tabs()
    {
        if (ImGui.BeginTabBar("studio"))
        {
            try
            {
                Tab("Adventurer Plate", ShowPlate);
                Tab("Duty Portraits", Browse);
                Tab(T("肖像收藏庫","Collection","コレクション"), () =>
                {
                    Collection();
                    if (!ImGui.CollapsingHeader(T("匯入代碼","Import code","コード入力"))) return;
                    ImGui.InputText("HTPS", ref code, 256);
                    if (ImGui.Button(T("從代碼匯入","Import code","コードを取り込む")))
                    {
                        var p = PortraitPreset.FromExportedString(code.Trim());
                        if (p == null) status = T("代碼無效","Invalid code","無効なコード");
                        else
                        {
                            var added = library.Capture(new(p.ToExportedString(),"HTPS",DateTimeOffset.UtcNow,"Import"));
                            status = added ? T("已匯入","Imported","取り込みました") : T("已收藏過","Already saved","登録済み");
                            if (added) code = "";
                        }
                    }
                });

                Tab(T("肖像編輯","Editor","編集"), EditPage, selectEditor);
                selectEditor = false;
                Tab(T("插件設定","Settings","設定"), SettingsPage, selectSettings);
                selectSettings = false;
            }
            finally { ImGui.EndTabBar(); }
        }
        ImGui.Separator();
        ImGui.TextWrapped(SafeText(status));
    }

    private static void Tab(string label, Action draw, bool select = false)
    {
        if (!ImGui.BeginTabItem(label, select ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) return;
        try { draw(); } finally { ImGui.EndTabItem(); }
    }

    private void FolderButton()
    {
        if (ImGui.Button(T("變更收藏資料夾","Change collection folder","保存先を変更")))
            dialogs.OpenFolderDialog(T("收藏資料夾","Collection folder","保存先"), (ok, folder) =>
            {
                if (!ok || string.IsNullOrWhiteSpace(folder)) return;
                try
                {
                    var destination = library.CopyTo(folder);
                    config.LibraryFolder = destination.Folder;
                    Save(); library = destination;
                    status = destination.Folder;
                }
                catch (Exception ex) { status = ex.Message; }
            });
    }

    private void SettingsPage()
    {
        FolderButton(); ImGui.SameLine();
        if (ImGui.Button(T("開啟資料夾","Open folder","フォルダーを開く")))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(library.Folder) { UseShellExecute = true });
        ImGui.TextWrapped(SafeText(library.Folder));
        if (ImGui.Checkbox(T("自動暫存副本隊友（不加入收藏）","Cache party temporarily","パーティを一時保管"),ref config.CacheParty)) Save();
        if (ImGui.Combo("語言 / Language", ref config.Language, new[] {"繁體中文","English","日本語"}, 3)) Save();
        if (ImGui.Checkbox(T("顯示縮圖","Thumbnails","サムネイル"), ref config.Thumbnails)) Save();
        if (ImGui.Checkbox(T("銘牌旁顯示擷取按鈕","Show plate capture buttons","プレートに保存ボタンを表示"), ref config.PlateButton)) Save();
        if (ImGui.Checkbox(T("對齊輔助線","Alignment guides","補助線"), ref config.Grid)) Save();
        if (ImGui.Button(T("備份收藏庫","Back up collection","バックアップ")))
        { library.Backup(); status = library.BackupPath; }
        ImGui.SameLine();
        var restore = T("還原備份","Restore backup","バックアップを復元");
        if (ImGui.Button(restore)) ImGui.OpenPopup("restore");
        if (ImGui.BeginPopup("restore"))
        {
            try
            {
                ImGui.TextWrapped(T("以備份取代目前收藏？","Replace collection with backup?","バックアップで上書きしますか？"));
                if (ImGui.Button(restore)) { library.Restore(); picked = ""; editing = null; status = restore; ImGui.CloseCurrentPopup(); }
            }
            finally { ImGui.EndPopup(); }
        }
        ImGui.TextWrapped(SafeText(library.BackupPath));
    }

    private string Source(string source) => source switch
    {
        "Duty" => T("隊伍","Party","パーティ"), "Plate" => T("冒險者銘牌","Adventurer plate","プレート"),
        "Editor" => T("編輯器","Editor","編集"), _ => T("匯入","Import","インポート")
    };

    private int page;
    private IReadOnlyList<Entry>? cachedItems;
    private (string, bool, int, int) cachedQuery;
    private Entry[] results = [];
    private unsafe void Compatibility(Entry e)
    {
        string Job(byte id) => data.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>()?.TryGetRow(id,out var row) == true ? row.Abbreviation.ToString() : $"#{id}";
        string Race(byte id) => data.GetExcelSheet<Lumina.Excel.Sheets.Race>()?.TryGetRow(id,out var row) == true ? row.Masculine.ToString() : $"#{id}";
        if (e.Job == 0 && e.Race == 0)
            ImGui.TextUnformatted(T("來源職業／種族未記錄","Source job/race unknown","元のジョブ・種族は不明"));
        else
            ImGui.TextWrapped(SafeText(string.Join(" · ", new[]{e.Job == 0 ? "" : Job(e.Job), e.Race == 0 ? "" : Race(e.Race)}.Where(x=>x.Length>0))));
        if (PortraitPreset.FromExportedString(e.Code) is {} preset) ShowPose(preset.BannerTimeline);
        if (!Editor(out var state,out _)) return;
        var character = state->CharaView->PortraitCharacterData;
        if (e.Job != 0 && e.Job != character.ClassJobId)
            ImGui.TextWrapped(T("⚠ 來源職業不同，職業限定姿勢可能無法套用。","Different job: some poses may be unavailable.","ジョブが異なるため、一部のポーズは使用できません。"));
        if (e.Race != 0 && e.Race != character.CustomizeData.Data[0])
            ImGui.TextWrapped(T("⚠ 來源種族不同，姿勢及構圖可能有差異。","Different race: pose and framing may look different.","種族によってポーズや構図が異なる場合があります。"));
    }

    private void Collection()
    {
        ImGui.SetNextItemWidth(180);
        ImGui.InputText(T("搜尋","Search","検索"), ref search, 128);
        ImGui.SameLine(); ImGui.Checkbox(T("最愛","Favorites","お気に入り"), ref favorites);
        ImGui.SameLine(); ImGui.SetNextItemWidth(125);
        ImGui.Combo("##sort", ref sort, new[]{T("最新","Newest","新しい順"), T("最早","Oldest","古い順"), T("名稱","Name","名前順")}, 3);
        ImGui.SameLine();
        if (ImGui.Checkbox(T("縮圖","Thumbnails","サムネイル"), ref config.Thumbnails)) Save();
        var query = (search,favorites,sort,config.Language);
        if (cachedItems != library.Items || query != cachedQuery)
        {
            if (query != cachedQuery) page = 0;
            cachedItems = library.Items; cachedQuery = query;
            var filtered = library.Items.Where(e => (!favorites || e.Favorite) &&
                $"{e.Name} {e.Tags} {Source(e.Source)}".Contains(search,StringComparison.CurrentCultureIgnoreCase));
            results = (sort switch { 1 => filtered.OrderBy(e=>e.Captured), 2 => filtered.OrderBy(e=>e.Name),
                _ => filtered.OrderByDescending(e=>e.Captured) }).ToArray();
        }
        const int perPage = 12;
        var last = Math.Max(0,(results.Length-1)/perPage);
        page = Math.Clamp(page,0,last);
        if (ImGui.ArrowButton("prev",ImGuiDir.Left)) page=Math.Max(0,page-1);
        ImGui.SameLine(); ImGui.TextUnformatted($"{page+1} / {last+1}");
        ImGui.SameLine(); if (ImGui.ArrowButton("next",ImGuiDir.Right)) page=Math.Min(last,page+1);
        var visible = results.Skip(page*perPage).Take(perPage).ToArray();
        if (visible.Length==0) return;
        if (!visible.Any(e=>e.Id==picked)) Pick(visible[0]);
        if (ImGui.BeginTable("browser",2))
        {
            try
            {
                ImGui.TableSetupColumn("list"); ImGui.TableSetupColumn("detail");
                ImGui.TableNextColumn();
                foreach (var e in visible)
                {
                    ImGui.PushID(e.Id);
                    if (config.Thumbnails && library.PreviewFile(e) is string thumb &&
                        ImGui.IsRectVisible(new Vector2(30,48)))
                    {
                        var tex = textures.GetFromFile(thumb).GetWrapOrDefault();
                        if (tex != null) { ImGui.Image(tex.Handle,new Vector2(28,44)); if (ImGui.IsItemClicked()) Pick(e); ImGui.SameLine(); }
                    }
                    if (ImGui.Selectable((e.Favorite?"★ ":"")+e.Name.Replace("#","＃")+"###pick",picked==e.Id)) Pick(e);
                    ImGui.PopID();
                }
                ImGui.TableNextColumn();
                var selected = visible.First(e=>e.Id==picked);
                Compatibility(selected);
                ImGui.TextUnformatted($"{Source(selected.Source)} · {selected.Captured.ToLocalTime():g}");
                if (library.PreviewFile(selected) is string file)
                {
                    var tex = textures.GetFromFile(file).GetWrapOrDefault();
                    if (tex != null && tex.Width>0)
                    {
                        var w=Math.Min(320f,ImGui.GetContentRegionAvail().X);
                        ImGui.Image(tex.Handle,new Vector2(w,w*tex.Height/tex.Width));
                    }
                }
                if (ImGui.Button(T("套用並編輯","Apply and edit","適用して編集")) &&
                    Apply(PortraitPreset.FromExportedString(selected.Code)!,mask))
                { editing=selected.Id; selectEditor=true; }
            }
            finally { ImGui.EndTable(); }
        }
        var item = visible.First(e=>e.Id==picked);
        ImGui.InputText(T("名稱","Name","名前"),ref name,128);
        ImGui.InputText(T("標籤","Tags","タグ"),ref tags,256);
        if (ImGui.Button(T("儲存名稱及標籤","Save name and tags","名前とタグを保存")) && !string.IsNullOrWhiteSpace(name))
            library.Edit(item.Id,e=>e with { Name=name.Trim(), Tags=tags.Trim() });
        ImGui.SameLine();
        if (ImGui.Button(item.Favorite ? "★" : "☆")) library.Edit(item.Id,e=>e with { Favorite=!e.Favorite });
        ImGui.SameLine();
        if (ImGui.Button(T("匯出代碼","Export code","コードをコピー"))) ImGui.SetClipboardText(item.Code);
        ImGui.SameLine();
        if (ImGui.Button(T("刪除","Delete","削除"))) deleting = item.Id;
        if (deleting == item.Id)
        {
            ImGui.SameLine();
            if (ImGui.Button(T("確認刪除","Confirm deletion","削除を確定")))
            {
                if (editing == item.Id) editing = null;
                library.Delete(item.Id);
                deleting = picked = "";
                return;
            }
        }
        if (ImGui.CollapsingHeader(T("選擇套用項目","Choose fields to apply","適用項目")))
        {
            foreach (var flag in Enum.GetValues<ImportFlags>().Where(x=>x is not (ImportFlags.All or ImportFlags.None)))
            {
                var enabled = mask.HasFlag(flag);
                if (ImGui.Checkbox(FieldName(flag),ref enabled)) mask = enabled ? mask|flag : mask&~flag;
            }
        }
        ImGui.BeginDisabled(start == null || mask == ImportFlags.None);
        try
        {
            if (ImGui.Button(T("套用","Apply","適用"))) Apply(PortraitPreset.FromExportedString(item.Code)!,mask);

        }
        finally { ImGui.EndDisabled(); }
        if (start == null) EditorHint();
    }
    private void Pick(Entry e) { picked=e.Id; name=e.Name; tags=e.Tags; deleting=""; }
    private void EditorHint() => ImGui.TextWrapped(T("請先開啟遊戲原生的肖像編輯器。","Open the game's portrait editor first.","ゲーム内のポートレート編集を開いてください。"));
    private string FieldName(ImportFlags f)
    {
        string[] zh = ["背景","外框","裝飾","姿勢","表情","環境光亮度","環境光顏色","方向光亮度","方向光顏色","光源垂直角度","光源水平角度","動作時間","鏡頭位置","鏡頭目標","頭部方向","眼神方向","縮放","旋轉"];
        string[] ja = ["背景","フレーム","装飾","ポーズ","表情","環境光の明るさ","環境光の色","照明の明るさ","照明の色","照明の垂直角度","照明の水平角度","再生位置","カメラ位置","注視点","顔の向き","視線","ズーム","回転"];
        var index = System.Numerics.BitOperations.TrailingZeroCount((uint)f);
        return T(zh[index], f.ToString(), ja[index]);
    }
}
