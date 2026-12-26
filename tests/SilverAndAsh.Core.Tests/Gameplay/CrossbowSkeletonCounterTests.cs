using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The counter of issue #1087 on the crossbow skeleton (issue #334; the rules all enemies share: <see cref="CounterTests"/>):
/// a charged blow in the last moment before the shot breaks it off. No other push moves it, but the whip always pulls it in -
/// it runs away and shoots from afar. The shipped values, only more health; a skeleton that <c>stands</c> also does not mind
/// how near a player is, so that a shot nobody counters still comes.
/// </summary>
public class CrossbowSkeletonCounterTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly CounterBalance Values = Balance.Default.Counter;
    private static readonly int Window = Ticks(Values.Window);
    private static readonly int Warning = Ticks(Balance.Default.CrossbowSkeleton.WindUpTime);

    // The player in the middle; no wall stops a flight.
    private static readonly string Hall = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));

    public static TheoryData<WeaponKind> Weapons() => new(WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip);

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    /// <summary>The skeleton three cells (6 m) ahead of the player: farther than where it runs away, just in reach of the whip.</summary>
    private static (GameWorld World, CrossbowSkeleton Skeleton) Arena(WeaponKind weapon, bool stands = false, int health = 1_000_000, bool mortal = false)
    {
        var skeleton = Balance.Default.CrossbowSkeleton with { MaxHealth = health };
        var balance = Balance.Default with { CrossbowSkeleton = stands ? skeleton with { EvadeRange = 0.1f, EvadeEndRange = 0.2f } : skeleton };
        var world = new GameWorld(LevelParser.Parse(Hall).WithEnemies([], [], skeletonCells: [(8, 11)]), 1, balance) { PlayersCannotDie = !mortal };
        world.Player.EquipMelee(weapon);
        world.Player.Id = 2;   // online co-op: the one who struck, not a fixed zero
        return (world, world.CrossbowSkeletons[0]);
    }

    private static List<GameEvent> Step(GameWorld world, CrossbowSkeleton skeleton, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, skeleton.Position + new Vector3(0f, 1f, 0f));
        world.Tick(input);
        return [.. world.Events];
    }

    private static List<GameEvent> Wait(GameWorld world, CrossbowSkeleton skeleton, int ticks) =>
        Enumerable.Range(0, ticks).SelectMany(_ => Step(world, skeleton, PlayerInput.None)).ToList();

    /// <summary>
    /// Strikes in tick <paramref name="at"/> of the window (1 the first that counts, <see cref="Window"/> the last, in the very
    /// tick of the shot), charged to the full or for <paramref name="hold"/> ticks. The whip strikes from where the player
    /// stands; for the other weapons the skeleton is put 1.5 m before them. Returns the events of the tick of the blow.
    /// </summary>
    private static List<GameEvent> StrikeInWindow(GameWorld world, CrossbowSkeleton skeleton, int at, int? hold = null)
    {
        var charge = Ticks(Balance.Default.Melee(world.Player.Melee).ChargeTime);
        for (var waited = 0; !Step(world, skeleton, hold is null ? Melee : PlayerInput.None).Any(e => e is CrossbowSkeletonWindUp) || (hold is null && waited <= charge); waited++)
        {
            Assert.True(waited < 1200, "It never announced a shot.");
        }

        var blowIn = Warning - Window + at;
        for (var tick = 1; tick < blowIn; tick++)
        {
            Step(world, skeleton, hold is null || tick >= blowIn - hold ? Melee : PlayerInput.None);
        }

        if (world.Player.Melee != WeaponKind.Whip)
        {
            skeleton.PlaceAt(world.Player.Position + new Vector3(0f, 0f, 1.5f));
        }

        var events = Step(world, skeleton, PlayerInput.None);
        Assert.Contains(events, e => e is TargetHitBy hit && hit.TargetId == skeleton.Id);
        return events;
    }

    // Until the weapon is seen to arrive nothing moves; returns the events of that tick, the first of the flight.
    private static List<GameEvent> UntilTheWeaponArrives(GameWorld world, CrossbowSkeleton skeleton)
    {
        var place = skeleton.Position;
        for (var tick = 1; tick < 60; tick++)
        {
            var events = Step(world, skeleton, PlayerInput.None);
            if (events.Any(e => e is CounterLanded))
            {
                return events;
            }

            Assert.Equal(place, skeleton.Position);
        }

        throw new InvalidOperationException("The weapon never arrived.");
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_charged_blow_in_the_window_breaks_the_shot_off_and_moves_it_a_quarter_of_the_way(WeaponKind weapon)
    {
        foreach (var at in new[] { 1, Window })
        {
            var (world, skeleton) = Arena(weapon);
            var events = StrikeInWindow(world, skeleton, at);

            var countered = Assert.Single(events.OfType<EnemyCountered>());
            Assert.Equal((skeleton.Id, 2, weapon), (countered.TargetId, countered.PlayerId, countered.Weapon));
            Assert.Single(events, e => e is CrossbowSkeletonBrokeOff);
            Assert.Single(events, e => e is EnemyStaggered);
            Assert.DoesNotContain(events, e => e is MeleePulled);
            Assert.Equal(CrossbowSkeletonState.BreakingOff, skeleton.State);
            Assert.False(skeleton.CounterWindow.IsOpen);

            var hitAt = skeleton.Position;
            UntilTheWeaponArrives(world, skeleton);
            var own = Balance.Default.Melee(weapon);
            var (push, seconds) = own.ChargedKnockback > Values.Knockback ? (own.ChargedKnockback, own.KnockbackTime) : (Values.Knockback, Values.KnockbackTime);
            var after = Wait(world, skeleton, Ticks(seconds) - 1);
            var flown = (skeleton.Position - hitAt) with { Y = 0f };
            Assert.Equal(push * Balance.Default.Weight.HeavyKnockbackMax, flown.Length(), 0.02f);
            Assert.True(Vector3.Dot(Vector3.Normalize(flown), Vector3.UnitZ) > 0.999f, "It did not fly straight away from the player.");

            // The whip pulls it in after its flight.
            Assert.Equal(weapon == WeaponKind.Whip ? 1 : 0, after.Count(e => e is MeleePulled));
            if (weapon == WeaponKind.Whip)
            {
                after.AddRange(Wait(world, skeleton, Ticks(own.KnockbackTime)));
                Assert.Equal(own.PullTo, FlatDistance(world.Player.Position, skeleton.Position), 0.02f);
            }

            // It stands its whole stagger, the crossbow is down, and the shot never comes.
            var landed = skeleton.Position;
            after.AddRange(Wait(world, skeleton, Ticks(Balance.Default.Stagger.Heavy.Seconds)));
            Assert.Equal(landed, skeleton.Position);
            Assert.Equal(CrossbowSkeletonState.Ready, skeleton.State);
            Assert.DoesNotContain(after, e => e is CrossbowSkeletonShot or CrossbowSkeletonWindUp or EnemyCountered);

            // Then it runs, and the next shot has its full warning.
            AssertNextShotHasItsWarning(world, skeleton);
        }
    }

    private static void AssertNextShotHasItsWarning(GameWorld world, CrossbowSkeleton skeleton)
    {
        int? announced = null;
        for (var tick = 0; tick < 1800; tick++)
        {
            var events = Step(world, skeleton, PlayerInput.None);
            announced = events.Any(e => e is CrossbowSkeletonWindUp) ? tick : announced;
            if (events.Any(e => e is CrossbowSkeletonShot))
            {
                Assert.Equal(Warning, tick - announced);
                return;
            }
        }

        Assert.Fail("It never shot again.");
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_blow_too_early_or_with_too_little_charge_leaves_the_shot_alone_and_only_the_whip_moves_it(WeaponKind weapon)
    {
        var own = Balance.Default.Melee(weapon);
        var tooShort = Math.Min((int)(Ticks(own.ChargeTime) * Values.MinCharge) - 1, Warning - 2);
        foreach (var (at, hold) in new (int, int?)[] { (0, null), (1, tooShort) })
        {
            var (world, skeleton) = Arena(weapon, stands: true);
            var events = StrikeInWindow(world, skeleton, at, hold);
            var pull = weapon == WeaponKind.Whip ? Ticks(own.KnockbackTime) : 0;
            Assert.Equal(pull > 0 ? 1 : 0, events.Count(e => e is MeleePulled));

            // The shot comes in its own time; the pull is waited for.
            var place = skeleton.Position;
            events.AddRange(Wait(world, skeleton, Window - at + pull - 1));
            Assert.DoesNotContain(events, e => e is CrossbowSkeletonShot);
            events.AddRange(Step(world, skeleton, PlayerInput.None));
            Assert.Single(events, e => e is CrossbowSkeletonShot);
            Assert.DoesNotContain(events, e => e is EnemyCountered or CounterLanded or CrossbowSkeletonBrokeOff);
            Assert.Equal(weapon == WeaponKind.Whip ? own.PullTo : 1.5f, FlatDistance(world.Player.Position, skeleton.Position), 0.02f);
            Assert.True(pull > 0 || place == skeleton.Position, "A blow that is no counter moved it.");
        }
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_blow_right_after_the_shot_counters_nothing(WeaponKind weapon)
    {
        var (world, skeleton) = Arena(weapon, stands: true);
        var events = StrikeInWindow(world, skeleton, Window + 1);

        Assert.Equal(CrossbowSkeletonState.Settling, skeleton.State);
        Assert.DoesNotContain(events, e => e is EnemyCountered or CrossbowSkeletonBrokeOff);
        Assert.DoesNotContain(Wait(world, skeleton, 60), e => e is CounterLanded);
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void While_it_announces_nothing_only_the_whip_moves_it(WeaponKind weapon)
    {
        // Charged to the full: the club would hurl a ghoul 6 m.
        var (world, skeleton) = Arena(weapon, stands: true);
        Assert.True(RunUntil(world, Melee, 600, w => w.Events.Any(e => e is CrossbowSkeletonShot)));
        Run(world, Melee, 20);
        Assert.NotEqual(CrossbowSkeletonState.Announcing, skeleton.State);
        skeleton.PlaceAt(world.Player.Position + new Vector3(0f, 0f, weapon == WeaponKind.Whip ? 5f : 1.5f));

        var events = Step(world, skeleton, PlayerInput.None);
        Assert.Contains(events, e => e is MeleeSwung { Charge: 1f });
        Assert.Contains(events, e => e is TargetHitBy);
        Assert.Equal(weapon == WeaponKind.Whip, skeleton.Knockback.IsActive);
        Wait(world, skeleton, 30);

        Assert.Equal(weapon == WeaponKind.Whip ? Balance.Default.Whip.PullTo : 1.5f, FlatDistance(world.Player.Position, skeleton.Position), 0.02f);
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_blow_in_the_window_that_kills_it_counters_too_but_it_does_not_fly(WeaponKind weapon)
    {
        foreach (var at in new[] { 1, Window })
        {
            var (world, skeleton) = Arena(weapon, health: 1);
            var events = StrikeInWindow(world, skeleton, at);

            Assert.True(skeleton.IsDead);
            Assert.Single(events, e => e is CrossbowSkeletonDied);
            Assert.Single(events, e => e is EnemyCountered);
            Assert.DoesNotContain(events, e => e is EnemyStaggered or CrossbowSkeletonBrokeOff or CrossbowSkeletonShot);
            var place = skeleton.Position;
            events = UntilTheWeaponArrives(world, skeleton);
            events.AddRange(Wait(world, skeleton, 120));
            Assert.Single(events, e => e is CounterLanded);
            Assert.DoesNotContain(events, e => e is MeleePulled or EnemyStaggered or CrossbowSkeletonShot);
            Assert.Equal(place, skeleton.Position);
        }
    }

    [Fact]
    public void The_star_shows_exactly_while_a_blow_counters()
    {
        var (world, skeleton) = Arena(WeaponKind.Whip);
        for (var shot = 0; shot < 2; shot++)
        {
            while (!Step(world, skeleton, PlayerInput.None).Any(e => e is CrossbowSkeletonWindUp))
            {
                Assert.Equal(0f, CounterStar.Size(skeleton.CounterWindow));
                Assert.True(world.Ticks < 1200, "It never announced a shot.");
            }

            var shown = new List<bool>();
            do
            {
                shown.Add(CounterStar.Size(skeleton.CounterWindow) > 0f);
            }
            while (!Step(world, skeleton, PlayerInput.None).Any(e => e is CrossbowSkeletonShot));

            Assert.Equal(Enumerable.Range(0, Warning).Select(tick => tick >= Warning - Window), shown);
            Assert.False(skeleton.CounterWindow.IsOpen);
        }
    }

    [Fact]
    public void When_the_player_it_aims_at_dies_the_window_shuts()
    {
        var (world, skeleton) = Arena(WeaponKind.Whip, mortal: true);
        Assert.True(RunUntil(world, PlayerInput.None, 600, _ => skeleton.CounterWindow.IsOpen));

        world.Player.TakeDamage(world.Player.Health, []);
        for (var tick = 0; tick < 2 * Warning; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(skeleton.CounterWindow.IsOpen);
            Assert.DoesNotContain(world.Events, e => e is CrossbowSkeletonShot);
        }
    }

    [Fact]
    public void Hurled_away_it_takes_the_crossbow_down_on_the_way()
    {
        // The club arrives before the crossbow is down. Standing still meanwhile the picture would hold it up until it lands.
        var (world, skeleton) = Arena(WeaponKind.Club);
        StrikeInWindow(world, skeleton, at: 1);
        UntilTheWeaponArrives(world, skeleton);
        Assert.True(skeleton.Knockback.IsActive);
        Assert.Equal(CrossbowSkeletonState.BreakingOff, skeleton.State);

        var ticks = skeleton.StateTicks;
        Step(world, skeleton, PlayerInput.None);
        Assert.True(skeleton.Knockback.IsActive);
        Assert.Equal(ticks + 1, skeleton.StateTicks);
    }
}
