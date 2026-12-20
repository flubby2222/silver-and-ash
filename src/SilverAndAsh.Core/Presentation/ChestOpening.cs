using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How a chest opens (issue #1338), tick by tick, at 60 ticks a second. A locked chest first unlatches (version B of the
/// motion study, issue #1336): the hasp flips open, the lock swings sideways, drops and is gone after
/// <see cref="LockTicks"/> ticks; then the lid cracks and slams open. An unlocked chest has no lock and no unlatching:
/// only the lid moves. The numbers are the study's; the lid angle and the poses of the lock parts follow its script
/// (tools/models, design/proben/animation/kiste-entriegeln-1336).
/// </summary>
public static class ChestOpening
{
    /// <summary>Ticks of the unlatching (hasp, lock) of a locked chest; the lid starts after them.</summary>
    public const int LockTicks = Chest.UnlatchTicks;

    /// <summary>Ticks of the lid: the crack, the pause, the slam open.</summary>
    public const int LidTicks = Chest.LidTicks;

    /// <summary>The lid at the end: wide open over the back edge (degrees, see <see cref="Rig.Lift"/>).</summary>
    public const float OpenLidDegrees = 113f;

    // The rest places of the moving parts in the model file (the pivots of its nodes padlock and hasp).
    private static readonly Vector3 PadlockRest = new(0f, 0.375f, 0.4f);
    private static readonly Vector3 HaspRest = new(0f, 0.36f, 0.4f);

    private const float Degree = MathF.PI / 180f;
    private const float CrackDegrees = 1.4f;
    private const int CrackTicks = 7;
    private const int PauseEnd = 10;
    private const float SlamExponent = 2.2f;

    /// <summary>All ticks from pressing F to the open lid.</summary>
    public static int TotalTicks(bool hadLock) => Chest.TotalOpeningTicks(hadLock);

    /// <summary>The lid at <paramref name="tick"/> ticks after opening started (degrees): 0 closed, <see cref="OpenLidDegrees"/> open.</summary>
    public static float LidDegrees(int tick, bool hadLock)
    {
        var t = tick - (hadLock ? LockTicks : 0);
        if (t <= 0)
        {
            return 0f;
        }

        if (t < CrackTicks)
        {
            return CrackDegrees * MathF.Pow(t / (float)CrackTicks, 3f);
        }

        if (t < PauseEnd)
        {
            return CrackDegrees * (1f - MathF.Pow((t - CrackTicks) / (float)(PauseEnd - CrackTicks), 3f));
        }

        return t >= LidTicks ? OpenLidDegrees : OpenLidDegrees * MathF.Pow((t - PauseEnd) / (float)(LidTicks - PauseEnd), SlamExponent);
    }

    /// <summary>True while the lock (padlock and hasp) is still to be seen - it is gone after <see cref="LockTicks"/> ticks.</summary>
    public static bool LockVisible(int tick) => tick < LockTicks;

    /// <summary>The turn of the padlock around its pivot, in the form <see cref="Rig.Pose"/> wants (includes the move off its rest place).</summary>
    public static Matrix4x4 PadlockTurn(int tick)
    {
        var (pivot, angle, _) = Lock(tick);
        return Matrix4x4.CreateRotationZ(angle * Degree) * Matrix4x4.CreateTranslation(pivot - PadlockRest);
    }

    /// <summary>The turn of the hasp: it tips outwards and goes with the padlock when this swings and falls.</summary>
    public static Matrix4x4 HaspTurn(int tick)
    {
        var (pivot, angle, tilt) = Lock(tick);
        var lift = 0.015f * Ramp(tick, 0, 3);
        var (sin, cos) = MathF.SinCos(angle * Degree);
        var place = pivot + new Vector3((0.015f - lift) * sin, (lift - 0.015f) * cos, 0f);
        return Matrix4x4.CreateRotationX(tilt * Degree) * Matrix4x4.CreateRotationZ(angle * Degree)
            * Matrix4x4.CreateTranslation(place - HaspRest);
    }

    // The padlock's pivot, its angle about z and the hasp's tilt about x (degrees) at a tick of the unlatching.
    private static (Vector3 Pivot, float Angle, float Tilt) Lock(int tick)
    {
        var tilt = (74f * (1f - MathF.Pow(1f - Ramp(tick, 3, 9), 2f))) - (16f * Ramp(tick, 9, 13));
        var swing = 68f * MathF.Sin(Ramp(tick, 9, 25) * 1.95f);
        var fall = Ramp(tick, 25, LockTicks - 4);
        var angle = swing + (26f * fall);
        var (sin, cos) = MathF.SinCos(angle * Degree);
        var bottom = (0.17f * cos) + (0.10f * sin);
        var bounce = 0.018f * MathF.Sin(MathF.PI * Ramp(tick, LockTicks - 4, LockTicks - 1));
        var pivot = new Vector3(
            0.13f * fall,
            (0.375f * (1f - (fall * fall))) + (bottom * fall * fall) + bounce,
            0.4f + (0.050f * Ramp(tick, 0, 10)) + (0.085f * fall));
        return (pivot, angle, tilt);
    }

    private static float Ramp(int tick, int from, int to) => Math.Clamp((tick - from) / (float)(to - from), 0f, 1f);
}
