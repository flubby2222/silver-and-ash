using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1087, the counter: a blow that staggers an enemy while it announces an attack breaks the attack off and hurls the
/// enemy back; Gorm only staggers. The tests charge and swing like a player and watch the enemy tick by tick, with the
/// values of <see cref="Balance.Default"/> (only health, sight and the attacks that would get in the way are changed).
/// </summary>
public class CounterTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly CounterBalance Values = Balance.Default.Counter;

    /// <summary>A hall wide enough that no wall stops a flight, the player in its middle.</summary>
    private static readonly string Hall = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));

    /// <summary>Everybody survives everything; the shipped attacks.</summary>
    private static readonly Balance Lasting = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        Bat = Tough.Bat with { MaxHealth = 1_000_000 },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000 },
        Gorm = Tough.Gorm with { MaxHealth = 1_000_000 },
    };

    private static readonly Balance NoRing = Lasting with { CryptWarden = Lasting.CryptWarden with { RingTriggerRange = 0.01f } };
    private static readonly Balance OnlyRing = Lasting with { CryptWarden = Lasting.CryptWarden with { AttackReach = 0.01f } };

    /// <summary>What can be broken off: G ghoul, V variant ghoul, B the spit of a bat, W the blow of a warden, R its ring.</summary>
    private const string Attacks = "GVBWR";

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    private static Balance For(char attack, Balance? balance = null)
    {
        balance ??= attack switch { 'W' => NoRing, 'R' => OnlyRing, _ => Lasting };
        return attack != 'V'
            ? balance
            : balance with { Variants = new VariantsBalance { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } } };
    }

    /// <summary>A world with the enemy of <paramref name="attack"/> three cells ahead of the player, which it has seen.</summary>
    private static (GameWorld World, IEnemy Enemy) Arena(char attack, WeaponKind weapon = WeaponKind.SilverBlade, Balance? balance = null, int seed = 1, string? map = null)
    {
        (int, int)[] ghouls = attack is 'G' or 'V' ? [(8, 11)] : [];
        (int, int)[] bats = attack == 'B' ? [(8, 11)] : [];
        (int, int)[] wardens = attack is 'W' or 'R' ? [(8, 11)] : [];
        var level = LevelParser.Parse(map ?? Hall).WithEnemies(ghouls, bats, null, wardens);
        var world = new GameWorld(level, seed, For(attack, balance));
        world.Player.EquipMelee(weapon);
        return (world, world.Enemies.Single());
    }

    private static bool Announces(IEnemy enemy) => enemy switch
    {
        Ghoul ghoul => ghoul.IsAnnouncingBlow,
        CryptWarden warden => warden.IsAnnouncingBlow || warden.IsAnnouncingRing,
        Bat bat => bat.SpitWindUpProgress > 0f,
        _ => false,
    };

    /// <summary>The attack itself, after its warning.</summary>
    private static bool Strikes(GameEvent e) => e is GhoulStruck or BatSpat or CryptWardenStruck or CryptWardenRingReleased;

    private static bool Begins(GameEvent e) => e is GhoulWindUp or BatSpitWindUp or CryptWardenWindUp or CryptWardenRingWindUp;

    private static List<GameEvent> Aimed(GameWorld world, IEnemy enemy, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));
        world.Tick(input);
        return [.. world.Events];
    }

    private static List<GameEvent> Wait(GameWorld world, IEnemy enemy, int ticks) =>
        Enumerable.Range(0, ticks).SelectMany(_ => Aimed(world, enemy, PlayerInput.None)).ToList();

    /// <summary>
    /// Holds the button until the charge is full and the enemy has begun to announce its attack, then lets go; with
    /// <paramref name="hold"/> it presses the button only then, for that many ticks. Returns the events of the tick of the blow, the last tick run. An attack that begins out of the weapon's reach (the
    /// bat, the ring) finds the enemy put 1.5 m in front of the player.
    /// </summary>
    private static List<GameEvent> StrikeIntoWarning(GameWorld world, IEnemy enemy, int? hold = null)
    {
        var values = Balance.Default.Melee(world.Player.Melee);
        var waited = 0;
        while (!Aimed(world, enemy, hold is null ? Melee : PlayerInput.None).Any(Begins) || (hold is null && waited <= Ticks(values.ChargeTime)))
        {
            Assert.True(++waited < 60 * Second, "It never announced an attack.");
        }

        for (var tick = 0; tick < (hold ?? 1); tick++)
        {
            Aimed(world, enemy, Melee);
        }

        Assert.True(Announces(enemy), "Nothing to break off - the test would prove nothing.");
        BringIntoReach(world, enemy, values);
        var events = Aimed(world, enemy, PlayerInput.None);
        Assert.Contains(events, e => e is TargetHitBy hit && hit.TargetId == enemy.Id);
        return events;
    }

    private static void BringIntoReach(GameWorld world, IEnemy enemy, MeleeBalance values)
    {
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));
        if (!MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, enemy.Body, values))
        {
            var away = Vector3.Normalize((enemy.Body.Position - world.Player.Position) with { Y = 0f });
            enemy.PlaceAt((world.Player.Position + (away * 1.5f)) with { Y = enemy.Body.Position.Y });
        }
    }

    /// <summary>The share of a ghoul's flight the enemy takes, from the shipped values: its own factor, a heavy one at most the share of its class.</summary>
    private static float ShareOf(char attack) => attack switch
    {
        'G' => Balance.Default.Ghoul.KnockbackFactor,
        'B' => Balance.Default.Bat.KnockbackFactor,
        'V' => MathF.Min(Balance.Default.Variants.Ghoul.KnockbackFactor * Balance.Default.Ghoul.KnockbackFactor, Balance.Default.Weight.HeavyKnockbackMax),
        _ => MathF.Min(Balance.Default.CryptWarden.KnockbackFactor, Balance.Default.Weight.HeavyKnockbackMax),
    };

    public static TheoryData<char, WeaponKind> AttacksAndWeapons()
    {
        var data = new TheoryData<char, WeaponKind>();
        foreach (var attack in Attacks)
        {
            foreach (var weapon in new[] { WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip })
            {
                data.Add(attack, weapon);
            }
        }

        return data;
    }

    // ---- The counter -------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(AttacksAndWeapons))]
    public void A_stagger_into_an_announced_attack_breaks_it_off_and_hurls_the_enemy_away(char attack, WeaponKind weapon)
    {
        var (world, enemy) = Arena(attack, weapon);
        world.Player.Id = 2;   // online co-op: the one who struck, not a fixed zero

        var events = StrikeIntoWarning(world, enemy);
        var hitAt = events.OfType<EnemyCountered>().Single().Place!.Value;

        Assert.Equal(new EnemyCountered(enemy.Id, 2, weapon) { Place = hitAt }, Assert.Single(events.OfType<EnemyCountered>()));
        Assert.Equal(events.FindIndex(e => e is EnemyStaggered) + 1, events.FindIndex(e => e is EnemyCountered));
        Assert.DoesNotContain(events, e => e is MeleePulled);
        Assert.False(Announces(enemy), "It still announces its attack.");
        Assert.Equal(attack == 'R', events.Any(e => e is CryptWardenRingBroken));

        // The flight: straight away from the player, as far as the shipped values say.
        var own = Balance.Default.Melee(weapon);
        var (push, seconds) = own.ChargedKnockback > Values.Knockback ? (own.ChargedKnockback, own.KnockbackTime) : (Values.Knockback, Values.KnockbackTime);
        var after = Wait(world, enemy, Ticks(seconds) - 1);
        var flown = (enemy.Body.Position - hitAt) with { Y = 0f };
        Assert.Equal(push * ShareOf(attack), flown.Length(), 0.02f);
        Assert.True(Vector3.Dot(Vector3.Normalize(flown), Vector3.Normalize((hitAt - world.Player.Position) with { Y = 0f })) > 0.999f, "It did not fly straight away from the player.");

        // Then it stands its whole stagger; the attack does not come, a new one only with its own full warning.
        var stagger = Ticks(Balance.Default.Stagger.Of(WeightClasses.Of(enemy)).Seconds);
        var landed = enemy.Body.Position;
        after.AddRange(Wait(world, enemy, stagger));
        Assert.Equal(0f, FlatDistance(landed, enemy.Body.Position), 0.001f);
        Assert.DoesNotContain(after, e => Strikes(e) || Begins(e) || e is EnemyCountered);
        AssertNextAttackIsAnnounced(world, enemy);
    }

    // No strike before a new warning has begun, and it comes in the end: nothing of the old attack is left.
    private static void AssertNextAttackIsAnnounced(GameWorld world, IEnemy enemy)
    {
        for (var tick = 0; tick < 30 * Second; tick++)
        {
            var events = Aimed(world, enemy, PlayerInput.None);
            Assert.DoesNotContain(events, Strikes);
            if (events.Any(Begins))
            {
                return;
            }
        }

        Assert.Fail("It never attacked again.");
    }

    [Fact]
    public void The_shipped_values_throw_a_bat_furthest_and_the_heavy_ones_least()
    {
        // The rule of the issue, in the shipped values; provisional until the playtest.
        Assert.Equal(Values.Knockback, Values.Knockback * ShareOf('G'));
        Assert.True(ShareOf('B') > ShareOf('G'));
        Assert.All("VWR", heavy => Assert.Equal(Balance.Default.Weight.HeavyKnockbackMax, ShareOf(heavy)));
        Assert.True(Balance.Default.Club.ChargedKnockback > Values.Knockback, "The club no longer pushes further than a counter.");
    }

    [Fact]
    public void The_longer_push_of_the_counter_and_the_club_counts_not_both()
    {
        // The other way round (the club's own push the longer one) is the shipped case, tested above with every weapon.
        var far = Lasting with { Counter = Values with { Knockback = Balance.Default.Club.ChargedKnockback + 1f } };
        var (world, ghoul) = Arena('G', WeaponKind.Club, far);

        var hitAt = StrikeIntoWarning(world, ghoul).OfType<EnemyCountered>().Single().Place!.Value;
        Wait(world, ghoul, Ticks(Values.KnockbackTime) - 1);

        Assert.Equal(far.Counter.Knockback * ShareOf('G'), FlatDistance(hitAt, ghoul.Body.Position), 0.02f);
    }

    [Fact]
    public void A_counter_without_a_flight_still_breaks_the_attack_off()
    {
        var (world, ghoul) = Arena('G', balance: Lasting with { Counter = Values with { Knockback = 0f } });

        Assert.Single(StrikeIntoWarning(world, ghoul), e => e is EnemyCountered);

        Assert.False(ghoul.Knockback!.IsActive);
        AssertNextAttackIsAnnounced(world, ghoul);
    }

    [Fact]
    public void A_wall_behind_the_enemy_ends_the_flight()
    {
        // The hall ends one cell behind the player's: less than three metres are free behind the ghoul.
        var map = string.Join('\n', Hall.Split('\n').Select((row, z) => z > 9 ? new string('#', 17) : row));
        var level = LevelParser.Parse(map).WithEnemies([(8, 9)], [], null, []);
        var world = new GameWorld(level, 1, Lasting);
        var ghoul = world.Enemies.Single();

        var hitAt = StrikeIntoWarning(world, ghoul).OfType<EnemyCountered>().Single().Place!.Value;
        Wait(world, ghoul, Ticks(Values.KnockbackTime));

        Assert.True(FlatDistance(hitAt, ghoul.Body.Position) < Values.Knockback - 0.1f);
        Assert.False(world.Level.CellAt(ghoul.Body.Position).IsSolid);
        AssertNextAttackIsAnnounced(world, ghoul);
    }

    // ---- What is no counter ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData('G')]
    [InlineData('W')]
    public void An_uncharged_blow_breaks_nothing_off_also_when_it_pushes(char attack)
    {
        // The plain blow of the club never staggers, it only pushes (not the warden): the announced blow comes, as before the counter.
        var (world, enemy) = Arena(attack, WeaponKind.Club);

        var events = StrikeIntoWarning(world, enemy, hold: 1);

        Assert.Equal(0f, events.OfType<MeleeSwung>().Single().Charge);
        Assert.DoesNotContain(events, e => e is EnemyStaggered or EnemyCountered);
        Assert.Equal(attack == 'G', enemy.Knockback!.IsActive);
        Assert.True(Announces(enemy));
        AssertAttackComes(world, enemy);
    }

    // It strikes without a new warning: the attack it announced ran on.
    private static void AssertAttackComes(GameWorld world, IEnemy enemy)
    {
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            var events = Aimed(world, enemy, PlayerInput.None);
            Assert.DoesNotContain(events, Begins);
            if (events.Any(Strikes))
            {
                return;
            }
        }

        Assert.Fail("The attack never came.");
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void In_the_time_of_grace_there_is_no_counter(char attack)
    {
        // Safe from staggering for so long that its next attack falls into it.
        var (world, enemy) = Arena(attack, WeaponKind.Club);
        Assert.True(enemy.Stagger.TryStart(new StaggerStep { Seconds = 0.001f, GraceSeconds = 60f }, 0));

        var events = StrikeIntoWarning(world, enemy);

        Assert.True(enemy.Stagger.IsImmune);
        Assert.Equal(1f, events.OfType<MeleeSwung>().Single().Charge);
        Assert.DoesNotContain(events, e => e is EnemyStaggered or EnemyCountered or CryptWardenRingBroken);
        Assert.True(Announces(enemy));
        AssertAttackComes(world, enemy);
    }

    [Fact]
    public void A_stagger_of_an_enemy_that_announces_nothing_is_no_counter()
    {
        var (world, ghoul) = Arena('G');
        var held = 0;
        while (held <= Ticks(Balance.Default.Blade.ChargeTime) || FlatDistance(ghoul.Body.Position, world.Player.Position) > 2.2f)
        {
            Aimed(world, ghoul, Melee);
            Assert.True(++held < 20 * Second);
            if (held == 1)
            {
                ghoul.PlaceAt(world.Level.CellCenter(8, 15));   // far enough to still come on with the charge ready
            }
        }

        Assert.False(Announces(ghoul));
        var events = Aimed(world, ghoul, PlayerInput.None);

        Assert.Single(events, e => e is EnemyStaggered);
        Assert.DoesNotContain(events, e => e is EnemyCountered);
        Assert.False(ghoul.Knockback!.IsActive);
    }

    [Fact]
    public void Gorm_staggers_but_his_announced_attack_runs_on()
    {
        // Up close he draws back for his blow. The same fight, with and without the stagger: the wind-up lasts as long.
        static int WindUp(bool strike)
        {
            var world = GormHallWorld(balance: Lasting with { Gorm = Lasting.Gorm with { FarRange = 0f, ChargeRange = 0f } });
            EnterGormHall(world);
            var gorm = world.Gorm!;
            var held = 0;
            while (!(Aimed(world, gorm, Melee).Any(e => e is GormWindUp) && held > Ticks(Balance.Default.Blade.ChargeTime)))
            {
                Assert.True(++held < 60 * Second, "Gorm never drew back.");
            }

            BringIntoReach(world, gorm, Balance.Default.Blade);
            var before = gorm.Body.Position;
            var events = Aimed(world, gorm, strike ? PlayerInput.None : Melee);
            Assert.Equal(strike, events.Any(e => e is EnemyStaggered));
            Assert.DoesNotContain(events, e => e is EnemyCountered);
            Assert.False(((IEnemy)gorm).BreakOffAttack([]));
            Assert.Equal(before, gorm.Body.Position);
            var ticks = 1;
            while (gorm.State == GormState.WindingUp)
            {
                Aimed(world, gorm, strike ? PlayerInput.None : Melee);
                Assert.True(++ticks < 10 * Second);
            }

            Assert.NotEqual(GormState.Walking, gorm.State);
            return ticks;
        }

        Assert.Equal(WindUp(strike: false), WindUp(strike: true));
    }

    [Fact]
    public void The_screech_and_the_dive_of_a_bat_are_not_broken_off()
    {
        // Only the spit glows red (issue #1087: "bat (spitting)"); a dive already under way comes, as before.
        var (world, bat) = Arena('B');
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Events.Any(e => e is BatScreeched)));
        Assert.False(bat.BreakOffAttack([]));
        Assert.Equal(BatState.Screeching, world.Bats[0].State);

        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, w => w.Bats[0].State == BatState.Diving));
        Assert.False(bat.BreakOffAttack([]));
        Assert.Equal(BatState.Diving, world.Bats[0].State);
    }

    // ---- The crypt warden, which only a counter moves -----------------------------------------------------------------

    [Theory]
    [InlineData('W', false)]
    [InlineData('W', true)]
    [InlineData('R', false)]
    [InlineData('R', true)]
    public void Without_a_counter_no_blow_of_the_club_moves_the_warden(char attack, bool charged)
    {
        // Uncharged it does not stagger, and the full charge falls into the time of grace: no counter, so no push either.
        var (world, warden) = Arena(attack, WeaponKind.Club);
        if (charged)
        {
            Assert.True(warden.Stagger.TryStart(new StaggerStep { Seconds = 0.001f, GraceSeconds = 60f }, 0));
        }

        var events = StrikeIntoWarning(world, warden, hold: charged ? null : 1);
        Assert.Equal(charged ? 1f : 0f, events.OfType<MeleeSwung>().Single().Charge);
        AssertItStands(world, warden, Ticks(Balance.Default.Club.KnockbackTime));
    }

    [Fact]
    public void A_stagger_that_is_no_counter_does_not_move_the_warden_either()
    {
        // It comes on and announces nothing: the full charge of the club staggers it on the spot.
        var (world, warden) = Arena('W', WeaponKind.Club);
        var held = 0;
        while (held <= Ticks(Balance.Default.Club.ChargeTime) || !world.CryptWardens[0].IsHittable)
        {
            Aimed(world, warden, Melee);
            Assert.True(++held < 20 * Second);
            warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, 2.4f));
        }

        Assert.False(Announces(warden), "It announces its attack - that would be a counter.");
        var events = Aimed(world, warden, PlayerInput.None);

        Assert.Single(events, e => e is EnemyStaggered);
        Assert.DoesNotContain(events, e => e is EnemyCountered);
        AssertItStands(world, warden, Ticks(Balance.Default.Stagger.Of(WeightClass.Heavy).Seconds) - 1);
    }

    private static void AssertItStands(GameWorld world, IEnemy enemy, int ticks)
    {
        Assert.False(enemy.Knockback!.IsActive);
        var before = enemy.Body.Position;
        Wait(world, enemy, ticks);
        Assert.Equal(0f, FlatDistance(before, enemy.Body.Position), 0.001f);
    }

    [Fact]
    public void The_whip_still_does_not_pull_the_warden_in()
    {
        var (world, warden) = Arena('W', WeaponKind.Whip);
        Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, w => FlatDistance(w.Player.Position, warden.Body.Position) < 5f));
        Aimed(world, warden, Melee);

        var events = Aimed(world, warden, PlayerInput.None);

        Assert.Contains(events, e => e is TargetHitBy);
        Assert.DoesNotContain(events, e => e is MeleePulled);
        Assert.False(warden.Knockback!.IsActive);
    }

    // ---- The rule of the weight class --------------------------------------------------------------------------------

    [Fact]
    public void A_heavy_body_takes_at_most_the_share_of_its_class_and_less_if_its_own_factor_is_smaller()
    {
        static float Pushed(float factor, WeightClass of)
        {
            var knockback = new Knockback(factor);
            knockback.Blow(Vector3.UnitX, 2f, 0.5f, Balance.Default.Weight.KnockbackMax(of));
            return knockback.Velocity.Length() * 0.5f;
        }

        Assert.Equal(2f * Balance.Default.Weight.HeavyKnockbackMax, Pushed(1.2f, WeightClass.Heavy), 0.001f);
        Assert.Equal(0.2f, Pushed(0.1f, WeightClass.Heavy), 0.001f);
        Assert.Equal(2.4f, Pushed(1.2f, WeightClass.Light), 0.001f);
        Assert.Equal(2.4f, Pushed(1.2f, WeightClass.Boss), 0.001f);
    }
}
