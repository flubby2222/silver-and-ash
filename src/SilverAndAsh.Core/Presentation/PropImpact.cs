using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How long after the tick in which the rules dealt a hit on a prop it is seen and heard (issue #1443): a swing reaches
/// it when the blade does, like the hit-stop (<see cref="HitStop.SecondsToImpact"/>), a shot one tick later, a thrown
/// knife and a dash (no weapon, issue #1737) at once - their hit is dealt when they arrive.
/// </summary>
public static class PropImpact
{
    /// <summary>Ticks from the shot until the bullet is seen to arrive.</summary>
    public const int ShotTicks = 1;

    /// <summary>True for a weapon that swings: its blow sweeps across.</summary>
    public static bool Swings(WeaponKind? weapon) =>
        weapon is WeaponKind.SilverBlade or WeaponKind.Club or WeaponKind.HuntersAxe or WeaponKind.Whip;

    /// <summary>Ticks to wait after the hit of <paramref name="weapon"/>; null for a dash.</summary>
    public static int DelayTicks(WeaponKind? weapon, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (weapon is { } swung && Swings(swung))
        {
            return SimulationClock.SecondsToTicks(HitStop.SecondsToImpact(swung, balance.Melee(swung).Cooldown));
        }

        return weapon is null or WeaponKind.ThrowingKnives ? 0 : ShotTicks;
    }
}
