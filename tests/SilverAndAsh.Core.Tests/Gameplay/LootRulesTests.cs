using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The loot rules of a level, decided by the human on 2026-12-09 (issue #974): at least one weapon, a corridor of pieces
/// per level, Gorm's piece by a fixed pattern, and keys for the locks in the treasure rooms. The rules for whole runs
/// are checked on real runs of level 0 (the loot report plays them with the world's own rules); the plan on its own
/// with small hand-made lists.
/// </summary>
public class LootRulesTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    /// <summary>Real runs of level 0: every enemy beaten, every chest opened, Gorm last (see <see cref="LootReport"/>).</summary>
    private static readonly Lazy<IReadOnlyList<LootRun>> Runs = new(() => LootReport.Run(Templates, Balance.Default, 1, 60));

    private static LootBalance Loot => Balance.Default.Loot;

    private static PlacedRoom Room(int index, RoomKind kind) => new(index, kind, "test", 0, 0, 1, 1, 0, [], [], []);

    private static ChestPlan Chest(int room, ChestTier tier, bool locked = false) => new(0, 0, room, tier, locked, false);

    /// <summary>Every chest tier holds equipment with <paramref name="chance"/>.</summary>
    private static Balance Chances(float chance)
    {
        var chests = Balance.Default.Chests;
        return Balance.Default with
        {
            Chests = chests with
            {
                Beggar = chests.Beggar with { EquipmentChance = chance },
                Guard = chests.Guard with { EquipmentChance = chance },
                King = chests.King with { EquipmentChance = chance },
                Vampire = chests.Vampire with { EquipmentChance = chance },
            },
        };
    }

    // Rooms 0 .. 5: start, combat, combat, treasure, secret, boss.
    private static readonly IReadOnlyList<PlacedRoom> Rooms =
    [
        Room(0, RoomKind.Start), Room(1, RoomKind.Combat), Room(2, RoomKind.Combat),
        Room(3, RoomKind.Treasure), Room(4, RoomKind.Secret), Room(5, RoomKind.Boss),
    ];

    // More chests than the most pieces, of all tiers, in all rooms that hold chests.
    private static readonly IReadOnlyList<ChestPlan> ManyChests =
    [
        Chest(1, ChestTier.Beggar), Chest(1, ChestTier.Guard), Chest(2, ChestTier.King), Chest(2, ChestTier.Beggar),
        Chest(3, ChestTier.King), Chest(3, ChestTier.Vampire), Chest(4, ChestTier.Vampire), Chest(2, ChestTier.Guard),
    ];

    [Fact]
    public void Every_run_finds_at_least_one_weapon()
    {
        Assert.All(Runs.Value, run => Assert.True(run.Total.Weapons >= 1, $"Seed {run.Seed} found no weapon."));
    }

    [Fact]
    public void Every_run_finds_pieces_within_the_corridor()
    {
        Assert.All(Runs.Value, run =>
            Assert.InRange(run.Total.Weapons + run.Total.Items, Loot.PiecesPerLevelMin, Loot.PiecesPerLevelMax));

        // All chests were opened, so the corridor is what the plan holds - not what the measurement missed.
        Assert.All(Runs.Value, run => Assert.Equal(run.Chests, run.ChestsOpened));
    }

    [Fact]
    public void Gorm_gives_a_weapon_if_none_dropped_before_him_else_an_item()
    {
        var withWeaponBefore = 0;
        var usedUp = 0;
        foreach (var run in Runs.Value)
        {
            var before = run.Pieces.Where(piece => piece.Source != LootReport.Gorm).Select(piece => piece.Piece).ToList();
            // A weapon from a secret room does not count: the guarantee of #1042 wants one that can be had outside it.
            var weaponsBefore = run.Pieces.Count(piece => piece.Source != LootReport.Gorm && piece.Source != LootReport.SecretChests && piece.Piece.IsWeapon);
            var gorms = Assert.Single(run.Pieces, piece => piece.Source == LootReport.Gorm).Piece;
            withWeaponBefore += weaponsBefore > 0 ? 1 : 0;
            if (gorms.IsWeapon == (weaponsBefore == 0))
            {
                continue;
            }

            // The one way out (the pool's rule): every piece of the wanted kind in his tier already dropped before him.
            var wanted = Equipment.All.Where(piece => piece.Tier == gorms.Tier && piece.IsWeapon == (weaponsBefore == 0));
            // (Epic has only two items, so this happens in some runs - a collision of rules 2 and 3, see docs/balancing.md.)
            Assert.True(wanted.All(before.Contains), $"Seed {run.Seed}: {weaponsBefore} weapons before Gorm, he gave {gorms}.");
            usedUp++;
        }

        // Both ways really came up, and the usual way more often than the way out.
        Assert.InRange(withWeaponBefore, 1, Runs.Value.Count - 1);
        Assert.True(usedUp < withWeaponBefore - usedUp, $"{usedUp} of {withWeaponBefore} runs with a weapon before Gorm had his tier's items used up.");
    }

    [Fact]
    public void Good_chests_are_capped_so_that_the_corridor_holds_over_seeds_1_to_200()
    {
        // Issue #975: fewer and fewer good chests instead of empty ones - at most GoodChestsMax stand in a level, and
        // every level (chests and Gorm together) holds 2 to 4 pieces, as long as the pool reaches.
        var levelZero = new LevelZero(Templates);
        var chestCounts = new List<int>();
        for (var seed = 1; seed <= 200; seed++)
        {
            var world = levelZero.NewRun(seed, Balance.Default);
            var good = world.Chests.Count(chest => chest.Tier != ChestTier.Beggar);
            Assert.True(good <= Balance.Default.Chests.GoodChestsMax, $"Seed {seed}: {good} good chests.");
            chestCounts.Add(world.Chests.Count);
            var pieces = LootReport.Measure(world);
            Assert.InRange(pieces.Total.Weapons + pieces.Total.Items, Loot.PiecesPerLevelMin, Loot.PiecesPerLevelMax);
        }

        Assert.True(chestCounts.Max() > chestCounts.Min(), "Every level has the same number of chests - the test would prove little.");
    }

    [Fact]
    public void Every_chest_but_a_Beggars_Chest_gives_a_piece_as_long_as_the_pool_reaches()
    {
        var levelZero = new LevelZero(Templates);
        var nonBeggarChests = 0;
        var beggarChestsWithout = 0;
        for (var seed = 1; seed <= 200; seed++)
        {
            var world = levelZero.NewRun(seed, Balance.Default);
            var run = LootReport.Measure(world);
            Assert.Equal(run.Chests, run.ChestsOpened);

            foreach (var tier in new[] { ChestTier.Guard, ChestTier.King, ChestTier.Vampire })
            {
                var chests = world.Chests.Count(chest => chest.Tier == tier);
                var given = run.Pieces.Count(piece => piece.Chest == tier);
                nonBeggarChests += chests;
                if (given < chests)
                {
                    // The one way out: nothing of this tier or above is left in the pool - it gave silver instead.
                    Assert.DoesNotContain(world.LootPool.Left, piece => piece.Tier >= tier.LootTier());
                }
            }

            beggarChestsWithout += world.Chests.Count(chest => chest.Tier == ChestTier.Beggar)
                - run.Pieces.Count(piece => piece.Chest == ChestTier.Beggar);
        }

        Assert.True(nonBeggarChests > 200, "Hardly any chests above the Beggar's - the test would prove nothing.");
        Assert.True(beggarChestsWithout > 0, "Every Beggar's Chest gave a piece - the Beggar's Chest must stay as it was.");
    }

    [Fact]
    public void A_lone_chest_above_the_Beggars_holds_a_piece_even_if_the_plan_rolled_none_and_the_most_is_reached()
    {
        var none = NoChanceNoCorridor();
        foreach (var tier in new[] { ChestTier.Guard, ChestTier.King, ChestTier.Vampire })
        {
            IReadOnlyList<ChestPlan> chests = [Chest(1, tier)];
            Assert.Empty(LootPlan.ChestsWithEquipment(1, chests, Rooms, withBoss: false, none));
            Assert.Equal([0], LootPlan.ChestsGivingEquipment(1, chests, Rooms, withBoss: false, none));
        }
    }

    [Fact]
    public void Above_the_most_every_chest_above_the_Beggars_still_holds_a_piece_and_a_Beggars_Chest_stays_as_it_was()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var rolled = LootPlan.ChestsWithEquipment(seed, ManyChests, Rooms, withBoss: true, Chances(1f));
            var given = LootPlan.ChestsGivingEquipment(seed, ManyChests, Rooms, withBoss: true, Chances(1f));

            var above = Enumerable.Range(0, ManyChests.Count).Where(index => ManyChests[index].Tier != ChestTier.Beggar).ToList();
            Assert.All(above, index => Assert.Contains(index, given));
            // A Beggar's Chest holds a piece exactly if the plan of before gave it one.
            var beggars = Enumerable.Range(0, ManyChests.Count).Where(index => ManyChests[index].Tier == ChestTier.Beggar);
            Assert.All(beggars, index => Assert.Equal(rolled.Contains(index), given.Contains(index)));
        }
    }

    /// <summary>No chest rolls equipment, and the corridor asks for none: the plan of before gives nothing.</summary>
    private static Balance NoChanceNoCorridor() =>
        Chances(0f) with { Loot = Loot with { PiecesPerLevelMin = 0, PiecesPerLevelMax = 0 } };

    [Fact]
    public void Every_run_drops_keys_for_all_locks_in_the_treasure_rooms()
    {
        Assert.All(Runs.Value, run => Assert.True(run.Total.Keys >= run.TreasureLocks, $"Seed {run.Seed}: {run.Total.Keys} keys for {run.TreasureLocks} locks."));
        Assert.Contains(Runs.Value, run => run.TreasureLocks > 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Too_many_rolled_pieces_leave_out_the_chests_of_the_lowest_tiers(bool withBoss)
    {
        var most = Loot.PiecesPerLevelMax - (withBoss ? 1 : 0);
        Assert.True(ManyChests.Count > most, "Not more chests than the most pieces - the test would prove nothing.");

        for (var seed = 0; seed < 20; seed++)
        {
            var with = LootPlan.ChestsWithEquipment(seed, ManyChests, Rooms, withBoss, Chances(1f));

            Assert.Equal(most, with.Count);
            var lowestKept = with.Min(index => ManyChests[index].Tier);
            var highestLeftOut = Enumerable.Range(0, ManyChests.Count).Where(index => !with.Contains(index)).Max(index => ManyChests[index].Tier);
            Assert.True(lowestKept >= highestLeftOut, $"Seed {seed}: a {highestLeftOut} chest was left out, a {lowestKept} kept.");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Too_few_rolled_pieces_fill_chests_outside_secret_rooms_the_highest_tiers_first(bool withBoss)
    {
        var fewest = Loot.PiecesPerLevelMin - (withBoss ? 1 : 0);
        var outside = Enumerable.Range(0, ManyChests.Count).Where(index => Rooms[ManyChests[index].Room].Kind != RoomKind.Secret).ToList();
        Assert.True(fewest > 0 && outside.Count >= fewest, "The test needs a fewest above 0 and enough chests outside secret rooms.");

        for (var seed = 0; seed < 20; seed++)
        {
            var with = LootPlan.ChestsWithEquipment(seed, ManyChests, Rooms, withBoss, Chances(0f));

            Assert.Equal(fewest, with.Count);
            Assert.All(with, index => Assert.NotEqual(RoomKind.Secret, Rooms[ManyChests[index].Room].Kind));
            var lowestFilled = with.Min(index => ManyChests[index].Tier);
            var highestEmpty = outside.Where(index => !with.Contains(index)).Max(index => ManyChests[index].Tier);
            Assert.True(lowestFilled >= highestEmpty, $"Seed {seed}: a {highestEmpty} chest stayed empty, a {lowestFilled} was filled.");
        }
    }

    [Fact]
    public void Chests_in_secret_rooms_are_filled_if_there_are_no_others()
    {
        IReadOnlyList<ChestPlan> secret = [Chest(4, ChestTier.Guard), Chest(4, ChestTier.Beggar), Chest(4, ChestTier.King)];

        var with = LootPlan.ChestsWithEquipment(1, secret, Rooms, withBoss: false, Chances(0f));

        Assert.Equal(Math.Min(Loot.PiecesPerLevelMin, secret.Count), with.Count);
    }

    [Fact]
    public void Fewer_chests_than_the_fewest_pieces_all_hold_one()
    {
        var balance = Chances(0f) with { Loot = Loot with { PiecesPerLevelMin = ManyChests.Count + 5, PiecesPerLevelMax = ManyChests.Count + 5 } };

        var with = LootPlan.ChestsWithEquipment(1, ManyChests, Rooms, withBoss: true, balance);

        Assert.Equal(Enumerable.Range(0, ManyChests.Count), with.Order());
        Assert.Empty(LootPlan.ChestsWithEquipment(1, [], Rooms, withBoss: true, balance));
    }

    [Fact]
    public void Inside_the_corridor_every_chest_keeps_what_it_rolled()
    {
        // Three chests and Gorm: a roll of 1 or 2 pieces in the chests lies inside the corridor and is not touched.
        IReadOnlyList<ChestPlan> three = [Chest(1, ChestTier.Guard), Chest(2, ChestTier.Guard), Chest(3, ChestTier.King)];
        var wide = Balance.Default with { Loot = Loot with { PiecesPerLevelMin = 0, PiecesPerLevelMax = int.MaxValue } };

        var inside = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var rolled = LootPlan.ChestsWithEquipment(seed, three, Rooms, withBoss: true, wide);
            var pieces = rolled.Count + 1;
            if (pieces < Loot.PiecesPerLevelMin || pieces > Loot.PiecesPerLevelMax)
            {
                continue;
            }

            inside++;
            Assert.Equal(rolled.Order(), LootPlan.ChestsWithEquipment(seed, three, Rooms, withBoss: true, Balance.Default).Order());
        }

        Assert.True(inside > 20, "Hardly any roll lay inside the corridor - the test would prove nothing.");
    }

    [Fact]
    public void The_locks_in_treasure_rooms_are_their_locked_doors_and_locked_chests()
    {
        IReadOnlyList<LevelDoor> doors =
        [
            new(0, 0, 3, 2, RoomSide.North, DoorKind.Locked),
            new(0, 0, 1, 0, RoomSide.North),
            new(0, 0, 4, 1, RoomSide.North, DoorKind.Cracked),
        ];
        IReadOnlyList<ChestPlan> chests =
        [
            Chest(3, ChestTier.King, locked: true), Chest(3, ChestTier.Vampire, locked: true), Chest(3, ChestTier.Guard),
            Chest(4, ChestTier.Guard, locked: true), Chest(1, ChestTier.King, locked: true),
        ];

        Assert.Equal(3, LootPlan.TreasureLocks(chests, Rooms, doors));
        Assert.Equal(0, LootPlan.TreasureLocks([Chest(4, ChestTier.Guard, locked: true)], Rooms, []));
    }

    [Fact]
    public void Every_lock_in_a_treasure_room_has_a_sure_key_in_a_combat_room()
    {
        IReadOnlyList<LevelDoor> doors = [new(0, 0, 3, 2, RoomSide.North, DoorKind.Locked)];
        IReadOnlyList<ChestPlan> chests = [Chest(3, ChestTier.King, locked: true), Chest(3, ChestTier.Vampire, locked: true)];
        var locks = LootPlan.TreasureLocks(chests, Rooms, doors);
        var combat = Rooms.Count(room => room.Kind == RoomKind.Combat);

        var rooms = new HashSet<int>();
        for (var seed = 0; seed < 20; seed++)
        {
            var keys = LootPlan.GuaranteedKeys(seed, chests, Rooms, doors);

            Assert.Equal(locks, keys.Values.Sum());
            Assert.All(keys, key => Assert.Equal(RoomKind.Combat, Rooms[key.Key].Kind));
            Assert.All(keys.Values, count => Assert.InRange(count, 1, (locks + combat - 1) / combat));
            rooms.UnionWith(keys.Keys);
        }

        // More locks than combat rooms: every combat room gets one, whatever the order (the order is checked below).
        Assert.Equal(combat, rooms.Count);
    }

    [Fact]
    public void With_fewer_locks_than_combat_rooms_chance_picks_the_rooms_of_the_sure_keys()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(3, ChestTier.King, locked: true)];
        var combat = Rooms.Where(room => room.Kind == RoomKind.Combat).Select(room => room.Index).ToList();
        Assert.True(LootPlan.TreasureLocks(chests, Rooms, []) < combat.Count, "Not fewer locks than combat rooms - the test would prove nothing.");

        var picked = new HashSet<int>();
        for (var seed = 0; seed < 20; seed++)
        {
            picked.UnionWith(LootPlan.GuaranteedKeys(seed, chests, Rooms, []).Keys);
        }

        // Over the seeds every combat room comes up, not always the one with the lowest number.
        Assert.Equal(combat.Order(), picked.Order());
    }

    [Fact]
    public void Too_many_rolled_pieces_leave_out_a_chest_of_the_lowest_tier_by_chance()
    {
        // Two Beggar's Chests and enough higher ones: exactly one Beggar's Chest has to go.
        IReadOnlyList<ChestPlan> chests = [Chest(1, ChestTier.Beggar), Chest(2, ChestTier.Beggar), Chest(1, ChestTier.King), Chest(2, ChestTier.King)];
        var most = Loot.PiecesPerLevelMax - 1;
        Assert.True(chests.Count - most == 1, "Not exactly one chest too many - the test would prove nothing.");

        var leftOut = new HashSet<int>();
        for (var seed = 0; seed < 20; seed++)
        {
            var with = LootPlan.ChestsWithEquipment(seed, chests, Rooms, withBoss: true, Chances(1f));
            leftOut.Add(Assert.Single(Enumerable.Range(0, chests.Count), index => !with.Contains(index)));
        }

        // Within the tier the order is chance: over the seeds both Beggar's Chests are left out at times.
        Assert.Equal([0, 1], leftOut.Order());
    }

    [Fact]
    public void Without_locks_or_without_combat_rooms_no_key_is_sure()
    {
        IReadOnlyList<LevelDoor> doors = [new(0, 0, 3, 2, RoomSide.North, DoorKind.Locked)];
        IReadOnlyList<ChestPlan> locked = [Chest(3, ChestTier.King, locked: true)];
        IReadOnlyList<PlacedRoom> noCombat = [Room(0, RoomKind.Start), Room(1, RoomKind.Corridor), Room(2, RoomKind.Corridor), Room(3, RoomKind.Treasure)];

        Assert.Empty(LootPlan.GuaranteedKeys(1, [Chest(3, ChestTier.King)], Rooms, []));
        Assert.Empty(LootPlan.GuaranteedKeys(1, locked, noCombat, doors));
    }

    [Fact]
    public void More_locks_than_combat_rooms_give_a_room_several_sure_keys()
    {
        IReadOnlyList<PlacedRoom> one = [Room(0, RoomKind.Start), Room(1, RoomKind.Combat), Room(2, RoomKind.Treasure)];
        IReadOnlyList<ChestPlan> chests = [Chest(2, ChestTier.King, locked: true), Chest(2, ChestTier.Guard, locked: true)];
        IReadOnlyList<LevelDoor> doors = [new(0, 0, 2, 1, RoomSide.North, DoorKind.Locked)];

        var keys = LootPlan.GuaranteedKeys(1, chests, one, doors);

        Assert.Equal(new Dictionary<int, int> { [1] = 3 }, keys);
    }

    [Fact]
    public void A_given_kind_is_drawn_and_the_draw_uses_the_same_rolls_as_a_rolled_one()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var weapon = new LootPool(seed, Loot);
            var item = new LootPool(seed, Loot);
            var rolled = new LootPool(seed, Loot);

            Assert.True(weapon.Draw(ItemTier.Common, item: false)!.IsWeapon);
            Assert.False(item.Draw(ItemTier.Common, item: true)!.IsWeapon);
            rolled.Draw(ItemTier.Common);

            // The next draw of another tier is the same in all three pools: none used a number more or less.
            var next = rolled.Draw(ItemTier.Vampiric);
            Assert.Equal(next, weapon.Draw(ItemTier.Vampiric));
            Assert.Equal(next, item.Draw(ItemTier.Vampiric));
        }
    }
}
