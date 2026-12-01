using System.Collections.Frozen;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How far a long weapon is moved out of its resting posture by the reload at one moment (issue #860): the shift of the hand
/// (camera space, metres, before <see cref="WeaponPose.ShrinkTowardsEye"/>), the extra lift of the muzzle and the extra lean
/// to the right (degrees, as in <see cref="LongWeaponPose.Hand"/>) and the turn of the hammer around its own pivot (degrees).
/// All zero is the weapon at rest.
/// </summary>
public readonly record struct LongReloadPose(Vector3 Shift, float LiftDegrees, float RollDegrees, float HammerDegrees)
{
    /// <summary>The same pose shown to the degree <paramref name="weight"/> (0: at rest, 1: whole).</summary>
    public LongReloadPose Weighted(float weight) => new(Shift * weight, LiftDegrees * weight, RollDegrees * weight, HammerDegrees * weight);
}

/// <summary>
/// The reload of the rifle and the blunderbuss in the hand (issue #860, the approved motions of the probe of that issue: the
/// rifle in round 2, the blunderbuss in round 1) as pure arithmetic over the progress of the reload (0..1) - the time comes
/// from <c>reloadTime</c> in balance.json, the motion only follows it. The rifle lowers its muzzle, opens the chamber (a jerk
/// back), takes four rounds (four pushes down), shuts the chamber (a jerk forward) and cocks; the blunderbuss lifts its muzzle,
/// drives the ramrod home with two pushes and cocks the hammer.
/// <para>
/// A motion is a table entry (<see cref="Tracks"/>): key postures with the easing of the stretch that ends in them, pulses
/// (a push that rises quickly and eases back), the swinging out after the cock, a slight breathing of the weapon in between,
/// and the hammer's turn. The numbers are the probe's, in its ticks (<see cref="Track.Ticks"/> = <c>reloadTime</c> x 60);
/// the tests compare every tick with the probe's measurements.
/// </para>
/// </summary>
public static class LongWeaponReload
{
    // The weapon breathes a little in the hand while it is loaded (zero at both ends): window and the two waves of the probe.
    private const double BreathFrom = 10;
    private const double BreathBeforeEnd = 12;
    private const double BreathFade = 16;

    private static readonly FrozenDictionary<WeaponKind, Track> Tracks = new Dictionary<WeaponKind, Track>
    {
        // Round 2 of the probe for the rifle: lowered by 8 degrees (muzzle down), four pushes of 32 to 36 mm, 150 ticks (2.5 s).
        [WeaponKind.Rifle] = new(
            150,
            [
                new(0, default, Ease.InOut),
                new(8, V(lift: 1.5, y: 0.004, z: -0.010), Ease.Out),
                new(32, Low(lift: 8, roll: 14, x: -0.025, y: -0.050, z: -0.035), Ease.InOut),
                new(118, Low(lift: 8, roll: 14, x: -0.025, y: -0.050, z: -0.035), Ease.Linear),
                new(128, V(lift: 10, roll: 14, x: -0.025, y: -0.050, z: -0.015), Ease.InOut),
                new(150, default, Ease.InOut),
            ],
            [
                new(34, 10, 0.35, V(lift: -3.0, roll: 4.0, z: -0.032)),   // chamber open: a hard jerk back
                new(47, 15, 0.35, V(lift: -2.5, roll: 4.0, y: -0.033)),   // the four rounds: pushes down, not in step
                new(65, 14, 0.35, V(lift: -2.5, roll: -4.0, y: -0.032)),
                new(82, 16, 0.35, V(lift: -2.5, roll: 4.0, y: -0.034)),
                new(100, 16, 0.35, V(lift: -3.0, roll: -4.0, y: -0.036)),
                new(118, 8, 0.4, V(lift: 3.0, z: 0.030)),                 // chamber shut: a jerk forward
            ],
            [
                new(0, Hammer(0), Ease.InOut), new(34, Hammer(0), Ease.InOut), new(40, Hammer(30), Ease.Out),
                new(126, Hammer(30), Ease.Linear), new(130, Hammer(0), Ease.In), new(150, Hammer(0), Ease.Linear),
            ],
            new(130, V(lift: -2.5, z: -0.012), 12, 8),
            SpringFadeTicks: 14),

        // Round 1 of the probe for the blunderbuss: muzzle up by 8 degrees, the ramrod with two pushes, the hammer cocked; 108 ticks (1.8 s).
        [WeaponKind.Blunderbuss] = new(
            108,
            [
                new(0, default, Ease.InOut),
                new(6, V(lift: -1.5, y: 0.003, z: -0.008), Ease.Out),
                new(24, V(lift: 8, roll: 13, x: -0.014, y: -0.038, z: -0.040), Ease.InOut),
                new(80, V(lift: 8, roll: 13, x: -0.014, y: -0.038, z: -0.040), Ease.Linear),
                new(88, V(lift: 9, roll: 8, x: -0.012, y: -0.030, z: -0.020), Ease.InOut),
                new(108, default, Ease.InOut),
            ],
            [
                new(26, 8, 0.4, V(lift: 1.5, z: -0.012)),                 // the ramrod drawn: a small jerk back
                new(36, 20, 0.30, V(lift: -1.5, roll: 2.0, y: -0.032)),   // first push: quick down, slow back
                new(58, 20, 0.30, V(lift: -1.5, roll: -2.0, y: -0.034)),  // second push
                new(78, 8, 0.4, V(lift: 0.8, y: 0.003)),                  // the ramrod back: the weapon rises briefly
            ],
            [
                new(0, Hammer(0), Ease.InOut), new(80, Hammer(0), Ease.InOut), new(86, Hammer(30), Ease.Out),
                new(92, Hammer(30), Ease.Linear), new(95, Hammer(0), Ease.In), new(108, Hammer(0), Ease.Linear),
            ],
            new(95, V(lift: -1.0, z: -0.005), 12, 8),
            SpringFadeTicks: null),
    }.ToFrozenDictionary();

    /// <summary>Whether <paramref name="kind"/> has a reload motion of this kind.</summary>
    public static bool Has(WeaponKind kind) => Tracks.ContainsKey(kind);

    /// <summary>The length of the probe's motion of <paramref name="kind"/> in ticks (the reload time of balance.json at 60 ticks per second).</summary>
    public static int Ticks(WeaponKind kind) => Tracks[kind].Ticks;

    /// <summary>
    /// The posture at <paramref name="progress"/> (0..1, the share of the reload that has run): all zero at 0, and the rest
    /// of the posture at 1 (the blunderbuss' last tick of the probe is 0.5 mm and 0.1 degrees away from it; the game ends
    /// the motion with the reload's last tick, see <see cref="ReloadMotion"/>). A weapon without a motion stays at rest.
    /// </summary>
    public static LongReloadPose At(WeaponKind kind, float progress)
    {
        if (!Tracks.TryGetValue(kind, out var track))
        {
            return default;
        }

        var tick = Math.Clamp(progress, 0f, 1f) * (double)track.Ticks;
        var move = Sample(track.Keys, tick);
        foreach (var pulse in track.Pulses)
        {
            move += pulse.Push * pulse.Amount(tick);
        }

        var swing = track.Swing;
        var fade = track.SpringFadeTicks is { } fadeTicks ? Math.Min(1.0, (track.Ticks - tick) / fadeTicks) : 1.0;
        move += swing.Amplitude * (swing.Amount(tick) * fade);
        move += Breathing(tick, track.Ticks);

        return new LongReloadPose(
            new Vector3((float)move.X, (float)move.Y, (float)move.Z),
            (float)move.Lift,
            (float)move.Roll,
            (float)Sample(track.Hammer, tick).Hammer);
    }

    /// <summary>The posture at <paramref name="progress"/> shown to the degree <paramref name="weight"/> (see <see cref="ReloadMotion.Weight"/>).</summary>
    public static LongReloadPose At(WeaponKind kind, float progress, float weight) => At(kind, progress).Weighted(weight);

    /// <summary>The turn of the hammer around its pivot for <see cref="Rig.Pose"/>: about the weapon's side axis, as in the probe.</summary>
    public static Matrix4x4 HammerTurn(float degrees) =>
        degrees == 0f ? Matrix4x4.Identity : Matrix4x4.CreateRotationX(degrees * MathF.PI / 180f);

    // The weapon breathes by a lift of 0.35 degrees (period 70 ticks) and a shift of 1.2 mm (period 95 ticks), faded in and out.
    private static Offset Breathing(double tick, int ticks)
    {
        var weight = Window(tick, BreathFrom, ticks - BreathBeforeEnd, BreathFade);
        return weight == 0 ? default : V(
            lift: 0.35 * Math.Sin(2 * Math.PI * tick / 70) * weight,
            x: 0.0012 * Math.Sin((2 * Math.PI * tick / 95) + 1.0) * weight);
    }

    // 0 outside [from, to], 1 in the middle, soft at the edges.
    private static double Window(double tick, double from, double to, double fade)
    {
        if (tick <= from || tick >= to)
        {
            return 0;
        }

        var u = Math.Min(Math.Min((tick - from) / fade, (to - tick) / fade), 1.0);
        return u * u * (3 - (2 * u));
    }

    // The value of the key list at a tick: the postures between two keys eased with the easing of the later key.
    private static Offset Sample(Key[] keys, double tick)
    {
        if (tick <= keys[0].Tick)
        {
            return keys[0].Value;
        }

        for (var i = 1; i < keys.Length; i++)
        {
            if (tick <= keys[i].Tick)
            {
                var u = keys[i].Ease.Apply((tick - keys[i - 1].Tick) / (keys[i].Tick - keys[i - 1].Tick));
                return keys[i - 1].Value + ((keys[i].Value - keys[i - 1].Value) * u);
            }
        }

        return keys[^1].Value;
    }

    private static Offset V(double lift = 0, double roll = 0, double x = 0, double y = 0, double z = 0) => new(lift, roll, x, y, z, 0);

    private static Offset Low(double lift, double roll, double x, double y, double z) => V(lift, roll, x, y, z);

    private static Offset Hammer(double degrees) => new(0, 0, 0, 0, 0, degrees);

    private enum Ease
    {
        InOut,
        Out,
        In,
        Linear,
    }

    private static double Apply(this Ease ease, double u) => ease switch
    {
        Ease.InOut => u * u * (3 - (2 * u)),
        Ease.Out => 1 - ((1 - u) * (1 - u)),
        Ease.In => u * u,
        _ => u,
    };

    // One value of every channel the reload moves: lift and roll in degrees, the shift in metres, the hammer in degrees.
    private readonly record struct Offset(double Lift, double Roll, double X, double Y, double Z, double Hammer)
    {
        public static Offset operator +(Offset a, Offset b) => new(a.Lift + b.Lift, a.Roll + b.Roll, a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.Hammer + b.Hammer);

        public static Offset operator -(Offset a, Offset b) => new(a.Lift - b.Lift, a.Roll - b.Roll, a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.Hammer - b.Hammer);

        public static Offset operator *(Offset a, double f) => new(a.Lift * f, a.Roll * f, a.X * f, a.Y * f, a.Z * f, a.Hammer * f);
    }

    // A posture at a tick, reached by the stretch from the key before with this easing.
    private readonly record struct Key(double Tick, Offset Value, Ease Ease);

    // A push: from its tick over `Length` ticks, rising (u squared) over the share `Rise` of the time, then easing back softly.
    private readonly record struct Pulse(double Tick, double Length, double Rise, Offset Push)
    {
        public double Amount(double tick)
        {
            var u = (tick - Tick) / Length;
            if (u <= 0 || u >= 1)
            {
                return 0;
            }

            if (u < Rise)
            {
                return (u / Rise) * (u / Rise);
            }

            var w = (u - Rise) / (1 - Rise);
            return 1 - (w * w * (3 - (2 * w)));
        }
    }

    // The swinging out after the cock: amplitude x e^(-dt/decay) x sin(2 pi dt / period).
    private readonly record struct Swing(double Tick, Offset Amplitude, double Period, double Decay)
    {
        public double Amount(double tick)
        {
            var dt = tick - Tick;
            return dt <= 0 ? 0 : Math.Exp(-dt / Decay) * Math.Sin(2 * Math.PI * dt / Period);
        }
    }

    // One weapon's motion; SpringFadeTicks: the swinging out ends exactly at rest over this many ticks before the end (null: it runs on).
    private sealed record Track(int Ticks, Key[] Keys, Pulse[] Pulses, Key[] Hammer, Swing Swing, double? SpringFadeTicks);
}
