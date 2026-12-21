using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The motion of the hand between two shots (issue #1146, the approved probe "Schussfolge" for the rifle and the throwing
/// knives): the wait after a shot is no standing still - the rifle's hand takes a new grip, jerks back and cocks the hammer,
/// the knife hand reaches for the next knife. The motion is a table, one row per tick of the probe's wait (rifle 84 ticks,
/// knives 60), read at the progress of the wait (<c>1 - Cooldown.RemainingFraction</c>, 1 = ready, see
/// <see cref="HandsMotion.WaitProgress"/>); the length of the wait itself comes from <c>cooldown</c> in balance.json, the
/// motion only follows it. The rows are added on top of the rest and the shot's kick (or the knife's throw), shown to the
/// degree <c>1 - ReloadWeight</c>: the first and the last row are all zero, so nothing jumps at the shot, at the end (the
/// rest posture) or where the reload takes over. Put away and drawn again is the cooldown's business
/// (<see cref="Cooldown.PutAway"/>): a broken-off wait starts at 0 again, one put away in the buffer stays at 1 - at rest.
/// The pistol, the blunderbuss and the crossbow have no such motion (yet): they stay as they are.
/// </summary>
public static class ShotGapMotion
{
    /// <summary>The ticks of the rifle's table (the wait of the probe, 1.4 s at 60 ticks per second).</summary>
    public const int RifleTicks = 84;

    /// <summary>The ticks of the knives' table (1.0 s).</summary>
    public const int KnifeTicks = 60;

    // Rifle rows: x, y, z (metres), lift, roll, hammer (degrees). Knife rows: x, y, z (metres), pitch, yaw, roll, fan (degrees).
    private static readonly float[][] RifleRows = Build(RifleTicks, RifleRow);

    private static readonly float[][] KnifeRows = Build(KnifeTicks, KnifeRow);

    /// <summary>Whether <paramref name="kind"/> has a motion between two shots.</summary>
    public static bool Has(WeaponKind kind) => kind is WeaponKind.Rifle or WeaponKind.ThrowingKnives;

    /// <summary>
    /// <paramref name="reload"/> with the motion between two shots of <paramref name="kind"/> added, at <paramref name="progress"/>
    /// of the wait (0..1) and shown to the degree <paramref name="weight"/> (0..1, <c>1 - ReloadWeight</c>). A weapon without
    /// such a motion (and every weapon but the rifle in the long hold) returns <paramref name="reload"/> unchanged.
    /// </summary>
    public static LongReloadPose OnTop(LongReloadPose reload, WeaponKind kind, float progress, float weight)
    {
        if (kind != WeaponKind.Rifle)
        {
            return reload;
        }

        var row = Sample(RifleRows, progress);
        var between = new LongReloadPose(new Vector3(row[0], row[1], row[2]), row[3], row[4], row[5]).Weighted(Math.Clamp(weight, 0f, 1f));
        return new LongReloadPose(reload.Shift + between.Shift, reload.LiftDegrees + between.LiftDegrees, reload.RollDegrees + between.RollDegrees, reload.HammerDegrees + between.HammerDegrees);
    }

    /// <summary>
    /// <paramref name="move"/> (the throw and the reload) with the knife hand's reach for the next knife added, at
    /// <paramref name="progress"/> of the wait (0..1) and shown to the degree <paramref name="weight"/> (0..1, <c>1 - ReloadWeight</c>).
    /// </summary>
    public static KnifeMotion OnTop(KnifeMotion move, float progress, float weight)
    {
        var row = Sample(KnifeRows, progress);
        var w = Math.Clamp(weight, 0f, 1f);
        return new KnifeMotion(
            move.Shift + (new Vector3(row[0], row[1], row[2]) * w),
            move.PitchDegrees + (row[3] * w),
            move.YawDegrees + (row[4] * w),
            move.RollDegrees + (row[5] * w),
            move.FanDegrees + (row[6] * w));
    }

    // The table read at a progress, the rows next to it blended in a straight line (a progress between two ticks).
    private static float[] Sample(float[][] rows, float progress)
    {
        var at = Math.Clamp(progress, 0f, 1f) * (rows.Length - 1);
        var i = Math.Min((int)MathF.Floor(at), rows.Length - 2);
        var u = at - i;
        var result = new float[rows[i].Length];
        for (var c = 0; c < result.Length; c++)
        {
            result[c] = rows[i][c] + ((rows[i + 1][c] - rows[i][c]) * u);
        }

        return result;
    }

    private static float[][] Build(int ticks, Func<int, float[]> row)
    {
        var rows = new float[ticks + 1][];
        for (var tick = 0; tick <= ticks; tick++)
        {
            rows[tick] = row(tick);
        }

        return rows;
    }

    // The rifle (the probe's numbers): regrip at 8..44 (hand 20 mm lower, 22 mm back, muzzle 4 degrees down, roll 5), a jerk
    // of the hand at 38..58 (16 mm back, 2.5 degrees up, roll -3), the hammer tilts to 30 degrees at 40..48 and goes back from 66 to 80.
    private static float[] RifleRow(int tick)
    {
        var regrip = Pulse(tick, 8, 22, 30, 44);
        var pull = Pulse(tick, 38, 46, 48, 58);
        var hammer = 30.0 * Smooth((tick - 40) / 8.0) * (1 - Smooth((tick - 66) / 14.0));
        return
        [
            0f,
            (float)(-0.020 * regrip),
            (float)((-0.022 * regrip) - (0.016 * pull)),
            (float)((-4.0 * regrip) + (2.5 * pull)),
            (float)((5.0 * regrip) - (3.0 * pull)),
            (float)hammer,
        ];
    }

    // The knives (the probe's numbers): the hand reaches for the next knife at 14..52 (30 mm lower, 12 mm right, 10 mm back,
    // pitch 10, yaw -6, roll -14 degrees), a small tug at 40..58 (8 mm up, fan +3, roll +5 degrees, pitch -6).
    private static float[] KnifeRow(int tick)
    {
        var grab = Pulse(tick, 14, 30, 38, 52);
        var tug = Pulse(tick, 40, 46, 48, 58);
        return
        [
            (float)(0.012 * grab),
            (float)((-0.030 * grab) + (0.008 * tug)),
            (float)(-0.010 * grab),
            (float)((10.0 * grab) - (6.0 * tug)),
            (float)(-6.0 * grab),
            (float)((-14.0 * grab) + (5.0 * tug)),
            (float)(3.0 * tug),
        ];
    }

    private static double Smooth(double u)
    {
        u = Math.Clamp(u, 0.0, 1.0);
        return u * u * (3 - (2 * u));
    }

    // 0 up to a, rising smoothly to b, 1 to c, falling smoothly to d, 0 from d on.
    private static double Pulse(double t, double a, double b, double c, double d)
    {
        if (t <= a || t >= d)
        {
            return 0.0;
        }

        if (t < b)
        {
            return Smooth((t - a) / (b - a));
        }

        return t <= c ? 1.0 : 1.0 - Smooth((t - c) / (d - c));
    }
}
