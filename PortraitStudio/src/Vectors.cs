using FFXIVClientStructs.FFXIV.Common.Math;
namespace PortraitStudio;
internal static class Vectors
{
    public static void Write(this BinaryWriter writer, HalfVector4 v)
    {
        writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); writer.Write(v.W);
    }
    public static void Write(this BinaryWriter writer, HalfVector2 v)
    {
        writer.Write(v.X); writer.Write(v.Y);
    }
    public static HalfVector4 ReadHalfVector4(this BinaryReader r) => new() { X=r.ReadHalf(), Y=r.ReadHalf(), Z=r.ReadHalf(), W=r.ReadHalf() };
    public static HalfVector2 ReadHalfVector2(this BinaryReader r) => new() { X=r.ReadHalf(), Y=r.ReadHalf() };
}
