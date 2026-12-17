namespace XIVPhotoStudio;
internal sealed class OutputMonitor
{
    internal enum Result { Waiting, Stable, Timeout }
    private long start, since;
    private uint width,height;
    private int consecutive;

    internal void Start(long now,uint w,uint h)
    {
        start=now; width=w; height=h; consecutive=0;
    }

    internal Result Check(long now,uint w,uint h)
    {
        if(w!=width||h!=height)consecutive=0;
        else{
            if(consecutive++==0)since=now;
            if(consecutive>=12 && now-since>=1500)return Result.Stable;
        }
        return now-start>=15000?Result.Timeout:Result.Waiting;
    }
}
