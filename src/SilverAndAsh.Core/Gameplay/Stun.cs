namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Stun (issue #509): a stunned ghoul or bat stands still and attacks no more - a blow it is drawing back for breaks
/// off. Gorm does not stand still (issue #1594): he only walks slower for as long (<see cref="GormPace"/>). The rule
/// alone, without a world - the one place every enemy asks whether it may act.
///
/// A stun that holds an enemy is followed by a time of grace (issue #1088): from the hit that puts it on until that time
/// after its end has passed no new one takes hold, so no weapon holds an enemy for good, and a running stun is never
/// renewed. Gorm, whom a stun only slows, has no grace: a new one takes hold on him at any time.
/// </summary>
public static class Stun
{
    /// <summary>Ticks a fresh stun lasts, on every enemy (at least one).</summary>
    public static int DurationTicks(StunBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Math.Max(1, SimulationClock.SecondsToTicks(values.Seconds));
    }

    /// <summary>The values for an enemy that takes only <paramref name="share"/> of the stun time (issue #1036).</summary>
    public static StunBalance Shortened(StunBalance values, float share)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values with { Seconds = values.Seconds * share };
    }

    /// <summary>
    /// A fresh stun has taken hold on an enemy of <paramref name="weight"/> carrying <paramref name="status"/> (issue
    /// #1088): it is out of reach of a new one for as long as this one lasts and the time of grace after it. Not the boss,
    /// whom a stun does not hold. The world asks <see cref="StatusEffects.IsImmuneTo"/> before it puts one on.
    /// </summary>
    public static void BeginGrace(StatusEffects status, WeightClass weight, StunBalance values)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(values);
        if (weight == WeightClass.Boss)
        {
            return;
        }

        status.MakeImmune(StatusKind.Stun, DurationTicks(values) + SimulationClock.SecondsToTicks(values.GraceSeconds));
    }

    /// <summary>True while a stun holds the enemy carrying <paramref name="status"/>.</summary>
    public static bool Holds(StatusEffects status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return status.Has(StatusKind.Stun);
    }
}
