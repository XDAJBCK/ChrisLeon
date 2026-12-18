using System;
using System.Numerics;

namespace XIVPhotoStudio;
internal static class Composition
{
    internal static Vector2 Fit(Vector2 source, Vector2 area){
        if(source.X<=0||source.Y<=0||area.X<=0||area.Y<=0)return Vector2.Zero;
        return source*MathF.Min(area.X/source.X,area.Y/source.Y);
    }
    internal static ReadOnlySpan<float> Lines(int guide) => guide switch {
        1 => [1f/3,2f/3],
        2 => [.381966f,.618034f],
        3 => [.5f],
        _ => []
    };
    internal static bool StopClean(bool inPose,bool foreground,bool toggle,bool restore) =>
        !inPose || !foreground || toggle || restore;
    internal static bool RestoreHud(bool hiddenByStudio,bool currentlyVisible)=>
        hiddenByStudio && !currentlyVisible;
}
