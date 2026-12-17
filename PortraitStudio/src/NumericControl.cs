namespace PortraitStudio;
internal static class NumericControl
{
    public static float Frame(float value,float current,int total) =>
        Constrain(value,current,0,total>0 ? total : current+1,false);
    public static float Constrain(float value, float current, float min, float max, bool integer)
    {
        if (!float.IsFinite(value)) return current;
        return Math.Clamp(integer ? MathF.Round(value) : value, min, max);
    }
}
