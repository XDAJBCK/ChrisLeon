using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace PortraitStudio;

public sealed partial class Plugin
{
    private string search = "", code = "", name = "", tags = "", picked = "", deleting = "";
    private bool minimized;
    private Vector2 miniPosition;
    private int sort;
    private bool favorites;
    private ImportFlags mask = ImportFlags.All;
    private static string SafeText(string s) => s.Replace("%", "%%");
    private void Draw()
    {
        try
        {
            dutyCache.ProcessPendingImages();
            FinishPreviews();
            dialogs.Draw();
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Left)) gesture = null;
            if ((!open && !compact) || ImGui.IsMouseClicked(ImGuiMouseButton.Left)) scrub.Reset();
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
            if (compact && !open) DrawCompactEditor();
            if (!open) return;
            using var theme = new Glass();
            if (minimized)
            {
                var style = ImGui.GetStyle();
                var size = new Vector2(ImGui.CalcTextSize("Portrait Studio").X + 7.5f * Glass.U + 2 * style.ItemSpacing.X,
                    2 * Glass.U) + 2 * style.WindowPadding;
                var vp = ImGui.GetMainViewport();
                miniPosition = Vector2.Clamp(miniPosition, vp.WorkPos, Vector2.Max(vp.WorkPos, vp.WorkPos + vp.WorkSize - size));
                ImGui.SetNextWindowPos(miniPosition);
                ImGui.SetNextWindowSize(size);
                bool visible = ImGui.Begin("###PortraitStudioMinimized", ref open,
                    ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoMove);
                try
                {
                    if (visible)
                    {
                        Glass.Header(textures, "Portrait Studio", ImGui.GetContentRegionAvail().X, ref open, ref minimized);
                        miniPosition = ImGui.GetWindowPos();
                    }
                }
                finally { ImGui.End(); }
                if (!open) minimized = false;
                return;
            }
            ImGui.SetNextWindowSize(new Vector2(790, 690), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSizeConstraints(new Vector2(560,380),new Vector2(6000,6000));
            var show = ImGui.Begin("Portrait Studio###ChrisLeonPortraitStudio", ref open, ImGuiWindowFlags.NoTitleBar);
            try
            {
                if (show)
                {
                    Glass.Header(textures, "Portrait Studio", ImGui.GetContentRegionAvail().X, ref open, ref minimized);
                    if (minimized) miniPosition = ImGui.GetWindowPos();
                    else Tabs();
                }
            }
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
        if(!config.PlateButton)return;
        OwnOverlay();
        var card = gui.GetAddonByName("CharaCard");
        if (!config.PlateButton || card.IsNull || !card.IsReady || !card.IsVisible) return;
        DrawCaptureBar((FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase*)card.Address,false);
    }
    private unsafe void DrawCaptureBar(FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase* native,bool own)
    {
        using var theme = new Glass();
        var save=T("儲存至收藏庫","Save to collection","コレクションに保存");
        var copy=T("複製代碼","Copy code","コードをコピー");
        var screen=ImGui.GetIO().DisplaySize;
        const float plateScale=1.12f;
        var unit=Glass.U*plateScale;
        var longest=Math.Max(ImGui.CalcTextSize(save).X,Math.Max(ImGui.CalcTextSize(copy).X,ImGui.CalcTextSize("Portrait Studio").X))*plateScale;
        var natural=longest+unit*1.75f;
        var stack=screen.X<3*natural+56;
        var buttons=stack?1:3;
        var width=Math.Clamp((float)native->GetScaledWidth(true),Math.Min(screen.X-12,buttons*natural+28+(buttons-1)*6),Math.Max(screen.X-12,0));
        width=Math.Max(80,Math.Min(width,buttons*(natural+unit*3)+28+(buttons-1)*6));
        var buttonWidth=MathF.Floor((width-28-(buttons-1)*6)/buttons);
        var height=24+MathF.Ceiling((stack?3:1)*2.45f*unit)+(stack?14:0);
        var x=Math.Clamp(native->X+(native->GetScaledWidth(true)-width)*.5f,0,Math.Max(0,screen.X-width));
        float y=native->Y+native->GetScaledHeight(true)+4;
        if(y+height>screen.Y && native->Y>=height+4)y=native->Y-height-4;
        ImGui.SetNextWindowPos(new(x,Math.Clamp(y,0,Math.Max(0,screen.Y-height))));
        ImGui.SetNextWindowSize(new(width,height));
        bool show=ImGui.Begin(own?"###PortraitStudioOwn":"###PortraitStudioPlate", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing);
        try
        {
            if(!show)return;
            ImGui.SetWindowFontScale(plateScale);
            if(Glass.Button(save,buttonWidth,true,2.45f)){if(own)CaptureSelected(native,false);else Plate();}
            if(!stack)ImGui.SameLine();
            if(Glass.Button(copy,buttonWidth,false,2.45f)){if(own)CaptureSelected(native,true);else Plate(true);}
            if(!stack)ImGui.SameLine();
            if(Glass.Button("Portrait Studio",buttonWidth,false,2.45f))Toggle();
            if(own && Environment.TickCount64<ownFeedbackUntil)ImGui.SetTooltip(SafeText(ownFeedback));
        }
        finally { ImGui.End(); }
    }

    private void Tabs()
    {
        if (ImGui.BeginTabBar("studio"))
        {
            try
            {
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

                Tab(T("銘牌","Adventurer Plate","プレート"), ShowPlate);
                Tab(T("隊伍肖像","Duty Portraits","パーティ"), Browse);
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
        if (ImGui.Checkbox(T("銘牌及肖像列表顯示快捷按鈕","Show plate and portrait list buttons","プレートとポートレート一覧にボタンを表示"), ref config.PlateButton)) Save();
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
        "Own" => T("我的肖像","My portraits","自分の肖像"),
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

    private void GalleryCard(Entry entry,float width)
    {
        ImGui.PushID(entry.Id);
        try{
            bool active=entry.Id==picked;
            float u=Glass.U, height=Math.Clamp(width*.85f,u*4,u*9);
            var size=new Vector2(width,height);
            var startPos=ImGui.GetCursorScreenPos();
            var draw=ImGui.GetWindowDrawList();
            ImGui.BeginGroup();
            try{
                if(ImGui.InvisibleButton("##card",size))Pick(entry);
                bool hover=ImGui.IsItemHovered();
                if(hover)ImGui.SetTooltip(SafeText(entry.Name));
                draw.AddRectFilled(startPos,startPos+size,ImGui.GetColorU32(new Vector4(.14f,.1f,.20f,1)),8);
                var file=library.PreviewFile(entry);
                var image=file==null?null:textures.GetFromFile(file).GetWrapOrDefault();
                if(image!=null&&image.Width>0&&image.Height>0){
                    float ratio=(width/height)*image.Height/image.Width;
                    var uv=new Vector2(Math.Min(1,ratio),Math.Min(1,1/ratio));
                    var origin=(Vector2.One-uv)*new Vector2(.5f,.24f);
                    draw.AddImageRounded(image.Handle,startPos,startPos+size,origin,origin+uv,0xffffffff,8);
                }else{
                    var logo=textures.GetFromManifestResource(typeof(Glass).Assembly,"Studio.png").GetWrapOrDefault();
                    var side=new Vector2(Math.Min(width,height)*.57f);
                    var center=startPos+(size-side)/2;
                    if(logo!=null)draw.AddImage(logo.Handle,center,center+side);
                }
                draw.AddRect(startPos,startPos+size,ImGui.GetColorU32(active?Glass.Light:hover?Glass.Accent:new Vector4(.48f,.38f,.57f,1)),8,ImDrawFlags.None,active?3:1);
                float fav=Math.Min(2*u,width*.36f);
                if(Glass.Button(entry.Favorite?"♥":"♡",fav,entry.Favorite,1.65f))
                    library.Edit(entry.Id,x=>x with { Favorite=!x.Favorite });
                ImGui.SameLine();
                var text=entry.Name.Replace("#","＃");
                if(ImGui.Selectable(text+"###pick",active,ImGuiSelectableFlags.None,new(width-fav-6,1.65f*u)))Pick(entry);
                if(ImGui.IsItemHovered())ImGui.SetTooltip(SafeText(entry.Name));
            }finally{ImGui.EndGroup();}
        }finally{ImGui.PopID();}
    }

    private void Collection()
    {
        var available=ImGui.GetContentRegionAvail().X;
        float filterWidth=MathF.Floor((available-6)/2);
        if(Glass.Button(T("全部","All","すべて"),filterWidth,!favorites,1.8f))favorites=false;
        ImGui.SameLine();
        if(Glass.Button(T("我的最愛","Favorites","お気に入り"),filterWidth,favorites,1.8f))favorites=true;
        ImGui.SetNextItemWidth(available*.41f);
        ImGui.InputTextWithHint("##search",T("搜尋名稱或標籤","Search name or tags","名前・タグを検索"),ref search,128);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(available*.25f);
        ImGui.Combo("##sort", ref sort, new[]{T("最新","Newest","新しい順"), T("最早","Oldest","古い順"), T("名稱","Name","名前順")}, 3);
        ImGui.SameLine();
        if (ImGui.Checkbox(T("縮圖","Thumbnails","サムネイル"), ref config.Thumbnails)) {page=0;Save();}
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
        int perPage = config.Thumbnails ? 4 : 12;
        var last = Math.Max(0,(results.Length-1)/perPage);
        page = Math.Clamp(page,0,last);
        if (ImGui.ArrowButton("prev",ImGuiDir.Left)) page=Math.Max(0,page-1);
        ImGui.SameLine(); ImGui.TextUnformatted($"{page+1} / {last+1}");
        ImGui.SameLine(); if (ImGui.ArrowButton("next",ImGuiDir.Right)) page=Math.Min(last,page+1);
        var visible = results.Skip(page*perPage).Take(perPage).ToArray();
        if (visible.Length==0) {
            ImGui.TextWrapped(T("沒有符合的肖像。可清除搜尋，或從銘牌及隊伍肖像儲存。","No matches. Clear your search or save a portrait from another tab.","該当するポートレートがありません。"));
            return;
        }
        if (!visible.Any(e=>e.Id==picked)) Pick(visible[0]);
        if (ImGui.BeginTable("browser",2))
        {
            try
            {
                ImGui.TableSetupColumn("list"); ImGui.TableSetupColumn("detail");
                ImGui.TableNextColumn();
                if(config.Thumbnails){
                    float width=MathF.Max(64,MathF.Floor((ImGui.GetContentRegionAvail().X-6)/2));
                    for(int i=0;i<visible.Length;i++){
                        if(i%2==1)ImGui.SameLine();
                        GalleryCard(visible[i],width);
                    }
                }else{
                    foreach(var e in visible){
                        ImGui.PushID(e.Id);
                        try{
                            if(ImGui.Selectable((e.Favorite?"★ ":"")+e.Name.Replace("#","＃")+"###pick",picked==e.Id))Pick(e);
                        }finally{ImGui.PopID();}
                    }
                }
                ImGui.TableNextColumn();
                var selected = visible.First(e=>e.Id==picked);
                ImGui.TextColored(Glass.Light,SafeText(selected.Name));
                if(library.PreviewFile(selected) is string file){
                    var tex=textures.GetFromFile(file).GetWrapOrDefault();
                    if(tex!=null && tex.Width>0 && tex.Height>0){
                        var area=ImGui.GetContentRegionAvail().X;
                        var w=MathF.Min(area,Math.Clamp(ImGui.GetWindowHeight()*.4f,130,420)*tex.Width/tex.Height);
                        ImGui.SetCursorPosX(ImGui.GetCursorPosX()+(area-w)/2);
                        ImGui.Image(tex.Handle,new Vector2(w,w*tex.Height/tex.Width));
                        if(ImGui.IsItemHovered()){
                            ImGui.BeginTooltip();
                            try{
                                float h=Math.Min(ImGui.GetIO().DisplaySize.Y*.72f,tex.Height);
                                ImGui.Image(tex.Handle,new Vector2(h*tex.Width/tex.Height,h));
                            }finally{ImGui.EndTooltip();}
                        }
                    }
                }else ImGui.TextDisabled(T("此收藏沒有縮圖","No thumbnail","サムネイルなし"));
                ImGui.BeginDisabled(start==null||mask==ImportFlags.None);
                try{
                    if(Glass.Button(T("套用並編輯","Apply and edit","適用して編集"),ImGui.GetContentRegionAvail().X,true)
                       && Apply(PortraitPreset.FromExportedString(selected.Code)!,mask)){
                        editing=selected.Id;selectEditor=true;
                    }
                }finally{ImGui.EndDisabled();}
                if(start==null)EditorHint();
                Compatibility(selected);
                ImGui.TextUnformatted($"{Source(selected.Source)} · {selected.Captured.ToLocalTime():g}");
            }
            finally { ImGui.EndTable(); }
        }
        var item = visible.First(e=>e.Id==picked);
        ImGui.InputText(T("名稱","Name","名前"),ref name,128);
        ImGui.InputText(T("標籤","Tags","タグ"),ref tags,256);
        if (ImGui.Button(T("儲存名稱及標籤","Save name and tags","名前とタグを保存")) && !string.IsNullOrWhiteSpace(name))
            library.Edit(item.Id,e=>e with { Name=name.Trim(), Tags=tags.Trim() });
        if (!config.Thumbnails) ImGui.SameLine();
        if (!config.Thumbnails && ImGui.Button(item.Favorite ? "★" : "☆")) library.Edit(item.Id,e=>e with { Favorite=!e.Favorite });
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
