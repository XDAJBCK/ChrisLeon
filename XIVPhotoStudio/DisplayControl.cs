using System;
using System.Runtime.InteropServices;
using Dalamud.Game.Config;
using Device=FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device;
using Phase=XIVPhotoStudio.DisplayTransition.Phase;

namespace XIVPhotoStudio;
public sealed partial class Plugin
{
    private readonly DisplayTransition transition=new();
    private bool allowSwitch, borderless, syncSent;
    private long resizeAt,restoreUntil;
    private (uint w,uint h) restoreSize;
    private void CheckBorderlessRestore(){
        long remaining=restoreUntil-Environment.TickCount64;
        if(remaining<=0 || Screen()!=2 || hwnd!=pi.UiBuilder.WindowHandlePtr){
            restoreUntil=0;
            if(Output()!=restoreSize)status="未確認無邊框還原，請檢查遊戲顯示設定。";
            return;
        }
        if(GraphicsBusy() || remaining>4500)return;
        if(Output()==restoreSize){restoreUntil=0;return;}
        if(remaining>2500 && GetForegroundWindow()==hwnd && SyncBorderless(hwnd,restoreSize))
            restoreUntil=Environment.TickCount64+2400;
    }
    private string reason="";
    private bool Active=>saved||transition.Owned;
    private static unsafe bool GraphicsBusy(){
        var dev=Device.Instance();
        return dev==null || dev->SwapChain==null || dev->RequestResolutionChange!=0;
    }
    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint h,uint message,nuint w,nint l);
    private static unsafe bool SyncBorderless(nint h,(uint w,uint h) size){
        if(size.w==0 || size.h==0 || ClientSize(h)!=size || GraphicsBusy())return false;
        var dev=Device.Instance();
        if(dev==null)return false;
        dev->NewWidth=size.w;
        dev->NewHeight=size.h;
        dev->RequestResolutionChange=1;
        PostMessageW(h,0x0232,0,0); // WM_EXITSIZEMOVE
        return true;
    }
    private void BeginApply(int mode){
        restoreUntil=0;
        if(Screen()!=1){Apply(mode);return;}
        if(!allowSwitch || Active)throw new InvalidOperationException("請先啟用全螢幕測試或改用普通視窗。");
        var h=pi.UiBuilder.WindowHandlePtr;
        var original=Output();
        if(h==0 || GetForegroundWindow()!=h || IsIconic(h) || original==default || GraphicsBusy())
            throw new InvalidOperationException("請等遊戲畫面穩定後再試。");
        reason="";
        transition.Begin(Environment.TickCount64,mode,original);
        status="正嘗試暫轉普通視窗，F9 可取消。";
        config.Set(SystemConfigOption.ScreenMode,0u);
    }
    private void ReturnMode(){
        transition.Set(Phase.Returning,Environment.TickCount64);
        status=reason+"正在確認全螢幕還原…";
        config.Set(SystemConfigOption.ScreenMode,1u);
    }
    private void EndSession(string note=""){
        if(hiddenForPhoto){open=true;hiddenForPhoto=false;}
        pending=0;checking=stable=false;
        bool hadWindow=saved;
        if(saved)Restore();
        if(!transition.Owned){
            status=note!=""?note:hadWindow?"已還原原本的視窗。":"已是原生大小。";
            return;
        }
        if(note!="")reason=note;
        if(disposed){config.Set(SystemConfigOption.ScreenMode,1u);return;}
        if(transition.State is Phase.Returning or Phase.Settling)return;
        if(!hadWindow){ReturnMode();return;}
        transition.Set(Phase.Settling,Environment.TickCount64);
        status=reason+"正在還原視窗尺寸…";
    }
    private void AdvanceMode(){
        var h=pi.UiBuilder.WindowHandlePtr;
        long now=Environment.TickCount64;
        var phase=transition.State;
        if(transition.Expired(now)){
            if(phase==Phase.Returning){
                transition.Set(Phase.Idle,now);
                allowSwitch=false;
                status=reason+"未確認還原，請在遊戲設定檢查全螢幕模式。";
            }else{
                if(phase==Phase.Entering)reason="遊戲未完成視窗切換，已取消。";
                ReturnMode();
            }
            return;
        }
        if(!IsWindow(h)||IsIconic(h)||GetForegroundWindow()!=h)return;
        bool caption=(ReadStyle(h,GWL_STYLE).ToInt64()&WS_CAPTION)==WS_CAPTION;
        if(!transition.Ready(now,Screen(),caption,GraphicsBusy(),ClientSize(h),Output()))return;
        if(phase==Phase.Entering){
            transition.Set(Phase.Active,now);
            Apply(transition.Mode);
        }else if(phase==Phase.Settling)ReturnMode();
        else{
            transition.Set(Phase.Idle,now);
            status=reason+"已確認全螢幕及原本輸出尺寸。";
        }
    }
}
