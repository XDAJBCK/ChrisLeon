namespace PortraitStudio;

// Only retain frame numbers, never native pointers. A seek can rebuild the timeline.
internal sealed class FrameScrub
{
    internal float? Target { get; private set; }
    private int pose, duration;
    internal bool Active => Target.HasValue;
    internal void Reset() => Target=null;
    internal int Duration(int id,int actual)
    {
        if (Active && id!=pose) Reset();
        return Active ? duration : actual;
    }
    internal void Move(int id,int total,float requested)
    {
        if(total<=0 || !float.IsFinite(requested))return;
        pose=id;duration=total;Target=Math.Clamp(requested,0,total);
    }
    internal float? Commit()
    {
        var value=Target;
        Reset();
        return value;
    }
    // Never restart the native animation while the slider owns the mouse.
    internal enum Seek { Hold, Advance, Absolute }
    internal static Seek Plan(bool dragging,float position,float target) =>
        !dragging ? Seek.Absolute : ForwardDelta(position,target)>0 ? Seek.Advance : Seek.Hold;
    internal static float ForwardDelta(float position,float target) =>
        float.IsFinite(position) && position>=0 && target>position ? target-position : 0;
}
