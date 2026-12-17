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
    private bool open, disposed, saved, f9WasDown, restoreFailed;
    private int pending, waitFrames, currentMode, verifyFrames;
    private nint hwnd;
    private WINDOWPLACEMENT originalPlacement;
    private RECT originalRect;
    private nint originalStyle, originalExStyle;
    private bool shaderActive;
    private string status = "Ready. Disable dynamic resolution in game settings.";
    private const int GWL_STYLE=-16, GWL_EXSTYLE=-20, VK_F9=0x78;
    private const long WS_CAPTION=0x00C00000L, WS_OVERLAPPEDWINDOW=0x00CF0000L, WS_POPUP=0x80000000L, WS_MAXIMIZE=0x01000000L, WS_MINIMIZE=0x20000000L;
    private const uint SWP_FLAGS=0x0034;
    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IFramework framework)
    {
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
    private void Draw()
    {
        if(!open)return;
        if(ImGui.Begin("XIV Photo Studio",ref open,ImGuiWindowFlags.AlwaysAutoResize)){
            ImGui.TextUnformatted(currentMode==0?"Original resolution":$"{currentMode}K requested");
            bool busy=pending!=0||verifyFrames>0;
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
            if(shaderActive)ImGui.TextWrapped("External shader detected. Resize compatibility is experimental.");
        }
        ImGui.End();
    }
    private void Request(int target)
    {
        if(disposed)return;
        if(target==1){pending=1;waitFrames=0;verifyFrames=0;return;}
        if(pending!=0||verifyFrames>0||restoreFailed)return;
        if(saved&&currentMode==target)return;
        shaderActive=DetectExternalShader();
        pending=saved&&currentMode!=0?target+10:target;
        waitFrames=shaderActive?6:2;
        status="Preparing resize...";
    }
    private void Update(IFramework _)
    {
        if(disposed)return;
        bool down=(GetAsyncKeyState(VK_F9)&0x8000)!=0;
        if(down&&!f9WasDown&&saved&&GetForegroundWindow()==hwnd)Request(1);
        f9WasDown=down;
        try {
            if(pending!=0){
                if(waitFrames>0){waitFrames--;return;}
                int action=pending;pending=0;
                if(action==1){Restore();return;}
                if(action==14||action==18){Restore();pending=action-10;waitFrames=shaderActive?12:6;return;}
                Apply(action);return;
            }
            if(verifyFrames>0&&--verifyFrames==0){
                if(!GetClientRect(hwnd,out var r))throw new InvalidOperationException("Cannot verify client size.");
                int w=currentMode==4?3840:7680,h=currentMode==4?2160:4320;
                status=r.Right-r.Left==w&&r.Bottom-r.Top==h?$"Client size {w} x {h}. Verify screenshot dimensions.":$"Windows/game limited client size to {r.Right-r.Left} x {r.Bottom-r.Top}. Use Restore.";
            }
        }catch(Exception ex){
            pending=0;verifyFrames=0;
            string error=ex.Message;
            if(saved){try{Restore();}catch(Exception rollback){restoreFailed=true;status=error+"; restore failed: "+rollback.Message;return;}}
            status=error;
        }
    }
    private void Apply(int mode)
    {
        if(mode!=4&&mode!=8)throw new ArgumentException("Invalid mode.");
        using var proc=Process.GetCurrentProcess();
        nint h=proc.MainWindowHandle;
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
        long target=(style&~(WS_POPUP|WS_MAXIMIZE|WS_MINIMIZE))|WS_OVERLAPPEDWINDOW;
        if(target!=style)WriteStyle(h,GWL_STYLE,(nint)target);
        int w=mode==4?3840:7680,height=mode==4?2160:4320;
        var r=new RECT{Right=w,Bottom=height};
        uint dpi=GetDpiForWindow(h);
        if(dpi==0||!AdjustWindowRectExForDpi(ref r,unchecked((uint)target),GetMenu(h)!=0,unchecked((uint)ReadStyle(h,GWL_EXSTYLE).ToInt64()),dpi))throw new InvalidOperationException("Cannot calculate window size.");
        if(!SetWindowPos(h,0,originalRect.Left,originalRect.Top,r.Right-r.Left,r.Bottom-r.Top,SWP_FLAGS))throw new InvalidOperationException("Resize failed.");
        currentMode=mode;verifyFrames=shaderActive?12:4;status="Resize requested...";
    }
    private void Restore()
    {
        if(!saved){currentMode=0;restoreFailed=false;status="Already restored.";return;}
        if(!IsWindow(hwnd))throw new InvalidOperationException("Original window no longer exists.");
        WriteStyle(hwnd,GWL_STYLE,originalStyle);WriteStyle(hwnd,GWL_EXSTYLE,originalExStyle);
        if(!SetWindowPos(hwnd,0,originalRect.Left,originalRect.Top,originalRect.Right-originalRect.Left,originalRect.Bottom-originalRect.Top,SWP_FLAGS))throw new InvalidOperationException("Cannot restore original bounds.");
        var placement=originalPlacement;
        if(!SetWindowPlacement(hwnd,ref placement))throw new InvalidOperationException("Cannot restore original window placement.");
        saved=false;restoreFailed=false;currentMode=0;verifyFrames=0;status="Original window restored.";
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
    private static bool DetectExternalShader()
    {
        try{
            using var proc=Process.GetCurrentProcess();
            foreach(ProcessModule mod in proc.Modules){
                string name=mod.ModuleName;
                if(name.Equals("ReShade64.dll",StringComparison.OrdinalIgnoreCase)||name.Equals("ReShade.dll",StringComparison.OrdinalIgnoreCase))return true;
                if((name.Equals("dxgi.dll",StringComparison.OrdinalIgnoreCase)||name.Equals("d3d11.dll",StringComparison.OrdinalIgnoreCase))&&!mod.FileName.StartsWith(Environment.SystemDirectory+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return true;
            }
        }catch{}
        return false;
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
