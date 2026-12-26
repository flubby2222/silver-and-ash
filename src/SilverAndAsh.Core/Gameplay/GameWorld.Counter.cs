using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What a counter does (issue #1087; what makes a blow one: <see cref="Counters"/>). The release of the button decides: in that
/// tick the attack is broken off, and the enemy stands. When the weapon is seen to arrive, it flies
/// (<see cref="LandCounters"/>); the whip then pulls it in (<see cref="PullTheHurled"/>).
/// </summary>
public sealed partial class GameWorld
{
    private sealed record CounterOnItsWay(IEnemy Enemy, Player Attacker, WeaponKind Weapon, float Charge, long LandsAt);

    /// <summary>
    /// The counter: breaks the attack of <paramref name="enemy"/> off and lets it stand until the weapon of
    /// <paramref name="attacker"/> arrives. It takes the place of the blow's own push.
    /// </summary>
    private void Counter(IEnemy enemy, Player attacker, MeleeSwung swing)
    {
        enemy.BreakOffAttack(_events);
        var ticks = TicksToImpact(swing.Weapon);
        enemy.Knockback?.Hold(ticks);
        _counters.Add(new CounterOnItsWay(enemy, attacker, swing.Weapon, swing.Charge, Ticks + ticks));
    }

    // The picture's own answer, the one HeldBlows and the hit-stop use: the rules have no second number for it.
    private int TicksToImpact(WeaponKind weapon) => HeldBlows.TicksToImpact(
        HitStop.SecondsToImpact(weapon, SimulationClock.SecondsToTicks(Balance.Melee(weapon).Cooldown) * SimulationClock.SecondsPerTick));

    // Until its counter lands no other blow pushes or pulls the enemy.
    private bool AwaitsItsCounter(ITarget target) => _counters.Any(counter => ReferenceEquals(counter.Enemy, target));

    /// <summary>
    /// The weapons that arrive in this tick: whoever they countered begins its flight, and with it its whole stagger. Before the
    /// enemies act, so the first tick of the flight is this one. The dead fly nowhere; a player who died since has struck all the same.
    /// </summary>
    private void LandCounters()
    {
        foreach (var counter in _counters.Where(counter => counter.LandsAt <= Ticks).ToList())
        {
            _counters.Remove(counter);
            if (!counter.Enemy.IsDead)
            {
                Land(counter);
            }
        }
    }

    /// <summary>
    /// Hurls the enemy away from where the attacker stands now - as far with every melee weapon, unless the blow itself pushes
    /// further (the charged club). A weapon that pulls (the whip) pulls it in once it has landed (<see cref="PullTheHurled"/>).
    /// </summary>
    private void Land(CounterOnItsWay counter)
    {
        var (enemy, attacker, weapon) = (counter.Enemy, counter.Attacker, counter.Weapon);
        var (point, direction) = ContactOf(enemy, attacker.EyePosition);
        _events.Add(new CounterLanded(enemy.Id, attacker.Id, weapon, point, direction) { Place = point });

        var values = Balance.Melee(weapon);
        var push = values.KnockbackAt(counter.Charge);
        if (push > Balance.Counter.Knockback)
        {
            KnockBack(enemy, attacker, push, values.KnockbackTime);
        }
        else
        {
            KnockBack(enemy, attacker, Balance.Counter.Knockback, Balance.Counter.KnockbackTime);
        }

        // Never in the list already: whoever still flies announces nothing, so it cannot be countered again.
        if (values.PullTo > 0f && !enemy.OnlyCountersMoveIt)
        {
            _hurled.Add((enemy, attacker, weapon));
        }

        enemy.Stagger.Start(Balance.Stagger.Of(WeightClasses.Of(enemy)), SlideTicks(enemy, weapon));
    }

    /// <summary>
    /// Issue #1087: whoever the whip countered and hurled away is pulled in as soon as the flight is over - from where it
    /// really landed (a wall may have stopped it), to where the player who struck stands by then. After the enemies have
    /// acted, so the pull goes on in the tick after the last one of the flight.
    /// </summary>
    private void PullTheHurled()
    {
        foreach (var pull in _hurled.Where(pull => pull.Enemy.Knockback is not { IsActive: true }).ToList())
        {
            _hurled.Remove(pull);
            if (!pull.Attacker.IsDead)
            {
                PullIn(pull.Enemy, pull.Attacker, Balance.Melee(pull.Weapon), pull.Weapon);
            }
        }
    }

    // How long the push or pull of a blow moves an enemy: a hurled one also through the pull that follows (PullTheHurled).
    private int SlideTicks(IEnemy enemy, WeaponKind weapon) =>
        (enemy.Knockback?.TicksLeft ?? 0)
        + (_hurled.Any(pull => ReferenceEquals(pull.Enemy, enemy)) ? SimulationClock.SecondsToTicks(Balance.Melee(weapon).KnockbackTime) : 0);
}
