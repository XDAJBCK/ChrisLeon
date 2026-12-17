namespace PortraitStudio;

// Only retain frame numbers, never native pointers. A seek can rebuild the timeline.
internal sealed class FrameScrub
{
    internal float? Target { get; private set; }
    private int pose, duration;
    internal bool Active => Target.HasValue;
    private float? localOffset;
    private bool pending;
    internal bool Sampling => localOffset.HasValue;
    internal bool PreviewDue => Active && (pending || Sampling);
    internal void Reset() { Target=null; pending=false; localOffset=null; }
    internal int Total => duration;
    internal void Presented() => pending=false;

    // Banner time is measured in 30 fps frames. Havok uses clip-local seconds.
    // Anchor the offset once, so reversing direction again cannot accumulate drift.
    internal bool Sample(ref FFXIVClientStructs.Havok.Animation.Playback.Control.hkaAnimationControl control,
        float position,float seconds)
    {
        if(Target is not float frame || !float.IsFinite(seconds) || seconds<=0 ||
           !float.IsFinite(control.LocalTime) || !float.IsFinite(position) || position<0 ||
           FrameCount(seconds)!=duration)return false;
        if(!Sampling)
        {
            float offset=control.LocalTime-position/30f;
            localOffset=offset>=0 && offset<=.51f ? offset : 0;
        }
        control.LocalTime=Math.Clamp(localOffset.GetValueOrDefault()+frame/30f,0,seconds);
        return true;
    }
    internal static int FrameCount(float seconds) =>
        float.IsFinite(seconds) && seconds>0 ? Math.Max(0,(int)Math.Round(30*(seconds>.5f?seconds-.5f:seconds))) : 0;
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

    internal enum Seek { Hold, Advance, Sample, Absolute }
    internal static Seek Plan(bool dragging,float position,float target,bool sampling=false) =>
        !dragging ? Seek.Absolute :
        !float.IsFinite(position) || position<0 || !float.IsFinite(target) ? Seek.Hold :
        sampling || target<position ? Seek.Sample :
        target==position ? Seek.Hold : Seek.Advance;
    internal static float ForwardDelta(float position,float target) =>
        float.IsFinite(position) && position>=0 && target>position ? target-position : 0;
}
