namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Stun (issue #509): a stunned ghoul or bat stands still and attacks no more - a blow it is drawing back for breaks
/// off. Gorm does not stand still (issue #1594): he only walks slower for as long (<see cref="GormPace"/>). The rule
/// alone, without a world - the one place every enemy asks whether it may act.
/// </summary>
public static class Stun
{
    /// <summary>Ticks a fresh stun lasts, on every enemy (at least one).</summary>
    public static int DurationTicks(StunBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Math.Max(1, SimulationClock.SecondsToTicks(values.Seconds));
    }

    /// <summary>True while a stun holds the enemy carrying <paramref name="status"/>.</summary>
    public static bool Holds(StatusEffects status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return status.Has(StatusKind.Stun);
    }
}
