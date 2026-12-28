using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the hand with the throwing knives moves (issue #1459): the tables of the accepted probe B (issue #1452) with two
/// changes. At its lowest it goes further down and closes sooner, so no knife changes in sight or stands in closing
/// fingers. And it comes up without tipping back over its rest: there the spare knife came within 8 pixels of the crosshair. The throw
/// comes out of the wrist and belongs to the wait between two throws: it is read at the progress of the wait
/// (<see cref="HandsMotion.WaitProgress"/>), so a shorter wait is a faster throw. After the follow-through the hand dips
/// out of the picture and comes back with the next knife between thumb and forefinger. The reload is read at its own
/// progress. Both are soft through every row.
/// </summary>
public static class KnifeHandMotion
{
    /// <summary>The ticks of the throw's table; the wait of balance.json is stretched over them.</summary>
    public const float WaitTicks = 60f;

    /// <summary>
    /// From this tick of the wait on the next knife is held between thumb and forefinger. From here to tick 25 all three knives
    /// are below the picture; the span is wide enough for the two ticks a step has with consecrated ammunition.
    /// </summary>
    public const float NextKnifeAt = 23.5f;

    /// <summary>In this tick no knife is in the picture: here the hand waits for a reload pressed early (<see cref="KnifeHandClock"/>).</summary>
    internal const float HiddenAt = 24f;

    /// <summary>
    /// The share of a reload at which the hand is down out of the picture and takes the new knives. From here on hand and
    /// HUD show the full magazine (<see cref="ShownRounds"/>), though it can only be thrown from the end of the reload on.
    /// </summary>
    public const float RefilledAt = 0.22f;

    // The hand is lowest here. Weapon drawn while the wait still runs: nothing was thrown, the hand comes up from here.
    private const float LowestAt = 27f;

    // The hand with nothing left to throw sinks and opens over these ticks of the wait.
    private const float EmptyFrom = 9f;
    private const float EmptyTicks = 22f;

    // Tick of the wait; the wrist moved to the right, up, forward (metres); the hand turned forward, to the left, rolled
    // (degrees); the fingers (0 hold, 1 have let go, 2 open).
    private static readonly float[][] Throw =
    [
        [0, 0.000f, 0.000f, 0.000f, 0, 0, 0, 0.0f],
        [2, -0.010f, 0.008f, 0.014f, 18, 8, -4, 1.0f],
        [4, -0.022f, 0.006f, 0.026f, 32, 18, -10, 1.6f],
        [7, -0.032f, -0.006f, 0.032f, 40, 26, -16, 2.0f],
        [12, -0.034f, -0.017f, 0.030f, 41, 28, -18, 1.9f],
        [19, -0.014f, -0.066f, -0.012f, 32, 18, -12, 1.2f],
        [24, 0.006f, -0.134f, -0.052f, 18, 4, 0, 0.0f],
        [27, 0.008f, -0.137f, -0.054f, 8, 0, 4, 0.0f],
        [38, 0.004f, -0.003f, 0.000f, -1, 0, 3, 0.0f],
        [46, 0.000f, -0.004f, 0.002f, 4, 0, 0, 0.0f],
        [54, 0.000f, 0.001f, 0.000f, -1, 0, 0, 0.0f],
        [60, 0.000f, 0.000f, 0.000f, 0, 0, 0, 0.0f],
    ];

    // The same columns over the reload's progress in percent.
    private static readonly float[][] Load =
    [
        [0, -0.004f, -0.014f, 0.004f, 12, 6, -6, 1.0f],
        [13, 0.010f, -0.134f, -0.058f, 20, 0, 6, 0.4f],
        [20, 0.010f, -0.144f, -0.063f, 17, 0, 7, 0.0f],
        [24, 0.010f, -0.147f, -0.064f, 14, 0, 8, 0.0f],
        [34, 0.010f, -0.139f, -0.062f, 12, 0, 8, 0.0f],
        [48, 0.004f, -0.026f, -0.014f, 10, -6, 12, 0.0f],
        [56, 0.000f, -0.030f, -0.020f, 14, -8, 16, 0.0f],
        [72, 0.000f, -0.027f, -0.018f, 12, -8, 14, 0.0f],
        [84, -0.002f, -0.006f, 0.002f, -1, 0, 2, 0.0f],
        [91, 0.000f, -0.004f, 0.003f, 6, 0, -1, 0.0f],
        [100, 0.000f, 0.000f, 0.000f, 0, 0, 0, 0.0f],
    ];

    /// <summary>The hand at rest, a knife held.</summary>
    public static KnifeHandRow Rest { get; }

    /// <summary>The hand with nothing left to throw: lower and open. The reload begins in it.</summary>
    public static KnifeHandRow Empty { get; } = At(Load, 0f);

    /// <summary>The hand at the lowest of the reload: nothing of it is in the picture (<see cref="KnifeHandDive"/>).</summary>
    internal static KnifeHandRow Down { get; } = At(Load, 24f);

    /// <summary>
    /// The tick of <see cref="Throw"/> at <paramref name="wait"/> (0..1) of the wait. If the wait does not come from a throw
    /// of the hand as it is now (<paramref name="thrown"/> false: put away in the wait and drawn again, issue #1146), the
    /// throw is not shown again: the hand stays down with the next knife until the table comes up from there.
    /// </summary>
    public static float TickOf(float wait, bool thrown)
    {
        var tick = Math.Clamp(wait, 0f, 1f) * WaitTicks;
        return thrown ? tick : MathF.Max(tick, LowestAt);
    }

    /// <summary>
    /// How many knives <paramref name="magazine"/> shows, in the hand and in the HUD alike: its rounds, in a reload from
    /// <see cref="RefilledAt"/> on all of them. If that reload is broken off, the hand is behind until it is out of the picture
    /// (<see cref="KnifeHandDive"/>).
    /// </summary>
    public static int ShownRounds(Magazine magazine)
    {
        ArgumentNullException.ThrowIfNull(magazine);
        return Refilled(magazine) ? magazine.Size : magazine.Rounds;
    }

    /// <summary>
    /// The knives in the hand at <paramref name="tick"/> of the wait. Until the hand has taken the next one between thumb and
    /// forefinger (<see cref="NextKnifeAt"/>) every one left still stands between the other fingers.
    /// </summary>
    public static KnifeStock Stock(Magazine magazine, float tick)
    {
        var shown = Math.Min(ShownRounds(magazine), ThrowingKnivesPose.Count);
        var holds = shown > 0 && (Refilled(magazine) || tick >= NextKnifeAt);
        return new KnifeStock(holds, Math.Min(holds ? shown - 1 : shown, ThrowingKnivesPose.Count - 1));
    }

    /// <summary>
    /// The posture of the hand: the throw at <paramref name="tick"/>, sinking into <see cref="Empty"/> if
    /// <paramref name="rounds"/> is 0, and in it, to the degree <paramref name="weight"/>, the reload at
    /// <paramref name="reload"/> (both 0..1, <see cref="ReloadMotion"/>).
    /// </summary>
    public static KnifeHandRow Posture(int rounds, float tick, float reload, float weight)
    {
        var row = At(Throw, tick);
        if (rounds == 0)
        {
            row = KnifeHandRow.Lerp(row, Empty, Smooth((tick - EmptyFrom) / EmptyTicks));
        }

        if (weight <= 0f)
        {
            return row;
        }

        // Until the hand is down it goes as it was: open and empty, or closed around the knife still in it.
        var load = At(Load, Math.Clamp(reload, 0f, 1f) * 100f);
        return KnifeHandRow.Lerp(row, rounds > 0 && reload < RefilledAt ? load with { Open = 0f } : load, weight);
    }

    private static bool Refilled(Magazine magazine) => magazine.IsReloading && magazine.ReloadProgress >= RefilledAt;

    // The table read at a tick, soft through every row: a cubic whose slope at a row comes from the rows beside it.
    private static KnifeHandRow At(float[][] rows, float at)
    {
        var i = 0;
        while (i < rows.Length - 2 && at >= rows[i + 1][0])
        {
            i++;
        }

        var length = rows[i + 1][0] - rows[i][0];
        var u = Math.Clamp((at - rows[i][0]) / length, 0f, 1f);
        var (u2, u3) = (u * u, u * u * u);
        float Column(int c) =>
            (((2f * u3) - (3f * u2) + 1f) * rows[i][c]) + ((u3 - (2f * u2) + u) * Slope(rows, i, c) * length) +
            (((-2f * u3) + (3f * u2)) * rows[i + 1][c]) + ((u3 - u2) * Slope(rows, i + 1, c) * length);

        return new KnifeHandRow(new Vector3(Column(1), Column(2), Column(3)), Column(4), Column(5), Column(6), Column(7));
    }

    // Flat in the last row and wherever a value turns, so nothing swings past a row. In the first row the hand is already
    // on its way: the knife leaves it in the tick of the shot.
    private static float Slope(float[][] rows, int i, int c)
    {
        if (i == rows.Length - 1)
        {
            return 0f;
        }

        var after = (rows[i + 1][c] - rows[i][c]) / (rows[i + 1][0] - rows[i][0]);
        if (i == 0)
        {
            return after;
        }

        var before = (rows[i][c] - rows[i - 1][c]) / (rows[i][0] - rows[i - 1][0]);
        return before * after <= 0f ? 0f : 2f * before * after / (before + after);
    }

    internal static float Smooth(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }
}

/// <summary>One posture of the hand with the throwing knives, as seen against its rest (<see cref="KnifeHandPose.Place"/>).</summary>
/// <param name="Shift">The wrist is moved by this (camera space, metres, before <see cref="WeaponPose.ShrinkTowardsEye"/>).</param>
/// <param name="ForwardDegrees">The hand is turned forward out of the wrist.</param>
/// <param name="LeftDegrees">The hand is turned to the left.</param>
/// <param name="RollDegrees">The hand is rolled around the line of sight; positive: its top to the right.</param>
/// <param name="Open">Thumb and forefinger: 0 hold, 1 have let go, 2 open.</param>
public readonly record struct KnifeHandRow(Vector3 Shift, float ForwardDegrees, float LeftDegrees, float RollDegrees, float Open)
{
    /// <summary>From <paramref name="from"/> (<paramref name="share"/> 0) to <paramref name="to"/> (1).</summary>
    public static KnifeHandRow Lerp(KnifeHandRow from, KnifeHandRow to, float share) => new(
        Vector3.Lerp(from.Shift, to.Shift, share),
        float.Lerp(from.ForwardDegrees, to.ForwardDegrees, share),
        float.Lerp(from.LeftDegrees, to.LeftDegrees, share),
        float.Lerp(from.RollDegrees, to.RollDegrees, share),
        float.Lerp(from.Open, to.Open, share));
}
