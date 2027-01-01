using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Balancing;

public class BalanceReportTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
    private static readonly LevelZero Catacombs = new(Templates);

    private static double Value(IReadOnlyList<Figure> figures, string group, string name) =>
        Assert.Single(figures, figure => figure.Group == group && figure.Name == name).Value;

    [Fact]
    public void Counts_are_the_real_counts_of_the_level()
    {
        var level = Catacombs.Build(4, Balance.Default);

        var figures = BalanceReport.Measure(level, Balance.Default);

        Assert.Equal(level.Rooms.Count(room => room.Kind == RoomKind.Combat), Value(figures, BalanceReport.Rooms, "Combat rooms"));
        Assert.Equal(1, Value(figures, BalanceReport.Rooms, "Secret rooms"));
        Assert.Equal(level.Level.GhoulPositions.Count, Value(figures, BalanceReport.Enemies, "Ghouls"));
        Assert.Equal(level.Level.BatPositions.Count, Value(figures, BalanceReport.Enemies, "Bats"));
        Assert.Equal(level.Chests!.Count, Value(figures, BalanceReport.Chests, "Chests"));
        // Issue #1304: chests give no silver; the total is what the enemies are expected to drop (from Balance.Default).
        var silver = Balance.Default.Silver;
        var expectedSilver = (level.Level.GhoulPositions.Count * silver.GhoulChance * ((silver.GhoulMin + silver.GhoulMax) / 2.0))
            + (level.Level.BatPositions.Count * silver.BatChance * ((silver.BatMin + silver.BatMax) / 2.0))
            + (level.Level.WardenPositions.Count * ((silver.CryptWardenMin + silver.CryptWardenMax) / 2.0));
        Assert.Equal(expectedSilver, Value(figures, BalanceReport.Silver, "Total"), 6);
        Assert.Equal(
            level.Chests!.Count(chest => chest.IsLocked) + level.Doors.Count(door => door.Kind == DoorKind.Locked),
            Value(figures, BalanceReport.Keys, "Locks"));
        Assert.Equal(
            Enum.GetValues<ItemTier>().Sum(tier => Value(figures, BalanceReport.Chests, $"{tier} contents")),
            Value(figures, BalanceReport.Chests, "Chests"));
    }

    [Fact]
    public void Crypt_wardens_count_with_their_health_experience_and_loot()
    {
        // No limit of elites per room (#1812): a warden takes the place of a stronger ghoul, and what is asked here is
        // what the warden adds by itself. The limit has tests of its own (EliteLimitTests).
        var balance = Balance.Default with
        {
            Difficulty = Balance.Default.Difficulty with { MaxElitesPerRoom = 1000 },
        };
        var level = Catacombs.Build(4, balance);
        var wardens = level.Level.WardenPositions.Count;
        static (int X, int Z) Cell(System.Numerics.Vector3 position) => Level.ToGrid(position.X, position.Z);
        var without = level with
        {
            Level = level.Level.WithEnemies(
                level.Level.GhoulPositions.Select(Cell), level.Level.BatPositions.Select(Cell), level.Level.BossPositions.Select(Cell),
                skeletonCells: level.Level.SkeletonPositions.Select(Cell)),
        };

        var figures = BalanceReport.Measure(level, balance);
        var plain = BalanceReport.Measure(without, balance);
        double Extra(string group, string name) => Value(figures, group, name) - Value(plain, group, name);

        Assert.True(wardens > 0, "The level has no crypt warden - the test would prove nothing.");
        Assert.Equal(wardens, Value(figures, BalanceReport.Enemies, "Crypt wardens"));
        Assert.Equal(wardens, Extra(BalanceReport.Enemies, "Enemies"));
        var combatRooms = level.Rooms.Count(room => room.Kind == RoomKind.Combat);
        Assert.Equal((double)wardens / combatRooms, Extra(BalanceReport.Enemies, "Enemies per combat room"), 6);
        Assert.Equal(wardens * balance.CryptWarden.MaxHealth, Extra(BalanceReport.Enemies, "Enemy health (with Gorm)"), 6);
        Assert.Equal(wardens * balance.Experience.CryptWarden, Extra(BalanceReport.Enemies, "Experience"));
        Assert.Equal(wardens * (balance.Silver.CryptWardenMin + balance.Silver.CryptWardenMax) / 2.0, Extra(BalanceReport.Silver, "Total"), 6);
        Assert.Equal(wardens * balance.Keys.CryptWardenChance, Extra(BalanceReport.Keys, "Keys (expected)"), 6);
        Assert.Equal(
            wardens * (balance.Drops.CryptWardenVialsMin + balance.Drops.CryptWardenVialsMax) / 2.0,
            Extra(BalanceReport.Healing, "Blood vials from enemies (expected)"), 6);
    }

    [Fact]
    public void Chances_count_as_chance_times_number()
    {
        var always = Balance.Default with
        {
            // The crossbow skeletons (issue #334) have chances of their own and a test of their own below.
            Keys = new KeysBalance { RoomChance = 1f, EnemyChance = 1f, CrossbowSkeletonChance = 0f },
            Silver = new SilverBalance { GhoulChance = 1f, GhoulMin = 2, GhoulMax = 2, BatChance = 0.5f, BatMin = 4, BatMax = 6 },
            // The warden's vials get a range of their own: the game's values are one number (#1518), the average of a span is checked here.
            Drops = new DropsBalance { GhoulChance = 1f, BatChance = 0f, CrossbowSkeletonChance = 0f, ConsecratedAmmoShare = 0.25f, CryptWardenVialsMin = 2, CryptWardenVialsMax = 5 },
            // Variants (far from the start) have a key chance of their own; this test is about the plain chances.
            Variants = new VariantsBalance { Ghoul = Balance.Default.Variants.Ghoul with { Chance = 0f, MaxChance = 0f } },
        };
        var level = Catacombs.Build(4, always);
        var ghouls = level.Level.GhoulPositions.Count;
        var bats = level.Level.BatPositions.Count;
        var arenas = level.Rooms.Count(room => room.Kind is RoomKind.Combat or RoomKind.Boss);

        var figures = BalanceReport.Measure(level, always);
        // Crypt wardens (issue #1518: every level has one) bring their own silver, key chance and vials.
        var wardens = level.Level.WardenPositions.Count;
        var wardenSilver = (always.Silver.CryptWardenMin + always.Silver.CryptWardenMax) / 2.0;
        var wardenVials = (always.Drops.CryptWardenVialsMin + always.Drops.CryptWardenVialsMax) / 2.0;

        Assert.Equal(arenas + ghouls + bats + (wardens * (double)always.Keys.CryptWardenChance), Value(figures, BalanceReport.Keys, "Keys (expected)"), 6);
        Assert.Equal((ghouls * 2) + (bats * 0.5 * 5) + (wardens * wardenSilver), Value(figures, BalanceReport.Silver, "From enemies (expected)"), 6);
        Assert.Equal((ghouls * 0.75) + (wardens * wardenVials), Value(figures, BalanceReport.Healing, "Blood vials from enemies (expected)"), 6);
    }

    [Fact]
    public void Variants_count_as_chance_of_the_room_times_ghouls_and_raise_the_keys_and_health()
    {
        var variants = new VariantsBalance
        {
            Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 0.5f, MaxChance = 0.5f, ChancePerStep = 0f, HealthFactor = 3f, KeyChance = 1f },
        };
        var balance = Balance.Default with
        {
            Variants = variants,
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f, CrossbowSkeletonChance = 0f },
            // The limit of elites in a room (issue #1812, EliteLimitTests) is put out of the way: this is about the chances.
            Difficulty = Balance.Default.Difficulty with { MaxElitesPerRoom = 1000 },
        };
        var level = Catacombs.Build(4, balance);
        var ghouls = level.Level.GhoulPositions.Count;
        var plain = BalanceReport.Measure(level, balance with { Variants = new VariantsBalance { Ghoul = variants.Ghoul with { Chance = 0f, MaxChance = 0f } } });

        var figures = BalanceReport.Measure(level, balance);

        Assert.Equal(ghouls * 0.5, Value(figures, BalanceReport.Enemies, "Ghoul variants (expected)"), 6);
        var wardenKeys = level.Level.WardenPositions.Count * balance.Keys.CryptWardenChance;
        Assert.Equal((ghouls * 0.5) + wardenKeys, Value(figures, BalanceReport.Keys, "Keys (expected)"), 6);
        Assert.Equal(0, Value(plain, BalanceReport.Enemies, "Ghoul variants (expected)"));
        Assert.Equal(
            Value(plain, BalanceReport.Enemies, "Enemy health (with Gorm)") + (ghouls * 0.5 * 2 * Balance.Default.Ghoul.MaxHealth),
            Value(figures, BalanceReport.Enemies, "Enemy health (with Gorm)"), 6);
    }

    [Fact]
    public void A_variants_key_chance_replaces_the_enemy_chance_instead_of_adding_to_it()
    {
        // Enemy chance 0.5, half of the ghouls are variants with key chance 1: a variant gives 1 key instead of 0.5,
        // so the keys are bats * 0.5 + ghouls * (0.5 * 0.5 + 0.5 * 1) = bats * 0.5 + ghouls * 0.75.
        var balance = Balance.Default with
        {
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0.5f, CrossbowSkeletonChance = 0f },
            Variants = new VariantsBalance
            {
                Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 0.5f, MaxChance = 0.5f, ChancePerStep = 0f, KeyChance = 1f },
            },
            // No limit of elites in a room (issue #1812): this is about the chances.
            Difficulty = Balance.Default.Difficulty with { MaxElitesPerRoom = 1000 },
        };
        var level = Catacombs.Build(4, balance);
        var ghouls = level.Level.GhoulPositions.Count;
        var bats = level.Level.BatPositions.Count;

        var figures = BalanceReport.Measure(level, balance);

        var wardenKeys = level.Level.WardenPositions.Count * balance.Keys.CryptWardenChance;
        Assert.Equal((bats * 0.5) + (ghouls * 0.75) + wardenKeys, Value(figures, BalanceReport.Keys, "Keys (expected)"), 6);
    }

    [Fact]
    public void Crossbow_skeletons_count_in_every_figure_about_enemies()
    {
        // The same level (issue #334), once with skeletons worth nothing: what is left over is what they bring.
        var balance = Balance.Default with { Difficulty = Balance.Default.Difficulty with { CrossbowSkeletonWeight = 5f } };
        var worthless = balance with
        {
            CrossbowSkeleton = balance.CrossbowSkeleton with { MaxHealth = 0 },
            Experience = balance.Experience with { CrossbowSkeleton = 0 },
            Keys = balance.Keys with { CrossbowSkeletonChance = 0f },
            Drops = balance.Drops with { CrossbowSkeletonChance = 0f },
        };
        var level = Catacombs.Build(4, balance);
        var skeletons = level.Level.SkeletonPositions.Count;
        Assert.True(skeletons > 3, $"Only {skeletons} skeletons - the test would prove little.");

        var figures = BalanceReport.Measure(level, balance);
        var without = BalanceReport.Measure(level, worthless);
        double Brought(string group, string name) => Value(figures, group, name) - Value(without, group, name);

        Assert.Equal(skeletons, Value(figures, BalanceReport.Enemies, "Crossbow skeletons"));
        Assert.Equal(
            level.Level.GhoulPositions.Count + level.Level.BatPositions.Count + level.Level.WardenPositions.Count + skeletons, Value(figures, BalanceReport.Enemies, "Enemies"));
        Assert.Equal(skeletons * Balance.Default.CrossbowSkeleton.MaxHealth, Brought(BalanceReport.Enemies, "Enemy health (with Gorm)"), 3);
        Assert.Equal(skeletons * Balance.Default.Experience.CrossbowSkeleton, Brought(BalanceReport.Enemies, "Experience"), 3);
        Assert.Equal(skeletons * (double)Balance.Default.Keys.CrossbowSkeletonChance, Brought(BalanceReport.Keys, "Keys (expected)"), 3);
        Assert.Equal(
            skeletons * (double)Balance.Default.Drops.CrossbowSkeletonChance * (1 - (double)Balance.Default.Drops.ConsecratedAmmoShare),
            Brought(BalanceReport.Healing, "Blood vials from enemies (expected)"), 3);
    }

    [Fact]
    public void With_the_standard_values_the_expected_variants_sit_only_in_far_rooms()
    {
        var level = Catacombs.Build(4, Balance.Default);
        var minDistance = Balance.Default.Variants.Ghoul.MinDistance;
        var farGhouls = level.Level.GhoulPositions.Count(position =>
            level.Rooms.First(room => room.FloorCells.Contains(Level.ToGrid(position.X, position.Z))).DistanceFromStart >= minDistance);

        var expected = Value(BalanceReport.Measure(level, Balance.Default), BalanceReport.Enemies, "Ghoul variants (expected)");

        Assert.True(farGhouls > 0, "No ghoul in a far room - the test would prove nothing.");
        Assert.True(expected > 0);
        Assert.True(expected <= farGhouls * Balance.Default.Variants.Ghoul.MaxChance + 1e-9);
    }

    [Fact]
    public void Healing_is_the_vials_times_what_one_heals()
    {
        var level = Catacombs.Build(9, Balance.Default);

        var figures = BalanceReport.Measure(level, Balance.Default);

        var vials = Value(figures, BalanceReport.Healing, "Blood vials from enemies (expected)");
        Assert.Equal(vials * Balance.Default.BloodVial.Heal, Value(figures, BalanceReport.Healing, "Health healed (expected)"), 6);
        Assert.Equal(
            vials * Balance.Default.BloodVial.Heal / Balance.Default.Player.MaxHealth,
            Value(figures, BalanceReport.Healing, "Healed / max health"), 6);
    }

    [Fact]
    public void The_time_estimate_grows_with_floor_and_enemy_health()
    {
        var level = Catacombs.Build(2, Balance.Default);
        var slow = Balance.Default with { Player = Balance.Default.Player with { MaxSpeed = Balance.Default.Player.MaxSpeed / 2 } };

        var normal = BalanceReport.Measure(level, Balance.Default);
        var slower = BalanceReport.Measure(level, slow);

        Assert.Equal(2 * Value(normal, BalanceReport.Time, "Walking (min)"), Value(slower, BalanceReport.Time, "Walking (min)"), 6);
        Assert.Equal(
            Value(normal, BalanceReport.Time, "Walking (min)") + Value(normal, BalanceReport.Time, "Fighting with the blade (min)"),
            Value(normal, BalanceReport.Time, "Total (min)"), 6);
    }

    [Fact]
    public void Walking_crosses_every_floor_cell_once_at_top_speed()
    {
        var level = Catacombs.Build(2, Balance.Default);
        var cells = level.Rooms.Sum(room => room.FloorCells.Count);

        var figures = BalanceReport.Measure(level, Balance.Default);

        Assert.Equal(cells, Value(figures, BalanceReport.Rooms, "Floor cells"));
        Assert.Equal(
            cells * (double)Level.CellSize / Balance.Default.Player.MaxSpeed / 60,
            Value(figures, BalanceReport.Time, "Walking (min)"), 6);
    }

    /// <summary>Level 1 and the levels at and around every threshold of the standard table (9, 10, 11, 19, 20, 21).</summary>
    public static TheoryData<int> LevelsAroundThresholds()
    {
        var levels = new TheoryData<int> { 1 };
        foreach (var row in Balance.Default.Experience.LevelCosts.Skip(1))
        {
            levels.Add(row.FromLevel - 1);
            levels.Add(row.FromLevel);
            levels.Add(row.FromLevel + 1);
        }

        return levels;
    }

    [Theory]
    [MemberData(nameof(LevelsAroundThresholds))]
    public void The_level_reached_follows_the_rows_of_the_level_costs(int level)
    {
        // Issue #503: the experience for a level is summed up straight from the rows of the standard table - one
        // point less is one level less.
        var rows = Balance.Default.Experience.LevelCosts;
        var needed = Enumerable.Range(0, level).Sum(below => rows.Last(row => row.FromLevel <= below).Cost);

        Assert.Equal(level, BalanceReport.LevelReached(needed, Balance.Default.Experience));
        Assert.Equal(level - 1, BalanceReport.LevelReached(needed - 1, Balance.Default.Experience));
    }

    [Fact]
    public void The_report_counts_levels_exactly_as_a_player_climbs_them()
    {
        // One rule for game and report (issue #503): any amount of experience leads a fresh player to the same level.
        for (var experience = 0; experience <= 20000; experience += 37)
        {
            var player = new Player(LevelParser.Parse("P"), new Random(0));
            player.AddExperience(experience, []);

            Assert.Equal(player.Level, BalanceReport.LevelReached(experience, Balance.Default.Experience));
        }
    }

    [Fact]
    public void Summarize_gives_average_smallest_and_largest_value_in_measured_order()
    {
        IReadOnlyList<Figure>[] levels =
        [
            [new("A", "x", 2), new("A", "y", 10)],
            [new("A", "x", 4), new("A", "y", 30)],
            [new("A", "x", 9), new("A", "y", 20)],
        ];

        var summary = BalanceReport.Summarize(levels);

        Assert.Equal([new FigureSummary("A", "x", 5, 2, 9), new FigureSummary("A", "y", 20, 10, 30)], summary);
    }

    [Fact]
    public void A_well_counts_its_expected_throws_silver_and_piece()
    {
        // Issue #438: a player with the silver throws until the first hit or the last throw.
        var balance = Balance.Default;
        var level = Enumerable.Range(1, 50).Select(seed => Catacombs.Build(seed, balance)).First(built => built.Well is not null);

        var figures = BalanceReport.Measure(level, balance);
        var without = BalanceReport.Measure(level with { Well = null }, balance);

        var well = balance.Well;
        var miss = 1 - (double)well.HitChance;
        var throws = Enumerable.Range(0, well.MaxThrows).Sum(thrown => Math.Pow(miss, thrown));
        var pieces = 1 - Math.Pow(miss, well.MaxThrows);
        Assert.Equal(1, Value(figures, BalanceReport.Well, "Wells"));
        Assert.Equal(throws, Value(figures, BalanceReport.Well, "Throws (expected)"), 6);
        Assert.Equal(throws * well.Price, Value(figures, BalanceReport.Well, "Silver spent (expected)"), 6);
        Assert.Equal(pieces, Value(figures, BalanceReport.Equipment, "From Sirius' Relief (expected)"), 6);
        Assert.Equal(
            Value(without, BalanceReport.Equipment, "Total (expected)") + pieces, Value(figures, BalanceReport.Equipment, "Total (expected)"), 6);
        Assert.Equal(0, Value(without, BalanceReport.Well, "Silver spent (expected)"));
    }

    [Fact]
    public void Silver_in_props_has_a_row_of_its_own()
    {
        var balance = Balance.Default;
        var level = Catacombs.Build(4, balance);
        var breakable = level.Level.Props.Where(prop => prop.Kind.Breaks).ToList();
        var chances = balance.Props.SilverChances;
        // Containers and furniture, with chances of their own (issue #1814): one chance for all would give another sum.
        Assert.True(breakable.Select(prop => chances.Of(prop.Kind)).Distinct().Count() > 1, "All one chance - the test would prove nothing.");

        var figures = BalanceReport.Measure(level, balance);

        var props = balance.Props;
        Assert.Equal(
            breakable.Sum(prop => (double)chances.Of(prop.Kind)) * ((props.SilverMin + props.SilverMax) / 2.0),
            Value(figures, BalanceReport.Silver, "In breakable props, all broken (expected)"), 6);
    }

    [Fact]
    public void The_same_values_and_seeds_give_the_same_report()
    {
        Assert.Equal(BalanceReport.Run(Templates, Balance.Default, 5), BalanceReport.Run(Templates, Balance.Default, 5));
    }

    [Fact]
    public void Other_values_give_another_report()
    {
        var moreRooms = Balance.Default with { Layout = Balance.Default.Layout with { CombatRoomsMin = 12, CombatRoomsMax = 12 } };

        var report = BalanceReport.Run(Templates, moreRooms, 3);

        var combat = Assert.Single(report, line => line.Name == "Combat rooms");
        Assert.Equal(new FigureSummary(BalanceReport.Rooms, "Combat rooms", 12, 12, 12), combat);
    }

    [Fact]
    public void The_game_and_the_report_build_the_same_level()
    {
        var world = Catacombs.NewRun(6, Balance.Default);
        var level = Catacombs.Build(6, Balance.Default);

        Assert.Equal(world.Ghouls.Count, level.Level.GhoulPositions.Count);
        Assert.Equal(world.Doors.Count, level.Doors.Count);
        Assert.Equal(world.Chests.Select(chest => chest.Plan), level.Chests!);
    }
}
