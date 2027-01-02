using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1088: after a stun comes a time of grace in which no new one takes hold, and a running stun is never renewed -
/// so no weapon, and no stun and stagger in turn, holds an enemy for good. The fights are run tick by tick with weapons
/// whose hits always stun; only health, the counter and the warden's call are changed from <see cref="Balance.Default"/>.
/// </summary>
public class StunGraceTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly int StunTicks = SimulationClock.SecondsToTicks(Balance.Default.StatusEffects.Stun.Seconds);
    private static readonly int GraceTicks = SimulationClock.SecondsToTicks(Balance.Default.StatusEffects.Stun.GraceSeconds);

    /// <summary>Everybody survives, every hit of a weapon with an effect sets it off, the warden calls no ghouls.</summary>
    private static readonly Balance Lasting = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
        Ghoul = Balance.Default.Ghoul with { MaxHealth = 1_000_000 },
        Bat = Balance.Default.Bat with { MaxHealth = 1_000_000 },
        CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { MaxHealth = 1_000_000, EvadeRange = 0f, EvadeEndRange = 0f },
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 1_000_000, SummonInterval = 1_000_000f },
        Gorm = Balance.Default.Gorm with { MaxHealth = 1_000_000 },
        StatusEffects = Balance.Default.StatusEffects with
        {
            WeaponHitChance = new WeaponHitChanceBalance { Common = 1f, Rare = 1f, Epic = 1f, Legendary = 1f, Vampiric = 1f },
        },
    };

    /// <summary>
    /// A world with one enemy of <paramref name="kind"/> two cells ahead: G ghoul, E strong ghoul, B bat, S skeleton,
    /// W crypt warden, T Gorm.
    /// </summary>
    private static (GameWorld World, IEnemy Enemy) Arena(char kind, Balance? balance = null)
    {
        if (kind == 'E')
        {
            var ghouls = (balance ?? Lasting).Variants.Ghoul with { MinDistance = 0, Chance = 1f, ChancePerStep = 0f, MaxChance = 1f };
            var strong = Arena('G', (balance ?? Lasting) with { Variants = (balance ?? Lasting).Variants with { Ghoul = ghouls } });
            Assert.Equal(EnemyClass.Elite, strong.Enemy.Class);
            return strong;
        }

        const string hall = ".........\n.........\n....P....\n.........\n.........\n.........\n.........\n.........";
        var level = LevelParser.Parse(hall);
        (int, int)[] ahead = [(4, 4)];
        level = kind switch
        {
            'G' => level.WithEnemies(ahead, []),
            'B' => level.WithEnemies([], ahead),
            'S' => level.WithEnemies([], [], skeletonCells: ahead),
            'W' => level.WithEnemies([], [], null, ahead),
            'T' => level.WithEnemies([], [], ahead),
            _ => throw new ArgumentException($"Unknown kind '{kind}'."),
        };
        var world = new GameWorld(level, 1, balance ?? Lasting);
        return (world, world.Enemies.Single());
    }

    private static bool Stuns(GameWorld world, IEnemy enemy) => world.ApplyStatus(enemy, StatusKind.Stun, world.Player);

    [Fact]
    public void A_hit_while_a_stun_runs_does_not_renew_it()
    {
        var (world, ghoul) = Arena('G');
        Assert.True(Stuns(world, ghoul));
        Run(world, PlayerInput.None, StunTicks / 2);
        var left = ghoul.Status.Get(StatusKind.Stun)!.Value.TicksLeft;
        var events = world.Events.Count;

        Assert.False(Stuns(world, ghoul));

        Assert.Equal(left, ghoul.Status.Get(StatusKind.Stun)!.Value.TicksLeft);
        Assert.Equal(events, world.Events.Count);   // nothing is told of a stun that did not take hold
    }

    [Theory]
    [InlineData('G')]
    [InlineData('E')]
    [InlineData('B')]
    [InlineData('S')]
    [InlineData('W')]
    public void After_a_stun_nothing_stuns_the_enemy_again_until_the_grace_is_over(char kind)
    {
        var (world, enemy) = Arena(kind);
        Assert.True(Stuns(world, enemy));

        for (var tick = 1; tick < StunTicks + GraceTicks; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(Stuns(world, enemy), $"A new stun took hold after {tick} ticks.");
        }

        Assert.False(enemy.Status.Has(StatusKind.Stun));
        world.Tick(PlayerInput.None);
        Assert.True(Stuns(world, enemy), "No stun takes hold after the grace.");
    }

    [Fact]
    public void Gorm_whom_a_stun_only_slows_has_no_grace()
    {
        var (world, gorm) = Arena('T');
        Assert.True(Stuns(world, gorm));
        Run(world, PlayerInput.None, StunTicks / 2);

        Assert.True(Stuns(world, gorm));

        Assert.False(gorm.Status.IsImmuneTo(StatusKind.Stun));
        Assert.Equal(StunTicks, gorm.Status.Get(StatusKind.Stun)!.Value.TicksLeft);
    }

    [Fact]
    public void A_shot_that_hits_in_the_grace_hurts_and_tells_of_no_stun()
    {
        var (world, ghoul) = Arena('G');
        world.Give(world.Player, GiveOptions.Find("blunderbuss"));
        world.WeaponEffects.Give(WeaponKind.Blunderbuss, StatusKind.Stun);
        var slot = world.Player.RangedSlots.ToList().FindIndex(s => s?.Kind == WeaponKind.Blunderbuss);
        Assert.True(Stuns(world, ghoul));
        Run(world, PlayerInput.None, StunTicks);   // the stun is over, its grace runs
        Assert.False(ghoul.Status.Has(StatusKind.Stun));

        PhotoStudio.Face(world.Player, ghoul.Body.Position + new System.Numerics.Vector3(0f, ghoul.Body.Height / 2f, 0f));
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        var events = new List<GameEvent>();
        for (var tick = 0; tick < Second && !events.Any(e => e is GhoulHit); tick++)
        {
            PhotoStudio.Face(world.Player, ghoul.Body.Position + new System.Numerics.Vector3(0f, ghoul.Body.Height / 2f, 0f));
            world.Tick(PlayerInput.None with { Shoot = tick % 2 == 0 });
            events.AddRange(world.Events);
        }

        Assert.Contains(events, e => e is GhoulHit);
        Assert.True(ghoul.Status.IsImmuneTo(StatusKind.Stun), "The grace was over before the shot hit.");
        Assert.DoesNotContain(events, e => e is StatusApplied);
        Assert.False(ghoul.Status.Has(StatusKind.Stun));
    }

    [Fact]
    public void The_grace_refuses_missing_values()
    {
        Assert.Throws<ArgumentNullException>(() => Stun.BeginGrace(null!, WeightClass.Light, Balance.Default.StatusEffects.Stun));
        Assert.Throws<ArgumentNullException>(() => Stun.BeginGrace(new StatusEffects(), WeightClass.Light, null!));
    }

    [Theory]
    [InlineData(StatusKind.Marked)]
    [InlineData(StatusKind.CleansingFlame)]
    [InlineData(StatusKind.GraveChill)]
    public void The_grace_of_a_stun_keeps_no_other_effect_away(StatusKind kind)
    {
        var (world, ghoul) = Arena('G');
        Assert.True(Stuns(world, ghoul));

        Assert.True(world.ApplyStatus(ghoul, kind, world.Player));
        Assert.True(world.ApplyStatus(ghoul, kind, world.Player));   // and is renewed as before
    }

    [Theory]
    [InlineData(StatusKind.Marked)]
    [InlineData(StatusKind.CleansingFlame)]
    [InlineData(StatusKind.GraveChill)]
    public void No_other_effect_begins_the_grace_of_a_stun(StatusKind kind)
    {
        var (world, ghoul) = Arena('G');
        Assert.True(world.ApplyStatus(ghoul, kind, world.Player));

        Assert.False(ghoul.Status.IsImmuneTo(StatusKind.Stun));
        Assert.True(Stuns(world, ghoul), $"No stun takes hold after {kind}.");
    }

    [Fact]
    public void A_grace_of_zero_still_renews_no_running_stun_and_lets_the_next_one_in_at_once()
    {
        var none = Lasting with
        {
            StatusEffects = Lasting.StatusEffects with { Stun = Lasting.StatusEffects.Stun with { GraceSeconds = 0f } },
        };
        var (world, ghoul) = Arena('G', none);
        Assert.True(Stuns(world, ghoul));
        Run(world, PlayerInput.None, StunTicks - 1);
        Assert.False(Stuns(world, ghoul));

        world.Tick(PlayerInput.None);

        Assert.True(Stuns(world, ghoul));
    }

    /// <summary>What one long fight showed: stretches in ticks, and how often the enemy got an attack through.</summary>
    private sealed record Fight(int LongestStun, int ShortestPause, int LongestHeld, int Stuns, int Staggers, int Attacks);

    /// <summary>
    /// A minute in which the whip and the blunderbuss, both stunning, never rest; the whip is held for
    /// <paramref name="hold"/> ticks before each blow. No counters: a counter is meant to break an attack off.
    /// </summary>
    private static Fight FightWithoutABreak(char kind, int hold)
    {
        var (world, enemy) = Arena(kind, Lasting with { Counter = Lasting.Counter with { MinCharge = 2f } });
        world.Give(world.Player, GiveOptions.Find("whip"));
        world.Give(world.Player, GiveOptions.Find("blunderbuss"));
        world.WeaponEffects.Give(WeaponKind.Whip, StatusKind.Stun);
        world.WeaponEffects.Give(WeaponKind.Blunderbuss, StatusKind.Stun);
        var slot = world.Player.RangedSlots.ToList().FindIndex(s => s?.Kind == WeaponKind.Blunderbuss);

        var (stun, longestStun, pause, shortest, held, longestHeld) = (0, 0, 0, int.MaxValue, 0, 0);
        var (stuns, staggers, attacks, button) = (0, 0, 0, 0);
        for (var tick = 0; tick < 60 * Second; tick++)
        {
            PhotoStudio.Face(world.Player, enemy.Body.Position + new System.Numerics.Vector3(0f, enemy.Body.Height / 2f, 0f));
            var swing = world.Player.MeleeCharge.IsCharging ? button < hold : world.Player.MeleeCooldown.IsReady;
            world.Tick(PlayerInput.None with { Melee = swing, Shoot = tick % 2 == 0, SelectSlot = tick == 0 ? slot : null });
            button = swing ? button + 1 : 0;

            var stunned = enemy.Status.Has(StatusKind.Stun);
            if (stunned)
            {
                shortest = stun == 0 && longestStun > 0 ? Math.Min(shortest, pause) : shortest;
                longestStun = Math.Max(longestStun, ++stun);
                pause = 0;
            }
            else
            {
                stun = 0;
                pause++;
            }

            held = stunned || enemy.Stagger.IsActive || enemy.Knockback is { IsActive: true } ? held + 1 : 0;
            longestHeld = Math.Max(longestHeld, held);
            stuns += world.Events.Count(e => e is StatusApplied { Kind: StatusKind.Stun });
            staggers += world.Events.Count(e => e is EnemyStaggered);
            attacks += world.Events.Count(e => e is GhoulStruck or CryptWardenStruck or CryptWardenRingReleased or BatSpat or BatBit
                or BatDiveMissed or CrossbowSkeletonShot);
        }

        return new(longestStun, shortest, longestHeld, stuns, staggers, attacks);
    }

    [Theory]
    [InlineData('G')]
    [InlineData('E')]
    [InlineData('B')]
    [InlineData('S')]
    [InlineData('W')]
    public void Stunning_weapons_that_never_rest_hold_no_enemy_for_good(char kind)
    {
        var fight = FightWithoutABreak(kind, hold: 1);
        var told = fight.ToString();

        Assert.True(fight.Stuns >= 10, told);                  // the fight does stun it again and again
        Assert.True(fight.LongestStun <= StunTicks, told);
        Assert.True(fight.ShortestPause >= GraceTicks, told);
        Assert.True(fight.Attacks >= 10, told);                // and it still gets its attacks through
    }

    [Theory]
    [InlineData('G')]
    [InlineData('E')]
    [InlineData('B')]
    [InlineData('S')]
    [InlineData('W')]
    public void Stun_and_stagger_in_turn_hold_no_enemy_for_good(char kind)
    {
        var full = 1 + SimulationClock.SecondsToTicks(Balance.Default.Whip.ChargeTime);
        var fight = FightWithoutABreak(kind, full);
        var told = fight.ToString();

        // A stagger before the stun and one at its end, each with the pull of the whip before it: no longer at a stretch.
        var staggered = SimulationClock.SecondsToTicks(Balance.Default.Stagger.Light.Seconds)
            + SimulationClock.SecondsToTicks(Balance.Default.Whip.KnockbackTime);
        Assert.True(fight.Stuns >= 10 && fight.Staggers >= 10, told);
        Assert.True(fight.LongestHeld <= StunTicks + 2 * staggered, told);
        Assert.True(fight.Attacks >= 5, told);
    }

    [Theory]
    [InlineData("0", 0f)]
    [InlineData("0.5", 0.5f)]
    [InlineData("60", 60f)]
    public void The_grace_of_a_stun_is_read_from_the_balancing_file(string value, float expected)
    {
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "stun": { "graceSeconds": {{value}} } } }""");

        Assert.Equal(expected, result.Balance.StatusEffects.Stun.GraceSeconds);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("61")]
    public void A_grace_of_a_stun_out_of_its_limits_falls_back_to_its_standard(string value)
    {
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "stun": { "graceSeconds": {{value}} } } }""");

        Assert.Equal(Balance.Default.StatusEffects.Stun.GraceSeconds, result.Balance.StatusEffects.Stun.GraceSeconds);
        Assert.Contains(result.Warnings, w => w.Contains("statusEffects.stun.graceSeconds", StringComparison.Ordinal));
    }
}
