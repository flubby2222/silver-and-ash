using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1087, the counter: a charged blow in the last moment before the attack an enemy announces breaks the attack off
/// and hurls the enemy back, without chance and without a time of grace; Gorm only staggers. The tests charge and swing
/// like a player and watch the enemy tick by tick, with the values of <see cref="Balance.Default"/> (only health, sight and
/// the attacks that would get in the way are changed).
/// </summary>
public class CounterTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly CounterBalance Values = Balance.Default.Counter;

    /// <summary>So many blows count, one a tick: the ticks of the window.</summary>
    private static readonly int Window = Ticks(Values.Window);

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

    /// <summary>The ticks from the announcement of <paramref name="attack"/> to the attack itself.</summary>
    private static int Warning(char attack) => Ticks(attack switch
    {
        'G' or 'V' => Balance.Default.Ghoul.WindUpTime,
        'B' => Balance.Default.Bat.SpitWindUpTime,
        'W' => Balance.Default.CryptWarden.WindUpTime,
        _ => Balance.Default.CryptWarden.RingWindUpTime,
    });

    private static Balance For(char attack, Balance? balance = null)
    {
        balance ??= attack switch { 'W' => NoRing, 'R' => OnlyRing, _ => Lasting };
        return attack != 'V'
            ? balance
            : balance with
            {
                Variants = new VariantsBalance { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
                GhoulLeap = balance.GhoulLeap with { Chance = 0f },   // here it is about its blow; the leap: GhoulLeapTests (issue #1581)
            };
    }

    /// <summary>A world with the enemy of <paramref name="attack"/> three cells ahead of the player, which it has seen.</summary>
    private static (GameWorld World, IEnemy Enemy) Arena(char attack, WeaponKind weapon = WeaponKind.SilverBlade, Balance? balance = null, int seed = 1, string? map = null, int row = 11)
    {
        (int, int)[] ghouls = attack is 'G' or 'V' ? [(8, row)] : [];
        (int, int)[] bats = attack == 'B' ? [(8, row)] : [];
        (int, int)[] wardens = attack is 'W' or 'R' ? [(8, row)] : [];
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
    /// Strikes in tick <paramref name="at"/> of the window of the next attack: 1 is the first blow that counts,
    /// <see cref="Window"/> the last, in the very tick of the attack; 0 comes one tick too early, one more too late. The
    /// button is held long enough for the full charge, or for exactly <paramref name="hold"/> ticks. An attack that begins
    /// out of the weapon's reach (the bat, the ring) finds the enemy put 1.5 m in front of the player. Returns the events of
    /// the tick of the blow, the last tick run.
    /// </summary>
    private static List<GameEvent> StrikeInWindow(GameWorld world, IEnemy enemy, char attack, int at, int? hold = null)
    {
        var values = Balance.Default.Melee(world.Player.Melee);
        var waiting = hold is null ? Melee : PlayerInput.None;
        var waited = 0;
        while (!Aimed(world, enemy, waiting).Any(Begins) || (hold is null && waited <= Ticks(values.ChargeTime)))
        {
            Assert.True(++waited < 60 * Second, "It never announced an attack.");
        }

        // The announcement began in the tick just run; the attack comes Warning ticks later. The window is that of the
        // balance, but of the world where that one is shorter (see WithATickBeforeTheWindow).
        var blowIn = Warning(attack) - Math.Min(Window, Ticks(world.Balance.Counter.Window)) + at;
        for (var tick = 1; tick < blowIn; tick++)
        {
            Aimed(world, enemy, hold is null || tick >= blowIn - hold ? Melee : PlayerInput.None);
        }

        BringIntoReach(world, enemy, values);
        var events = Aimed(world, enemy, PlayerInput.None);
        Assert.Contains(events, e => e is TargetHitBy hit && hit.TargetId == enemy.Id);
        return events;
    }

    /// <summary>The ticks from the release of the button until <paramref name="weapon"/> is seen to arrive: the picture's own answer.</summary>
    private static int OnItsWay(WeaponKind weapon) =>
        HeldBlows.TicksToImpact(HitStop.SecondsToImpact(weapon, new Cooldown(Balance.Default.Melee(weapon).Cooldown).DurationTicks * SimulationClock.SecondsPerTick));

    /// <summary>
    /// After a counter, up to the tick in which the weapon arrives: until then the enemy stands and nothing else happens to it.
    /// Returns the events of that tick, the first one of the flight.
    /// </summary>
    private static List<GameEvent> UntilTheWeaponArrives(GameWorld world, IEnemy enemy)
    {
        var place = enemy.Body.Position;
        for (var tick = 1; tick < OnItsWay(world.Player.Melee); tick++)
        {
            Assert.DoesNotContain(Aimed(world, enemy, PlayerInput.None), e => e is CounterLanded or MeleePulled || Strikes(e) || Begins(e));
            Assert.Equal(place, enemy.Body.Position);
        }

        var events = Aimed(world, enemy, PlayerInput.None);
        Assert.Single(events, e => e is CounterLanded landed && landed.TargetId == enemy.Id);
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
    public void A_charged_blow_in_the_window_breaks_the_attack_off_and_hurls_the_enemy_away(char attack, WeaponKind weapon)
    {
        var (world, enemy) = Arena(attack, weapon);
        world.Player.Id = 2;   // online co-op: the one who struck, not a fixed zero

        var events = StrikeInWindow(world, enemy, attack, at: 1);
        var hitAt = events.OfType<EnemyCountered>().Single().Place!.Value;

        Assert.Equal(new EnemyCountered(enemy.Id, 2, weapon) { Place = hitAt }, Assert.Single(events.OfType<EnemyCountered>()));
        Assert.Equal(events.FindIndex(e => e is EnemyStaggered) + 1, events.FindIndex(e => e is EnemyCountered));
        Assert.DoesNotContain(events, e => e is MeleePulled);
        Assert.False(Announces(enemy), "It still announces its attack.");
        Assert.False(enemy.CounterWindow.IsOpen);
        Assert.Equal(attack == 'R', events.Any(e => e is CryptWardenRingBroken));

        // The flight, once the weapon arrives: straight away from the player, as far as the shipped values say.
        UntilTheWeaponArrives(world, enemy);
        var own = Balance.Default.Melee(weapon);
        var (push, seconds) = own.ChargedKnockback > Values.Knockback ? (own.ChargedKnockback, own.KnockbackTime) : (Values.Knockback, Values.KnockbackTime);
        var after = Wait(world, enemy, Ticks(seconds) - 1);
        var flown = (enemy.Body.Position - hitAt) with { Y = 0f };
        Assert.Equal(push * ShareOf(attack), flown.Length(), 0.02f);
        Assert.True(Vector3.Dot(Vector3.Normalize(flown), Vector3.Normalize((hitAt - world.Player.Position) with { Y = 0f })) > 0.999f, "It did not fly straight away from the player.");

        // The whip pulls in what it has hurled, not the warden; the pull starts as the flight ends.
        var pulled = weapon == WeaponKind.Whip && attack is 'G' or 'V' or 'B' && own.PullTo > 0f;
        Assert.Equal(pulled ? 1 : 0, after.Count(e => e is MeleePulled));
        if (pulled)
        {
            Assert.Equal(enemy.Body.Position, after.OfType<MeleePulled>().Single().Place);
            Assert.Equal(2, after.OfType<MeleePulled>().Single().PlayerId);
            after = Wait(world, enemy, Ticks(own.KnockbackTime));
            Assert.Equal(own.PullTo, FlatDistance(world.Player.Position, enemy.Body.Position), 0.02f);
        }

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

    // ---- The window --------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(AttacksAndEdges))]
    public void Only_a_blow_in_the_window_counters_and_outside_nothing_is_broken_off(char attack, int fromTheEnd, int at)
    {
        at += fromTheEnd * Window;
        var (world, enemy) = Arena(attack, balance: at < 1 ? WithATickBeforeTheWindow(attack, For(attack)) : null);

        var events = StrikeInWindow(world, enemy, attack, at);

        var counters = at >= 1 && at <= Window;
        Assert.Equal(counters ? 1 : 0, events.Count(e => e is EnemyCountered));
        Assert.Equal(1f, events.OfType<MeleeSwung>().Single().Charge);
        Assert.DoesNotContain(events, Strikes);
        if (at < 1)
        {
            // Too early: the attack comes in its own time, the rest of the window later.
            Assert.True(Announces(enemy));
            Assert.DoesNotContain(events, e => e is CryptWardenRingBroken);
            Assert.DoesNotContain(Wait(world, enemy, Ticks(world.Balance.Counter.Window) - at - 1), e => Strikes(e) || e is CryptWardenRingBroken);
            Assert.Single(Aimed(world, enemy, PlayerInput.None), Strikes);
        }
    }

    /// <summary>
    /// <paramref name="balance"/> with room for a blow before the window. A warning no longer than the window (the spit of a
    /// bat, since issue #1798) is all window and leaves none: there the window of the cases "too early" ends one tick short
    /// of the warning.
    /// </summary>
    private static Balance WithATickBeforeTheWindow(char attack, Balance balance) =>
        Warning(attack) > Window ? balance : balance with { Counter = Values with { Window = (float)(Warning(attack) - 1) / Second } };

    /// <summary>One tick before the window, its first tick, the last - the tick of the attack - and the one after it.</summary>
    public static TheoryData<char, int, int> AttacksAndEdges()
    {
        var data = new TheoryData<char, int, int>();
        foreach (var attack in Attacks)
        {
            data.Add(attack, 0, 0);
            data.Add(attack, 0, 1);
            data.Add(attack, 1, -1);
            data.Add(attack, 1, 0);
            data.Add(attack, 1, 1);
        }

        return data;
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void The_star_begins_in_the_tick_the_window_opens_and_ends_with_the_attack(char attack)
    {
        var (world, enemy) = Arena(attack);
        while (!Aimed(world, enemy, PlayerInput.None).Any(Begins))
        {
            Assert.Equal(0f, CounterStar.Size(enemy.CounterWindow));
            Assert.True(world.Ticks < 60 * Second);
        }

        // From the picture of the announcement to that of the attack.
        var sizes = new List<float> { CounterStar.Size(enemy.CounterWindow) };
        var open = new List<bool> { enemy.CounterWindow.IsOpen };
        while (!Aimed(world, enemy, PlayerInput.None).Any(Strikes))
        {
            sizes.Add(CounterStar.Size(enemy.CounterWindow));
            open.Add(enemy.CounterWindow.IsOpen);
        }

        // Dark until the picture before the first blow that counts, then a star in every one until the attack.
        Assert.Equal(Warning(attack), sizes.Count);
        Assert.Equal(Enumerable.Range(0, sizes.Count).Select(tick => tick >= Warning(attack) - Window), sizes.Select(size => size > 0f));
        Assert.Equal(open, sizes.Select(size => size > 0f));
        Assert.Equal(0f, CounterStar.Size(enemy.CounterWindow));

        // It bursts open - big in the first picture, full soon after - and then only shrinks, in steps.
        var star = sizes.Where(size => size > 0f).ToList();
        Assert.True(star[0] >= 0.7f);
        Assert.InRange(star.IndexOf(1f), 1, 4);
        Assert.Equal(star.Skip(star.IndexOf(1f)).OrderDescending(), star.Skip(star.IndexOf(1f)));
        Assert.InRange(star.Distinct().Count(), 3, 5);
    }

    [Fact]
    public void A_dead_enemy_has_a_star_only_as_long_as_it_still_stands_in_the_picture()
    {
        var window = new CounterWindow(TicksLeft: 5, Ticks: 10);

        Assert.True(CounterStar.Size(window) > 0f);
        Assert.Equal(0f, CounterStar.Size(window, isDead: true));
        Assert.Equal(CounterStar.Size(window), CounterStar.Size(window, isDead: true, stillStands: true));
        Assert.Equal(0f, CounterStar.Size(default, isDead: true, stillStands: true));
    }

    [Fact]
    public void A_window_longer_than_the_warning_is_open_for_the_whole_warning()
    {
        Assert.False(CounterWindow.Of(0, 10, 30).IsOpen);
        Assert.Equal(new CounterWindow(10, 10), CounterWindow.Of(10, 10, 30));
        Assert.Equal(0f, CounterWindow.Of(10, 10, 30).Progress);
        Assert.Equal(new CounterWindow(1, 10), CounterWindow.Of(1, 10, 30));
        Assert.False(CounterWindow.Of(11, 30, 10).IsOpen);
    }

    /// <summary>
    /// The flash of every tick from the announcement to the attack itself, as the game shows it: one picture after each tick.
    /// </summary>
    private static List<float> Flashes(GameWorld world, IEnemy enemy)
    {
        while (!Aimed(world, enemy, PlayerInput.None).Any(Begins))
        {
            Assert.Equal(0f, CounterStar.Size(enemy.CounterWindow));
            Assert.True(world.Ticks < 60 * Second, "It never announced an attack.");
        }

        var sizes = new List<float> { CounterStar.Size(enemy.CounterWindow) };
        while (!Aimed(world, enemy, PlayerInput.None).Any(Strikes))
        {
            sizes.Add(CounterStar.Size(enemy.CounterWindow));
        }

        Assert.Equal(0f, CounterStar.Size(enemy.CounterWindow));
        return sizes;
    }

    /// <summary>The bright burst of the flash, the same however long the window is (issue #1798); then the ember.</summary>
    private static readonly float[] Burst = [0.75f, 1f, 1f, 1f, 1f, 1f, 0.6f, 0.6f, 0.3f, 0.3f];
    private const float Ember = 0.08f;

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void The_burst_lasts_as_long_in_a_longer_window_and_only_the_ember_lasts_on(char attack)
    {
        foreach (var seconds in new[] { Values.Window - 0.1f, Values.Window })
        {
            var (world, enemy) = Arena(attack, balance: For(attack) with { Counter = Values with { Window = seconds } });

            var flashes = Flashes(world, enemy).SkipWhile(size => size == 0f).ToList();

            Assert.Equal(Math.Min(Ticks(seconds), Warning(attack)), flashes.Count);
            Assert.Equal(Burst, flashes.Take(Burst.Length));
            Assert.All(flashes.Skip(Burst.Length), size => Assert.Equal(Ember, size));
        }
    }

    // A window longer than a warning: it is the whole warning then, and the flash still bursts in the picture of the announcement.
    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void A_window_longer_than_the_warning_never_begins_before_the_announcement(char attack)
    {
        var seconds = Balance.Default.CryptWarden.RingWindUpTime + 1f;
        var (world, enemy) = Arena(attack, balance: For(attack) with { Counter = Values with { Window = seconds } });

        var flashes = Flashes(world, enemy);

        Assert.Equal(Warning(attack), flashes.Count);
        Assert.Equal(Burst, flashes.Take(Burst.Length));
        Assert.All(flashes.Skip(Burst.Length), size => Assert.Equal(Ember, size));
    }

    [Fact]
    public void The_window_is_a_value_of_the_balance()
    {
        var longer = Lasting with { Counter = Values with { Window = Values.Window + 0.1f } };

        Assert.DoesNotContain(StrikeInWindow(Arena('G').World, out var _, at: -3), e => e is EnemyCountered);
        Assert.Contains(StrikeInWindow(Arena('G', balance: longer).World, out var _, at: -3), e => e is EnemyCountered);
    }

    private static List<GameEvent> StrikeInWindow(GameWorld world, out IEnemy enemy, int at)
    {
        enemy = world.Enemies.Single();
        return StrikeInWindow(world, enemy, 'G', at);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void After_the_attack_the_window_stays_shut_until_the_next_announcement(char attack)
    {
        // Also at the end of the rest after the blow, which counts down just as the wind-up does.
        var (world, enemy) = Arena(attack);
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Events.Any(Strikes)), "It never attacked.");
        Assert.False(enemy.CounterWindow.IsOpen);

        var waited = 0;
        while (!Aimed(world, enemy, PlayerInput.None).Any(Begins))
        {
            Assert.False(enemy.CounterWindow.IsOpen, $"Open {waited} ticks after the attack, with nothing announced.");
            Assert.True(++waited < 60 * Second, "It never announced another attack.");
        }

        Assert.True(waited > 0);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void An_enemy_whose_prey_dies_while_it_announces_has_no_window_any_more(char attack)
    {
        var (world, enemy) = Arena(attack);
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, _ => enemy.CounterWindow.IsOpen), "The window never opened.");

        world.Player.TakeDamage(world.Player.Health, []);

        for (var tick = 0; tick < 2 * Warning(attack); tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(enemy.CounterWindow.IsOpen);
            Assert.DoesNotContain(world.Events, Strikes);
        }
    }

    // ---- The charge --------------------------------------------------------------------------------------------------

    [Fact]
    public void From_half_the_charge_on_a_blow_in_the_window_always_counters_below_it_never_does()
    {
        // Every length of holding the button that fits into the warning and the approach, with several seeds: no luck in it.
        var charges = new SortedDictionary<float, HashSet<bool>>();
        var full = Ticks(Balance.Default.Blade.ChargeTime);
        for (var hold = 1; hold <= Math.Min(full, Warning('W') - 2); hold++)
        {
            for (var seed = 1; seed <= 5; seed++)
            {
                var (world, warden) = Arena('W', seed: seed);
                var events = StrikeInWindow(world, warden, 'W', at: Window, hold);
                var charge = events.OfType<MeleeSwung>().Single().Charge;
                charges.TryAdd(charge, []);
                charges[charge].Add(events.Any(e => e is EnemyCountered));
            }
        }

        Assert.Equal(0.5f, Values.MinCharge);
        Assert.All(charges, pair => Assert.Equal(pair.Key >= Values.MinCharge, Assert.Single(pair.Value)));
        Assert.InRange(charges.Keys.First(charge => charge >= Values.MinCharge), Values.MinCharge, Values.MinCharge + (1.5f / full));
        Assert.InRange(charges.Keys.Last(charge => charge < Values.MinCharge), Values.MinCharge - (1.5f / full), Values.MinCharge);
    }

    [Fact]
    public void The_charge_it_takes_is_a_value_of_the_balance()
    {
        var hold = (Ticks(Balance.Default.Blade.ChargeTime) * 3 / 4) + 1;
        foreach (var (minCharge, counters) in new[] { (0.7f, true), (0.9f, false) })
        {
            var (world, warden) = Arena('W', balance: NoRing with { Counter = Values with { MinCharge = minCharge } });
            var events = StrikeInWindow(world, warden, 'W', at: Window, hold);

            Assert.InRange(events.OfType<MeleeSwung>().Single().Charge, 0.7f, 0.89f);
            Assert.Equal(counters, events.Any(e => e is EnemyCountered));
        }
    }

    [Theory]
    [InlineData('G')]
    [InlineData('W')]
    public void An_uncharged_blow_breaks_nothing_off_also_when_it_pushes(char attack)
    {
        // The plain blow of the club never staggers, it only pushes (not the warden): the announced blow comes, as before the counter.
        var (world, enemy) = Arena(attack, WeaponKind.Club);

        var events = StrikeInWindow(world, enemy, attack, at: 2, hold: 1);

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

    // ---- No time of grace --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void In_the_time_of_grace_a_counter_works_and_any_other_blow_staggers_nobody(char attack)
    {
        // Safe from staggering for so long that its next attack falls into it.
        foreach (var at in new[] { 0, 1 })
        {
            var (world, enemy) = Arena(attack, balance: at < 1 ? WithATickBeforeTheWindow(attack, For(attack)) : null);
            Assert.True(enemy.Stagger.TryStart(new StaggerStep { Seconds = 0.001f, GraceSeconds = 60f }, 0));

            var events = StrikeInWindow(world, enemy, attack, at);

            Assert.Equal(at, events.Count(e => e is EnemyCountered));
            Assert.Equal(at, events.Count(e => e is EnemyStaggered));
            Assert.Equal(at == 1, enemy.Stagger.IsActive);
            Assert.Equal(at == 0, Announces(enemy));
        }
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    public void The_next_attack_can_be_countered_again_at_once(char attack)
    {
        var (world, enemy) = Arena(attack);
        var stagger = Ticks(Balance.Default.Stagger.Of(WeightClasses.Of(enemy)).Seconds);
        var inGrace = 0;
        for (var counter = 1; counter <= 3; counter++)
        {
            var events = StrikeInWindow(world, enemy, attack, at: 1);
            Assert.Single(events, e => e is EnemyCountered);
            Assert.Single(events, e => e is EnemyStaggered);

            // Each one brings its whole stagger again, after the flight.
            UntilTheWeaponArrives(world, enemy);
            Wait(world, enemy, Ticks(Values.KnockbackTime) + stagger - 2);
            Assert.True(enemy.Stagger.IsActive);
            Aimed(world, enemy, PlayerInput.None);
            Assert.False(enemy.Stagger.IsActive);
            inGrace += enemy.Stagger.IsImmune ? 1 : 0;
        }

        Assert.Equal(3, inGrace);
    }

    // ---- The flight --------------------------------------------------------------------------------------------------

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

        var hitAt = StrikeInWindow(world, ghoul, 'G', at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        UntilTheWeaponArrives(world, ghoul);
        Wait(world, ghoul, Ticks(Values.KnockbackTime) - 1);

        Assert.Equal(far.Counter.Knockback * ShareOf('G'), FlatDistance(hitAt, ghoul.Body.Position), 0.02f);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Whip)]
    public void A_counter_without_a_flight_still_breaks_the_attack_off(WeaponKind weapon)
    {
        var (world, ghoul) = Arena('G', weapon, Lasting with { Counter = Values with { Knockback = 0f } });

        var events = StrikeInWindow(world, ghoul, 'G', at: 1);
        Assert.Single(events, e => e is EnemyCountered);

        // The whip pulls as soon as it arrives then - if the ghoul is not that near already.
        events = UntilTheWeaponArrives(world, ghoul);
        Assert.Equal(events.Any(e => e is MeleePulled), ghoul.Knockback!.IsActive);
        AssertNextAttackIsAnnounced(world, ghoul);
    }

    /// <summary>The hall ends right behind the enemy: less than three metres are free there.</summary>
    private static string WallBehind => string.Join('\n', Hall.Split('\n').Select((row, z) => z > 9 ? new string('#', 17) : row));

    [Fact]
    public void A_wall_behind_the_enemy_ends_the_flight()
    {
        var (world, ghoul) = Arena('G', map: WallBehind, row: 9);

        var hitAt = StrikeInWindow(world, ghoul, 'G', at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        UntilTheWeaponArrives(world, ghoul);
        Wait(world, ghoul, Ticks(Values.KnockbackTime));

        Assert.True(FlatDistance(hitAt, ghoul.Body.Position) < Values.Knockback - 0.1f);
        Assert.False(world.Level.CellAt(ghoul.Body.Position).IsSolid);
        AssertNextAttackIsAnnounced(world, ghoul);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    public void The_whip_hurls_the_enemy_against_the_wall_and_then_pulls_it_in(char attack)
    {
        // A passage of a single cell with the player at its other end: also a bat, which circles, can only have the wall behind it.
        var passage = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('#', 8) + (z == 8 ? 'P' : z == 9 ? '.' : '#') + new string('#', 8)));
        var (world, enemy) = Arena(attack, WeaponKind.Whip, map: passage, row: 9);
        StrikeInWindow(world, enemy, attack, at: 1);
        UntilTheWeaponArrives(world, enemy);

        // The flight, tick by tick: never into the wall, and a ghoul that flies far enough ends right at it.
        var wall = 10 * Level.CellSize;
        var events = new List<GameEvent>();
        for (var tick = 1; tick < Ticks(Values.KnockbackTime); tick++)
        {
            Assert.DoesNotContain(events, e => e is MeleePulled);
            events = Aimed(world, enemy, PlayerInput.None);
            Assert.True(enemy.Body.Position.Z + enemy.Body.Radius <= wall + 0.001f, "It sticks in the wall.");
        }

        var landed = enemy.Body.Position;
        if (attack != 'V')
        {
            Assert.Equal(wall - enemy.Body.Radius, landed.Z, 0.02f);
        }

        // The pull starts where the flight really ended and brings it in front of the player.
        var pull = Assert.Single(events.OfType<MeleePulled>());
        Assert.Equal(landed, pull.Place);
        Wait(world, enemy, Ticks(Balance.Default.Whip.KnockbackTime));
        Assert.Equal(pull.Distance, FlatDistance(landed, enemy.Body.Position), 0.02f);
        Assert.Equal(Balance.Default.Whip.PullTo, FlatDistance(world.Player.Position, enemy.Body.Position), 0.02f);
        Assert.False(enemy.Knockback!.IsActive);
        Assert.DoesNotContain(Wait(world, enemy, Ticks(Balance.Default.Whip.KnockbackTime)), e => e is MeleePulled);
    }

    [Fact]
    public void An_enemy_that_dies_in_its_flight_is_not_pulled_in()
    {
        var (world, ghoul) = Arena('G', WeaponKind.Whip);
        StrikeInWindow(world, ghoul, 'G', at: 1);
        UntilTheWeaponArrives(world, ghoul);
        Wait(world, ghoul, 3);

        ghoul.TakeDamage(ghoul.Health, []);

        Assert.True(ghoul.IsDead);
        Assert.DoesNotContain(Wait(world, ghoul, Second), e => e is MeleePulled);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('B')]
    public void A_player_who_dies_during_the_flight_pulls_nobody_in(char attack)
    {
        var (world, enemy) = Arena(attack, WeaponKind.Whip);
        var hitAt = StrikeInWindow(world, enemy, attack, at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        UntilTheWeaponArrives(world, enemy);
        Wait(world, enemy, 3);
        Assert.True(enemy.Knockback!.IsActive);

        world.Player.TakeDamage(world.Player.Health, []);

        // It flies to the end of the push and stays there.
        Assert.DoesNotContain(Wait(world, enemy, Second), e => e is MeleePulled);
        Assert.Equal(Values.Knockback * ShareOf(attack), FlatDistance(hitAt, enemy.Body.Position), 0.02f);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void A_stun_during_the_flight_does_not_shorten_it(char attack)
    {
        var (world, enemy) = Arena(attack);
        var hitAt = StrikeInWindow(world, enemy, attack, at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        UntilTheWeaponArrives(world, enemy);
        Assert.True(world.ApplyStatus(enemy, StatusKind.Stun, world.Player));

        Wait(world, enemy, Ticks(Values.KnockbackTime) - 1);

        Assert.True(enemy.Status.Has(StatusKind.Stun));
        Assert.False(enemy.Knockback!.IsActive);
        Assert.Equal(Values.Knockback * ShareOf(attack), FlatDistance(hitAt, enemy.Body.Position), 0.02f);
    }

    // ---- While the weapon is on its way ------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(AttacksAndWeapons))]
    public void The_enemy_stands_until_the_weapon_arrives_and_flies_in_that_very_tick(char attack, WeaponKind weapon)
    {
        var (world, enemy) = Arena(attack, weapon);
        world.Player.Id = 2;
        var blows = new HeldBlows(world.Player.Id);
        StrikeInWindow(world, enemy, attack, at: 1);
        ReadAsTheGameDoes();
        var place = enemy.Body.Position;
        var struckAt = world.Ticks;
        var eye = world.Player.EyePosition;

        var shownAt = blows.Shown.Any(e => e is TargetHitBy) ? world.Ticks : 0;
        while (!Aimed(world, enemy, PlayerInput.None).Any(e => e is CounterLanded))
        {
            Assert.Equal(place, enemy.Body.Position);
            Assert.True(enemy.Stagger.IsActive);
            Assert.True(world.Ticks - struckAt < Second, "The weapon never arrived.");
            ReadAsTheGameDoes();
            shownAt = blows.Shown.Any(e => e is TargetHitBy) ? world.Ticks : shownAt;
        }

        ReadAsTheGameDoes();
        shownAt = blows.Shown.Any(e => e is TargetHitBy) ? world.Ticks : shownAt;
        Assert.Equal(OnItsWay(weapon), world.Ticks - struckAt);
        Assert.True(OnItsWay(weapon) > 0);
        Assert.True(FlatDistance(place, enemy.Body.Position) > 0.01f, "It does not fly yet.");

        // The picture shows a hit that counters in the same tick, with every weapon (issue #1087); the ordinary hits of club and
        // whip still show with the swing (CounterLandingTests).
        Assert.Equal(world.Ticks, shownAt);

        // It met the side of the body that faces the player, at the height of the eyes or the end of the body next to it.
        var landed = Assert.Single(world.Events.OfType<CounterLanded>());
        var away = Vector3.Normalize((place - eye) with { Y = 0f });
        var height = Math.Clamp(eye.Y, place.Y, place.Y + enemy.Body.Height);
        Assert.Equal((enemy.Id, 2, weapon), (landed.TargetId, landed.PlayerId, landed.Weapon));
        Assert.Equal(landed.Point, landed.Place);
        Assert.True(Vector3.Distance(away, landed.Direction) < 0.001f);
        Assert.True(Vector3.Distance((place with { Y = height }) - (away * enemy.Body.Radius), landed.Point) < 0.001f);

        void ReadAsTheGameDoes() =>
            blows.Read(world, HitStop.SecondsToImpact(world.Player.Melee, world.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
    }

    [Fact]
    public void The_enemy_flies_away_from_where_the_player_stands_when_the_weapon_arrives()
    {
        var (world, ghoul) = Arena('G', WeaponKind.Whip);
        var place = StrikeInWindow(world, ghoul, 'G', at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        var before = Vector3.Normalize((place - world.Player.Position) with { Y = 0f });

        var events = new List<GameEvent>();
        for (var tick = 0; tick < OnItsWay(WeaponKind.Whip); tick++)
        {
            events = Aimed(world, ghoul, PlayerInput.None with { Move = new Vector2(1f, 0f) });
        }

        var now = Vector3.Normalize((place - world.Player.Position) with { Y = 0f });
        Assert.True(Vector3.Dot(before, now) < 0.98f, "The player has hardly moved.");
        Assert.True(Vector3.Distance(now, events.OfType<CounterLanded>().Single().Direction) < 0.001f);
        Wait(world, ghoul, 5);
        Assert.True(Vector3.Dot(now, Vector3.Normalize((ghoul.Body.Position - place) with { Y = 0f })) > 0.999f);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void An_enemy_that_dies_before_the_weapon_arrives_does_not_fly(char attack)
    {
        var (world, enemy) = Arena(attack, WeaponKind.Whip);
        StrikeInWindow(world, enemy, attack, at: 1);
        Wait(world, enemy, 2);
        var place = enemy.Body.Position;

        enemy.TakeDamage(enemy.Health, []);

        Assert.True(enemy.IsDead);
        Assert.DoesNotContain(Wait(world, enemy, Second), e => e is CounterLanded or MeleePulled);
        Assert.Equal(0f, FlatDistance(place, enemy.Body.Position), 0.001f);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('B')]
    public void The_weapon_of_a_player_who_dies_arrives_all_the_same_but_pulls_nobody_in(char attack)
    {
        var (world, enemy) = Arena(attack, WeaponKind.Whip);
        var hitAt = StrikeInWindow(world, enemy, attack, at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        world.Player.TakeDamage(world.Player.Health, []);

        UntilTheWeaponArrives(world, enemy);
        Assert.DoesNotContain(Wait(world, enemy, Second), e => e is MeleePulled);

        Assert.Equal(Values.Knockback * ShareOf(attack), FlatDistance(hitAt, enemy.Body.Position), 0.02f);
    }

    [Theory]
    [InlineData(WeaponKind.Whip, WeaponKind.Club)]
    [InlineData(WeaponKind.SilverBlade, WeaponKind.Whip)]
    public void Another_blow_in_between_hurts_but_neither_moves_the_enemy_nor_stops_the_counter(WeaponKind first, WeaponKind second)
    {
        // The player takes up another weapon at once and strikes uncharged: the club would push, the whip would pull.
        var (world, ghoul) = Arena('G', first);
        StrikeInWindow(world, ghoul, 'G', at: 1);
        var place = ghoul.Body.Position;
        world.Player.EquipMelee(second);

        Aimed(world, ghoul, Melee);
        var blow = Aimed(world, ghoul, PlayerInput.None);
        Assert.Contains(blow, e => e is TargetHitBy hit && hit.TargetId == ghoul.Id);
        Assert.DoesNotContain(blow, e => e is MeleePulled or EnemyStaggered);
        Assert.Equal(place, ghoul.Body.Position);
        for (var tick = 3; tick < OnItsWay(first); tick++)
        {
            Assert.DoesNotContain(Aimed(world, ghoul, PlayerInput.None), e => e is CounterLanded);
            Assert.Equal(place, ghoul.Body.Position);
        }

        Assert.Equal(first, Assert.Single(Aimed(world, ghoul, PlayerInput.None).OfType<CounterLanded>()).Weapon);
        Wait(world, ghoul, Ticks(Values.KnockbackTime) - 1);
        Assert.Equal(Values.Knockback, FlatDistance(place, ghoul.Body.Position), 0.02f);
    }

    // Two ghouls to the left and right of the middle line: they come on alike and draw back in the same tick. The whip is
    // fully charged, and the next tick is the first in which its blow counters both.
    // Since issue #1403 the blows on one player land attackTurns.gap apart, so the windows of two ghouls no longer open
    // together; what the whip does with several is tested without that gap (attacks on two players can still coincide).
    private static GameWorld TwoGhoulsInTheirWindow()
    {
        var world = new GameWorld(LevelParser.Parse(Hall).WithEnemies([(7, 11), (9, 11)], [], null, []), 1, Lasting with { AttackTurns = new AttackTurnsBalance { Gap = 0f } });
        world.Player.EquipMelee(WeaponKind.Whip);
        var ahead = world.Player.Position + new Vector3(0f, 1f, 5f);
        var held = 0;
        while (held <= Ticks(Balance.Default.Whip.ChargeTime) || !world.Ghouls.All(ghoul => ghoul.CounterWindow.IsOpen))
        {
            PhotoStudio.Face(world.Player, ahead);
            world.Tick(Melee);
            Assert.True(++held < 60 * Second, "Their windows never opened together.");
        }

        for (var i = 0; i < 2; i++)
        {
            world.Ghouls[i].PlaceAt(world.Player.Position + new Vector3(i == 0 ? -0.5f : 0.5f, 0f, 1.8f));
        }

        return world;
    }

    [Fact]
    public void One_whip_blow_hurls_all_it_countered_each_its_own_way_and_pulls_them_all_in()
    {
        var world = TwoGhoulsInTheirWindow();
        var places = world.Ghouls.Select(ghoul => ghoul.Position).ToList();
        world.Tick(PlayerInput.None);
        Assert.Equal(2, world.Events.Count(e => e is EnemyCountered));
        for (var tick = 1; tick < OnItsWay(WeaponKind.Whip); tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(places, world.Ghouls.Select(ghoul => ghoul.Position));
        }

        world.Tick(PlayerInput.None);
        var landed = world.Events.OfType<CounterLanded>().ToList();
        Assert.Equal(world.Ghouls.Select(ghoul => ghoul.Id), landed.Select(e => e.TargetId));
        Assert.All(landed, (e, i) => Assert.True(Vector3.Distance(Vector3.Normalize((places[i] - world.Player.Position) with { Y = 0f }), e.Direction) < 0.001f));

        var pulled = new List<int>();
        for (var tick = 1; tick < Ticks(Values.KnockbackTime); tick++)
        {
            Assert.Empty(pulled);
            world.Tick(PlayerInput.None);
            pulled.AddRange(world.Events.OfType<MeleePulled>().Select(e => e.TargetId));
        }

        Assert.Equal(world.Ghouls.Select(ghoul => ghoul.Id), pulled);
        Assert.All(world.Ghouls, (ghoul, i) => Assert.Equal(Values.Knockback, FlatDistance(places[i], ghoul.Position), 0.02f));
    }

    [Theory]
    [InlineData('G')]
    [InlineData('B')]
    public void An_enemy_with_its_back_to_the_wall_stays_there_for_the_flight_and_is_then_pulled_in(char attack)
    {
        var (world, enemy) = Arena(attack, WeaponKind.Whip, map: WallBehind, row: 9);
        var wall = 10 * Level.CellSize;
        StrikeInWindow(world, enemy, attack, at: 1);
        var place = new Vector3(world.Player.Position.X, enemy.Body.Position.Y, wall - enemy.Body.Radius);
        enemy.PlaceAt(place);

        UntilTheWeaponArrives(world, enemy);
        var events = Wait(world, enemy, Ticks(Values.KnockbackTime) - 1);

        Assert.Equal(0f, FlatDistance(place, enemy.Body.Position), 0.01f);
        Assert.Contains(events, e => e is MeleePulled);
        Wait(world, enemy, Ticks(Balance.Default.Whip.KnockbackTime));
        Assert.Equal(Balance.Default.Whip.PullTo, FlatDistance(world.Player.Position, enemy.Body.Position), 0.02f);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void A_stun_while_the_weapon_is_on_its_way_changes_nothing_about_the_flight(char attack)
    {
        var (world, enemy) = Arena(attack);
        var hitAt = StrikeInWindow(world, enemy, attack, at: 1).OfType<EnemyCountered>().Single().Place!.Value;
        Assert.True(world.ApplyStatus(enemy, StatusKind.Stun, world.Player));

        UntilTheWeaponArrives(world, enemy);
        Wait(world, enemy, Ticks(Values.KnockbackTime) - 1);

        Assert.True(enemy.Status.Has(StatusKind.Stun));
        Assert.Equal(Values.Knockback * ShareOf(attack), FlatDistance(hitAt, enemy.Body.Position), 0.02f);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void It_stands_until_the_weapon_arrives_however_short_its_stagger_is(char attack)
    {
        // A stagger much shorter than the way of the whip: standing does not hang on that value of the balance.
        var step = new StaggerStep { Seconds = 0.02f, GraceSeconds = 0f };
        var basis = attack switch { 'W' => NoRing, 'R' => OnlyRing, _ => Lasting };
        var (world, enemy) = Arena(attack, WeaponKind.Whip, basis with { Stagger = new StaggerBalance { Light = step, Heavy = step, Boss = step } });

        StrikeInWindow(world, enemy, attack, at: 1);

        UntilTheWeaponArrives(world, enemy);
    }

    [Fact]
    public void While_the_world_is_paused_the_weapon_does_not_arrive()
    {
        var (world, ghoul) = Arena('G', WeaponKind.Whip);
        StrikeInWindow(world, ghoul, 'G', at: 1);

        Assert.DoesNotContain(Enumerable.Range(0, Second).SelectMany(_ => Aimed(world, ghoul, PlayerInput.None with { Paused = true })), e => e is CounterLanded);

        UntilTheWeaponArrives(world, ghoul);
    }

    [Fact]
    public void A_world_started_again_knows_nothing_of_a_weapon_on_its_way()
    {
        var (old, ghoul) = Arena('G', WeaponKind.Whip);
        StrikeInWindow(old, ghoul, 'G', at: 1);

        var (world, fresh) = Arena('G', WeaponKind.Whip);

        // Beyond the tick in which it would arrive in the old world.
        Assert.DoesNotContain(Wait(world, fresh, (int)old.Ticks + Second), e => e is CounterLanded or MeleePulled);
        UntilTheWeaponArrives(old, ghoul);
    }

    // ---- A counter that kills ----------------------------------------------------------------------------------------

    /// <summary>Everybody dies of the first blow; otherwise as in <see cref="For"/>.</summary>
    private static Balance Frail(char attack)
    {
        var balance = For(attack);
        return balance with
        {
            Ghoul = balance.Ghoul with { MaxHealth = 1 },
            Bat = balance.Bat with { MaxHealth = 1 },
            CryptWarden = balance.CryptWarden with { MaxHealth = 1 },
        };
    }

    private static bool Dies(GameEvent e) => e is GhoulDied or BatDied or CryptWardenDied;

    [Theory]
    [MemberData(nameof(AttacksAndWeapons))]
    public void A_blow_in_the_window_that_kills_counters_too_but_nothing_flies(char attack, WeaponKind weapon)
    {
        foreach (var at in new[] { 1, Window })
        {
            var (world, enemy) = Arena(attack, weapon, Frail(attack));
            world.Player.Id = 2;

            var events = StrikeInWindow(world, enemy, attack, at);

            Assert.True(enemy.IsDead);
            var told = Assert.Single(events.OfType<EnemyCountered>());
            Assert.Equal(new EnemyCountered(enemy.Id, 2, weapon), told);

            // Where it was struck: a dead bat begins to fall in this very tick.
            var (body, place) = (enemy.Body, Assert.NotNull(told.Place));
            Assert.True(Vector3.Distance(place, body.Position) < 0.01f);
            var countered = events.FindIndex(e => e is EnemyCountered);
            Assert.InRange(events.FindIndex(e => e is TargetHitBy), 0, countered - 1);
            Assert.InRange(events.FindIndex(Dies), 0, countered - 1);
            Assert.DoesNotContain(events, e => e is EnemyStaggered or CounterLanded || Strikes(e));

            // The weapon arrives in the tick the picture shows it, once, at the body where it was struck (a dead bat falls
            // meanwhile) and away from the player.
            Assert.DoesNotContain(Wait(world, enemy, OnItsWay(weapon) - 1), e => e is CounterLanded);
            var landed = Assert.Single(Aimed(world, enemy, PlayerInput.None).OfType<CounterLanded>());
            var away = Vector3.Normalize((place - world.Player.Position) with { Y = 0f });
            Assert.False(enemy.Stagger.IsActive);
            Assert.Equal((enemy.Id, 2, weapon), (landed.TargetId, landed.PlayerId, landed.Weapon));
            Assert.Equal(landed.Point, landed.Place);
            Assert.True(Vector3.Distance(away, landed.Direction) < 0.001f);
            Assert.Equal(body.Radius, FlatDistance(place, landed.Point), 0.001f);
            Assert.Equal(Math.Clamp(world.Player.EyePosition.Y, place.Y, place.Y + body.Height), landed.Point.Y, 0.001f);

            Assert.DoesNotContain(Wait(world, enemy, Second), e => e is EnemyCountered or CounterLanded or EnemyStaggered or MeleePulled || Strikes(e));
            Assert.Equal(0f, FlatDistance(place, enemy.Body.Position), 0.001f);
            Assert.False(enemy.Knockback!.IsActive);
            Assert.False(enemy.Stagger.IsActive);
        }
    }

    [Theory]
    [MemberData(nameof(AttacksAndWeapons))]
    public void A_blow_that_kills_before_the_window_or_with_too_little_charge_is_no_counter(char attack, WeaponKind weapon)
    {
        var tooShort = (int)(Ticks(Balance.Default.Melee(weapon).ChargeTime) * Values.MinCharge) - 1;
        foreach (var (at, hold) in new (int, int?)[] { (0, null), (Window, Math.Min(tooShort, Warning(attack) - 2)), (Window, 1) })
        {
            var (world, enemy) = Arena(attack, weapon, at < 1 ? WithATickBeforeTheWindow(attack, Frail(attack)) : Frail(attack));

            var events = StrikeInWindow(world, enemy, attack, at, hold);

            Assert.True(enemy.IsDead);
            var charge = events.OfType<MeleeSwung>().Single().Charge;
            Assert.True(hold is null ? charge == 1f : charge < Values.MinCharge, $"Charged to {charge}.");
            events.AddRange(Wait(world, enemy, Second));
            Assert.Single(events, Dies);
            Assert.DoesNotContain(events, e => e is EnemyCountered or CounterLanded or EnemyStaggered or MeleePulled);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void One_whip_blow_that_kills_one_or_both_tells_of_each_once_and_hurls_only_the_living(int killed)
    {
        var world = TwoGhoulsInTheirWindow();
        foreach (var ghoul in world.Ghouls.Take(killed))
        {
            ghoul.TakeDamage(ghoul.Health - 1, []);
        }

        var places = world.Ghouls.Select(ghoul => ghoul.Position).ToList();
        var ids = world.Ghouls.Select(ghoul => ghoul.Id).ToList();
        world.Tick(PlayerInput.None);
        Assert.Equal(killed, world.Ghouls.Count(ghoul => ghoul.IsDead));
        Assert.Equal(ids, world.Events.OfType<EnemyCountered>().Select(e => e.TargetId));
        Assert.Equal(ids.Skip(killed), world.Events.OfType<EnemyStaggered>().Select(e => e.TargetId));

        var events = new List<GameEvent>();
        for (var tick = 1; tick <= OnItsWay(WeaponKind.Whip) + Ticks(Values.KnockbackTime) - 1; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(tick == OnItsWay(WeaponKind.Whip) ? ids : [], world.Events.OfType<CounterLanded>().Select(e => e.TargetId));
            events.AddRange(world.Events);
        }

        Assert.Equal(ids.Skip(killed), events.OfType<MeleePulled>().Select(e => e.TargetId));
        Assert.All(world.Ghouls, (ghoul, i) => Assert.Equal(i < killed ? 0f : Values.Knockback, FlatDistance(places[i], ghoul.Position), 0.02f));
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    [InlineData('W')]
    [InlineData('R')]
    public void A_countered_enemy_that_burns_to_death_before_the_weapon_arrives_is_not_struck_by_it(char attack)
    {
        // It survives the counter with one point of health left; the next pulse of the flame comes before the whip does.
        var balance = For(attack);
        var flame = balance.StatusEffects.CleansingFlame with { TickSeconds = 0.1f };
        var (world, enemy) = Arena(attack, WeaponKind.Whip, balance with { StatusEffects = balance.StatusEffects with { CleansingFlame = flame } });
        Assert.Single(StrikeInWindow(world, enemy, attack, at: 1), e => e is EnemyCountered);
        enemy.TakeDamage(enemy.Health - 1, []);
        world.ApplyStatus(enemy, StatusKind.CleansingFlame, world.Player);

        var events = Wait(world, enemy, OnItsWay(WeaponKind.Whip) - 1);

        Assert.Single(events, e => e is TargetHitBy { Weapon: Weapon.CleansingFlame });
        Assert.Single(events, Dies);
        Assert.DoesNotContain(events.Concat(Wait(world, enemy, Second)), e => e is CounterLanded or MeleePulled);
    }

    // ---- What is no counter ------------------------------------------------------------------------------------------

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

    [Theory]
    [InlineData('G')]
    [InlineData('W')]
    public void A_hit_that_does_not_count_neither_staggers_nor_counters(char attack)
    {
        // In the showroom the enemies are exhibits: the blow reaches them and does nothing.
        var level = LevelParser.Parse(Hall).WithEnemies(attack == 'G' ? [(8, 9)] : [], [], null, attack == 'W' ? [(8, 9)] : []);
        var world = new GameWorld(level, 1, For(attack)) { Showroom = new ShowroomExhibits(null, [], [], [], []) };
        world.Player.EquipMelee(WeaponKind.SilverBlade);
        var enemy = world.Enemies.Single();
        for (var tick = 0; tick <= Ticks(Balance.Default.Blade.ChargeTime); tick++)
        {
            Aimed(world, enemy, Melee);
        }

        BringIntoReach(world, enemy, Balance.Default.Blade);
        Assert.True(enemy.IsHittable);
        Assert.True(MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, enemy.Body, Balance.Default.Blade));
        var events = Aimed(world, enemy, PlayerInput.None);

        Assert.Equal(1f, events.OfType<MeleeSwung>().Single().Charge);
        Assert.DoesNotContain(events, e => e is TargetHitBy or EnemyStaggered or EnemyCountered);
        Assert.False(enemy.Stagger.IsImmune);
        Assert.False(enemy.Knockback!.IsActive);
    }

    [Fact]
    public void Gorm_staggers_but_his_announced_attack_runs_on_and_no_star_flashes()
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
                Assert.False(((IEnemy)gorm).CounterWindow.IsOpen);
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
        // Only the spit can be countered (issue #1087: "bat (spitting)"); a dive already under way comes, as before.
        var (world, bat) = Arena('B');
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Events.Any(e => e is BatScreeched)));
        Assert.False(bat.CounterWindow.IsOpen);
        Assert.False(bat.BreakOffAttack([]));
        Assert.Equal(BatState.Screeching, world.Bats[0].State);

        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, w => w.Bats[0].State == BatState.Diving));
        Assert.False(bat.CounterWindow.IsOpen);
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
        // Uncharged in the window, and with the full charge one tick before it: no counter, so no push either.
        var (world, warden) = Arena(attack, WeaponKind.Club);

        var events = StrikeInWindow(world, warden, attack, at: charged ? 0 : 1, hold: charged ? null : 1);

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

    [Theory]
    [InlineData(1.5f)]
    [InlineData(6f)]
    public void A_warden_that_slides_neither_comes_on_nor_begins_an_attack(float distance)
    {
        // In a fight its stagger always lasts longer than its flight; here it slides without one, near enough to strike and far off.
        var (world, warden) = Arena('W');
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.CryptWardens[0].State == CryptWardenState.Advancing && warden.IsHittable));
        warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, distance));
        var from = warden.Body.Position;
        warden.Knockback!.Start(Vector3.UnitZ, 1f, 0.25f);
        Assert.False(warden.Stagger.IsActive);

        var events = Wait(world, warden, Ticks(0.25f));

        Assert.False(warden.Knockback.IsActive);
        Assert.Equal(1f, warden.Body.Position.Z - from.Z, 0.02f);
        Assert.DoesNotContain(events, Begins);
        AssertNextAttackIsAnnounced(world, warden);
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
