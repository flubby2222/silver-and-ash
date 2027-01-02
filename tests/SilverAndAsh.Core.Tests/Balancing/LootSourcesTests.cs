using System.Numerics;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Tests.Gameplay;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Balancing;

/// <summary>
/// Issue #1886: both reports say how much silver and loot a level really holds, by source. The loot report is checked
/// against the game played tick by tick on the same seeds - real blows at every prop, every pile walked over - and the
/// balance report against what the loot report's seeds really gave.
/// </summary>
public class LootSourcesTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly PlayerInput Blow = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Use = PlayerInput.None with { Interact = true };

    // No treasure chest: Gorm has to give both kinds (issue #1042), so he leaves a second piece and a second pile can come.
    private static readonly Balance NoTreasureChests = Balance.Default with
    {
        Chests = Balance.Default.Chests with { TreasureChestsMin = 0, TreasureChestsMax = 0 },
    };

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(7, false)]
    [InlineData(3, true)]
    public void The_loot_report_says_what_the_game_lays_out_tick_by_tick(int seed, bool noTreasureChests)
    {
        var balance = noTreasureChests ? NoTreasureChests : Balance.Default;
        var report = LootReport.Run(Templates, balance, seed, seed).Single();
        var world = new LevelZero(Templates).NewRun(seed, balance);
        var player = world.Player;

        // Everybody but Gorm, then the rooms with their chests, then Gorm - the order the report's silver and pieces come from.
        foreach (var enemy in world.Enemies.Where(enemy => !ReferenceEquals(enemy, world.Gorm)).ToList())
        {
            enemy.TakeDamage(1_000_000, new List<GameEvent>());
        }

        RunTicks(world, PlayerInput.None, GameWorld.WardenLootDelayTicks);
        foreach (var room in world.Rooms.Where(room => room.Kind != RoomKind.Boss))
        {
            var (x, z) = PlacementMath.MiddleCell(room.Cells);
            player.PlaceAt(world.Level.CellCenter(x, z));
            RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Chest.RiseSeconds) + 2);
            foreach (var chest in world.Chests.Where(chest => chest.Plan.Room == room.Index).ToList())
            {
                player.AddKeys(1);
                Assert.True(StandBefore(world, chest, chest.Position, Chest.Height, 0.9f), "No place to open a chest from.");
                world.Tick(Use);
                RunTicks(world, PlayerInput.None, 3 * Second);
                Assert.True(chest.IsOpen, "A chest stayed shut.");
            }
        }

        world.Gorm!.TakeDamage(1_000_000, new List<GameEvent>());
        RunTicks(world, PlayerInput.None, 3);

        BreakEveryPropByBlows(world);
        RunTicks(world, PlayerInput.None, 5 * Second);
        WalkOverEveryPile(world);

        Assert.Equal(report.Total.Silver, player.Silver);
        Assert.Equal(
            report.Pieces.Select(piece => piece.Piece.Name).Order(),
            world.EquipmentDrops.Select(drop => drop.Piece.Name).Order());
        Assert.True(report.BySource[LootReport.HallProps].Silver > 0, "No silver in the hall - the test would prove nothing.");
        Assert.True(report.BySource[LootReport.RoomProps].Silver > 0, "No silver in the rooms - the test would prove nothing.");
        Assert.Equal(noTreasureChests ? 2 : 1, report.Pieces.Count(piece => piece.Source == LootReport.Gorm));

        // Sirius' Relief, as long as it takes throws, for a player who can always pay.
        var well = world.Well!;
        var throws = 0;
        var spent = 0;
        Equipment? gift = null;
        Assert.True(StandBefore(world, well, well.Position, WellOfSirius.Height, well.Radius + BodySizes.Player.Radius), "No place to throw from.");
        for (var tick = 0; tick < 30 * Second && !well.IsSpent; tick++)
        {
            if (well.IsBusy)
            {
                world.Tick(PlayerInput.None);
            }
            else
            {
                player.AddSilver(Math.Max(0, well.Price - player.Silver));
                var before = player.Silver;
                world.Tick(Use);
                spent += before - player.Silver;
                throws += world.Events.OfType<WellOfSiriusUsed>().Count();
            }

            gift ??= world.Events.OfType<WellOfSiriusGave>().FirstOrDefault()?.Piece;
        }

        Assert.True(throws > 0, "Nothing thrown.");
        Assert.Equal((report.WellThrows, report.WellSilver, report.WellGift), (throws, spent, gift));
    }

    [Fact]
    public void The_balance_report_counts_the_pieces_of_chests_and_Gorm_as_the_game_gives_them()
    {
        var levelZero = new LevelZero(Templates);
        var both = 0;
        // With the standard values Gorm never has to add a second piece; without treasure chests he does.
        var runs = DefaultLootRuns.Runs(DefaultLootRuns.Seeds).Select(run => (Run: run, Balance: Balance.Default))
            .Concat(LootReport.Run(Templates, NoTreasureChests, 1, 25, withPropsAndWell: false).Select(run => (Run: run, Balance: NoTreasureChests)));
        foreach (var (run, balance) in runs)
        {
            var figures = BalanceReport.Measure(levelZero.Build(run.Seed, balance), balance);

            var fromGorm = run.Pieces.Count(piece => piece.Source == LootReport.Gorm);
            Assert.Equal((double)run.Pieces.Count(piece => piece.Chest is not null), Value(figures, BalanceReport.Equipment, "From chests (expected)"));
            Assert.Equal((double)fromGorm, Value(figures, BalanceReport.Equipment, "From Gorm"));
            both += fromGorm == 2 ? 1 : 0;

            Assert.Equal(
                Value(figures, BalanceReport.Silver, "In breakable props, all broken (expected)"),
                Value(figures, BalanceReport.Silver, "In props in rooms (expected)") + Value(figures, BalanceReport.Silver, "In props in Gorm's hall (expected)"),
                6);
            Assert.Equal(
                Value(figures, BalanceReport.Silver, "Total")
                    + Value(figures, BalanceReport.Silver, "From Gorm (expected)")
                    + Value(figures, BalanceReport.Silver, "In breakable props, all broken (expected)"),
                Value(figures, BalanceReport.Silver, "All sources, all taken (expected)"),
                6);
        }

        Assert.True(both > 0, "Gorm never gave a second piece - the test would prove nothing about it.");
    }

    // With the standard values every chest gives a piece, so the loot plan's set and all chests are the same number. Here
    // Common chests give only where the plan wants them to: the report has to count the plan's chests.
    [Fact]
    public void The_balance_report_leaves_out_the_chests_the_loot_plan_leaves_empty()
    {
        var emptyCommonChests = Balance.Default with
        {
            Chests = Balance.Default.Chests with { EquipmentChance = Balance.Default.Chests.EquipmentChance with { Common = 0f } },
            Loot = Balance.Default.Loot with { PiecesPerLevelMin = 1 },
        };
        var levelZero = new LevelZero(Templates);
        var runs = LootReport.Run(Templates, emptyCommonChests, 1, 25, withPropsAndWell: false);

        foreach (var run in runs)
        {
            var figures = BalanceReport.Measure(levelZero.Build(run.Seed, emptyCommonChests), emptyCommonChests);

            Assert.Equal((double)run.Pieces.Count(piece => piece.Chest is not null), Value(figures, BalanceReport.Equipment, "From chests (expected)"));
        }

        Assert.Contains(runs, run => run.Pieces.Count(piece => piece.Chest is not null) < run.Chests);
    }

    [Fact]
    public void The_balance_report_counts_Gorms_blood_vials_as_the_game_drops_them()
    {
        var levelZero = new LevelZero(Templates);
        foreach (var run in DefaultLootRuns.Runs(10))
        {
            var figures = BalanceReport.Measure(levelZero.Build(run.Seed, Balance.Default), Balance.Default);

            Assert.Equal((double)run.BySource[LootReport.Gorm].Vials, Value(figures, BalanceReport.Healing, "Blood vials from Gorm"));
        }
    }

    // Leaving out props and well (for callers that play many seeds) changes nothing of what comes before them.
    [Fact]
    public void Without_props_and_well_the_loot_report_plays_the_same_run_up_to_Gorm()
    {
        var full = DefaultLootRuns.Runs(10);
        var lean = LootReport.Run(Templates, Balance.Default, 1, 10, withPropsAndWell: false);

        Assert.All(full.Zip(lean), pair =>
        {
            Assert.Equal(pair.First.Pieces, pair.Second.Pieces);
            foreach (var source in new[] { LootReport.Enemies, LootReport.ClearedRooms, LootReport.TreasureChests, LootReport.SecretChests, LootReport.Gorm })
            {
                Assert.Equal(pair.First.BySource[source], pair.Second.BySource[source]);
            }

            Assert.Equal(LootTotals.None, pair.Second.BySource[LootReport.RoomProps]);
            Assert.Equal(LootTotals.None, pair.Second.BySource[LootReport.HallProps]);
            Assert.Equal((0, 0, null), (pair.Second.WellThrows, pair.Second.WellSilver, pair.Second.WellGift));
        });
        Assert.Contains(full, run => run.WellThrows > 0);
    }

    // The table the balancing round reads: each source's silver in its own row.
    [Fact]
    public void The_loot_report_shows_the_silver_of_every_source_in_its_row()
    {
        var text = LootReport.ToMarkdown([HandWithSilver()]);

        Assert.Contains($"| {LootReport.Enemies} | 10 | 10 | 10 | 10.0 |", text);
        Assert.Contains($"| {LootReport.RoomProps} | 20 | 20 | 20 | 20.0 |", text);
        Assert.Contains($"| {LootReport.Gorm} | 100 | 100 | 100 | 100.0 |", text);
        Assert.Contains($"| {LootReport.HallProps} | 3 | 3 | 3 | 3.0 |", text);
        Assert.Contains($"| {LootReport.All} | 133 | 133 | 133 | 133.0 |", text);
    }

    [Fact]
    public void The_loot_report_takes_the_throws_off_the_silver_of_enemies_and_room_props()
    {
        var text = LootReport.ToMarkdown([HandWithSilver()]);

        Assert.Contains("minus what the throws cost: min 5, mean 5.0; runs where it does not pay for every throw: 0 of 1.", text);
    }

    // One run: 10 silver from enemies, 20 from props in rooms, 100 from Gorm, 3 from his hall, 25 spent at the well.
    private static LootRun HandWithSilver()
    {
        var silver = new Dictionary<string, int>
        {
            [LootReport.Enemies] = 10,
            [LootReport.RoomProps] = 20,
            [LootReport.Gorm] = 100,
            [LootReport.HallProps] = 3,
        };
        var bySource = LootReport.Sources.ToDictionary(source => source, source => LootTotals.None with { Silver = silver.GetValueOrDefault(source) });
        return new LootRun(1, bySource, [], 0, 0, HasWell: true, WellThrows: 1, WellSilver: 25);
    }

    // The balance report's silver is an expected value; over many seeds the world's silver has to lie around it.
    [Theory]
    [InlineData(LootReport.Enemies, "From enemies (expected)")]
    [InlineData(LootReport.Gorm, "From Gorm (expected)")]
    [InlineData(LootReport.RoomProps, "In props in rooms (expected)")]
    [InlineData(LootReport.HallProps, "In props in Gorm's hall (expected)")]
    public void The_silver_the_balance_report_expects_from_a_source_is_what_the_seeds_give(string source, string row)
    {
        var levelZero = new LevelZero(Templates);
        var gaps = DefaultLootRuns.Runs(DefaultLootRuns.Seeds)
            .Select(run => run.BySource[source].Silver
                - Value(BalanceReport.Measure(levelZero.Build(run.Seed, Balance.Default), Balance.Default), BalanceReport.Silver, row))
            .ToList();

        var mean = gaps.Average();
        var error = Math.Sqrt(gaps.Sum(gap => (gap - mean) * (gap - mean)) / (gaps.Count - 1) / gaps.Count);
        Assert.InRange(mean, -4.5 * error, 4.5 * error);
    }

    // A piece from the level and one from Sirius' Relief are counted apart, and "either" counts a run once.
    [Fact]
    public void The_loot_report_says_in_how_many_runs_a_piece_is_found_and_where()
    {
        var whip = Equipment.Of(WeaponKind.Whip);
        var none = LootReport.Sources.ToDictionary(source => source, _ => LootTotals.None);
        var runs = new[]
        {
            new LootRun(1, none, [new LootPiece(LootReport.Gorm, whip, null)], 0, 0),
            new LootRun(2, none, [], 0, 0, HasWell: true, WellThrows: 2, WellSilver: 50, WellGift: whip),
            new LootRun(3, none, [new LootPiece(LootReport.Gorm, whip, null)], 0, 0, HasWell: true, WellThrows: 1, WellSilver: 25, WellGift: whip),
            new LootRun(4, none, [], 0, 0),
        };

        var text = LootReport.ToMarkdown(runs);

        Assert.Equal(ItemTier.Legendary, whip.Tier);
        Assert.Contains("| Any Legendary piece | Legendary | 50.0 % | 50.0 % | 75.0 % |", text);
        Assert.Contains($"| {whip.Name} | Legendary | 50.0 % | 50.0 % | 75.0 % |", text);
        Assert.Contains("Runs with one: 2 of 4; mean throws per run 0.75; mean silver spent per run 18.8; runs it gave a piece: 2.", text);
        Assert.Contains("min -50, mean -18.8; runs where it does not pay for every throw: 2 of 4.", text);
    }

    private static double Value(IReadOnlyList<Figure> figures, string group, string name) =>
        figures.Single(figure => figure.Group == group && figure.Name == name).Value;

    // One of the four sides of the thing from which F would use it.
    private static bool StandBefore(GameWorld world, IInteractable thing, Vector3 position, float height, float distance)
    {
        foreach (var step in new[] { Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX })
        {
            world.Player.PlaceAt(position + (step * distance));
            PhotoStudio.Face(world.Player, position + new Vector3(0f, height / 2f, 0f));
            if (ReferenceEquals(world.InteractionTarget(world.Player), thing))
            {
                return true;
            }
        }

        return false;
    }

    // Tries spot after spot round a standing piece until a real blow of the blade breaks it, until none is left.
    private static void BreakEveryPropByBlows(GameWorld world)
    {
        var breakable = world.Props.Where(piece => piece.Prop.Kind.Breaks).ToList();
        for (var round = 0; round < breakable.Count && breakable.Exists(piece => piece.IsStanding); round++)
        {
            foreach (var piece in breakable.Where(piece => piece.IsStanding).ToList())
            {
                BreakByABlow(world, piece);
            }

            RunTicks(world, PlayerInput.None, 2 * Second);
        }

        Assert.All(breakable, piece => Assert.True(
            piece.Condition == PropCondition.Broken,
            $"No blow breaks the {piece.Prop.Kind.Name} at {piece.Prop.Centre}, foot {piece.Prop.Foot}."));
    }

    private static void BreakByABlow(GameWorld world, PropPiece piece)
    {
        var prop = piece.Prop;
        var target = new Vector3(prop.Centre.X, prop.Foot + (prop.Kind.Body.Height / 2f), prop.Centre.Y);
        foreach (var distance in (float[])[1.3f, 1.8f, 1f, 2.2f])
        {
            for (var step = 0; step < 16 && piece.IsStanding; step++)
            {
                var turn = step * MathF.Tau / 16f;
                var spot = new Vector3(prop.Centre.X + (MathF.Sin(turn) * distance), 0f, prop.Centre.Y + (MathF.Cos(turn) * distance));
                if (world.Level.CellAt(spot).IsSolid)
                {
                    continue;
                }

                spot.Y = world.Level.CellAt(spot).FloorHeight;
                if (CharacterCollision.Overlaps(world.Level, spot, BodySizes.Player.Radius))
                {
                    continue;
                }

                world.Player.PlaceAt(spot);
                RunTicks(world, PlayerInput.None, Second / 4);
                PhotoStudio.Face(world.Player, target);
                world.Tick(Blow);
                RunTicks(world, PlayerInput.None, Second);
            }
        }
    }

    // A player takes silver by touching it.
    private static void WalkOverEveryPile(GameWorld world)
    {
        for (var tries = 0; tries < 2000 && world.SilverPiles.Count > 0; tries++)
        {
            world.Player.PlaceAt(world.SilverPiles[0].Position);
            RunTicks(world, PlayerInput.None, 10);
        }

        Assert.Empty(world.SilverPiles);
    }
}
