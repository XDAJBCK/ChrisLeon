using System.Numerics;

namespace PortraitStudio;

internal readonly record struct PortraitCamera(float Yaw, float Pitch, float Distance)
{
    internal const float PitchLimit = 89f * MathF.PI / 180f;
    internal static bool TryRead(Vector3 position, Vector3 target, out PortraitCamera camera)
    {
        var offset = position - target;
        float distance = offset.Length();
        camera = default;
        if (!float.IsFinite(distance) || distance < 0.000001f) return false;
        float horizontal = MathF.Sqrt(offset.X * offset.X + offset.Z * offset.Z);
        camera = new(MathF.Atan2(offset.X, offset.Z), MathF.Atan2(offset.Y, horizontal), distance);
        return true;
    }

    internal Vector3 Position(Vector3 target)
    {
        float horizontal = Distance * MathF.Cos(Pitch);
        // At the azimuth seam, sin(float.Pi) has the opposite sign to sin(pi-epsilon).
        float yaw = Math.Clamp(Yaw, -MathF.BitDecrement(MathF.PI), MathF.BitDecrement(MathF.PI));
        return target + new Vector3(horizontal * MathF.Sin(yaw), Distance * MathF.Sin(Pitch), horizontal * MathF.Cos(yaw));
    }
}
