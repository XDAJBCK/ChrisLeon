using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace XIVPhotoStudio;
public sealed partial class Plugin
{
    private static readonly string[] GuideLabels=["關閉","九宮格","黃金比例","中心線"];
    private bool previewOn,clean,ownedHud,oldUserHide,f8Down,togglePhoto,reposition;
    private Vector2 panelMin,panelSize;
    private long captureStart;
    private Task<IDalamudTextureWrap>? capture;
    private bool StudioBusy=>pending!=0||checking||transition.Busy||restoreUntil!=0||restoreFailed;

    private void StudioControls(float width,bool busy){
        ImGui.Separator();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("構圖輔助線");
        ImGui.SameLine();
        if(ImGui.Checkbox("高清縮放預覽",ref previewOn)&&previewOn)reposition=true;
        if(ImGui.IsItemHovered())ImGui.SetTooltip("顯示完整構圖，不改變輸出尺寸。高清預覽會額外使用顯存。");
        for(int i=0;i<GuideLabels.Length;i++){
            if(i>0)ImGui.SameLine();
            if(Glass.Button(GuideLabels[i]+"##guide",MathF.Floor((width-18)/4),settings.Guide==i,1.7f)){
                settings.Guide=i;Save();
            }
        }
        ImGui.BeginDisabled(busy||restoreFailed);
        if(Glass.Button("隱藏面板",(width-6)*.39f,false)){
            hiddenForPhoto=true;open=false;
        }
        if(ImGui.IsItemHovered())ImGui.SetTooltip("F8 顯示面板，F9 還原解像度");
        ImGui.SameLine();
        ImGui.BeginDisabled(!client.IsGPosing);
        if(Glass.Button("隱藏介面  F8",(width-6)*.61f,true))togglePhoto=true;
        ImGui.EndDisabled();
        ImGui.EndDisabled();
        ImGui.TextDisabled(client.IsGPosing?"F8 顯示介面  ·  F9 還原解像度":"進入 GPOSE 後可用 F8 隱藏介面");
    }

    private void SkipNativeDraw(AddonEvent _, AddonArgs args){
        if(clean && client.IsGPosing)args.PreventOriginal();
    }

    private unsafe void EnterPhoto(){
        var ui=RaptureAtkModule.Instance();
        if(ui==null){status="暫時無法取得遊戲介面。";return;}
        oldUserHide=pi.UiBuilder.DisableUserUiHide;
        clean=true;
        try{
            addons.RegisterListener(AddonEvent.PreDraw, SkipNativeDraw);
            pi.UiBuilder.DisableUserUiHide=true;
            ownedHud=ui->IsUiVisible;
            if(ownedHud)ui->SetUiVisibility(false);
        }catch{
            LeavePhoto();
            status="無法切換介面，已取消。";
        }
    }
    private unsafe void LeavePhoto(){
        togglePhoto=false;
        if(hiddenForPhoto){hiddenForPhoto=false;open=true;}
        if(!clean)return;
        clean=false;open=true;
        addons.UnregisterListener(AddonEvent.PreDraw, SkipNativeDraw);
        pi.UiBuilder.DisableUserUiHide=oldUserHide;
        if(ownedHud){
            try{
                var ui=RaptureAtkModule.Instance();
                if(ui==null)status="遊戲介面未就緒，請使用遊戲顯示快捷鍵還原。";
                else if(Composition.RestoreHud(ownedHud,ui->IsUiVisible))ui->SetUiVisibility(true);
            }catch{status="請使用遊戲的介面顯示快捷鍵還原。";}
            ownedHud=false;
        }
    }
    private void UpdateStudio(bool gpose){
        bool foreground=GetForegroundWindow()==pi.UiBuilder.WindowHandlePtr;
        bool key=(GetAsyncKeyState(0x77)&0x8000)!=0;
        bool toggle=togglePhoto||(key&&!f8Down&&foreground);
        f8Down=key;togglePhoto=false;
        if(clean||hiddenForPhoto){
            if(Composition.StopClean(gpose||(!wasGpose&&hiddenForPhoto),foreground,toggle,pending==1))
                LeavePhoto();
        }else if(gpose&&foreground&&open&&toggle&&!StudioBusy)EnterPhoto();
        if(!gpose&&wasGpose){previewOn=false;DropCapture();}
        if((!open&&!clean)||(!previewOn&&!clean))DropCapture();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo {public uint Size;public RECT Monitor,Work;public uint Flags;}
    [DllImport("user32.dll")]private static extern nint MonitorFromWindow(nint window,uint flags);
    [DllImport("user32.dll")]private static extern bool GetMonitorInfoW(nint monitor,ref MonitorInfo info);
    [DllImport("user32.dll")]private static extern bool ClientToScreen(nint h,ref POINT p);
    private (Vector2 min,Vector2 size) VisibleArea(){
        var vp=ImGui.GetMainViewport();
        var h=pi.UiBuilder.WindowHandlePtr;
        var pt=new POINT();
        var info=new MonitorInfo{Size=(uint)Marshal.SizeOf<MonitorInfo>()};
        if(ClientToScreen(h,ref pt)&&GetMonitorInfoW(MonitorFromWindow(h,2),ref info)){
            var r=info.Monitor;
            var first=Vector2.Max(Vector2.Zero,new(r.Left-pt.X,r.Top-pt.Y));
            var last=Vector2.Min(vp.Size,new(r.Right-pt.X,r.Bottom-pt.Y));
            if(last.X>first.X&&last.Y>first.Y)return(vp.Pos+first,last-first);
        }
        return(vp.Pos,vp.Size);
    }
    private void DropCapture(){
        var task=capture;capture=null;
        if(task==null)return;
        if(task.IsCompletedSuccessfully)task.Result.Dispose();
        else _=task.ContinueWith(t=>{
            if(t.IsCompletedSuccessfully)t.Result.Dispose();
            else _=t.Exception;
        },TaskScheduler.Default);
    }
    private void DrawStudio(){
        try{
            if((!open&&!clean)||hiddenForPhoto||StudioBusy){DropCapture();return;}
            var vp=ImGui.GetMainViewport();
            if(!clean&&!previewOn){
                DropCapture();
                if(settings.Guide!=0)DrawLines(vp.Pos,vp.Size,settings.Guide);
                return;
            }
            if(capture==null){
                captureStart=Environment.TickCount64;
                capture=textures.CreateFromImGuiViewportAsync(new ImGuiViewportTextureArgs{
                    ViewportId=vp.ID,AutoUpdate=true,TakeBeforeImGuiRender=true
                },"Photo Studio");
                return;
            }
            if(!capture.IsCompleted){
                if(Environment.TickCount64-captureStart>4000)throw new TimeoutException();
                return;
            }
            var frame=capture.GetAwaiter().GetResult();
            if(frame.Width<1||frame.Height<1)throw new InvalidOperationException();
            if(clean){
                // Restore the game image above ordinary Dalamud windows, without changing their settings.
                ImGui.GetForegroundDrawList(vp).AddImage(frame.Handle,vp.Pos,vp.Pos+vp.Size,Vector2.Zero,Vector2.One,0xffffffff);
                return;
            }
            var (min,area)=VisibleArea();
            var pad=new Vector2(12);
            min+=pad;area-=2*pad;
            float roomLeft=panelMin.X-min.X-12;
            float roomRight=min.X+area.X-panelMin.X-panelSize.X-12;
            if(panelSize.X>0&&MathF.Max(roomLeft,roomRight)>area.X*.3f){
                if(roomRight>=roomLeft){min.X=panelMin.X+panelSize.X+12;area.X=roomRight;}
                else area.X=roomLeft;
            }
            var size=Composition.Fit(new(frame.Width,frame.Height),area);
            if(size==Vector2.Zero)return;
            var p=min+(area-size)*.5f;
            var draw=ImGui.GetBackgroundDrawList(vp);
            draw.AddRectFilled(p-new Vector2(3),p+size+new Vector2(3),0xff281f19);
            draw.AddImage(frame.Handle,p,p+size,Vector2.Zero,Vector2.One,0xffffffff);
            DrawLines(p,size,settings.Guide);
        }catch{
            DropCapture();previewOn=false;LeavePhoto();
            status="畫面擷取失敗，已退出預覽。請降低解像度再試。";
        }
    }
    private static void DrawLines(Vector2 p,Vector2 size,int guide){
        var d=ImGui.GetBackgroundDrawList(ImGui.GetMainViewport());
        foreach(float f in Composition.Lines(guide)){
            var x=p+new Vector2(size.X*f,0);
            var y=p+new Vector2(0,size.Y*f);
            for(int i=0;i<2;i++){
                uint color=i==0?0x99000000u:0xe6ffffffu;
                float width=color==0x99000000?3:1;
                d.AddLine(x,x+new Vector2(0,size.Y),color,width);
                d.AddLine(y,y+new Vector2(size.X,0),color,width);
            }
        }
    }
}
