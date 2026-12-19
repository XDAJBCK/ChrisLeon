using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace XIVPhotoStudio;
[Serializable]
public sealed class PhotoSettings : Dalamud.Configuration.IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public int Selected { get; set; } = 1;
    public int Guide { get; set; }
    public int Aspect { get; set; }
    public bool RestoreOnExit { get; set; } = true;
}

public sealed partial class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IAddonLifecycle addons;
    private readonly IClientState client;
    private readonly IGameConfig config;
    private readonly ResizeCheck resize=new();
    private int outerWidth,outerHeight;
    private uint Screen(){
        try{if(config.TryGet(Dalamud.Game.Config.SystemConfigOption.ScreenMode,out uint mode))return mode;}
        catch{}
        return uint.MaxValue;
    }
    private static (uint w,uint h) ClientSize(nint h) =>
        GetClientRect(h,out var r) && r.Right>0 && r.Bottom>0 ? ((uint)r.Right,(uint)r.Bottom) : default;
    private static readonly string[] AspectLabels=["16:9","21:9","自動偵測","9:16","3:4","4:5"];
    private (uint w,uint h) originalAspect;
    private (uint width,uint height) requested;
    private (uint w,uint h) AspectSource() =>
        Active || pending!=0 || restoreUntil!=0 ? originalAspect :
        Screen()==1 ? Output() : ClientSize(pi.UiBuilder.WindowHandlePtr);
    private bool wasGpose;
    private readonly PhotoSettings settings;
    private bool stable;
    private void Save(){
        try{pi.SavePluginConfig(settings);}
        catch{status="無法儲存偏好設定，本次仍可使用。";}
    }
    private void Select(int mode){
        settings.Selected=Presets.Normalize(mode);
        Save();
    }
    private bool open, disposed, saved, f9WasDown, restoreFailed;
    private int pending, waitFrames, currentMode;
    private bool checking;
    private nint hwnd;
    private WINDOWPLACEMENT originalPlacement;
    private RECT originalRect;
    private nint originalStyle, originalExStyle;
    private string shader = "未識別";
    private bool hiddenForPhoto;
    private readonly OutputMonitor monitor = new();
    private string status = "選擇解像度後按「套用解像度」生效。";
    private const int GWL_STYLE=-16, GWL_EXSTYLE=-20, VK_F9=0x78;
    private const long WS_CAPTION=0x00C00000L, WS_OVERLAPPEDWINDOW=0x00CF0000L, WS_POPUP=0x80000000L, WS_MAXIMIZE=0x01000000L, WS_MINIMIZE=0x20000000L;
    private const uint SWP_FLAGS=0x0034;
    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IFramework framework, IClientState client, ITextureProvider textures, IGameConfig config, IAddonLifecycle addons)
    {
        this.addons=addons; this.config=config; this.client=client; this.textures=textures;
        try{settings=pi.GetPluginConfig() as PhotoSettings ?? new PhotoSettings();}
        catch{settings=new PhotoSettings();}
        settings.Selected=Presets.Normalize(settings.Selected);
        settings.Aspect=Presets.NormalizeAspect(settings.Aspect);
        settings.Guide=Math.Clamp(settings.Guide,0,3);
        pi.UiBuilder.DisableGposeUiHide=true;
        this.pi=pi; this.commands=commands; this.framework=framework;
        commands.AddHandler("/photostudio",new CommandInfo(OnCommand){HelpMessage="開啟拍照面板。2k / 4k / 6k / 8k 選擇解像度，restore 還原"});
        pi.UiBuilder.Draw+=Draw; pi.UiBuilder.OpenMainUi+=Open; framework.Update+=Update;
    }
    private void Open(){LeavePhoto();open=true;}
    private void OnCommand(string command,string args)
    {
        if(clean||hiddenForPhoto)LeavePhoto();
        switch(args.Trim().ToLowerInvariant()){
            case "2k": case "4k": case "6k": case "8k":
                if(pending!=0||checking||transition.Busy||restoreUntil!=0){open=true;break;}
                Select(args.Trim()[0]-'0');open=true;break;
            case "restore": case "reset": case "1": Request(1); break;
            default: open=!open; break;
        }
    }
    private static unsafe (uint w,uint h) Output()
    {
        var device=FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device.Instance();
        if(device==null || device->SwapChain==null)return (0u,0u);
        var chain=device->SwapChain;
        return (chain->Width,chain->Height);
    }
    private static unsafe int SceneHeight()
    {
        var rt=FFXIVClientStructs.FFXIV.Client.Graphics.Render.RenderTargetManager.Instance();
        return rt==null?0:rt->RenderHeight;
    }
    private readonly ITextureProvider textures;
    private bool details;
    private void Draw()
    {
        DrawStudio();
        if(!open||clean||hiddenForPhoto)return;
        using var glass=new Glass();
        float u=Glass.U, width=MathF.Max(345,u*21);
        var visibleArea=VisibleArea();
        if(reposition && visibleArea.size.X>0){
            ImGui.SetNextWindowPos(visibleArea.min+new Vector2(10,10));
            reposition=false;
        }
        ImGui.SetNextWindowSizeConstraints(new(width+28,0),new(width+28,Math.Max(320,visibleArea.size.Y-30)));
        bool visible=ImGui.Begin("XIV Photo Studio",ref open,ImGuiWindowFlags.AlwaysAutoResize|ImGuiWindowFlags.NoTitleBar);
        try{
            if(!visible)return;
            Glass.Header(textures,"XIV Photo Studio",width,ref open);
            width=Math.Max(280,ImGui.GetContentRegionAvail().X);
            var bright=new Vector4(.34f,1,.85f,1);
            var amber=new Vector4(1,.76f,.38f,1);
            var (w,h)=Output();
            var scene=SceneHeight();
            void Row(string label,string value){
                ImGui.TextUnformatted(label);
                ImGui.SameLine(Math.Max(ImGui.GetItemRectSize().X+10,width-ImGui.CalcTextSize(value).X));
                ImGui.TextColored(Glass.Light,value);
            }
            ImGui.TextColored(client.IsGPosing?bright:Glass.Light,client.IsGPosing?"●  GPOSE":"一般模式");
            ImGui.SameLine();
            int selected=settings.Selected;
            var preview=selected==1?default:Presets.Resolve(selected,settings.Aspect,AspectSource());
            bool busy=pending!=0||checking||transition.Busy||restoreUntil!=0;
            if(currentMode!=0 && !busy && preview!=resize.Target)
                ImGui.TextColored(amber,"  新設定待套用");
            else if(currentMode!=0){
                bool ok=stable && resize.Target==(w,h) && ClientSize(hwnd)==resize.Target;
                ImGui.TextColored(ok?bright:amber,ok?$"  {currentMode}K 輸出已穩定":checking?"  確認輸出中…":$"  未確認 {currentMode}K 輸出");
            }else ImGui.TextDisabled("  原生視窗");
            ImGui.Separator();
            var target=selected==1?"原生":preview==default?"請選固定比例":$"{preview.width} × {preview.height}";
            Row("目標解像度",target);
            ImGui.BeginDisabled(busy||restoreFailed);
            for(int i=0;i<AspectLabels.Length;i++){
                if(i%3!=0)ImGui.SameLine();
                if(Glass.Button(AspectLabels[i],MathF.Floor((width-16)/3),settings.Aspect==i,1.7f)){
                    settings.Aspect=i;Save();
                }
            }
            foreach(int mode in Presets.Modes){
                if(mode!=1)ImGui.SameLine();
                if(Glass.Button(mode==1?"原生":$"{mode}K",MathF.Floor((width-24)/5),selected==mode))Select(mode);
            }
            ImGui.EndDisabled();
            var screenMode=Screen();
            Row("顯示模式",screenMode switch {0=>"普通視窗",1=>"全螢幕",2=>"無邊框視窗",_=>"未知"});
            if(transition.Owned)ImGui.TextColored(amber,"暫轉視窗中，F9 還原全螢幕");
            else if(screenMode==1){
                ImGui.BeginDisabled(busy||saved);
                ImGui.Checkbox("自動暫轉普通視窗（實驗）",ref allowSwitch);
                ImGui.EndDisabled();
                ImGui.TextWrapped("請先關閉濾鏡。切換時可能短暫黑屏，離開 GPOSE 會自動還原。");
            }
            else if(screenMode==2)ImGui.TextDisabled("無邊框模式會同步遊戲輸出");
            if(selected!=1 && preview==default)ImGui.TextColored(amber,"無法使用此比例，請改用固定比例。");
            else if(selected==8)ImGui.TextColored(amber,"8K 顯存負載高，建議先試 4K。");
            ImGui.Separator();
            Row("遊戲輸出",w==0?"未知":$"{w} × {h}");
            Row("場景高度",scene==0?"未知":$"{scene} px");
            if(GetClientRect(pi.UiBuilder.WindowHandlePtr,out var rect))
                Row("視窗大小",$"{rect.Right-rect.Left} × {rect.Bottom-rect.Top}");
            if(ResizeCheck.LowScene(scene,h))ImGui.TextColored(amber,"場景高度偏低，請檢查渲染比例。");
            ImGui.Separator();
            if(ImGui.Selectable(details?"Aurora Shade   相容模式（實驗）   −":"Aurora Shade   相容模式（實驗）   +",details))details=!details;
            if(details){
                ImGui.TextWrapped("偵測結果  "+shader);
                ImGui.TextWrapped("請先關閉濾鏡，待輸出穩定後再開啟。");
            }
            ImGui.Separator();
            bool forced=transition.Owned||(screenMode==1&&allowSwitch);
            ImGui.BeginDisabled(forced);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("離開 GPOSE 時自動還原");
            ImGui.SameLine(width-2.6f*u);
            var pos=ImGui.GetCursorScreenPos();
            if(ImGui.InvisibleButton("##restoreOnExit",new(2.6f*u,1.42f*u))){
                settings.RestoreOnExit=!settings.RestoreOnExit;Save();
            }
            var dl=ImGui.GetWindowDrawList();
            var tint=(forced||settings.RestoreOnExit)?Glass.Accent:new Vector4(.3f,.28f,.4f,1);
            dl.AddRectFilled(pos,pos+new Vector2(2.6f*u,1.42f*u),ImGui.GetColorU32(ImGui.IsItemHovered()?Glass.Light:tint),u);
            dl.AddCircleFilled(pos+new Vector2((forced||settings.RestoreOnExit)?1.89f:.71f,.71f)*u,.53f*u,0xffffffff);
            ImGui.EndDisabled();
            ImGui.Separator();
            ImGui.TextWrapped(status.Replace("%","%%"));
            ImGui.BeginDisabled(busy||restoreFailed||(selected!=1 && (preview==default || (screenMode==1 && !allowSwitch))));
            if(Glass.Button("套用解像度",width*.62f,true,2.25f))Request(settings.Selected);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(!Active&&pending==0);
            if(Glass.Button("還原 F9",width*.38f-6,false,2.25f))Request(1);
            ImGui.EndDisabled();
            StudioControls(width,busy);
            panelMin=ImGui.GetWindowPos();panelSize=ImGui.GetWindowSize();
        }finally{ImGui.End();}
    }
    private void Request(int target)
    {
        if(disposed)return;
        if(target==1){LeavePhoto();DropCapture();pending=1;waitFrames=0;checking=false;return;}
        if(pending!=0||checking||restoreFailed||transition.Busy||restoreUntil!=0)return;
        if(Screen()==1&&!allowSwitch){status="全螢幕模式請先改用普通視窗模式。";return;}
        if(!Active)originalAspect=AspectSource();
        requested=Presets.Resolve(target,settings.Aspect,originalAspect);
        if(requested==default){status="無法使用此比例，請改用固定比例。";return;}
        if(saved&&currentMode==target && requested==resize.Target && Output()==resize.Target && ClientSize(hwnd)==resize.Target){
            monitor.Start(Environment.TickCount64,resize.Target.width,resize.Target.height);
            stable=false;checking=true;status="正在確認輸出…";return;
        }
        shader=DetectExternalShader();
        DropCapture();
        pending=target;
        waitFrames=6;
        status="正在準備切換…";
    }
    private void Update(IFramework _)
    {
        if(disposed)return;
        bool gpose=client.IsGPosing;
        UpdateStudio(gpose);
        if(gpose&&!wasGpose){open=true;shader=DetectExternalShader();}
        if(Presets.RestoreOnExit(wasGpose,gpose,settings.RestoreOnExit||transition.Owned||(pending>1&&Screen()==1),Active||pending>1)){
            Request(1);
        }
        wasGpose=gpose;
        bool down=(GetAsyncKeyState(VK_F9)&0x8000)!=0;
        if(down&&!f9WasDown&&(Active||pending!=0||hiddenForPhoto)&&GetForegroundWindow()==pi.UiBuilder.WindowHandlePtr)Request(1);
        f9WasDown=down;
        try {
            if(pending!=0){
                if(waitFrames>0){waitFrames--;return;}
                int action=pending;pending=0;
                if(action==1){EndSession();return;}
                BeginApply(action);return;
            }
            if(transition.Busy){AdvanceMode();return;}
            if(restoreUntil!=0){CheckBorderlessRestore();return;}
            if(checking){
                var (w,h)=Output();
                var now=Environment.TickCount64;
                var actual=ClientSize(hwnd);
                if(hwnd==pi.UiBuilder.WindowHandlePtr && !IsIconic(hwnd) && GetForegroundWindow()==hwnd &&
                    resize.Retry(now,actual,(w,h),Screen())){
                    // One fallback without WM_WINDOWPOSCHANGING, only for a rejected size.
                    if(borderless){
                        MeasureBorderless(hwnd,resize.Target);
                        syncSent=false;
                    }
                    const uint SWP_NOSENDCHANGING=0x0400;
                    if(!SetWindowPos(hwnd,0,originalRect.Left,originalRect.Top,outerWidth,outerHeight,SWP_FLAGS|SWP_NOSENDCHANGING))
                        throw new InvalidOperationException("視窗重試失敗。");
                    actual=ClientSize(hwnd);
                    resize.Retry(now,actual,(w,h),uint.MaxValue);
                    status="已重試一次，正在確認輸出…";
                }
                if(borderless && !syncSent && now-resizeAt>=100 && (w,h)!=resize.Target &&
                    actual==resize.Target && Screen()==2 && hwnd==pi.UiBuilder.WindowHandlePtr &&
                    GetForegroundWindow()==hwnd && !IsIconic(hwnd)){
                    syncSent=SyncBorderless(hwnd,resize.Target);
                    if(syncSent)status="正在同步無邊框輸出…";
                }
                var state=actual==resize.Target?monitor.Check(now,w,h):monitor.Check(now,0,0);
                if(state!=OutputMonitor.Result.Waiting){
                    checking=false;
                    stable=state==OutputMonitor.Result.Stable;
                    status=stable?
                        "拍照前請確認輸出尺寸及濾鏡效果。":
                        resize.Failure(actual,(w,h));
                    if(!stable && transition.Owned)EndSession("輸出未達目標，已取消。");
                }
            }
        }catch(Exception ex){
            pending=0;checking=false;
            string error=ex.Message;
            if(Active){try{EndSession(error);return;}catch(Exception rollback){restoreFailed=true;status=error+"; 還原失敗："+rollback.Message;return;}}
            status=error;
        }
    }
    private void MeasureBorderless(nint handle,(uint width,uint height) size)
    {
        if(!GetWindowRect(handle,out var bounds))
            throw new InvalidOperationException("無法量度視窗大小。");
        (outerWidth,outerHeight)=ResizeCheck.Outer(size,ClientSize(handle),
            bounds.Right-bounds.Left,bounds.Bottom-bounds.Top);
    }
    private void Apply(int mode)
    {
        restoreUntil=0;
        uint screen=Screen();
        if(screen is not (0 or 2))throw new InvalidOperationException("請先確認遊戲視窗模式。");
        if(transition.Owned && screen!=0)throw new InvalidOperationException("顯示模式已變更。");
        if(saved && borderless!=(screen==2))throw new InvalidOperationException("顯示模式已變更，請還原後再試。");
        if(!saved)borderless=screen==2;
        syncSent=false;
        resizeAt=Environment.TickCount64;
        var size=requested;
        if(size==default)throw new InvalidOperationException("目標尺寸無效。");
        nint h=pi.UiBuilder.WindowHandlePtr;
        if(h==0||!IsWindow(h)||IsIconic(h))throw new InvalidOperationException("遊戲視窗無法使用。");
        if(saved&&h!=hwnd)throw new InvalidOperationException("遊戲視窗已變更。");
        if(!saved){
            if(ClientSize(h)==default)throw new InvalidOperationException("無法確認原本的視窗尺寸。");
            var placement=new WINDOWPLACEMENT{Length=(uint)Marshal.SizeOf<WINDOWPLACEMENT>()};
            if(!GetWindowPlacement(h,ref placement)||!GetWindowRect(h,out originalRect))throw new InvalidOperationException("無法儲存原本的視窗。");
            originalStyle=ReadStyle(h,GWL_STYLE);originalExStyle=ReadStyle(h,GWL_EXSTYLE);
            originalPlacement=placement;hwnd=h;saved=true;
        }
        
        if(IsZoomed(h))ShowWindow(h,9);
        long style=ReadStyle(h,GWL_STYLE).ToInt64();
        long target=borderless?style:(style&~(WS_OVERLAPPEDWINDOW|WS_MAXIMIZE|WS_MINIMIZE))|WS_POPUP;
        if(target!=style)WriteStyle(h,GWL_STYLE,(nint)target);
        int w=(int)size.width,height=(int)size.height;
        if(borderless)MeasureBorderless(h,size);
        else{
            var r=new RECT{Right=w,Bottom=height};
            uint dpi=GetDpiForWindow(h);
            if(dpi==0||!AdjustWindowRectExForDpi(ref r,unchecked((uint)target),GetMenu(h)!=0,unchecked((uint)ReadStyle(h,GWL_EXSTYLE).ToInt64()),dpi))throw new InvalidOperationException("無法計算視窗大小。");
            outerWidth=r.Right-r.Left;outerHeight=r.Bottom-r.Top;
        }
        if(!SetWindowPos(h,0,originalRect.Left,originalRect.Top,outerWidth,outerHeight,SWP_FLAGS))throw new InvalidOperationException("切換失敗。");
        resize.Start(Environment.TickCount64,size,ClientSize(h));
        if(borderless && Output()!=size && GetForegroundWindow()==h)
            syncSent=SyncBorderless(h,size);
        reposition=true;currentMode=mode;stable=false;
        monitor.Start(Environment.TickCount64,(uint)w,(uint)height);
        checking=true;status="等待輸出穩定…";
    }
    private void Restore()
    {
        reposition=true;
        if(hiddenForPhoto){open=true;hiddenForPhoto=false;}
        if(!saved){currentMode=0;restoreFailed=false;status="已是原生大小。";return;}
        if(!IsWindow(hwnd))throw new InvalidOperationException("原本的視窗已關閉。");
        WriteStyle(hwnd,GWL_STYLE,originalStyle);WriteStyle(hwnd,GWL_EXSTYLE,originalExStyle);
        if(!SetWindowPos(hwnd,0,originalRect.Left,originalRect.Top,originalRect.Right-originalRect.Left,originalRect.Bottom-originalRect.Top,SWP_FLAGS))throw new InvalidOperationException("無法還原視窗大小。");
        var placement=originalPlacement;
        if(!SetWindowPlacement(hwnd,ref placement))throw new InvalidOperationException("無法還原視窗位置。");
        if(borderless && Screen()==2){
            var native=originalAspect;
            if(native==default || ClientSize(hwnd)!=native)
                throw new InvalidOperationException("無邊框未還原至原本尺寸，請再按 F9。");
            if(Output()!=native)SyncBorderless(hwnd,native);
            if(!disposed){
                restoreSize=native;
                restoreUntil=Environment.TickCount64+5000;
            }
        }
        saved=false;restoreFailed=false;currentMode=0;checking=false;status="已還原原本的視窗。";
    }
    private static nint ReadStyle(nint h,int index)
    {
        Marshal.SetLastPInvokeError(0);var value=GetWindowLongPtr(h,index);
        if(value==0&&Marshal.GetLastPInvokeError()!=0)throw new InvalidOperationException("無法讀取視窗樣式。");
        return value;
    }
    private static void WriteStyle(nint h,int index,nint value)
    {
        Marshal.SetLastPInvokeError(0);var previous=SetWindowLongPtr(h,index,value);
        if(previous==0&&Marshal.GetLastPInvokeError()!=0)throw new InvalidOperationException("無法變更視窗樣式。");
    }
    private static bool Aurora(string name) =>
        name.Replace(" ","").Replace("-","").Replace("_","").Contains("AuroraShade",StringComparison.OrdinalIgnoreCase);
    private string DetectExternalShader()
    {
        try{
            foreach(var plugin in pi.InstalledPlugins)
                if(plugin.IsLoaded&&(Aurora(plugin.Name)||Aurora(plugin.InternalName)))return "Aurora Shade 插件";
        }catch{}
        string result="未識別（相容模式仍生效）";
        try{
            using var proc=Process.GetCurrentProcess();
            foreach(ProcessModule mod in proc.Modules){
                string name=mod.ModuleName;
                if(Aurora(name))return "Aurora Shade 模組";
                if(name.Contains("ReShade",StringComparison.OrdinalIgnoreCase))result="ReShade 模組";
                else if(result.StartsWith("未識別") &&
                    (name.Equals("dxgi.dll",StringComparison.OrdinalIgnoreCase)||name.Equals("d3d11.dll",StringComparison.OrdinalIgnoreCase))&&
                    !mod.FileName.StartsWith(Environment.SystemDirectory+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    result="未知圖像模組";
            }
        }catch{}
        return result;
    }
    public void Dispose()
    {
        LeavePhoto();DropCapture();
        disposed=true;framework.Update-=Update;pi.UiBuilder.Draw-=Draw;pi.UiBuilder.OpenMainUi-=Open;commands.RemoveHandler("/photostudio");
        if(Active){try{EndSession();}catch{if(transition.Owned)try{config.Set(Dalamud.Game.Config.SystemConfigOption.ScreenMode,1u);}catch{}}}
    }
    [StructLayout(LayoutKind.Sequential)]private struct RECT{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct POINT{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)]private struct WINDOWPLACEMENT{public uint Length,Flags,ShowCmd;public POINT MinPosition,MaxPosition;public RECT NormalPosition;}
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]private static extern bool IsWindow(nint h);
    [DllImport("user32.dll")]private static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")]private static extern bool IsIconic(nint h);
    [DllImport("user32.dll")]private static extern bool ShowWindow(nint h,int cmd);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]private static extern nint GetWindowLongPtr(nint h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]private static extern nint SetWindowLongPtr(nint h,int index,nint value);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(nint h,out RECT r);
    [DllImport("user32.dll")]private static extern bool GetClientRect(nint h,out RECT r);
    [DllImport("user32.dll")]private static extern bool GetWindowPlacement(nint h,ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")]private static extern bool SetWindowPlacement(nint h,ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")]private static extern nint GetMenu(nint h);
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")]private static extern bool AdjustWindowRectExForDpi(ref RECT r,uint style,bool menu,uint exStyle,uint dpi);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
}
