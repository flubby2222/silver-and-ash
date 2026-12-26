using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What sits on a trembling enemy moves with it (issue #1529): status timers, shimmer, rime, stun sparks, flames and the health
/// bar over its head, and the knives stuck in it. The disc of frost lies on the floor and stays. Picture only, after the figures are drawn.
/// </summary>
public static class TrembleOverlays
{
    /// <summary>The <paramref name="readouts"/>, each moved by <paramref name="offsetOf"/> its enemy.</summary>
    public static IReadOnlyList<EnemyStatusReadout> Shift(IReadOnlyList<EnemyStatusReadout> readouts, Func<int, Vector3> offsetOf)
    {
        ArgumentNullException.ThrowIfNull(readouts);
        ArgumentNullException.ThrowIfNull(offsetOf);
        return readouts.Select(readout => Shift(readout, offsetOf(readout.EnemyId))).ToList();
    }

    /// <summary>The health <paramref name="bars"/>, each moved by <paramref name="offsetOf"/> its enemy.</summary>
    public static IReadOnlyList<EnemyLifeBar> Shift(IReadOnlyList<EnemyLifeBar> bars, Func<int, Vector3> offsetOf)
    {
        ArgumentNullException.ThrowIfNull(bars);
        ArgumentNullException.ThrowIfNull(offsetOf);
        return bars.Select(bar => bar with { Anchor = bar.Anchor + offsetOf(bar.EnemyId) }).ToList();
    }

    /// <summary>
    /// Where the point of <paramref name="knife"/> is drawn: <paramref name="point"/>, moved with the enemy it sticks in. A
    /// knife in a wall stays where it is.
    /// </summary>
    public static Vector3 Shift(StuckKnife knife, Vector3 point, Func<int, Vector3> offsetOf)
    {
        ArgumentNullException.ThrowIfNull(knife);
        ArgumentNullException.ThrowIfNull(offsetOf);
        return knife.TargetId is { } enemyId ? point + offsetOf(enemyId) : point;
    }

    private static EnemyStatusReadout Shift(EnemyStatusReadout readout, Vector3 offset) =>
        offset == Vector3.Zero
            ? readout
            : readout with
            {
                Feet = readout.Feet + offset,
                Cores = readout.Cores.Select(core => core with { From = core.From + offset, To = core.To + offset }).ToList(),
                FlameSpots = readout.FlameSpots.Select(spot => spot with { Foot = spot.Foot + offset }).ToList(),
            };
}
