namespace Freuds.Core.Model;

internal static class AimMath
{
    /// <summary>The angle (0 up, clockwise positive) of the direction from the origin to (dx, dy), y down.</summary>
    public static float AngleOf(float dx, float dy) => MathF.Atan2(dx, -dy);

    public static float Normalize(float a)
    {
        while (a > MathF.PI) a -= 2f * MathF.PI;
        while (a < -MathF.PI) a += 2f * MathF.PI;
        return a;
    }

    /// <summary>Turns from current towards target by at most maxStep radians, the short way round.</summary>
    public static float TurnToward(float current, float target, float maxStep)
    {
        float diff = Normalize(target - current);
        float step = MathF.Max(-maxStep, MathF.Min(maxStep, diff));
        return Normalize(current + step);
    }
}
