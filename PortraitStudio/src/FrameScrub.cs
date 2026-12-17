namespace PortraitStudio;

// Only retain frame numbers, never native pointers. A seek can rebuild the timeline.
internal sealed class FrameScrub
{
    internal float? Target { get; private set; }
    private int pose, duration;
    internal bool Active => Target.HasValue;
    private long nextSeek;
    private bool pending;
    internal void Reset() { Target=null; pending=false; nextSeek=0; }
    internal int Total => duration;
    // Coalesce rapid native pose rebuilds; keep the latest target, not a backlog.
    internal bool PreviewDue(long now) => Active && pending && now>=nextSeek;
    internal void Presented(long now,bool rebuilt)
    {
        pending=false;
        nextSeek=rebuilt ? now+33 : now;
    }
    internal int Duration(int id,int actual)
    {
        if (Active && id!=pose) Reset();
        return Active ? duration : actual;
    }
    internal void Move(int id,int total,float requested)
    {
        if(total<=0 || !float.IsFinite(requested))return;
        pending=true;pose=id;duration=total;Target=Math.Clamp(requested,0,total);
    }
    internal void Retarget(float value)
    {
        if(Active)Move(pose,duration,value);
    }
    internal float? Commit()
    {
        var value=Target;
        Reset();
        return value;
    }

    internal enum Seek { Hold, Advance, Absolute }
    internal static Seek Plan(bool dragging,float position,float target) =>
        !dragging ? Seek.Absolute :
        !float.IsFinite(position) || position<0 || position==target ? Seek.Hold :
        target<position ? Seek.Absolute : Seek.Advance;
    internal static float ForwardDelta(float position,float target) =>
        float.IsFinite(position) && position>=0 && target>position ? target-position : 0;
}
