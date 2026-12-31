using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The impacts of this world (issue #1035): an enemy hurled back (<see cref="Hurl"/>) takes damage where it hits stone, and
/// where it flies into another enemy both take damage and the other one is shoved away. Nothing chains: a shoved enemy hurls
/// nothing. The enemies are looked at before they act (<see cref="WatchHurls"/>) and judged after all of them have
/// (<see cref="StrikeImpacts"/>), every contact before the first damage - so their order changes nothing.
/// </summary>
public sealed partial class GameWorld
{
    // An enemy as it stood before the enemies acted; Hurl is null unless a blow is throwing it, then Velocity and Ticks are
    // those of its push.
    private readonly record struct Poised(IEnemy Enemy, CylinderBody Body, Hurl? Hurl, Vector3 Velocity, int Ticks);

    // Step: how far the push wanted to go in this tick (zero for one that is not thrown), Done: how far the enemy got.
    private readonly record struct Flown(Poised Before, Vector3 Step, Vector3 Done)
    {
        public bool IsThrown => Step != Vector3.Zero;

        // How far the push still has to go at the share `time` of this tick. Reckoned from the push alone, not from what the
        // enemy got done: two flying one behind the other are then as fast, whichever of them acts first.
        public Vector3 LeftAt(float time) => Step * (Before.Ticks - time);
    }

    // Every enemy that can be hit, in the order of their numbers - none while nobody is thrown, which is nearly every tick.
    private IReadOnlyList<Poised> WatchHurls()
    {
        if (!Enemies.Any(enemy => enemy.Knockback is { IsActive: true, Hurl: not null }))
        {
            return [];
        }

        return Enemies.Where(enemy => enemy.IsHittable)
            .OrderBy(enemy => enemy.Id)
            .Select(enemy => enemy.Knockback is { IsActive: true, Hurl: { } hurl } push
                ? new Poised(enemy, enemy.Body, hurl, push.Velocity, push.TicksLeft)
                : new Poised(enemy, enemy.Body, null, Vector3.Zero, 0))
            .ToList();
    }

    private void StrikeImpacts(IReadOnlyList<Poised> watched)
    {
        var flown = watched.Select(Measure).ToList();
        var walls = flown.Where(HitsStone).ToList();
        var bodies = new SortedDictionary<int, (IEnemy Enemy, Player By)>();
        var shoves = new SortedDictionary<int, (IEnemy Enemy, Vector2 Away)>();
        for (var i = 0; i < flown.Count; i++)
        {
            for (var j = i + 1; j < flown.Count; j++)
            {
                Collide(flown[i], flown[j], bodies, shoves);
            }
        }

        foreach (var flight in walls)
        {
            Jolt(flight.Before.Enemy, flight.Before.Hurl!.By, Balance.Impact.WallDamage, ImpactKind.Stone);
        }

        foreach (var (enemy, by) in bodies.Values)
        {
            Jolt(enemy, by, Balance.Impact.EnemyDamage, ImpactKind.Enemy);
        }

        foreach (var (enemy, away) in shoves.Values)
        {
            Shove(enemy, new Vector3(away.X, 0f, away.Y));
        }
    }

    // What this tick did with the push. An enemy that did not move by its push in this tick is not thrown.
    private static Flown Measure(Poised before)
    {
        var moved = before.Hurl is not null && before.Enemy.Knockback!.TicksLeft == before.Ticks - 1;
        var done = (before.Enemy.Body.Position - before.Body.Position) with { Y = 0f };
        return new Flown(before, moved ? before.Velocity * SimulationClock.SecondsPerTick : Vector3.Zero, done);
    }

    // Metres: a move that lost less than this lost it to rounding.
    private const float Lost = 0.001f;

    // What a move lost is what something took away from it; what of that stone took, see HeldByStone. It counts once a flight,
    // if so much of the push still pointed into the stone (a graze along a wall does not).
    private bool HitsStone(Flown flight)
    {
        var missing = flight.Step - flight.Done;
        if (!flight.IsThrown || flight.Before.Hurl!.HasHitStone || missing.Length() <= Lost)
        {
            return false;
        }

        var held = HeldByStone(flight, missing);
        if (held == Vector3.Zero)
        {
            return false;
        }

        // Of the push, what was still to come when it hit: all of it but what it got done in this tick.
        var direction = Vector3.Normalize(flight.Step);
        var left = direction * ((flight.Step.Length() * flight.Before.Ticks) - MathF.Max(0f, Vector3.Dot(flight.Done, direction)));
        if (!IsEnough(Vector3.Dot(left, Vector3.Normalize(held))))
        {
            return false;
        }

        flight.Before.Hurl.HasHitStone = true;
        return true;
    }

    // A column is round: hit off its middle, the rest of the tick slides the body a finger off it again, and no axis finds
    // it there. So if a column held the enemy and stone alone takes it to the very same place, all it lost is stone's. Else
    // a wall or a jamb answers only for the sides on which the enemy really stands against it: so neither a wall grazed
    // while a prop or a body stops the flight nor the seam of two cells a flight slides over is an impact.
    private Vector3 HeldByStone(Flown flight, Vector3 missing)
    {
        var enemy = flight.Before.Enemy;
        var alone = TakenBy(flight, Level.Solids.Where(solid => solid is Column or BossPortal));
        if (ImpactGeometry.Flat(alone - enemy.Body.Position).Length() <= Lost
            && ImpactGeometry.Flat(alone - TakenBy(flight, Level.Solids.Where(solid => solid is BossPortal))).Length() > Lost)
        {
            return missing;
        }

        // Each of the two axes on its own: in a corner both walls hold it.
        return Against(enemy, missing with { Y = 0f, Z = 0f }) + Against(enemy, missing with { X = 0f, Y = 0f });
    }

    // Where this tick would have taken the enemy with the walls and these solids alone.
    private Vector3 TakenBy(Flown flight, IEnumerable<ILevelSolid> solids)
    {
        var (enemy, start) = (flight.Before.Enemy, flight.Before.Body);
        var (end, _) = CharacterCollision.Move(
            Level.WithSolids(solids), start.Position, flight.Before.Velocity, start.Radius, SimulationClock.SecondsPerTick, start.Height,
            enemy.StepHeight);
        return end;
    }

    // The part of the lost move, if there is stone on the side it points to.
    private Vector3 Against(IEnemy enemy, Vector3 part) =>
        part.Length() > Lost && ImpactGeometry.StoneAt(Level, enemy.Body, Vector3.Normalize(part), enemy.StepHeight) ? part : Vector3.Zero;

    // Whether so much of a push was still to come that the impact hurts.
    private bool IsEnough(float left) => left > 0f && left >= Balance.Impact.MinPathLeft;

    // Two enemies: did they meet, with enough of a push left that brought them together? (Without a thrown one there is none.)
    // Then both are hurt - never two struck by the same blow - and one that nothing moves yet is shoved away. Flying side by side
    // is no collision.
    private void Collide(
        Flown one, Flown other,
        SortedDictionary<int, (IEnemy Enemy, Player By)> hurt, SortedDictionary<int, (IEnemy Enemy, Vector2 Away)> shoves)
    {
        var (a, b) = (one.Before, other.Before);
        if (a.Hurl?.Struck.Contains(b.Enemy.Id) == true || b.Hurl?.Struck.Contains(a.Enemy.Id) == true
            || !ImpactGeometry.Met(a.Body, a.Enemy.Body.Position, b.Body, b.Enemy.Body.Position))
        {
            return;
        }

        var towards = ImpactGeometry.Meeting(
            ImpactGeometry.Flat(b.Body.Position - a.Body.Position), ImpactGeometry.Flat(one.Step - other.Step), a.Body.Radius + b.Body.Radius,
            out var time);
        if (!IsEnough(Vector2.Dot(ImpactGeometry.Flat(one.LeftAt(time) - other.LeftAt(time)), towards)))
        {
            return;
        }

        a.Hurl?.Struck.Add(b.Enemy.Id);
        b.Hurl?.Struck.Add(a.Enemy.Id);

        // A death counts for the one who threw: its own thrower if it flies, else the one of what flew into it (the lowest
        // number first, when two do in one tick).
        if (a.Hurl?.SharesItsBlowWith(b.Enemy.Id) != true && b.Hurl?.SharesItsBlowWith(a.Enemy.Id) != true)
        {
            hurt.TryAdd(a.Enemy.Id, (a.Enemy, one.IsThrown ? a.Hurl!.By : b.Hurl!.By));
            hurt.TryAdd(b.Enemy.Id, (b.Enemy, other.IsThrown ? b.Hurl!.By : a.Hurl!.By));
        }

        AddShove(shoves, a.Enemy, -towards);
        AddShove(shoves, b.Enemy, towards);
    }

    // Struck from two sides at once, the directions add up.
    private static void AddShove(SortedDictionary<int, (IEnemy Enemy, Vector2 Away)> shoves, IEnemy enemy, Vector2 away) =>
        shoves[enemy.Id] = (enemy, shoves.TryGetValue(enemy.Id, out var before) ? before.Away + away : away);

    /// <summary>
    /// The damage of an impact: a fixed amount - no weapon, so no critical hit, no boon, mark or guard, nothing for the combo,
    /// no stagger and no weapon effect. A death is like one of passive damage: experience and loot for
    /// <paramref name="by"/>, with the bonus of their combo, never part of a multi-kill. A boss that deflects takes nothing.
    /// </summary>
    private void Jolt(IEnemy enemy, Player by, int damage, ImpactKind against)
    {
        if (damage <= 0 || enemy.IsDead || enemy.Deflects)
        {
            return;
        }

        _events.Add(new EnemyImpact(enemy.Id, by.Id, against) { Place = enemy.Body.Position });
        var kills = new AttackKills();
        var eventsBefore = _events.Count;
        var taken = enemy.TakeDamage(damage, _events);
        (enemy as CryptWarden)?.Wound.Jolted();
        Settle(enemy, hand: null, by, kills, wasAlive: true, counted: _events.Count > eventsBefore, taken);
        ReportKillBonus(kills, by);
    }

    /// <summary>
    /// Shoves an enemy another one flew into: the push of balance.json, times its own factor, at most the share of its weight
    /// class. Gorm stands firm. One that is being moved already (flying itself, pulled, held for a counter) stays as it is. The
    /// shove is no hurl: it hurts nobody.
    /// </summary>
    private void Shove(IEnemy enemy, Vector3 away)
    {
        if (enemy is not { IsDead: false, Knockback: { IsActive: false } knockback } || away.LengthSquared() < 0.0001f)
        {
            return;
        }

        var distance = Balance.Impact.Shove * MathF.Min(knockback.Factor, Balance.Weight.KnockbackMax(WeightClasses.Of(enemy)));
        var direction = Vector3.Normalize(away);

        // A walker's own collision stops it at bodies; a flier's push minds only walls, so its way is cut short here.
        if (!enemy.WalksOnTheFloor)
        {
            distance = ClearOfBodies(enemy, direction, distance);
        }

        knockback.Start(direction, distance, Balance.Impact.ShoveTime);
    }

    // How far of `distance` along `direction` before the body would reach into another one it did not reach into before.
    private float ClearOfBodies(IEnemy enemy, Vector3 direction, float distance)
    {
        var body = enemy.Body;
        // With each: how deep the body may reach into it - not at all, or as deep as it does where it starts.
        var others = ObstaclesFor(enemy)
            .Where(other => body.Position.Y < other.Position.Y + other.Height && other.Position.Y < body.Position.Y + body.Height)
            .Select(other => (Body: other, Deepest: MathF.Min(0f, Nearness(body.Position, other))))
            .ToList();
        var gone = 0f;
        var steps = (int)MathF.Ceiling(distance / PullPath.Step);
        for (var step = 1; step <= steps; step++)
        {
            var next = MathF.Min(step * PullPath.Step, distance);
            var there = body.Position + (direction * next);
            if (others.Any(other => Nearness(there, other.Body) < other.Deepest))
            {
                break;
            }

            gone = next;
        }

        return gone;

        // Below 0: the body at `at` reaches into the other one.
        float Nearness(Vector3 at, CylinderBody other) =>
            Vector2.Distance(ImpactGeometry.Flat(at), ImpactGeometry.Flat(other.Position)) - body.Radius - other.Radius;
    }
}
