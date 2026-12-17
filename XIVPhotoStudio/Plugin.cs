using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
namespace XIVPhotoStudio;
public sealed class Plugin : IDalamudPlugin {
 private readonly IDalamudPluginInterface pi;
 private readonly ICommandManager commands;
 private readonly IFramework framework;
 private bool open,disposed,saved;
 private int pending;
 private nint hwnd;
 private RECT original;
 private string status="Use Windowed mode. Disable dynamic resolution.";
 public Plugin(IDalamudPluginInterface pi,ICommandManager commands,IFramework framework) {
 this.pi=pi;this.commands=commands;this.framework=framework;
 commands.AddHandler("/photostudio",new CommandInfo((_,_)=>open=!open){HelpMessage="Open XIV Photo Studio"});
 pi.UiBuilder.Draw+=Draw;pi.UiBuilder.OpenMainUi+=Open;framework.Update+=Update;
 }
 private void Open()=>open=true;
 private void Draw(){
 if(!open)return;
 if(ImGui.Begin("XIV Photo Studio",ref open,ImGuiWindowFlags.AlwaysAutoResize)){
 if(ImGui.Button("4K"))Queue(4);ImGui.SameLine();if(ImGui.Button("8K"))Queue(8);
 if(ImGui.Button("Restore Resolution"))Queue(1);ImGui.TextUnformatted(status);}
 ImGui.End();}
 private void Queue(int value){if(pending==0)pending=value;}
 private void Update(IFramework _){
 if(disposed||pending==0)return;int action=pending;pending=0;
 try{
 if(action==1){Restore();return;}
 using var proc=Process.GetCurrentProcess();nint h=proc.MainWindowHandle;
 if(h==0||!IsWindow(h))throw new InvalidOperationException("Game window not found.");
 if(IsZoomed(h)||IsIconic(h))throw new InvalidOperationException("Restore normal window first.");
 int style=GetWindowLong(h,-16);
 if((style&0x00C00000)!=0x00C00000)throw new InvalidOperationException("Switch to Windowed mode first.");
 if(saved&&h!=hwnd)throw new InvalidOperationException("Game window changed; reload plugin.");
 if(!GetWindowRect(h,out var before))throw new InvalidOperationException("Cannot read bounds.");
 if(!saved){original=before;hwnd=h;saved=true;}
 int w=action==4?3840:7680,height=action==4?2160:4320;
 if(!GetClientRect(h,out var client))throw new InvalidOperationException("Cannot read client bounds.");
 if(client.Right==w&&client.Bottom==height){status="Already at requested size.";return;}
 var r=new RECT{Right=w,Bottom=height};
 if(!AdjustWindowRectExForDpi(ref r,unchecked((uint)style),GetMenu(h)!=0,unchecked((uint)GetWindowLong(h,-20)),GetDpiForWindow(h)))throw new InvalidOperationException("Cannot calculate bounds.");
 if(!SetWindowPos(h,0,before.Left,before.Top,r.Right-r.Left,r.Bottom-r.Top,0x0014))throw new InvalidOperationException("Resize failed.");
 status=$"Requested {w} x {height}. Check screenshot dimensions.";
 }catch(Exception ex){status=ex.Message;}}
 private void Restore(){
 if(!saved){status="No saved resolution.";return;}
 if(!IsWindow(hwnd)||!SetWindowPos(hwnd,0,original.Left,original.Top,original.Right-original.Left,original.Bottom-original.Top,0x0014)){status="Restore failed; use game settings.";return;}
 saved=false;status="Original window restored.";}
 public void Dispose(){disposed=true;framework.Update-=Update;pi.UiBuilder.Draw-=Draw;pi.UiBuilder.OpenMainUi-=Open;commands.RemoveHandler("/photostudio");}
 [StructLayout(LayoutKind.Sequential)]private struct RECT{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")]private static extern bool IsWindow(nint h);
 [DllImport("user32.dll")]private static extern bool IsZoomed(nint h);
 [DllImport("user32.dll")]private static extern bool IsIconic(nint h);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]private static extern int GetWindowLong(nint h,int index);
 [DllImport("user32.dll")]private static extern bool GetWindowRect(nint h,out RECT r);
 [DllImport("user32.dll")]private static extern bool GetClientRect(nint h,out RECT r);
 [DllImport("user32.dll")]private static extern nint GetMenu(nint h);
 [DllImport("user32.dll")]private static extern uint GetDpiForWindow(nint h);
 [DllImport("user32.dll")]private static extern bool AdjustWindowRectExForDpi(ref RECT r,uint style,bool menu,uint exStyle,uint dpi);
 [DllImport("user32.dll",SetLastError=true)]private static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
}