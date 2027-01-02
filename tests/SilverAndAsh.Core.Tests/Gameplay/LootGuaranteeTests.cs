using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The loot guarantee of a level (issue #1042, wish of the human): at least one weapon and one item that can be had
/// without a secret room, and still the corridor of pieces per level. The whole runs are checked on real runs of level 0
/// over 200 seeds (the loot report plays them with the world's own rules); the plan and the pool on their own.
/// </summary>
public class LootGuaranteeTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly Lazy<IReadOnlyList<LootRun>> Runs = new(() => DefaultLootRuns.Runs(200));

    private static LootBalance Loot => Balance.Default.Loot;

    private static PlacedRoom Room(int index, RoomKind kind) => new(index, kind, "test", 0, 0, 1, 1, 0, [], [], []);

    private static ChestPlan Chest(int room, ItemTier tier) => new(0, 0, room, tier, false, false);

    // Rooms 0 .. 4: start, combat, treasure, secret, boss.
    private static readonly IReadOnlyList<PlacedRoom> Rooms =
        [Room(0, RoomKind.Start), Room(1, RoomKind.Combat), Room(2, RoomKind.Treasure), Room(3, RoomKind.Secret), Room(4, RoomKind.Boss)];

    private static IReadOnlySet<int> All(IReadOnlyList<ChestPlan> chests) => Enumerable.Range(0, chests.Count).ToHashSet();

    [Fact]
    public void Every_level_gives_a_weapon_and_an_item_without_a_secret_room()
    {
        Assert.Equal(200, Runs.Value.Count);
        Assert.All(Runs.Value, run =>
        {
            var open = run.Pieces.Where(piece => piece.Source != LootReport.SecretChests).ToList();
            Assert.True(open.Any(piece => piece.Piece.IsWeapon), $"Seed {run.Seed}: no weapon outside the secret rooms.");
            Assert.True(open.Any(piece => !piece.Piece.IsWeapon), $"Seed {run.Seed}: no item outside the secret rooms.");
        });
    }

    // Seeds whose level has no chest giving equipment outside the secret rooms (issue #1042). The seeds the reviews of
    // PR #1136 named (209, 528, 529, 648) lost that shape when the chests lost their silver and vial rolls (#1304), the
    // next ones (240, 258, 295, 388) when the chests became one kind with chances by place and lock (#1306).
    private static readonly int[] NamedSeeds = [184, 199, 328, 409];

    [Fact]
    public void Every_level_of_the_seeds_1_to_1000_and_the_named_ones_gives_a_weapon_and_an_item_without_a_secret_room()
    {
        // The first seeds are the shared ones (issue #1620), the rest are played here.
        var runs = DefaultLootRuns.Runs(DefaultLootRuns.Seeds)
            .Concat(LootReport.Run(Templates, Balance.Default, DefaultLootRuns.Seeds + 1, 1000, withPropsAndWell: false))
            .Concat(NamedSeeds.SelectMany(seed => LootReport.Run(Templates, Balance.Default, seed, seed, withPropsAndWell: false)))
            .ToList();

        Assert.Equal(1000 + NamedSeeds.Length, runs.Count);
        Assert.All(runs, run =>
        {
            var open = run.Pieces.Where(piece => piece.Source != LootReport.SecretChests).ToList();
            Assert.True(open.Any(piece => piece.Piece.IsWeapon), $"Seed {run.Seed}: no weapon outside the secret rooms.");
            Assert.True(open.Any(piece => !piece.Piece.IsWeapon), $"Seed {run.Seed}: no item outside the secret rooms.");
            Assert.InRange(run.Pieces.Count, Loot.PiecesPerLevelMin, Loot.PiecesPerLevelMax);
        });
    }

    [Fact]
    public void Where_no_chest_outside_the_secret_rooms_gives_equipment_Gorm_gives_both_kinds_in_a_real_run()
    {
        // Issue #1568: the standard treasure chests always give, so such a level has no treasure chest at all.
        var noTreasureChests = Balance.Default with
        {
            Chests = Balance.Default.Chests with { TreasureChestsMin = 0, TreasureChestsMax = 0 },
        };
        foreach (var seed in NamedSeeds)
        {
            var run = LootReport.Run(Templates, noTreasureChests, seed, seed, withPropsAndWell: false).Single();

            var fromGorm = run.Pieces.Where(piece => piece.Source == LootReport.Gorm).ToList();
            Assert.Equal(2, fromGorm.Count);
            Assert.Contains(fromGorm, piece => piece.Piece.IsWeapon);
            Assert.Contains(fromGorm, piece => !piece.Piece.IsWeapon);
        }
    }

    [Fact]
    public void Without_a_chest_outside_secret_rooms_giving_equipment_Gorm_must_give_both_kinds_one_each()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Common), Chest(3, ItemTier.Epic)];
        var giving = new HashSet<int> { 1 };

        var sawWeaponFirst = false;
        var sawItemFirst = false;
        for (var seed = 0; seed < 50; seed++)
        {
            var guarantee = LootPlan.Guarantee(seed, chests, Rooms, giving, Balance.Default);

            Assert.Empty(guarantee.ChestKinds);
            Assert.NotNull(guarantee.GormItem);
            Assert.Equal(!guarantee.GormItem, guarantee.GormSecondItem);
            sawWeaponFirst |= guarantee.GormItem == false;
            sawItemFirst |= guarantee.GormItem == true;
        }

        Assert.True(sawWeaponFirst && sawItemFirst);
    }

    [Fact]
    public void The_guarantee_keeps_the_corridor_of_pieces_per_level()
    {
        Assert.All(Runs.Value, run =>
        {
            Assert.InRange(run.Pieces.Count, Loot.PiecesPerLevelMin, Loot.PiecesPerLevelMax);
            Assert.Equal(run.Chests, run.ChestsOpened);
        });
    }

    [Fact]
    public void The_same_seed_gives_the_same_loot()
    {
        var again = LootReport.Run(Templates, Balance.Default, 1, 60, withPropsAndWell: false);

        Assert.Equal(Runs.Value.Take(60).SelectMany(run => run.Pieces), again.SelectMany(run => run.Pieces));
    }

    [Fact]
    public void The_plan_names_one_chest_for_a_weapon_and_one_for_an_item_outside_secret_rooms()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Common), Chest(2, ItemTier.Epic), Chest(3, ItemTier.Vampiric), Chest(1, ItemTier.Rare)];

        for (var seed = 0; seed < 50; seed++)
        {
            var guarantee = LootPlan.Guarantee(seed, chests, Rooms, All(chests), Balance.Default);

            Assert.Equal(Loot.GuaranteedWeapons, guarantee.ChestKinds.Count(pair => !pair.Value));
            Assert.Equal(Loot.GuaranteedItems, guarantee.ChestKinds.Count(pair => pair.Value));
            Assert.DoesNotContain(2, guarantee.ChestKinds.Keys);
            Assert.Null(guarantee.GormItem);
        }
    }

    [Fact]
    public void The_plan_gives_each_kind_to_each_chest_now_and_then()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Rare), Chest(2, ItemTier.Rare)];

        var firstIsWeapon = Enumerable.Range(0, 100)
            .Select(seed => LootPlan.Guarantee(seed, chests, Rooms, All(chests), Balance.Default).ChestKinds[0])
            .ToList();

        Assert.Contains(false, firstIsWeapon);
        Assert.Contains(true, firstIsWeapon);
    }

    [Fact]
    public void One_chest_outside_secret_rooms_gives_one_kind_and_Gorm_the_other()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Rare), Chest(3, ItemTier.Epic)];

        var sawWeaponChest = false;
        var sawItemChest = false;
        for (var seed = 0; seed < 50; seed++)
        {
            var guarantee = LootPlan.Guarantee(seed, chests, Rooms, All(chests), Balance.Default);

            var kind = Assert.Single(guarantee.ChestKinds);
            Assert.Equal(0, kind.Key);
            Assert.Equal(!kind.Value, guarantee.GormItem);
            sawWeaponChest |= !kind.Value;
            sawItemChest |= kind.Value;
        }

        Assert.True(sawWeaponChest && sawItemChest, "Over 50 seeds the one chest should give both kinds.");
    }

    [Fact]
    public void Without_chests_outside_secret_rooms_the_plan_names_none_and_leaves_both_kinds_to_Gorm_and_the_pool()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(3, ItemTier.Epic)];

        var guarantee = LootPlan.Guarantee(1, chests, Rooms, All(chests), Balance.Default);

        Assert.Empty(guarantee.ChestKinds);
        Assert.NotNull(guarantee.GormItem);
        Assert.Empty(LootPlan.Guarantee(1, [], Rooms, new HashSet<int>(), Balance.Default).ChestKinds);
    }

    [Fact]
    public void A_chest_that_gives_no_equipment_is_never_named()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Common), Chest(1, ItemTier.Rare)];

        var guarantee = LootPlan.Guarantee(1, chests, Rooms, new HashSet<int> { 1 }, Balance.Default);

        Assert.Equal([1], guarantee.ChestKinds.Keys);
    }

    [Fact]
    public void With_both_counts_at_0_there_is_no_guarantee()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Rare), Chest(2, ItemTier.Epic)];
        var off = Balance.Default with { Loot = Loot with { GuaranteedWeapons = 0, GuaranteedItems = 0 } };

        var guarantee = LootPlan.Guarantee(1, chests, Rooms, All(chests), off);

        Assert.Empty(guarantee.ChestKinds);
        Assert.Null(guarantee.GormItem);
    }

    [Fact]
    public void The_plan_is_the_same_for_the_same_seed()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, ItemTier.Rare), Chest(2, ItemTier.Epic), Chest(1, ItemTier.Common)];

        var first = LootPlan.Guarantee(7, chests, Rooms, All(chests), Balance.Default);
        var second = LootPlan.Guarantee(7, chests, Rooms, All(chests), Balance.Default);

        Assert.Equal(first.ChestKinds.OrderBy(pair => pair.Key), second.ChestKinds.OrderBy(pair => pair.Key));
    }

    [Fact]
    public void An_exact_draw_looks_through_the_higher_tiers_for_the_kind_before_it_takes_the_other()
    {
        var pool = new LootPool(1, Loot with { HigherTierChance = 0f });
        foreach (var weapon in pool.Left.Where(piece => piece.IsWeapon && piece.Tier == ItemTier.Common).ToList())
        {
            pool.Take(weapon);
        }

        var exact = new LootPool(1, Loot with { HigherTierChance = 0f });
        foreach (var weapon in exact.Left.Where(piece => piece.IsWeapon && piece.Tier == ItemTier.Common).ToList())
        {
            exact.Take(weapon);
        }

        Assert.False(pool.Draw(ItemTier.Common, item: false)!.IsWeapon);
        var drawn = exact.Draw(ItemTier.Common, item: false, exact: true);
        Assert.True(drawn!.IsWeapon);
        Assert.True(drawn.Tier > ItemTier.Common);
    }

    [Fact]
    public void An_exact_draw_with_no_piece_of_the_kind_left_takes_the_other_kind_and_with_nothing_left_none()
    {
        var pool = new LootPool(1, Loot);
        foreach (var weapon in pool.Left.Where(piece => piece.IsWeapon).ToList())
        {
            pool.Take(weapon);
        }

        var item = pool.Draw(ItemTier.Common, item: false, exact: true);
        Assert.NotNull(item);
        Assert.False(item.IsWeapon);

        foreach (var left in pool.Left.ToList())
        {
            pool.Take(left);
        }

        Assert.Null(pool.Draw(ItemTier.Common, item: false, exact: true));
    }
}
