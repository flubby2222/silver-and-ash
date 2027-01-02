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
/// Issue #1036: one table in balance.json says for every kind of enemy which state acts on it (<see cref="ResistancesBalance"/>).
/// Every test drives a world tick by tick; the table is the only thing changed from one world to the next.
/// </summary>
public class ResistanceTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly StunBalance Stunned = Balance.Default.StatusEffects.Stun;
    private static readonly StaggerBalance Staggers = Balance.Default.Stagger;

    /// <summary>Everybody survives everything.</summary>
    private static readonly Balance Lasting = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        Bat = Tough.Bat with { MaxHealth = 1_000_000 },
        CrossbowSkeleton = Tough.CrossbowSkeleton with { MaxHealth = 1_000_000 },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000, SummonInterval = 1_000_000f },
        Gorm = Tough.Gorm with { MaxHealth = 1_000_000 },
    };

    /// <summary>The enemies only come on: Gorm and the warden's ring never strike, the skeleton walks up close and is not afraid.</summary>
    private static readonly Balance Walking = Lasting with
    {
        CrossbowSkeleton = Lasting.CrossbowSkeleton with { EvadeRange = 0f, EvadeEndRange = 0f, ApproachRange = 1f, StandRange = 1f },
        CryptWarden = Lasting.CryptWarden with { RingTriggerRange = 0.01f },
        Gorm = Lasting.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f, StopDistance = 1.5f },
    };

    // G ghoul, V variant ghoul, B bat, S crossbow skeleton, W crypt warden, T Gorm - each with its row of the table.
    private static readonly Dictionary<char, Func<ResistancesBalance, ResistanceBalance, ResistancesBalance>> Rows = new()
    {
        ['G'] = (table, row) => table with { Ghoul = row },
        ['V'] = (table, row) => table with { VariantGhoul = row },
        ['B'] = (table, row) => table with { Bat = row },
        ['S'] = (table, row) => table with { CrossbowSkeleton = row },
        ['W'] = (table, row) => table with { CryptWarden = row },
        ['T'] = (table, row) => table with { Gorm = row },
    };

    private static readonly ResistanceBalance Nothing = new()
    {
        Stagger = 0f,
        Stun = 0f,
        GraveChill = 0f,
        CleansingFlame = false,
        Marked = false,
        Leech = false,
    };

    public static TheoryData<char> Kinds() => [.. Rows.Keys];

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    private static Balance With(Balance balance, char kind, ResistanceBalance row) =>
        balance with { Resistances = Rows[kind](balance.Resistances, row) };

    // A world with one enemy of the kind eight cells ahead of the player; Gorm in his hall.
    private static (GameWorld World, IEnemy Enemy) Arena(char kind, Balance balance)
    {
        if (kind == 'V')
        {
            balance = balance with { Variants = new VariantsBalance { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } } };
        }

        GameWorld world;
        if (kind == 'T')
        {
            world = GormHallWorld(balance: balance);
            EnterGormHall(world);
        }
        else
        {
            const string hall = ".........\n....P....\n.........\n.........\n.........\n.........\n.........\n.........\n.........\n.........";
            var level = LevelParser.Parse(hall);
            (int, int)[] ahead = [(4, 8)];
            level = kind switch
            {
                'G' or 'V' => level.WithEnemies(ahead, []),
                'B' => level.WithEnemies([], ahead),
                'S' => level.WithEnemies([], [], skeletonCells: ahead),
                'W' => level.WithEnemies([], [], null, ahead),
                _ => throw new ArgumentException($"Unknown kind '{kind}'."),
            };
            world = new GameWorld(level, 1, balance);
        }

        var enemy = world.Enemies.Single();
        Assert.Equal(kind == 'V', enemy is Ghoul { IsVariant: true });
        return (world, enemy);
    }

    private static Vector3 Middle(IEnemy enemy) => enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f);

    private static List<GameEvent> Aimed(GameWorld world, IEnemy enemy, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, Middle(enemy));
        world.Tick(input);
        return [.. world.Events];
    }

    private static bool Reaches(GameWorld world, IEnemy enemy)
    {
        PhotoStudio.Face(world.Player, Middle(enemy));
        return MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, enemy.Body, world.Balance.Melee(world.Player.Melee));
    }

    // Holds the button until the blow is fully charged, the enemy in reach and <paramref name="when"/> holds, then lets go.
    // The events of the tick of the blow.
    private static List<GameEvent> FullBlow(GameWorld world, IEnemy enemy, Func<bool>? when = null)
    {
        var least = Ticks(world.Balance.Melee(world.Player.Melee).ChargeTime) + 1;
        var held = 0;
        while (held < least || !Reaches(world, enemy) || when?.Invoke() == false)
        {
            Aimed(world, enemy, Melee);
            Assert.True(++held < 30 * Second, "The moment of the blow never came.");
        }

        var events = Aimed(world, enemy, PlayerInput.None);
        Assert.Contains(events, e => e is TargetHitBy hit && hit.TargetId == enemy.Id);
        Assert.Equal(1f, events.OfType<MeleeSwung>().Single().Charge);
        return events;
    }

    // --- The table ---

    [Fact]
    public void As_shipped_every_state_acts_on_every_kind_in_full()
    {
        var table = Balance.Default.Resistances;
        var full = new ResistanceBalance();
        Assert.Equal((1f, 1f, 1f, true, true, true), (full.Stagger, full.Stun, full.GraveChill, full.CleansingFlame, full.Marked, full.Leech));
        Assert.All(
            new[] { table.Ghoul, table.VariantGhoul, table.Bat, table.CrossbowSkeleton, table.CryptWarden, table.Gorm },
            row => Assert.Equal(full, row));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_row_counts_for_its_own_kind_and_for_no_other(char closed)
    {
        var balance = With(Lasting, closed, Nothing);
        foreach (var kind in Rows.Keys)
        {
            foreach (var state in new[] { StatusKind.Marked, StatusKind.CleansingFlame, StatusKind.GraveChill, StatusKind.Stun })
            {
                var (world, enemy) = Arena(kind, balance);
                var told = world.Events.Count;

                Assert.Equal(kind != closed, world.ApplyStatus(enemy, state, world.Player));

                Assert.Equal(kind != closed, enemy.Status.Has(state));
                Assert.Equal(told + (kind != closed ? 1 : 0), world.Events.Count);
                if (kind == closed)
                {
                    // Nothing took hold, so there is no time of grace either.
                    Assert.False(enemy.Status.IsImmuneTo(state));
                }
            }
        }
    }

    [Theory]
    [InlineData(StatusKind.Marked)]
    [InlineData(StatusKind.CleansingFlame)]
    [InlineData(StatusKind.GraveChill)]
    [InlineData(StatusKind.Stun)]
    public void A_state_that_is_off_leaves_the_others_on(StatusKind off)
    {
        var row = off switch
        {
            StatusKind.Marked => new ResistanceBalance { Marked = false },
            StatusKind.CleansingFlame => new ResistanceBalance { CleansingFlame = false },
            StatusKind.GraveChill => new ResistanceBalance { GraveChill = 0f },
            _ => new ResistanceBalance { Stun = 0f },
        };
        var (world, ghoul) = Arena('G', With(Lasting, 'G', row));

        foreach (var state in new[] { StatusKind.Marked, StatusKind.CleansingFlame, StatusKind.GraveChill, StatusKind.Stun })
        {
            Assert.Equal(state != off, world.ApplyStatus(ghoul, state, world.Player));
        }
    }

    [Fact]
    public void Every_kind_of_enemy_there_is_has_its_row()
    {
        var found = Rows.Keys.Select(kind => Arena(kind, Lasting).Enemy).ToList();
        Assert.All(found, enemy => Assert.NotNull(Resistances.Of(enemy, Balance.Default.Resistances)));

        // A new kind of enemy must be added to the list of this test - and so to the table and to balance.json.
        var kinds = typeof(IEnemy).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(IEnemy).IsAssignableFrom(type));
        Assert.Equal(kinds.OrderBy(type => type.Name), found.Select(enemy => enemy.GetType()).Distinct().OrderBy(type => type.Name));
        Assert.Equal(Rows.Count, typeof(ResistancesBalance).GetProperties().Count(property => property.PropertyType == typeof(ResistanceBalance)));
    }

    [Fact]
    public void An_enemy_without_a_row_is_an_error_that_names_it()
    {
        var enemy = new FrostFleckTests.Unknown(new CylinderBody(Vector3.Zero, 0.4f, 1.5f));

        var error = Assert.Throws<InvalidOperationException>(() => Resistances.Of(enemy, Balance.Default.Resistances));

        Assert.Contains($"{nameof(FrostFleckTests.Unknown)} ({EnemyClass.Normal})", error.Message);
    }

    // --- The shares ---

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Half_the_stun_share_is_half_the_stun_time(char kind)
    {
        var (world, enemy) = Arena(kind, With(Lasting, kind, new ResistanceBalance { Stun = 0.5f }));
        var half = Ticks(Stunned.Seconds * 0.5f);
        Assert.True(half < Ticks(Stunned.Seconds));

        Assert.True(world.ApplyStatus(enemy, StatusKind.Stun, world.Player));
        Assert.Equal(half, enemy.Status.Get(StatusKind.Stun)!.Value.TicksLeft);
        for (var tick = 0; tick < half; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.False(enemy.Status.Has(StatusKind.Stun));

        // The time of grace after it stays as long (issue #1088); Gorm has none.
        var grace = 0;
        while (enemy.Status.IsImmuneTo(StatusKind.Stun))
        {
            world.Tick(PlayerInput.None);
            grace++;
        }

        Assert.Equal(kind == 'T' ? 0 : Ticks(Stunned.GraceSeconds), grace);
    }

    // Half a chill share is the same as a chill that slows half as much: the enemy goes the very same way.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Half_the_chill_share_slows_half_as_much(char kind)
    {
        var chill = Walking.StatusEffects.GraveChill;
        var weaker = Walking with
        {
            StatusEffects = Walking.StatusEffects with { GraveChill = chill with { Slow = chill.Slow / 2f, GormSlow = chill.GormSlow / 2f } },
        };

        Vector3 Walk(Balance balance)
        {
            var (world, enemy) = Arena(kind, balance);
            Assert.True(world.ApplyStatus(enemy, StatusKind.GraveChill, world.Player));
            for (var tick = 0; tick < Second; tick++)
            {
                world.Tick(PlayerInput.None);
            }

            Assert.True(enemy.Status.Has(StatusKind.GraveChill));
            return enemy.Body.Position;
        }

        var half = Walk(With(Walking, kind, new ResistanceBalance { GraveChill = 0.5f }));

        Assert.Equal(Walk(weaker), half);
        Assert.NotEqual(Walk(Walking), half);
    }

    [Fact]
    public void The_share_of_a_chill_goes_into_the_pace()
    {
        var (world, ghoul) = Arena('G', With(Lasting, 'G', new ResistanceBalance { GraveChill = 0.25f }));

        Assert.True(world.ApplyStatus(ghoul, StatusKind.GraveChill, world.Player));

        var chill = Balance.Default.StatusEffects.GraveChill;
        Assert.Equal(1f - chill.Slow * 0.25f, GraveChill.Pace(ghoul.Status, chill), 5);
    }

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(0.5f, 0.5f)]
    public void Gorm_s_chill_and_stun_take_his_shares(float chillShare, float stunShare)
    {
        var (world, gorm) = Arena('T', With(Lasting, 'T', new ResistanceBalance { GraveChill = chillShare, Stun = stunShare }));
        var effects = Balance.Default.StatusEffects;

        world.ApplyStatus(gorm, StatusKind.GraveChill, world.Player);

        Assert.Equal(1f - effects.GraveChill.GormSlow * chillShare, GormPace.Of(gorm.Status, effects), 5);

        world.ApplyStatus(gorm, StatusKind.Stun, world.Player);

        var stun = stunShare > 0f ? effects.Stun.GormSlow : 0f;
        Assert.Equal(1f - Math.Max(effects.GraveChill.GormSlow * chillShare, stun), GormPace.Of(gorm.Status, effects), 5);
        Assert.Equal(stunShare > 0f ? Ticks(effects.Stun.Seconds * stunShare) : 0, gorm.Status.Get(StatusKind.Stun)?.TicksLeft ?? 0);
    }

    // --- The stagger ---

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_charged_blow_staggers_for_the_share_of_the_time(char kind)
    {
        foreach (var share in new[] { 1f, 0.5f, 0f })
        {
            var (world, enemy) = Arena(kind, With(Walking, kind, new ResistanceBalance { Stagger = share }));
            var seconds = Staggers.Of(WeightClasses.Of(enemy)).Seconds;

            var events = FullBlow(world, enemy);

            Assert.Equal(share > 0f ? 1 : 0, events.OfType<EnemyStaggered>().Count());
            Assert.Equal(share > 0f ? Ticks(seconds * share) : 0, enemy.Stagger.Ticks);
            Assert.Equal(share > 0f, enemy.Stagger.IsImmune);
        }
    }

    [Fact]
    public void A_counter_staggers_for_the_full_time_whatever_the_share()
    {
        var (world, ghoul) = Arena('G', With(Lasting, 'G', new ResistanceBalance { Stagger = 0f }));

        var events = FullBlow(world, ghoul, () => ghoul.CounterWindow.IsOpen);

        Assert.Contains(events, e => e is EnemyCountered);
        Assert.Single(events, e => e is EnemyStaggered);
        Assert.Equal(Ticks(Staggers.Light.Seconds), ghoul.Stagger.Ticks);
    }

    // --- Gorm under many hits ---

    // Fully charged blows of the whip, one after the other for a minute and a half, each of which would also stun: his
    // stagger is short, his time of grace long, and neither hit nor stun holds him - with the shipped table and values.
    [Fact]
    public void Gorm_struck_over_and_over_is_never_held_for_good()
    {
        var always = Lasting with
        {
            StatusEffects = Lasting.StatusEffects with
            {
                WeaponHitChance = new WeaponHitChanceBalance { Common = 1f, Rare = 1f, Epic = 1f, Legendary = 1f, Vampiric = 1f },
            },
        };
        var (world, gorm) = Arena('T', always);
        world.Give(world.Player, GiveOptions.Find("whip"));
        world.WeaponEffects.Give(WeaponKind.Whip, StatusKind.Stun);
        Assert.Equal(WeaponKind.Whip, world.Player.Melee);

        var charge = Ticks(always.Melee(WeaponKind.Whip).ChargeTime) + 1;
        var (held, hits, stuns, attacks, stretch, longest, standing, free) = (0, 0, 0, 0, 0, 0, 0, 0);
        var between = new List<int>();   // ticks between the end of a stagger and the start of the next
        var staggered = false;
        const int Seconds = 90;
        for (var tick = 0; tick < Seconds * Second; tick++)
        {
            var release = held >= charge && Reaches(world, gorm);
            var events = Aimed(world, gorm, release ? PlayerInput.None : Melee);
            held = release ? 0 : held + 1;
            hits += events.Count(e => e is TargetHitBy hit && hit.TargetId == gorm.Id);
            stuns += events.Count(e => e is StatusApplied { Kind: StatusKind.Stun });
            attacks += events.Count(e => e is GormWindUp or GormChargeStarted);

            if (gorm.Stagger.IsActive)
            {
                if (stretch == 0 && staggered)
                {
                    between.Add(free);
                }

                staggered = true;
                stretch++;
                standing++;
                longest = Math.Max(longest, stretch);
                free = 0;
            }
            else
            {
                stretch = 0;
                free++;
            }
        }

        Assert.True(hits >= 30 && stuns >= 30 && between.Count >= 4, $"{hits} hits, {stuns} stuns, {between.Count + 1} staggers - the test would prove little.");
        Assert.True(longest <= Ticks(Staggers.Boss.Seconds), $"He stood staggering for {longest} ticks at a stretch.");
        Assert.All(between, ticks => Assert.True(ticks >= Ticks(Staggers.Boss.GraceSeconds), $"He staggered again after {ticks} ticks."));
        Assert.True(standing <= Seconds * Second / 20, $"He stood staggering for {standing} of {Seconds * Second} ticks.");
        Assert.True(attacks >= 10, $"He began only {attacks} attacks in {Seconds} s.");
        Assert.False(gorm.IsDead);
    }

    // --- The leech ---

    private static bool IsHitOnAnEnemy(GameEvent e) => e is GhoulHit or BatHit or GormHit or CrossbowSkeletonHit or CryptWardenHit;

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_leech_of_a_weapon_takes_nothing_from_a_kind_it_does_not_act_on(char kind)
    {
        foreach (var acts in new[] { true, false })
        {
            var always = Walking with
            {
                StatusEffects = Walking.StatusEffects with
                {
                    WeaponHitChance = new WeaponHitChanceBalance { Common = 1f, Rare = 1f, Epic = 1f, Legendary = 1f, Vampiric = 1f },
                },
            };
            var (world, enemy) = Arena(kind, With(always, kind, new ResistanceBalance { Leech = acts }));
            world.Give(world.Player, GiveOptions.Find("blunderbuss"));
            world.WeaponEffects.Give(WeaponKind.Blunderbuss, StatusKind.Leech);
            var slot = world.Player.RangedSlots.ToList().FindIndex(held => held?.Kind == WeaponKind.Blunderbuss);
            world.Tick(PlayerInput.None with { SelectSlot = slot });
            world.Player.TakeDamage(world.Player.MaxHealth / 2, []);

            // Shot after shot (reloaded by hand) until the first that hits.
            var health = 0;
            List<GameEvent> events = [];
            for (var shot = 0; shot < 20 && !events.Any(e => IsHitOnAnEnemy(e)); shot++)
            {
                Aimed(world, enemy, PlayerInput.None with { Reload = true });
                for (var tick = 0; tick < 3 * Second; tick++)
                {
                    Aimed(world, enemy, PlayerInput.None);
                }

                Assert.Equal(0m, world.Player.LeechSaved);
                health = world.Player.Health;
                events = Aimed(world, enemy, PlayerInput.None with { Shoot = true });
            }

            Assert.Contains(events, e => IsHitOnAnEnemy(e));
            Assert.Equal(acts, world.Player.Health > health || world.Player.LeechSaved > 0m);
        }
    }
}
