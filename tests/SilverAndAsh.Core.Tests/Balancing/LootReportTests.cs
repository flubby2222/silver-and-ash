using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Tests.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Balancing;

/// <summary>The loot report (issue #974): it plays the real loot rules of the world, so these tests check it against the real level and the real rules.</summary>
public class LootReportTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // No chest holds equipment: no chances, and (issue #974) no fewest pieces per level that would fill chests up.
    private static readonly Balance NoEquipment = Balance.Default with
    {
        Loot = Balance.Default.Loot with { PiecesPerLevelMin = 0 },
        Chests = Balance.Default.Chests with { EquipmentChance = new ItemTierValues() },
    };

    private static LootRun Hand(int seed, int weapons, int silver) =>
        new(seed, LootReport.Sources.ToDictionary(source => source, source => source == LootReport.Enemies ? new LootTotals(weapons, 0, silver, 0, 0, 0) : LootTotals.None), [], 0, 0);

    [Fact]
    public void Two_runs_with_the_same_seeds_give_the_same_report()
    {
        var first = LootReport.Run(Templates, Balance.Default, 1, 12);
        var second = LootReport.Run(Templates, Balance.Default, 1, 12);

        Assert.Equal(LootReport.ToCsv(first), LootReport.ToCsv(second));
        Assert.Equal(LootReport.ToMarkdown(first), LootReport.ToMarkdown(second));
        Assert.Equal(first.SelectMany(run => run.Pieces), second.SelectMany(run => run.Pieces));
    }

    [Fact]
    public void Another_seed_gives_another_loot()
    {
        var runs = LootReport.Run(Templates, Balance.Default, 1, 12);

        Assert.True(runs.Select(run => run.Total).Distinct().Count() > 6, "Twelve seeds gave nearly the same loot - the seed is not what rolls.");
    }

    [Fact]
    public void Every_chest_of_the_level_is_opened_and_each_piece_found_only_once()
    {
        foreach (var run in LootReport.Run(Templates, Balance.Default, 1, 25))
        {
            var level = new LevelZero(Templates).Build(run.Seed, Balance.Default);
            Assert.Equal(level.Chests!.Count, run.Chests);
            Assert.Equal(run.Chests, run.ChestsOpened);
            Assert.Equal(run.Pieces.Count, run.Pieces.Select(piece => piece.Piece).Distinct().Count());
            Assert.Equal(run.Total.Weapons + run.Total.Items, run.Pieces.Count);
        }
    }

    [Fact]
    public void Weapons_and_items_are_counted_apart_by_what_the_pieces_are()
    {
        var runs = LootReport.Run(Templates, Balance.Default, 1, 25);

        foreach (var run in runs)
        {
            Assert.Equal(run.Pieces.Count(piece => piece.Piece.IsWeapon), run.Total.Weapons);
            Assert.Equal(run.Pieces.Count(piece => !piece.Piece.IsWeapon), run.Total.Items);
        }

        // Both kinds really turned up, so the two lines above cannot hold by both being 0.
        Assert.Contains(runs, run => run.Total.Weapons > 0);
        Assert.Contains(runs, run => run.Total.Items > 0);
    }

    [Fact]
    public void Keys_are_counted_once_each_and_come_from_enemies_and_cleared_rooms()
    {
        // Every enemy is to drop its key, and a room with two keys is to show: the cap of a level (issue #1811, KeyCapTests),
        // which would hide both, is put out of the way here. A crypt warden has a chance of its own, 0.6 by default.
        var enemyKeys = Balance.Default with
        {
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 1f, CryptWardenChance = 1f, MaxAboveLocks = 100 },
        };
        var roomKeys = Balance.Default with { Keys = new KeysBalance { RoomChance = 1f, EnemyChance = 0f, MaxAboveLocks = 100 } };
        var never = Balance.Default with { Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f } };

        foreach (var run in LootReport.Run(Templates, enemyKeys, 1, 6))
        {
            // Every enemy but Gorm drops one - except a variant ghoul and a crossbow skeleton (issue #334: an elite since the
            // verdict of 2026-12-25), whose own chances may be below 1.
            var world = new LevelZero(Templates).NewRun(run.Seed, enemyKeys);
            var enemies = world.Enemies.Where(enemy => !ReferenceEquals(enemy, world.Gorm)).ToList();
            var certain = enemies.Count(enemy => enemy is not CrossbowSkeleton && (enemy is not Ghoul ghoul || ghoul.KeyChance >= 1f));
            Assert.InRange(run.BySource[LootReport.Enemies].Keys, certain, enemies.Count);
            // Rooms without a chance of their own still leave the sure keys of issues #974 and #1490.
            var promised = GuaranteedLootKeyTests.LockedPromisedChests(new LevelZero(Templates).Build(run.Seed, enemyKeys), enemyKeys);
            Assert.Equal(run.TreasureLocks + promised, run.BySource[LootReport.ClearedRooms].Keys);
        }

        foreach (var run in LootReport.Run(Templates, roomKeys, 1, 6))
        {
            // A cleared arena leaves one key (the sure keys of issue #974 are among them); no room leaves two while
            // there are at least as many combat rooms as locks in treasure rooms.
            var rooms = new LevelZero(Templates).NewRun(run.Seed, roomKeys).Rooms.Count(room => room.Kind == RoomKind.Combat);
            Assert.True(run.TreasureLocks <= rooms, "More treasure locks than combat rooms - the upper bound would not hold.");
            Assert.InRange(run.BySource[LootReport.ClearedRooms].Keys, 1, rooms);
        }

        // Without any chance, the cleared rooms leave just the sure keys: one per lock in the treasure rooms (issue #974)
        // and one per locked chest outside them with promised loot (issue #1490).
        Assert.All(LootReport.Run(Templates, never, 1, 6), run => Assert.Equal(
            run.TreasureLocks + GuaranteedLootKeyTests.LockedPromisedChests(new LevelZero(Templates).Build(run.Seed, never), never),
            run.BySource[LootReport.ClearedRooms].Keys));
        Assert.Contains(LootReport.Run(Templates, never, 1, 6), run => run.TreasureLocks > 0);
    }

    [Fact]
    public void Pieces_are_at_least_of_the_tier_of_their_chest_or_Epic_from_Gorm()
    {
        foreach (var piece in LootReport.Run(Templates, Balance.Default, 1, 40).SelectMany(run => run.Pieces))
        {
            if (piece.Chest is { } chest)
            {
                Assert.True(piece.Piece.Tier >= chest.Tier, $"{piece.Piece} from a chest with {chest.Tier} contents is below its tier.");
                // Issue #1306: and never above what its lock allows - no Vampiric from an unlocked chest.
                Assert.True(piece.Piece.Tier <= chest.HighestTier, $"{piece.Piece} from a chest locked {chest.IsLocked} is above {chest.HighestTier}.");
            }
            else
            {
                Assert.Equal(LootReport.Gorm, piece.Source);
                Assert.True(piece.Piece.Tier >= ItemTier.Epic, $"{piece.Piece} from Gorm is below Epic.");
            }
        }
    }

    [Fact]
    public void Without_equipment_chances_the_chests_give_no_silver_and_no_vials_only_the_guaranteed_pieces()
    {
        foreach (var run in LootReport.Run(Templates, NoEquipment, 1, 15))
        {
            var level = new LevelZero(Templates).Build(run.Seed, NoEquipment);
            var chestSilver = new[] { LootReport.TreasureChests, LootReport.SecretChests }.Sum(source => run.BySource[source].Silver);

            // Issue #1304: chests give no silver and no blood vials, whatever the level put in them.
            Assert.Equal(0, chestSilver);
            Assert.Equal(0, new[] { LootReport.TreasureChests, LootReport.SecretChests }.Sum(source => run.BySource[source].Vials));
            // Gorm's piece, and (issue #975, the rule changed this line from 1) one for every chest above Common contents: they
            // hold a piece whatever the chances say; a chest with Common contents and no chance holds none.
            // Issue #1568: with only two treasure chests it happens that none outside the secret room is above Common; then
            // Gorm gives the guaranteed pieces himself, two of them (issue #1042).
            var gorms = level.Chests!.Any(chest => chest.Tier != ItemTier.Common && level.Rooms[chest.Room].Kind != RoomKind.Secret) ? 1 : 2;
            Assert.Equal(gorms + level.Chests!.Count(chest => chest.Tier != ItemTier.Common), run.Total.Weapons + run.Total.Items);

            // Each chest counts for the kind of room it stands in (issue #1568: only treasure and secret rooms have any).
            Assert.Equal(
                level.Chests!.Count(chest => chest.Tier != ItemTier.Common && level.Rooms[chest.Room].Kind == RoomKind.Treasure),
                run.BySource[LootReport.TreasureChests].Weapons + run.BySource[LootReport.TreasureChests].Items);
            Assert.Equal(0, run.BySource[LootReport.TreasureChests].Silver);
            Assert.Equal(0, run.BySource[LootReport.SecretChests].Silver);
        }
    }

    [Fact]
    public void Silver_from_enemies_follows_the_balance_with_the_real_drop_rules()
    {
        var sure = Balance.Default with
        {
            Silver = new SilverBalance { GhoulChance = 1f, GhoulMin = 3, GhoulMax = 3, BatChance = 0f, BatMin = 1, BatMax = 1 },
        };

        foreach (var run in LootReport.Run(Templates, sure, 1, 10))
        {
            var level = new LevelZero(Templates).Build(run.Seed, sure);
            // Issue #1304: the crypt wardens always drop silver as well (their own range), among the enemies.
            var wardens = level.Level.WardenPositions.Count;
            Assert.InRange(
                run.BySource[LootReport.Enemies].Silver,
                (3 * level.Level.GhoulPositions.Count) + (wardens * sure.Silver.CryptWardenMin),
                (3 * level.Level.GhoulPositions.Count) + (wardens * sure.Silver.CryptWardenMax));
        }

        Assert.All(
            LootReport.Run(Templates, Balance.Default with { Silver = new SilverBalance { GhoulChance = 0f, BatChance = 0f, CryptWardenMin = 0, CryptWardenMax = 0 } }, 1, 10),
            run => Assert.Equal(0, run.BySource[LootReport.Enemies].Silver));
    }

    [Fact]
    public void Gorm_gives_his_piece_and_his_silver_and_the_enemies_none_of_it()
    {
        var run = LootReport.Run(Templates, Balance.Default, 7, 7).Single();

        Assert.Equal(1, run.BySource[LootReport.Gorm].Weapons + run.BySource[LootReport.Gorm].Items);
        Assert.InRange(run.BySource[LootReport.Gorm].Silver, Balance.Default.Gorm.SilverMin, Balance.Default.Gorm.SilverMax + Balance.Default.Gorm.ExtraSilver);
        Assert.Equal(0, run.BySource[LootReport.Enemies].Weapons + run.BySource[LootReport.Enemies].Items);
    }

    [Fact]
    public void Summary_gives_minimum_median_maximum_mean_and_the_share_of_runs_with_nothing()
    {
        var odd = LootReport.Summarize([Hand(1, 0, 10), Hand(2, 2, 40), Hand(3, 1, 20)]);
        var silver = odd.Single(row => row.Source == LootReport.Enemies && row.Metric == "Silver");
        var weapons = odd.Single(row => row.Source == LootReport.All && row.Metric == "Weapons");

        Assert.Equal((10, 20.0, 40), (silver.Min, silver.Median, silver.Max));
        Assert.Equal(70.0 / 3, silver.Mean, 6);
        Assert.Equal(1.0, weapons.Median);
        Assert.Equal(1.0 / 3, weapons.ZeroShare, 6);

        // Silver 10, 20, 40: mean 70/3, variance (13.33^2 + 3.33^2 + 16.67^2) / 3 = 155.56.
        Assert.Equal(Math.Sqrt(155.5555555556), silver.StdDev, 6);
        Assert.Equal(silver.StdDev / silver.Mean, silver.Variation, 9);
        Assert.Equal(0.0, LootReport.Summarize([Hand(1, 0, 0)]).First().Variation);

        var even = LootReport.Summarize([Hand(1, 0, 10), Hand(2, 0, 20), Hand(3, 0, 30), Hand(4, 0, 100)])
            .Single(row => row.Source == LootReport.Enemies && row.Metric == "Silver");
        Assert.Equal(25.0, even.Median);
        Assert.Empty(LootReport.Summarize([]));
    }

    [Fact]
    public void Csv_has_a_line_for_every_seed_and_source()
    {
        var csv = LootReport.ToCsv([Hand(5, 1, 10), Hand(6, 0, 20)]);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(1 + (2 * (LootReport.Sources.Count + 1)), lines.Length);
        Assert.Equal("seed,source,weapons,items,silver,blood_vials,ammunition,keys", lines[0]);
        Assert.Contains("5,Enemies,1,0,10,0,0,0", lines);
        Assert.Contains("6,All together,0,0,20,0,0,0", lines);
    }

    [Fact]
    public void Seeds_must_run_forwards()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LootReport.Run(Templates, Balance.Default, 5, 4));
    }
}
