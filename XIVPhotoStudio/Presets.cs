namespace XIVPhotoStudio;

internal static class Presets
{
    internal static readonly int[] Modes = [1, 2, 4, 6, 8];
    internal static int Normalize(int mode) => mode is 2 or 4 or 6 or 8 ? mode : 1;
    internal static (uint width,uint height) Size(int mode) => mode switch {
        2 => (2560,1440), 4 => (3840,2160), 6 => (5760,3240), 8 => (7680,4320),
        _ => throw new System.ArgumentOutOfRangeException(nameof(mode))
    };
    internal static int NormalizeAspect(int value)=>value is >=1 and <=5?value:0;
    internal static (uint width,uint height) Resolve(int mode,int aspect,(uint w,uint h) original)
    {
        var size=Size(mode);
        if(aspect==1)return (size.height/9*21,size.height);
        if(aspect==3)return (size.height,size.width);
        if(aspect==4)return (size.width*3/4,size.width);
        if(aspect==5)return (size.width*4/5,size.width);
        if(aspect!=2)return size;
        if(original.w==0 || original.h==0)return default;
        // Round to the nearest even pixel without truncating fractional aspect ratios.
        ulong width=((ulong)size.height*original.w+original.h)/(2UL*original.h)*2UL;
        return width is >= 2 and <= 16384 ? ((uint)width,size.height) : default;
    }
    internal static bool RestoreOnExit(bool previous,bool current,bool enabled,bool active)
        => previous && !current && enabled && active;
}
