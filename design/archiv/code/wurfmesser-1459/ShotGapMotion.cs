using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The motion of the hand between two shots (issue #1146, the approved probes "Schussfolge" for the rifle, the throwing
/// knives and the pistol, variant A "Daumenspann"): the wait after a shot is no standing still - the rifle's hand takes a new
/// grip, jerks back and cocks the hammer, the knife hand reaches for the next knife, the pistol hand turns the pistol towards
/// the thumb, the hammer goes back in two notches and the hand turns back. The motion is a table, one row per tick of the
/// probe's wait (rifle 84 ticks, knives 60, pistol 42), read at the progress of the wait (<c>1 - Cooldown.RemainingFraction</c>, 1 = ready, see
/// <see cref="HandsMotion.WaitProgress"/>); the length of the wait itself comes from <c>cooldown</c> in balance.json, the
/// motion only follows it. The rows are added on top of the rest and the shot's kick (or the knife's throw), shown to the
/// degree <c>1 - ReloadWeight</c>: the first and the last row are all zero, so nothing jumps at the shot, at the end (the
/// rest posture) or where the reload takes over. Put away and drawn again is the cooldown's business
/// (<see cref="Cooldown.PutAway"/>): a broken-off wait starts at 0 again, one put away in the buffer stays at 1 - at rest.
/// The pistol's hammer follows its table and no longer the recoil: it stays fallen for the start of the wait and is cocked in
/// the two notches (<see cref="Pistol(float)"/>). The blunderbuss and the crossbow have no such motion: they load one round
/// and reload after every shot.
/// </summary>
public static class ShotGapMotion
{
    /// <summary>The ticks of the rifle's table (the wait of the probe, 1.4 s at 60 ticks per second).</summary>
    public const int RifleTicks = 84;

    /// <summary>The ticks of the knives' table (1.0 s).</summary>
    public const int KnifeTicks = 60;

    /// <summary>The ticks of the pistol's table (0.7 s).</summary>
    public const int PistolTicks = 42;

    // Rifle rows: x, y, z (metres), lift, roll, hammer (degrees). Knife rows: x, y, z (metres), pitch, yaw, roll, fan (degrees).
    private static readonly float[][] RifleRows = Build(RifleTicks, RifleRow);

    private static readonly float[][] KnifeRows = Build(KnifeTicks, KnifeRow);

    // Pistol rows: twist, pitch (degrees), pull, rise, side (metres), hammer (share fallen).
    private static readonly float[][] PistolRows = Build(PistolTicks, PistolRow);

    /// <summary>Whether <paramref name="kind"/> has a motion between two shots.</summary>
    public static bool Has(WeaponKind kind) => kind is WeaponKind.Pistol or WeaponKind.Rifle or WeaponKind.ThrowingKnives;

    /// <summary>The row of the pistol's table at <paramref name="progress"/> of the wait (0..1).</summary>
    public static PistolGap Pistol(float progress)
    {
        var row = Sample(PistolRows, progress);
        return new PistolGap(row[0], row[1], row[2], row[3], row[4], row[5]);
    }

    /// <summary>
    /// The pistol in the hand as it is drawn: the pose of the shot's kick and the reload (<see cref="WeaponPose.Pistol(float, float, float)"/>)
    /// with the motion between two shots on top, the turn of the forearm that keeps it pointing at the shoulder, and the angle of
    /// the hammer. <paramref name="kick"/>, <paramref name="reload"/> and <paramref name="reloadWeight"/> as for the pose;
    /// <paramref name="wait"/> is the progress of the wait (<see cref="HandsMotion.WaitProgress"/>), <paramref name="forearmPivot"/>
    /// the forearm's pivot in the hand's model. The motion is shown to the degree <c>1 - reloadWeight</c>.
    /// </summary>
    public static PistolPicture PistolInHand(float kick, float reload, float reloadWeight, float wait, Vector3 forearmPivot)
    {
        var pose = OnTop(WeaponPose.Pistol(kick, reload, reloadWeight), wait, 1f - reloadWeight, forearmPivot);
        var turn = WeaponPose.ForearmTurn(pose, WeaponPose.Pistol(0f), forearmPivot, WeaponPose.PistolGripShoulder);
        return new PistolPicture(pose, turn, WeaponPose.ReloadCockDegrees(reload, reloadWeight, Pistol(wait).Hammer));
    }

    /// <summary>
    /// <paramref name="pose"/> of the pistol (file -> camera space) with the motion between two shots added, at
    /// <paramref name="progress"/> of the wait (0..1) and shown to the degree <paramref name="weight"/> (0..1): a turn about the
    /// forearm's axis (through the resting forearm's <paramref name="forearmPivot"/>, so the forearm does not have to turn
    /// with it), a flick of the muzzle about the grip, and a shift (towards the shoulder, up, to the side). At rest it returns
    /// <paramref name="pose"/> unchanged.
    /// </summary>
    public static Matrix4x4 OnTop(Matrix4x4 pose, float progress, float weight, Vector3 forearmPivot)
    {
        var gap = Pistol(progress);
        var w = Math.Clamp(weight, 0f, 1f);
        if (w <= 0f || gap with { Hammer = 0f } == default)
        {
            return pose;
        }

        var pivot = Vector3.Transform(forearmPivot, WeaponPose.Pistol(0f));
        var toShoulder = Vector3.Normalize(WeaponPose.PistolGripShoulder - pivot);
        var twist = Matrix4x4.CreateTranslation(-pivot) *
            Matrix4x4.CreateFromAxisAngle(-toShoulder, Radians(gap.TwistDegrees * w)) *
            Matrix4x4.CreateTranslation(pivot);
        var flick = Matrix4x4.CreateTranslation(-WeaponPose.PistolGrip) *
            Matrix4x4.CreateRotationX(Radians(-gap.PitchDegrees * w)) *
            Matrix4x4.CreateTranslation(WeaponPose.PistolGrip);
        var shift = (toShoulder * gap.Pull) + new Vector3(gap.Side, gap.Rise, 0f);
        return pose * twist * flick * Matrix4x4.CreateTranslation(shift * w);
    }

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

    // The pistol (the probe's numbers, variant A): the hand turns 13 degrees towards the thumb at 7..40 (and swings 1.6 degrees
    // back past rest at 34..42); the hammer goes back in two notches (half cock at 16..20, full cock at 24..28), each notch a
    // jolt that lifts the muzzle (1.5 and 3 degrees) and pulls the hand towards the shoulder.
    private static float[] PistolRow(int tick)
    {
        var turn = Pulse(tick, 7, 18, 29, 40);
        var past = Jolt(tick, 34, 4, 42);
        var half = Jolt(tick, 19, 2, 24);
        var full = Jolt(tick, 27, 2, 33);
        return
        [
            (float)((13.0 * turn) - (1.6 * past)),
            (float)((1.5 * half) + (3.0 * full)),
            (float)((0.004 * turn) + (0.003 * half) + (0.006 * full)),
            (float)(-0.001 * turn),
            (float)(-0.003 * turn),
            (float)(1.0 - (0.5 * Notch(tick, 16, 20)) - (0.5 * Notch(tick, 24, 28))),
        ];
    }

    // The pull of the hammer into a notch: slow at first, then fast up to the hard stop.
    private static double Notch(double t, double a, double b) => Math.Pow(Math.Clamp((t - a) / (b - a), 0.0, 1.0), 2.2);

    // A short jolt: there after `rise` ticks from `start`, gone again at `end`.
    private static double Jolt(double t, double start, double rise, double end)
    {
        if (t <= start || t >= end)
        {
            return 0.0;
        }

        return t < start + rise ? Smooth((t - start) / rise) : 1.0 - Smooth((t - start - rise) / (end - start - rise));
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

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

/// <summary>
/// The pistol's motion between two shots at one moment: the turn about the forearm's axis (degrees, positive = the top
/// towards the middle of the picture), the flick of the muzzle upwards (degrees), the pull towards the shoulder, the rise and
/// the shift to the right (metres, camera space) and how far the hammer is fallen (1 = fallen after the shot, 0 = cocked).
/// </summary>
public readonly record struct PistolGap(float TwistDegrees, float PitchDegrees, float Pull, float Rise, float Side, float Hammer);

/// <summary>
/// The pistol in the hand as it is drawn (<see cref="ShotGapMotion.PistolInHand"/>): the pose (file -> camera space, without
/// bob, sway and shrinking), the turn of the forearm and the angle of the hammer (degrees for <see cref="Rig.Lift"/>).
/// </summary>
public readonly record struct PistolPicture(Matrix4x4 Pose, Matrix4x4 Forearm, float CockDegrees);
