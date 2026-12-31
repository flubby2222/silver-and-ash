using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1086: a charged melee blow staggers the enemy it hits - as likely as it is charged. The enemy stands for a
/// moment and begins nothing; what it has begun runs on. Afterwards nothing staggers it for a while. The tests charge and
/// swing like a player and look at what the enemy really does, tick by tick, with the values of <see cref="Balance.Default"/>
/// (only health, sight and the attacks that would get in the way are changed).
/// </summary>
public class StaggerTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly StaggerBalance Values = Balance.Default.Stagger;

    /// <summary>Values that differ from class to class and from the standard ones: a mix-up of the classes shows.</summary>
    private static readonly StaggerBalance OwnValues = new()
    {
        Light = new StaggerStep { Seconds = 0.4f, GraceSeconds = 2f },
        Heavy = new StaggerStep { Seconds = 0.7f, GraceSeconds = 2.5f },
        Boss = new StaggerStep { Seconds = 1f, GraceSeconds = 3f },
    };

    /// <summary>Every kind of enemy: G ghoul, V variant ghoul, B bat, S crossbow skeleton, W crypt warden, T Gorm - and the class it must have.</summary>
    private static readonly Dictionary<char, WeightClass> Kinds = new()
    {
        ['G'] = WeightClass.Light,
        ['V'] = WeightClass.Heavy,
        ['B'] = WeightClass.Light,
        ['S'] = WeightClass.Heavy,
        ['W'] = WeightClass.Heavy,
        ['T'] = WeightClass.Boss,
    };

    /// <summary>Everybody survives everything; the shipped attacks.</summary>
    private static readonly Balance Lasting = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        Bat = Tough.Bat with { MaxHealth = 1_000_000 },
        CrossbowSkeleton = Tough.CrossbowSkeleton with { MaxHealth = 1_000_000 },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000 },
        Gorm = Tough.Gorm with { MaxHealth = 1_000_000 },
    };

    /// <summary>
    /// The same, but the enemies only come on: Gorm never attacks and walks up closer, the warden never plants its staff,
    /// the bat hangs still until it is hit (circling it would never come into a blade's reach), the crossbow skeleton walks
    /// up close and is not afraid (what it does when it is: <see cref="CrossbowSkeletonStaggerTests"/>).
    /// </summary>
    private static readonly Balance Calm = Lasting with
    {
        Bat = Lasting.Bat with { SightRange = 0.5f },
        CrossbowSkeleton = Lasting.CrossbowSkeleton with { EvadeRange = 0f, EvadeEndRange = 0f, ApproachRange = 1f, StandRange = 1f },
        CryptWarden = Lasting.CryptWarden with { RingTriggerRange = 0.01f },
        Gorm = Lasting.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f, StopDistance = 1.5f },
    };

    /// <summary>The same without counters, which need no luck and know no grace (issue #1087): only the stagger itself.</summary>
    private static readonly Balance NoCounters = Calm with { Counter = Calm.Counter with { MinCharge = 2f } };

    /// <summary>A stagger so long that a whole attack fits into it.</summary>
    private static readonly StaggerStep Long = new() { Seconds = 5f, GraceSeconds = 1f };

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    /// <summary>A world with one enemy of <paramref name="kind"/> ahead of the player: far enough that it still comes on when a full charge is ready.</summary>
    private static (GameWorld World, IEnemy Enemy) Arena(char kind, WeaponKind weapon = WeaponKind.SilverBlade, Balance? balance = null, int seed = 1)
    {
        balance ??= Calm;
        if (kind == 'V')
        {
            balance = balance with { Variants = new VariantsBalance { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } } };
        }

        GameWorld world;
        if (kind == 'T')
        {
            world = GormHallWorld(seed: seed, balance: balance);
            EnterGormHall(world);
        }
        else
        {
            var level = kind switch
            {
                'B' => LevelParser.Parse("P\nB\n.\n.\n."),
                'W' => LevelParser.Parse("P\n.\n.\n.\n.").WithEnemies([], [], null, [(0, 3)]),
                'S' => LevelParser.Parse("P\n.\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 3)]),
                _ => LevelParser.Parse("P\n.\n.\n.\n.\nG"),
            };
            world = new GameWorld(level, seed, balance);
        }

        world.Player.EquipMelee(weapon);
        var enemy = world.Enemies.Single();
        Assert.Equal(kind == 'V', enemy is Ghoul { IsVariant: true });
        return (world, enemy);
    }

    private static Vector3 Middle(IEnemy enemy) => enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f);

    /// <summary>One tick with <paramref name="input"/>, the player looking at <paramref name="enemy"/>; the events of that tick.</summary>
    private static List<GameEvent> Aimed(GameWorld world, IEnemy enemy, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, Middle(enemy));
        world.Tick(input);
        return [.. world.Events];
    }

    /// <summary>How many ticks the button must be held for a full charge with <paramref name="weapon"/>.</summary>
    private static int FullCharge(WeaponKind weapon) => Ticks(Balance.Default.Melee(weapon).ChargeTime) + 1;

    /// <summary>
    /// Holds the button for <paramref name="hold"/> ticks (a full charge if none is given) and on until the swing would hit
    /// <paramref name="enemy"/>, then lets go. The events of the tick of the blow; it is the last tick run.
    /// </summary>
    private static List<GameEvent> Blow(GameWorld world, IEnemy enemy, int? hold = null)
    {
        var weapon = world.Player.Melee;
        var least = hold ?? FullCharge(weapon);
        var held = 0;
        while (held < least || !Reaches(world, enemy))
        {
            Aimed(world, enemy, Melee);
            Assert.True(++held < 20 * Second, "The enemy never came into reach.");
        }

        var events = Aimed(world, enemy, PlayerInput.None);
        Assert.True(events.Any(e => e is TargetHitBy hit && hit.TargetId == enemy.Id), "The blow missed - the test would prove nothing.");
        if (hold is null)
        {
            Assert.Equal(1f, events.OfType<MeleeSwung>().Single().Charge);
        }

        return events;
    }

    private static bool Reaches(GameWorld world, IEnemy enemy)
    {
        PhotoStudio.Face(world.Player, Middle(enemy));
        return MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, enemy.Body, Balance.Default.Melee(world.Player.Melee));
    }

    /// <summary>Runs <paramref name="ticks"/> ticks without a blow, still looking at <paramref name="enemy"/>.</summary>
    private static List<GameEvent> Wait(GameWorld world, IEnemy enemy, int ticks) =>
        Enumerable.Range(0, ticks).SelectMany(_ => Aimed(world, enemy, PlayerInput.None)).ToList();

    /// <summary>How far <paramref name="enemy"/> gets in one tick.</summary>
    private static float Step(GameWorld world, IEnemy enemy)
    {
        var before = enemy.Body.Position;
        world.Tick(PlayerInput.None);
        return Vector3.Distance(before, enemy.Body.Position);
    }

    // ---- The chance --------------------------------------------------------------------------------------------------

    public static TheoryData<WeaponKind, char> WeaponsAndKinds()
    {
        var data = new TheoryData<WeaponKind, char>();
        foreach (var weapon in new[] { WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip })
        {
            foreach (var kind in Kinds.Keys)
            {
                data.Add(weapon, kind);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(WeaponsAndKinds))]
    public void A_fully_charged_blow_of_every_melee_weapon_staggers_every_enemy_and_says_so_once(WeaponKind weapon, char kind)
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var (world, enemy) = Arena(kind, weapon, seed: seed);
            world.Player.Id = 2;   // online co-op: the one who struck, not a fixed zero

            var events = Blow(world, enemy);
            var told = Assert.Single(events.OfType<EnemyStaggered>());

            Assert.Equal((enemy.Id, 2, weapon), (told.TargetId, told.PlayerId, told.Weapon));
            Assert.True(told.Place is { } place && Vector3.Distance(place, enemy.Body.Position) < 1f, "The event does not say where the enemy was.");
            Assert.True(events.IndexOf(told) > events.FindIndex(e => e is TargetHitBy), "The stagger must come after the hit.");
            Assert.True(enemy.Stagger.IsActive);
        }
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    public void An_uncharged_blow_never_staggers(WeaponKind weapon)
    {
        var (world, ghoul) = Arena('G', weapon);
        for (var blow = 0; blow < 60; blow++)
        {
            // In reach before the button goes down: waiting for the ghoul with it held would charge the blow.
            Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, w => Reaches(w, ghoul)), "The ghoul never came into reach.");
            var events = Blow(world, ghoul, hold: 1);
            Assert.Equal(0f, events.OfType<MeleeSwung>().Single().Charge);
            Assert.DoesNotContain(events, e => e is EnemyStaggered);
            Assert.False(ghoul.Stagger.IsImmune);
            Wait(world, ghoul, Ticks(Balance.Default.Melee(weapon).Cooldown));
        }
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    public void The_chance_is_the_charge_of_the_blow(float share)
    {
        // No grace and a stagger of a single tick: every blow can stagger again.
        var free = NoCounters with { Stagger = Calm.Stagger with { Light = new StaggerStep { Seconds = 0.001f, GraceSeconds = 0f } } };
        var (world, ghoul) = Arena('G', balance: free, seed: 7);
        var rolls = SeedStreams.Start(SeedStream.Stagger, 7);
        const int Blows = 300;
        var staggers = 0;
        var charges = 0f;
        for (var blow = 0; blow < Blows; blow++)
        {
            var events = Blow(world, ghoul, hold: 1 + (int)MathF.Round(share * Ticks(Balance.Default.Blade.ChargeTime)));
            var charge = events.OfType<MeleeSwung>().Single().Charge;
            charges += charge;

            // Exactly one roll of its own stream per blow, against the charge itself.
            var staggered = events.Any(e => e is EnemyStaggered);
            Assert.Equal(rolls.NextDouble() < charge, staggered);
            staggers += staggered ? 1 : 0;
            Wait(world, ghoul, Ticks(Balance.Default.Blade.Cooldown));
        }

        Assert.Equal(share, charges / Blows, 0.03f);
        Assert.Equal(share, (float)staggers / Blows, 0.08f);
    }

    [Fact]
    public void Every_hit_takes_one_roll_also_an_uncharged_one_a_counter_and_one_in_the_time_of_grace()
    {
        // So what the next hit gets hangs only on the hits before it, never on whether they could stagger. A counter
        // staggers against its roll (issue #1087), but takes one all the same.
        var (world, ghoul) = Arena('G', seed: 3);
        var rolls = SeedStreams.Start(SeedStream.Stagger, 3);
        var (refused, started, counters) = (0, 0, 0);
        foreach (var hold in Enumerable.Repeat(new[] { 1, 31, 46, 61 }, 20).SelectMany(holds => holds))
        {
            // One tick before the blow and at the blow the answer is the same but for the edge, which the test of the grace holds.
            var before = ghoul.Stagger.IsImmune;
            var events = Blow(world, ghoul, hold);
            var lucky = rolls.NextDouble() < events.OfType<MeleeSwung>().Single().Charge;
            var staggered = events.Any(e => e is EnemyStaggered);
            var countered = events.Any(e => e is EnemyCountered);
            counters += countered ? 1 : 0;
            Assert.True(lucky || countered || !staggered, "It staggered against its roll - the rolls are out of step.");
            Assert.True(staggered || !lucky || before, "A lucky roll on an enemy that could stagger did nothing.");
            refused += lucky && !staggered ? 1 : 0;
            started += staggered ? 1 : 0;
            Wait(world, ghoul, Ticks(Balance.Default.Blade.Cooldown));
        }

        Assert.True(refused > 0 && started - counters > 5 && counters > 0, $"{refused} refused, {started} started, {counters} counters - the test would prove little.");
    }

    [Theory]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.Rifle)]
    [InlineData(WeaponKind.Blunderbuss)]
    [InlineData(WeaponKind.StakeCrossbow)]
    [InlineData(WeaponKind.ThrowingKnives)]
    public void A_ranged_weapon_never_staggers(WeaponKind weapon)
    {
        var (world, ghoul) = Arena('G');
        world.Give(world.Player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
        var slot = world.Player.RangedSlots.ToList().FindIndex(held => held?.Kind == weapon);
        world.Tick(PlayerInput.None with { SelectSlot = slot });

        var hits = 0;
        for (var tick = 0; tick < 30 * Second; tick++)
        {
            var events = Aimed(world, ghoul, tick % 2 == 0 ? PlayerInput.None with { Shoot = true } : PlayerInput.None);
            hits += events.Count(e => e is GhoulHit);
            Assert.DoesNotContain(events, e => e is EnemyStaggered);
        }

        Assert.True(hits >= 5, $"Only {hits} hits - the test would prove little.");
        Assert.False(ghoul.Stagger.IsImmune);
    }

    [Fact]
    public void One_sweep_staggers_everyone_it_hits()
    {
        var still = Calm with { Ghoul = Calm.Ghoul with { SightRange = 0f } };
        var world = new GameWorld(LevelParser.Parse("P.\nGG\n..\n.."), 1, still);
        world.Player.EquipMelee(WeaponKind.HuntersAxe);

        var events = Blow(world, world.Ghouls[0]);

        Assert.Equal(2, events.Count(e => e is TargetHitBy));
        Assert.Equal(world.Ghouls.Select(ghoul => ghoul.Id), events.OfType<EnemyStaggered>().Select(e => e.TargetId));
    }

    [Fact]
    public void A_blow_that_kills_staggers_nobody()
    {
        var (world, ghoul) = Arena('G', balance: Calm with { Ghoul = Calm.Ghoul with { MaxHealth = 1 } });

        var events = Blow(world, ghoul);

        Assert.True(ghoul.IsDead);
        Assert.DoesNotContain(events, e => e is EnemyStaggered);
    }

    [Fact]
    public void A_blow_that_bounces_off_the_roaring_gorm_does_not_stagger_him()
    {
        var (world, enemy) = Arena('T');
        var gorm = (Gorm)enemy;
        for (var held = 0; held < FullCharge(WeaponKind.SilverBlade) || !Reaches(world, gorm); held++)
        {
            Aimed(world, gorm, Melee);
        }

        gorm.BeginPhase2(new List<GameEvent>());
        Assert.True(gorm.Deflects);
        var events = Aimed(world, gorm, PlayerInput.None);

        Assert.Contains(events, e => e is MeleeSwung { Charge: 1f });
        Assert.DoesNotContain(events, e => e is EnemyStaggered);
        Assert.False(gorm.Stagger.IsImmune);
    }

    // ---- What it does ------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData('G', false)]
    [InlineData('V', false)]
    [InlineData('B', false)]
    [InlineData('S', false)]
    [InlineData('W', false)]
    [InlineData('T', false)]
    [InlineData('G', true)]
    [InlineData('V', true)]
    [InlineData('B', true)]
    [InlineData('S', true)]
    [InlineData('W', true)]
    [InlineData('T', true)]
    public void It_stops_an_enemy_that_comes_on_for_the_time_of_its_class_and_then_lets_it_go_on(char kind, bool ownValues)
    {
        var values = ownValues ? OwnValues : Values;
        var (world, enemy) = Arena(kind, balance: Calm with { Stagger = values });
        var stand = Ticks(values.Of(Kinds[kind]).Seconds);
        Assert.Single(Blow(world, enemy), e => e is EnemyStaggered);   // tick T: the first of its ticks
        var steps = Enumerable.Range(0, stand).Select(_ => Step(world, enemy)).ToList();

        Assert.All(steps.Take(stand - 1), step => Assert.Equal(0f, step, 0.0001f));
        Assert.True(steps[^1] > 0.001f, "It did not go on after its stagger.");
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('W')]
    [InlineData('T')]
    [InlineData('S')]
    public void The_blow_stops_it_in_the_very_tick_it_lands(char kind)
    {
        var (world, enemy) = Arena(kind);
        var before = enemy.Body.Position;
        for (var held = 0; held < FullCharge(WeaponKind.SilverBlade) || !Reaches(world, enemy); held++)
        {
            before = enemy.Body.Position;
            Aimed(world, enemy, Melee);
        }

        Assert.True(FlatDistance(before, enemy.Body.Position) > 0.001f, "It was not coming on - the test would prove nothing.");
        before = enemy.Body.Position;
        Assert.Single(Aimed(world, enemy, PlayerInput.None), e => e is EnemyStaggered);
        Assert.Equal(0f, FlatDistance(before, enemy.Body.Position), 0.0001f);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('W')]
    [InlineData('T')]
    public void A_staggering_enemy_has_no_speed_left_and_gets_it_back_afterwards(char kind)
    {
        // The speed is what others go by (how fast the legs move, issue #1089): an enemy that merely is not moved on would
        // keep the speed of its last step while it stands.
        var (world, enemy) = Arena(kind);
        for (var held = 0; held < FullCharge(WeaponKind.SilverBlade) || !Reaches(world, enemy); held++)
        {
            Aimed(world, enemy, Melee);
        }

        Assert.True(FlatSpeed(enemy) > 0.1f, "It was not coming on - the test would prove nothing.");
        Assert.Single(Aimed(world, enemy, PlayerInput.None), e => e is EnemyStaggered);

        // The tick of the blow is the first one it stands.
        for (var tick = 1; tick <= Ticks(Values.Of(Kinds[kind]).Seconds); tick++)
        {
            Assert.Equal(0f, FlatSpeed(enemy), 0.0001f);
            world.Tick(PlayerInput.None);
        }

        Assert.True(FlatSpeed(enemy) > 0.1f, "It did not go on after its stagger.");
    }

    private static float FlatSpeed(IEnemy enemy)
    {
        var velocity = enemy switch
        {
            Ghoul ghoul => ghoul.Velocity,
            CryptWarden warden => warden.Velocity,
            Gorm gorm => gorm.Velocity,
            _ => throw new ArgumentException($"{enemy.GetType().Name} has no speed to look at.", nameof(enemy)),
        };
        return new Vector2(velocity.X, velocity.Z).Length();
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void A_pushed_or_pulled_ghoul_stands_its_whole_stagger_after_the_slide(WeaponKind weapon)
    {
        var (world, enemy) = Arena('G', weapon);
        var slide = Ticks(Balance.Default.Melee(weapon).KnockbackTime);
        var stand = Ticks(Values.Light.Seconds);

        Assert.Single(Blow(world, enemy), e => e is EnemyStaggered);   // the first tick of the slide
        Assert.True(enemy.Knockback!.IsActive, "It was not moved - the test would prove nothing.");
        Wait(world, enemy, slide - 1);
        Assert.False(enemy.Knockback.IsActive);

        for (var tick = 0; tick < stand; tick++)
        {
            Assert.Equal(0f, Step(world, enemy), 0.0001f);
            Assert.DoesNotContain(world.Events, e => e is GhoulWindUp);
        }

        // Free again: it crawls on, or it draws back at once if the whip has brought it into its reach.
        Assert.True(Step(world, enemy) > 0.001f || world.Events.Any(e => e is GhoulWindUp), "It did not go on after its stagger.");
    }

    /// <summary>How an attack begins and ends, by the enemy: what the test of a running attack watches.</summary>
    private static (Func<GameEvent, bool> Begins, Func<GameWorld, bool> IsOver) AttackOf(string attack) => attack switch
    {
        "ghoul blow" => (e => e is GhoulWindUp, w => w.Events.Any(e => e is GhoulStruck)),
        "warden blow" => (e => e is CryptWardenWindUp, w => w.Events.Any(e => e is CryptWardenStruck)),
        "warden ring" => (e => e is CryptWardenRingWindUp, w => w.Events.Any(e => e is CryptWardenRingReleased)),
        "bat spit" => (e => e is BatSpitWindUp, w => w.Events.Any(e => e is BatSpat)),
        "bat dive" => (e => e is BatScreeched, w => w.Events.Any(e => e is BatBit or BatDiveMissed)),
        "skeleton shot" => (e => e is CrossbowSkeletonWindUp, w => w.Events.Any(e => e is CrossbowSkeletonShot)),
        "gorm" => (e => e is GormWindUp, w => w.Gorm!.State != GormState.WindingUp),
        _ => throw new ArgumentOutOfRangeException(nameof(attack)),
    };

    [Theory]
    [InlineData('G', "ghoul blow")]
    [InlineData('V', "ghoul blow")]
    [InlineData('W', "warden blow")]
    [InlineData('W', "warden ring")]
    [InlineData('B', "bat spit")]
    [InlineData('B', "bat dive")]
    [InlineData('S', "skeleton shot")]
    [InlineData('T', "gorm")]
    public void An_attack_it_has_begun_runs_on_unchanged(char kind, string attack)
    {
        // The stagger alone, without the counter of issue #1087 (the world breaks the attack off, not the stagger): even one
        // longer than the attack changes nothing.
        var (begins, isOver) = AttackOf(attack);
        var balance = attack == "warden blow" ? Lasting with { CryptWarden = Calm.CryptWarden } : Lasting;
        int Length(bool staggered)
        {
            var (world, enemy) = Arena(kind, balance: balance);
            Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, w => w.Events.Any(begins)), "The attack never began.");
            if (staggered)
            {
                Assert.True(enemy.Stagger.TryStart(Long, 0));
            }

            for (var tick = 1; tick <= Ticks(Long.Seconds); tick++)
            {
                world.Tick(PlayerInput.None);
                if (isOver(world))
                {
                    Assert.Equal(staggered, enemy.Stagger.IsActive);
                    return tick;
                }
            }

            throw new Xunit.Sdk.XunitException("The attack never came.");
        }

        Assert.Equal(Length(staggered: false), Length(staggered: true));
    }

    [Fact]
    public void A_charged_blow_at_the_end_of_a_ghoul_s_wind_up_breaks_it_off()
    {
        // The rule since issue #1087 (before it, the blow still came in the same tick); all about it in CounterTests.
        var (world, ghoul) = Arena('G');
        while (!ghoul.CounterWindow.IsOpen)
        {
            Aimed(world, ghoul, Melee);
        }

        Assert.Single(Aimed(world, ghoul, PlayerInput.None), e => e is EnemyStaggered);
        var events = Wait(world, ghoul, Ticks(Balance.Default.Ghoul.WindUpTime) - 2);
        Assert.DoesNotContain(events, e => e is GhoulStruck);
        Assert.DoesNotContain(Aimed(world, ghoul, PlayerInput.None), e => e is GhoulStruck);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('W')]
    [InlineData('B')]
    [InlineData('T')]
    public void It_begins_no_attack_while_it_staggers_and_the_next_one_comes_that_much_later(char kind)
    {
        // Gorm throws his hook as soon as he sees somebody: without it he has to come closer first, like the others.
        var balance = Lasting with { CryptWarden = Calm.CryptWarden, Gorm = Lasting.Gorm with { FarRange = 0f } };
        static bool Begins(GameEvent e) => e is GhoulWindUp or CryptWardenWindUp or CryptWardenRingWindUp or BatSpitWindUp or BatScreeched or GormWindUp;

        // The enemy is awake and comes on; the stagger holds everything it does, so the first attack comes exactly that much later.
        int FirstAttack(bool staggered)
        {
            var (world, enemy) = Arena(kind, balance: balance);
            if (kind != 'T')
            {
                Run(world, PlayerInput.None, 5);
            }

            if (staggered)
            {
                Assert.True(enemy.Stagger.TryStart(Long, 0));
            }

            for (var tick = 1; tick <= 30 * Second; tick++)
            {
                var step = Step(world, enemy);
                var begun = world.Events.Any(Begins);
                if (staggered && tick <= Ticks(Long.Seconds))
                {
                    Assert.False(begun, "It began an attack while it staggered.");
                    Assert.Equal(0f, step, 0.0001f);
                }

                if (begun)
                {
                    return tick;
                }
            }

            throw new Xunit.Sdk.XunitException("It never attacked.");
        }

        Assert.Equal(FirstAttack(staggered: false) + Ticks(Long.Seconds), FirstAttack(staggered: true));
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    public void A_ghoul_whose_rest_ends_in_a_stagger_does_not_strike_again_before_it_is_over(char kind)
    {
        var (world, enemy) = Arena(kind, balance: Lasting);
        var ghoul = (Ghoul)enemy;
        Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, _ => ghoul.State == GhoulState.Recovering), "It never struck.");
        Assert.True(ghoul.Stagger.TryStart(Long, 0));

        var events = Run(world, PlayerInput.None, Ticks(Long.Seconds));

        Assert.Equal(GhoulState.Chasing, ghoul.State);
        Assert.DoesNotContain(events, e => e is GhoulWindUp);
        world.Tick(PlayerInput.None);
        Assert.Contains(world.Events, e => e is GhoulWindUp);
    }

    [Fact]
    public void A_warden_plants_its_staff_only_after_its_stagger()
    {
        var (world, warden) = Arena('W', balance: Lasting with { CryptWarden = Lasting.CryptWarden with { RingTriggerRange = 30f } });
        Assert.True(warden.Stagger.TryStart(Long, 0));

        Assert.DoesNotContain(Run(world, PlayerInput.None, Ticks(Long.Seconds)), e => e is CryptWardenRingWindUp);
        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, w => w.Events.Any(e => e is CryptWardenRingWindUp)), "It never planted its staff.");
    }

    [Fact]
    public void A_bat_that_climbs_after_its_dive_hangs_still_and_then_climbs_on()
    {
        var (world, enemy) = Arena('B', balance: Lasting);
        var bat = (Bat)enemy;
        Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, _ => bat.State == BatState.Rising), "It never dived.");
        Assert.True(bat.Stagger.TryStart(Values.Light, 0));

        for (var tick = 0; tick < Ticks(Values.Light.Seconds); tick++)
        {
            Assert.Equal(0f, Step(world, bat));
        }

        Assert.Equal(BatState.Rising, bat.State);
        Assert.Equal(Balance.Default.Bat.ClimbSpeed * SimulationClock.SecondsPerTick, Step(world, bat), 0.0001f);
    }

    // ---- The time of grace -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('W')]
    [InlineData('T')]
    [InlineData('S')]
    public void Nothing_staggers_it_again_until_its_time_of_grace_is_over(char kind)
    {
        var values = Values.Of(Kinds[kind]);
        var free = Ticks(values.Seconds) + Ticks(values.GraceSeconds);

        // The second blow lands so many ticks after the first: in the last tick of the grace, and in the first one after it.
        List<GameEvent> SecondBlowAfter(int ticks)
        {
            var (world, enemy) = Arena(kind, balance: NoCounters);
            Assert.Single(Blow(world, enemy), e => e is EnemyStaggered);
            var hold = FullCharge(WeaponKind.SilverBlade);
            Assert.DoesNotContain(Wait(world, enemy, ticks - 1 - hold), e => e is EnemyStaggered);
            for (var held = 0; held < hold; held++)
            {
                Aimed(world, enemy, Melee);
            }

            var events = Aimed(world, enemy, PlayerInput.None);
            Assert.Contains(events, e => e is TargetHitBy { Charge: 1f });
            return events;
        }

        Assert.DoesNotContain(SecondBlowAfter(free - 1), e => e is EnemyStaggered);
        Assert.Single(SecondBlowAfter(free), e => e is EnemyStaggered);
    }

    [Fact]
    public void A_blow_during_the_stagger_neither_counts_nor_stretches_it()
    {
        // Three seconds: long enough for a second full charge of the same player.
        var longer = Calm with { Stagger = Calm.Stagger with { Light = new StaggerStep { Seconds = 3f, GraceSeconds = 1f } } };
        var (world, ghoul) = Arena('G', balance: longer);
        Assert.Single(Blow(world, ghoul), e => e is EnemyStaggered);
        var wait = Ticks(Balance.Default.Blade.Cooldown);
        Wait(world, ghoul, wait);

        Assert.DoesNotContain(Blow(world, ghoul), e => e is EnemyStaggered);

        var left = Ticks(3f) - 1 - wait - FullCharge(WeaponKind.SilverBlade) - 1;
        Assert.All(Enumerable.Range(0, left), _ => Assert.Equal(0f, Step(world, ghoul), 0.0001f));
        Assert.True(Step(world, ghoul) > 0.001f, "The second blow stretched the stagger.");
    }

    [Fact]
    public void The_rule_alone_counts_the_slide_the_stagger_and_the_grace_one_after_the_other()
    {
        var stagger = new Stagger();
        var step = new StaggerStep { Seconds = Seconds(2), GraceSeconds = Seconds(3) };
        Assert.False(stagger.IsActive);
        Assert.False(stagger.IsImmune);
        stagger.Tick();   // nothing runs, nothing happens

        Assert.True(stagger.TryStart(step, slideTicks: 4));
        for (var tick = 0; tick < 4 + 2; tick++)
        {
            Assert.True(stagger.IsActive);
            Assert.False(stagger.TryStart(step, 0));
            stagger.Tick();
        }

        for (var tick = 0; tick < 3; tick++)
        {
            Assert.False(stagger.IsActive);
            Assert.True(stagger.IsImmune);
            Assert.False(stagger.TryStart(step, 0));
            stagger.Tick();
        }

        Assert.False(stagger.IsImmune);
        Assert.True(stagger.TryStart(step, 0));

        static float Seconds(int ticks) => ticks * SimulationClock.SecondsPerTick;
    }

    // Issue #1581: a ghoul in its leap cannot stand still yet. The push runs out meanwhile, the stagger itself does not.
    [Fact]
    public void A_stagger_that_waits_loses_nothing_but_the_slide_and_the_grace_runs_on()
    {
        var stagger = new Stagger();
        stagger.Start(new StaggerStep { Seconds = 2 * SimulationClock.SecondsPerTick, GraceSeconds = SimulationClock.SecondsPerTick }, slideTicks: 3);
        int[] elapsed = [-2, -1, 0, 0, 0];
        Assert.All(elapsed, expected =>
        {
            stagger.Tick(waits: true);
            Assert.Equal(expected, stagger.Elapsed);
        });

        stagger.Tick();
        Assert.True(stagger.IsActive);
        stagger.Tick();
        Assert.False(stagger.IsActive);
        Assert.True(stagger.IsImmune);
        stagger.Tick(waits: true);
        Assert.False(stagger.IsImmune);
    }

    [Fact]
    public void A_stagger_shorter_than_a_tick_still_lasts_one()
    {
        var stagger = new Stagger();
        Assert.True(stagger.TryStart(new StaggerStep { Seconds = 0.001f, GraceSeconds = 0f }, 0));
        Assert.True(stagger.IsActive);
        stagger.Tick();
        Assert.False(stagger.IsImmune);
    }

    [Fact]
    public void The_rule_refuses_missing_values_and_a_negative_slide()
    {
        var stagger = new Stagger();
        Assert.Throws<ArgumentNullException>(() => stagger.TryStart(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => stagger.TryStart(Values.Light, -1));
        Assert.False(stagger.IsImmune);
        Assert.Throws<ArgumentOutOfRangeException>(() => Values.Of((WeightClass)99));
        Assert.Throws<ArgumentNullException>(() => WeightClasses.Of(null!));
    }

    // ---- The classes and the stun ------------------------------------------------------------------------------------

    [Fact]
    public void Every_kind_of_enemy_there_is_has_its_row_in_the_table()
    {
        var enemies = Kinds.ToDictionary(kind => Arena(kind.Key).Enemy, kind => kind.Value);
        Assert.All(enemies, enemy => Assert.Equal(enemy.Value, WeightClasses.Of(enemy.Key)));

        // A new kind of enemy must be added to the list of this test - and so to the table.
        var kinds = typeof(IEnemy).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(IEnemy).IsAssignableFrom(type));
        Assert.Equal(kinds.OrderBy(type => type.Name), enemies.Keys.Select(enemy => enemy.GetType()).Distinct().OrderBy(type => type.Name));
    }

    [Fact]
    public void An_enemy_without_a_row_in_the_table_is_an_error_that_names_it()
    {
        // Never a weight class by default: a forgotten row must show at the first charged blow.
        var enemy = new FrostFleckTests.Unknown(new CylinderBody(Vector3.Zero, 0.4f, 1.5f));

        var error = Assert.Throws<InvalidOperationException>(() => WeightClasses.Of(enemy));

        Assert.Contains($"{nameof(FrostFleckTests.Unknown)} ({EnemyClass.Normal})", error.Message);
    }

    [Fact]
    public void Gorm_staggers_shorter_and_is_safe_longer_than_the_others_as_the_shipped_values_say()
    {
        Assert.Equal(Values.Light.GraceSeconds, Values.Heavy.GraceSeconds);
        Assert.True(Values.Boss.Seconds < Values.Light.Seconds && Values.Boss.Seconds < Values.Heavy.Seconds);
        Assert.True(Values.Boss.GraceSeconds > Values.Light.GraceSeconds);
        Assert.True(Math.Max(Values.Light.Seconds, Values.Heavy.Seconds) < Balance.Default.StatusEffects.Stun.Seconds, "A stagger is meant to be shorter than a stun.");
    }

    [Theory]
    [InlineData('G')]
    [InlineData('W')]
    [InlineData('S')]
    public void A_stun_holds_as_long_as_ever_also_on_an_enemy_that_staggers(char kind)
    {
        var (world, enemy) = Arena(kind);
        Assert.Single(Blow(world, enemy), e => e is EnemyStaggered);
        Assert.True(world.ApplyStatus(enemy, StatusKind.Stun, world.Player));

        var stun = Ticks(Balance.Default.StatusEffects.Stun.Seconds);
        for (var tick = 0; tick < stun; tick++)
        {
            Assert.Equal(0f, Step(world, enemy), 0.0001f);
        }

        Assert.False(enemy.Status.Has(StatusKind.Stun));
        Assert.True(Step(world, enemy) > 0.001f, "It did not go on after the stun.");
    }

    [Theory]
    [InlineData('G', "ghoul blow")]
    [InlineData('W', "warden blow")]
    public void A_stun_still_breaks_a_wind_up_off_and_is_no_stagger(char kind, string attack)
    {
        var (begins, isOver) = AttackOf(attack);
        var (world, enemy) = Arena(kind);
        Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, w => w.Events.Any(begins)), "The attack never began.");
        Assert.True(world.ApplyStatus(enemy, StatusKind.Stun, world.Player));
        Assert.False(enemy.Stagger.IsImmune);

        for (var tick = 0; tick < Ticks(Balance.Default.StatusEffects.Stun.Seconds); tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(isOver(world), "The stunned enemy struck all the same.");
        }

        Assert.False(enemy.Stagger.IsImmune);   // a stun leaves no time of grace behind
    }

    [Fact]
    public void The_same_seed_and_the_same_inputs_give_the_same_staggers()
    {
        static List<int> StaggerTicks(int seed)
        {
            var (world, ghoul) = Arena('G', seed: seed);
            var ticks = new List<int>();
            for (var tick = 0; tick < 60 * Second; tick++)
            {
                if (Aimed(world, ghoul, tick % 70 < 35 ? Melee : PlayerInput.None).Any(e => e is EnemyStaggered))
                {
                    ticks.Add(tick);
                }
            }

            return ticks;
        }

        var first = StaggerTicks(1);
        Assert.True(first.Count > 3, "Hardly any stagger - the test would prove little.");
        Assert.Equal(first, StaggerTicks(1));
        Assert.NotEqual(first, StaggerTicks(2));
    }
}
