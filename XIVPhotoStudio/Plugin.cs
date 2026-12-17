using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace XIVPhotoStudio;
public sealed class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IClientState client;
    private bool wasGpose;
    private bool open, disposed, saved, f9WasDown, restoreFailed;
    private int pending, waitFrames, currentMode;
    private bool checking;
    private nint hwnd;
    private WINDOWPLACEMENT originalPlacement;
    private RECT originalRect;
    private nint originalStyle, originalExStyle;
    private string shader = "Not identified";
    private bool hiddenForPhoto;
    private readonly OutputMonitor monitor = new();
    private string status = "Ready. Disable dynamic resolution in game settings.";
    private const int GWL_STYLE=-16, GWL_EXSTYLE=-20, VK_F9=0x78;
    private const long WS_CAPTION=0x00C00000L, WS_OVERLAPPEDWINDOW=0x00CF0000L, WS_POPUP=0x80000000L, WS_MAXIMIZE=0x01000000L, WS_MINIMIZE=0x20000000L;
    private const uint SWP_FLAGS=0x0034;
    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IFramework framework, IClientState client)
    {
        this.client=client;
        pi.UiBuilder.DisableGposeUiHide=true;
        this.pi=pi; this.commands=commands; this.framework=framework;
        commands.AddHandler("/photostudio",new CommandInfo(OnCommand){HelpMessage="Open Photo Studio; 4k, 8k, restore"});
        pi.UiBuilder.Draw+=Draw; pi.UiBuilder.OpenMainUi+=Open; framework.Update+=Update;
    }
    private void Open()=>open=true;
    private void OnCommand(string command,string args)
    {
        switch(args.Trim().ToLowerInvariant()){
            case "4k": Request(4); break;
            case "8k": Request(8); break;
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
    private void Draw()
    {
        if(!open)return;
        if(ImGui.Begin("XIV Photo Studio",ref open,ImGuiWindowFlags.AlwaysAutoResize)){
            ImGui.TextUnformatted(client.IsGPosing?"GPOSE":"Normal");
            if(GetClientRect(pi.UiBuilder.WindowHandlePtr,out var rect))
                ImGui.TextUnformatted($"Window: {rect.Right-rect.Left} x {rect.Bottom-rect.Top}");
            var (w,h)=Output();
            var scene=SceneHeight();
            ImGui.TextUnformatted(scene==0?"Scene height: unavailable":$"Scene height: {scene} px");
            if(scene>0 && scene<h) ImGui.TextUnformatted("Scene rendered below output height.");
            ImGui.TextUnformatted(w==0?"Output: unavailable":$"Output: {w} x {h}");
            if(currentMode!=0){
                bool ok=currentMode==8?w==7680&&h==4320:w==3840&&h==2160;
                ImGui.TextColored(ok?new Vector4(.3f,1,.5f,1):new Vector4(1,.7f,.2f,1),
                    ok?$"{currentMode}K output":checking?"Checking...":$"{currentMode}K not confirmed");
            }
            bool busy=pending!=0||checking;
            ImGui.BeginDisabled(busy||restoreFailed);
            if(ImGui.Button("4K",new Vector2(100,30)))Request(4);
            ImGui.SameLine();
            if(ImGui.Button("8K",new Vector2(100,30)))Request(8);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(!saved);
            if(ImGui.Button("Restore (F9)",new Vector2(120,30)))Request(1);
            ImGui.EndDisabled();
            ImGui.TextWrapped(status);
            ImGui.TextUnformatted("Aurora Shade compatibility mode: ON");
            ImGui.TextUnformatted("Detected: "+shader);
            ImGui.TextUnformatted("Check filters, then use the shader screenshot key.");
            if(saved && ImGui.Button("Hide panel for photo (F9 restores)")){
                hiddenForPhoto=true;open=false;
            }
        }
        ImGui.End();
    }
    private void Request(int target)
    {
        if(disposed)return;
        if(target==1){pending=1;waitFrames=0;checking=false;return;}
        if(pending!=0||checking||restoreFailed)return;
        if(saved&&currentMode==target && Output()==(target==8?(7680u,4320u):(3840u,2160u)))return;
        shader=DetectExternalShader();
        pending=target;
        waitFrames=6;
        status="Preparing resize...";
    }
    private void Update(IFramework _)
    {
        if(disposed)return;
        bool gpose=client.IsGPosing;
        if(gpose&&!wasGpose){open=true;shader=DetectExternalShader();}
        wasGpose=gpose;
        bool down=(GetAsyncKeyState(VK_F9)&0x8000)!=0;
        if(down&&!f9WasDown&&(saved||pending!=0)&&GetForegroundWindow()==pi.UiBuilder.WindowHandlePtr)Request(1);
        f9WasDown=down;
        try {
            if(pending!=0){
                if(waitFrames>0){waitFrames--;return;}
                int action=pending;pending=0;
                if(action==1){Restore();return;}
                Apply(action);return;
            }
            if(checking){
                var (w,h)=Output();
                var state=monitor.Check(Environment.TickCount64,w,h);
                if(state!=OutputMonitor.Result.Waiting){
                    checking=false;
                    status=state==OutputMonitor.Result.Stable?
                        "Check current output and filter preview before shooting.":
                        "Output not stable at target. F9 restores.";
                }
            }
        }catch(Exception ex){
            pending=0;checking=false;
            string error=ex.Message;
            if(saved){try{Restore();}catch(Exception rollback){restoreFailed=true;status=error+"; restore failed: "+rollback.Message;return;}}
            status=error;
        }
    }
    private void Apply(int mode)
    {
        if(mode!=4&&mode!=8)throw new ArgumentException("Invalid mode.");
        nint h=pi.UiBuilder.WindowHandlePtr;
        if(h==0||!IsWindow(h)||IsIconic(h))throw new InvalidOperationException("Game window unavailable.");
        if(saved&&h!=hwnd)throw new InvalidOperationException("Game window changed.");
        if(!saved){
            var placement=new WINDOWPLACEMENT{Length=(uint)Marshal.SizeOf<WINDOWPLACEMENT>()};
            if(!GetWindowPlacement(h,ref placement)||!GetWindowRect(h,out originalRect))throw new InvalidOperationException("Cannot save original window.");
            originalStyle=ReadStyle(h,GWL_STYLE);originalExStyle=ReadStyle(h,GWL_EXSTYLE);
            originalPlacement=placement;hwnd=h;saved=true;
        }
        
        if(IsZoomed(h))ShowWindow(h,9);
        long style=ReadStyle(h,GWL_STYLE).ToInt64();
        long target=(style&~(WS_OVERLAPPEDWINDOW|WS_MAXIMIZE|WS_MINIMIZE))|WS_POPUP;
        if(target!=style)WriteStyle(h,GWL_STYLE,(nint)target);
        int w=mode==4?3840:7680,height=mode==4?2160:4320;
        var r=new RECT{Right=w,Bottom=height};
        uint dpi=GetDpiForWindow(h);
        if(dpi==0||!AdjustWindowRectExForDpi(ref r,unchecked((uint)target),GetMenu(h)!=0,unchecked((uint)ReadStyle(h,GWL_EXSTYLE).ToInt64()),dpi))throw new InvalidOperationException("Cannot calculate window size.");
        if(!SetWindowPos(h,0,originalRect.Left,originalRect.Top,r.Right-r.Left,r.Bottom-r.Top,SWP_FLAGS))throw new InvalidOperationException("Resize failed.");
        currentMode=mode;
        monitor.Start(Environment.TickCount64,(uint)w,(uint)height);
        checking=true;status="Waiting for stable output...";
    }
    private void Restore()
    {
        if(hiddenForPhoto){open=true;hiddenForPhoto=false;}
        if(!saved){currentMode=0;restoreFailed=false;status="Already restored.";return;}
        if(!IsWindow(hwnd))throw new InvalidOperationException("Original window no longer exists.");
        WriteStyle(hwnd,GWL_STYLE,originalStyle);WriteStyle(hwnd,GWL_EXSTYLE,originalExStyle);
        if(!SetWindowPos(hwnd,0,originalRect.Left,originalRect.Top,originalRect.Right-originalRect.Left,originalRect.Bottom-originalRect.Top,SWP_FLAGS))throw new InvalidOperationException("Cannot restore original bounds.");
        var placement=originalPlacement;
        if(!SetWindowPlacement(hwnd,ref placement))throw new InvalidOperationException("Cannot restore original window placement.");
        saved=false;restoreFailed=false;currentMode=0;checking=false;status="Original window restored.";
    }
    private static nint ReadStyle(nint h,int index)
    {
        Marshal.SetLastPInvokeError(0);var value=GetWindowLongPtr(h,index);
        if(value==0&&Marshal.GetLastPInvokeError()!=0)throw new InvalidOperationException("Cannot read window style.");
        return value;
    }
    private static void WriteStyle(nint h,int index,nint value)
    {
        Marshal.SetLastPInvokeError(0);var previous=SetWindowLongPtr(h,index,value);
        if(previous==0&&Marshal.GetLastPInvokeError()!=0)throw new InvalidOperationException("Cannot restore/change window style.");
    }
    private static bool Aurora(string name) =>
        name.Replace(" ","").Replace("-","").Replace("_","").Contains("AuroraShade",StringComparison.OrdinalIgnoreCase);
    private string DetectExternalShader()
    {
        try{
            foreach(var plugin in pi.InstalledPlugins)
                if(plugin.IsLoaded&&(Aurora(plugin.Name)||Aurora(plugin.InternalName)))return "Aurora Shade plugin";
        }catch{}
        string result="Not identified (mode still active)";
        try{
            using var proc=Process.GetCurrentProcess();
            foreach(ProcessModule mod in proc.Modules){
                string name=mod.ModuleName;
                if(Aurora(name))return "Aurora Shade module";
                if(name.Contains("ReShade",StringComparison.OrdinalIgnoreCase))result="ReShade module";
                else if(result.StartsWith("Not") &&
                    (name.Equals("dxgi.dll",StringComparison.OrdinalIgnoreCase)||name.Equals("d3d11.dll",StringComparison.OrdinalIgnoreCase))&&
                    !mod.FileName.StartsWith(Environment.SystemDirectory+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    result="Graphics proxy (unknown)";
            }
        }catch{}
        return result;
    }
    public void Dispose()
    {
        disposed=true;framework.Update-=Update;pi.UiBuilder.Draw-=Draw;pi.UiBuilder.OpenMainUi-=Open;commands.RemoveHandler("/photostudio");
        if(saved){try{Restore();}catch{}}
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

