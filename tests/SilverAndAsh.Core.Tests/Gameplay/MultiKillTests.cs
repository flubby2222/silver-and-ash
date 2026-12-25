using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1015: one attack that kills several enemies gives more experience for all of them. Played tick by tick with
/// <see cref="Balance.Default"/>; only the health of the crypt wardens is lowered (one blow kills them) and, where a
/// test needs them all in one blow, the reach and cone of the weapon are widened.
/// </summary>
public class MultiKillTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    private static readonly int Warden = Balance.Default.Experience.CryptWarden;

    private static readonly Balance Frail = Balance.Default with
    {
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 1 },
    };

    private static int Total(int kills, float bonus, int each) =>
        (int)Math.Round(kills * each * (1.0 + bonus), MidpointRounding.AwayFromZero);

    public static TheoryData<int, float> Groups() => new()
    {
        { 1, 0f },
        { 2, Balance.Default.Experience.DoubleKillBonus },
        { 3, Balance.Default.Experience.TripleKillBonus },
        { 4, Balance.Default.Experience.TripleKillBonus },
        { 5, Balance.Default.Experience.MultiKillBonus },
        { 7, Balance.Default.Experience.MultiKillBonus },
    };

    [Theory]
    [MemberData(nameof(Groups))]
    public void A_swing_that_kills_several_pays_the_bonus_on_all_of_them(int kills, float bonus)
    {
        var balance = Frail with { Blade = Balance.Default.Blade with { Angle = 180, Range = 20 } };
        var world = WardensAbreast(kills, balance);

        var events = Swing(world);

        Assert.Equal(kills, events.OfType<CryptWardenDied>().Count());
        AssertPaid(events, world, Total(kills, bonus, Warden));
        AssertNews(events, world, kills, bonus);
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void A_stake_through_a_row_pays_the_bonus_on_all_of_them(int kills, float bonus)
    {
        var balance = Frail with { StakeCrossbow = Balance.Default.StakeCrossbow with { Pierce = 9 } };
        var world = WardensInARow(kills, balance, WeaponKind.StakeCrossbow);

        var events = Run(world, Shoot, 1);

        Assert.Equal(kills, events.OfType<CryptWardenDied>().Count());
        AssertPaid(events, world, Total(kills, bonus, Warden));
        AssertNews(events, world, kills, bonus);
    }

    [Fact]
    public void The_pellets_of_one_shot_are_one_attack()
    {
        // Pellets that fly the same line: each kills the next warden in the row.
        var balance = Frail with { Blunderbuss = Balance.Default.Blunderbuss with { Spread = 0, Range = 30 } };
        var world = WardensInARow(3, balance, WeaponKind.Blunderbuss);

        var events = Run(world, Shoot, 1);

        Assert.Equal(3, events.OfType<CryptWardenDied>().Count());
        AssertPaid(events, world, Total(3, Balance.Default.Experience.TripleKillBonus, Warden));
        AssertNews(events, world, 3, Balance.Default.Experience.TripleKillBonus);
    }

    [Fact]
    public void Knives_of_one_throw_that_land_ticks_apart_are_one_attack()
    {
        var balance = Frail with { ThrowingKnives = Balance.Default.ThrowingKnives with { Pellets = 3 } };
        var world = WardensInARow(3, balance, WeaponKind.ThrowingKnives);

        var byTick = new List<(long Tick, List<GameEvent> Events)>();
        world.Tick(Shoot);
        byTick.Add((world.Ticks, world.Events.ToList()));
        for (var i = 0; i < 40; i++)
        {
            world.Tick(PlayerInput.None);
            byTick.Add((world.Ticks, world.Events.ToList()));
        }

        var deaths = byTick.Where(step => step.Events.OfType<CryptWardenDied>().Any()).ToList();
        Assert.Equal(3, deaths.Count);   // three different ticks, or the test proves nothing
        var all = byTick.SelectMany(step => step.Events).ToList();
        AssertPaid(all, world, Total(3, Balance.Default.Experience.TripleKillBonus, Warden));

        // Each death pays at once: the first as ever, the next ones with what the grown group is owed.
        var two = Total(2, Balance.Default.Experience.DoubleKillBonus, Warden);
        var three = Total(3, Balance.Default.Experience.TripleKillBonus, Warden);
        Assert.Equal(
            new[] { Warden, two - Warden, three - two },
            deaths.Select(step => Assert.Single(step.Events.OfType<ExperienceGained>()).Amount));
        Assert.Equal(
            new[]
            {
                new MultiKill(world.Player.Id, 2, Balance.Default.Experience.DoubleKillBonus),
                new MultiKill(world.Player.Id, 3, Balance.Default.Experience.TripleKillBonus),
            },
            all.OfType<MultiKill>());
    }

    [Fact]
    public void Two_attacks_are_two_groups_even_in_quick_succession()
    {
        var world = WardensInARow(2, Frail, WeaponKind.Pistol);

        var first = Run(world, Shoot, 1);
        RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown) + 1);
        var second = Run(world, Shoot, 1);

        Assert.Single(first.OfType<CryptWardenDied>());
        Assert.Single(second.OfType<CryptWardenDied>());
        Assert.Equal(Warden, Assert.Single(first.OfType<ExperienceGained>()).Amount);
        Assert.Equal(Warden, Assert.Single(second.OfType<ExperienceGained>()).Amount);
        Assert.Empty(first.Concat(second).OfType<MultiKill>());
    }

    [Fact]
    public void Deaths_of_the_cleansing_flame_are_no_group()
    {
        // Two wardens catch fire at once and fall on the same pulse - nothing an attack killed.
        var world = WardensInARow(2, Frail, WeaponKind.Pistol);
        foreach (var warden in world.CryptWardens)
        {
            Assert.True(world.ApplyStatus(warden, StatusKind.CleansingFlame, world.Player));
        }

        var events = Run(world, PlayerInput.None, CleansingFlame.DurationTicks(Balance.Default.StatusEffects.CleansingFlame));

        Assert.Equal(2, events.OfType<CryptWardenDied>().Count());
        Assert.Equal(new[] { Warden, Warden }, events.OfType<ExperienceGained>().Select(gained => gained.Amount));
        Assert.Empty(events.OfType<MultiKill>());
    }

    [Fact]
    public void A_death_of_the_flame_after_a_kill_of_the_attack_gets_no_share_of_its_group()
    {
        var world = WardensInARow(2, Frail, WeaponKind.Pistol);
        Assert.True(world.ApplyStatus(world.CryptWardens[1], StatusKind.CleansingFlame, world.Player));

        var events = Run(world, Shoot, 1);
        events.AddRange(Run(world, PlayerInput.None, CleansingFlame.DurationTicks(Balance.Default.StatusEffects.CleansingFlame)));

        Assert.Equal(2, events.OfType<CryptWardenDied>().Count());
        Assert.Equal(new[] { Warden, Warden }, events.OfType<ExperienceGained>().Select(gained => gained.Amount));
        Assert.Empty(events.OfType<MultiKill>());
    }

    [Fact]
    public void The_bonus_and_the_news_belong_to_the_player_who_attacked()
    {
        var balance = Frail with { StakeCrossbow = Balance.Default.StakeCrossbow with { Pierce = 9 } };
        var world = WardensInARow(2, balance, WeaponKind.StakeCrossbow);
        world.Player.Id = 3;

        var events = Run(world, Shoot, 1);

        Assert.All(events.OfType<ExperienceGained>(), gained => Assert.Equal(3, gained.PlayerId));
        Assert.Equal(3, Assert.Single(events.OfType<MultiKill>()).PlayerId);
    }

    [Fact]
    public void Half_points_of_the_group_round_away_from_zero()
    {
        // Two wardens worth 1 each, +25 %: 2.5 becomes 3.
        var balance = Frail with
        {
            Experience = Balance.Default.Experience with { CryptWarden = 1 },
            StakeCrossbow = Balance.Default.StakeCrossbow with { Pierce = 9 },
        };
        var world = WardensInARow(2, balance, WeaponKind.StakeCrossbow);

        var events = Run(world, Shoot, 1);

        AssertPaid(events, world, 3);
    }

    [Fact]
    public void A_multi_kill_of_a_dead_player_pays_and_says_nothing()
    {
        // The knives are still in the air when their thrower dies.
        var balance = Frail with { ThrowingKnives = Balance.Default.ThrowingKnives with { Pellets = 2 } };
        var world = WardensInARow(2, balance, WeaponKind.ThrowingKnives);
        world.Tick(Shoot);
        world.Player.TakeDamage(world.Player.MaxHealth, new List<GameEvent>());

        var events = Run(world, PlayerInput.None, 40);

        Assert.Equal(2, events.OfType<CryptWardenDied>().Count());
        Assert.Empty(events.OfType<ExperienceGained>());
        Assert.Empty(events.OfType<MultiKill>());
    }

    // A hall: the player looks along +Z at `count` wardens side by side two rows ahead.
    private static GameWorld WardensAbreast(int count, Balance balance)
    {
        const int width = 9;
        var rows = Enumerable.Range(0, 5).Select(row => row == 0 ? "....P...." : new string('.', width));
        var cells = Enumerable.Range((width - count) / 2, count).Select(x => (x, 2)).ToList();
        var level = LevelParser.Parse(string.Join('\n', rows)).WithEnemies([], [], null, cells);
        var world = new GameWorld(level, 0, balance);
        Assert.Equal(count, world.CryptWardens.Count);
        return world;
    }

    // A corridor: the player looks along it (+Z, level) at `count` wardens one behind the other.
    private static GameWorld WardensInARow(int count, Balance balance, WeaponKind weapon)
    {
        var rows = new[] { "P" }.Concat(Enumerable.Repeat(".", count));
        var cells = Enumerable.Range(1, count).Select(z => (0, z)).ToList();
        var level = LevelParser.Parse(string.Join('\n', rows)).WithEnemies([], [], null, cells);
        var world = new GameWorld(level, 0, balance);
        if (Weapons.Info(weapon).Hand == WeaponHand.Ranged)
        {
            world.Player.Equip(0, weapon);
        }

        return world;
    }

    // One swing: press and let go. The events of both ticks.
    private static List<GameEvent> Swing(GameWorld world)
    {
        var events = Run(world, Melee, 1);
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }

    private static void AssertPaid(List<GameEvent> events, GameWorld world, int total)
    {
        var paid = events.OfType<ExperienceGained>().ToList();
        Assert.All(paid, gained => Assert.Equal(world.Player.Id, gained.PlayerId));
        Assert.Equal(total, paid.Sum(gained => gained.Amount));
    }

    private static void AssertNews(List<GameEvent> events, GameWorld world, int kills, float bonus)
    {
        if (kills < 2)
        {
            Assert.Empty(events.OfType<MultiKill>());
            return;
        }

        Assert.Equal(new MultiKill(world.Player.Id, kills, bonus), Assert.Single(events.OfType<MultiKill>()));
    }
}
