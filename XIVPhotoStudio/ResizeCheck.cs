using System;
namespace XIVPhotoStudio;

internal sealed class ResizeCheck
{
    internal (uint width,uint height) Target { get; private set; }
    private long started;
    private bool reached, retried;

    internal static (uint width,uint height) Size(int mode,bool keep,(uint w,uint h) native)
    {
        var size=Presets.Size(mode);
        if(!keep || native.w==0 || native.h==0)return size;
        // Keep the preset width and round the height to the nearest even pixel.
        var height=2*Math.Round(size.width*(double)native.h/native.w/2);
        return height is >= 480 and <= 8192 ? (size.width,(uint)height) : size;
    }
    internal void Start(long now,(uint,uint) target,(uint,uint) client)
    {
        started=now; Target=target; reached=client==target; retried=false;
    }
    internal bool Retry(long now,(uint,uint) client,(uint,uint) output,uint screen)
    {
        reached |= client==Target;
        if(reached || retried || screen is not (0 or 2) || client==default ||
           output==Target || now-started is <800 or >3000)return false;
        retried=true;
        return true;
    }
    internal string Failure((uint,uint) client,(uint,uint) output)
    {
        if(client==default)return "無法讀取視窗尺寸，請按 F9 還原。";
        if(client!=Target)return (reached?"視窗尺寸被改回。":"視窗未達目標尺寸。")+"請按 F9 還原，改用普通視窗模式再試。";
        if(output==default)return "無法讀取遊戲輸出，請按 F9 還原。";
        if(output!=Target)return "視窗已到目標尺寸，但遊戲輸出未同步。請按 F9 還原。";
        return "輸出尚未持續穩定，請按 F9 還原。";
    }
    internal static bool LowScene(int scene,uint height)=>scene>0 && scene<height*0.97;
}
