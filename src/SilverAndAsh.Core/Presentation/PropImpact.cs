using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How long after the tick in which the rules dealt a hit on a prop it is seen and heard (issue #1443): a swing reaches
/// it when the blade does, like the hit-stop (<see cref="HitStop.SecondsToImpact"/>), a shot one tick later, a thrown
/// knife at once - its hit is dealt when it arrives.
/// </summary>
public static class PropImpact
{
    /// <summary>Ticks from the shot until the bullet is seen to arrive.</summary>
    public const int ShotTicks = 1;

    /// <summary>True for a weapon that swings: its blow sweeps across.</summary>
    public static bool Swings(WeaponKind weapon) =>
        weapon is WeaponKind.SilverBlade or WeaponKind.Club or WeaponKind.HuntersAxe or WeaponKind.Whip;

    /// <summary>Ticks to wait after the hit of <paramref name="weapon"/>.</summary>
    public static int DelayTicks(WeaponKind weapon, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (Swings(weapon))
        {
            return SimulationClock.SecondsToTicks(HitStop.SecondsToImpact(weapon, balance.Melee(weapon).Cooldown));
        }

        return weapon == WeaponKind.ThrowingKnives ? 0 : ShotTicks;
    }

    /// <summary>
    /// The tick of the world from which <paramref name="piece"/> is no longer seen where it stood: it goes to pieces, or
    /// starts to fall after the blow that broke what carried it. Null while it stands.
    /// </summary>
    public static long? GoneFromTick(GameWorld world, PropPiece piece)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(piece);
        return piece switch
        {
            { Condition: PropCondition.Broken, HitBy: { } weapon } => piece.HitTick + DelayTicks(weapon, world.Balance),
            { Fall: { } fall } => fall.StartTick + DelayOfTheBlowAt(world, fall.StartTick) + fall.DelayTicks,
            _ => null,
        };
    }

    // The crate under a falling one breaks with the delay of the blow that broke it.
    private static int DelayOfTheBlowAt(GameWorld world, long tick) => world.Props
        .Where(piece => piece.Condition == PropCondition.Broken && piece.HitTick == tick && piece.HitBy is not null)
        .Select(piece => DelayTicks(piece.HitBy!.Value, world.Balance))
        .FirstOrDefault();
}
