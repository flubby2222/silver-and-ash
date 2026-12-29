using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

public class ChestPlacementTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // Built once: generating levels is the slow part. Enemies are placed first, as in the game.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() => Enumerable.Range(0, 200)
        .Select(seed => EnemyPlacement.Populate(LevelGenerator.Generate(Templates, seed, Balance.Default.Layout), Balance.Default.Difficulty))
        .ToArray());

    // The standard without its limit on chests above Common (issue #975): the tests here look at how a chest is placed
    // and rolled; the limit has its own tests (Good_chests_are_capped_...).
    private static readonly ChestsBalance Standard = Balance.Default.Chests with { GoodChestsMax = int.MaxValue };

    /// <summary>Two chests in every treasure room - to look at many chests.</summary>
    private static readonly ChestsBalance ManyChests = Standard with { TreasureChestsMin = 2, TreasureChestsMax = 2 };

    private static List<(GeneratedLevel Level, ChestPlan Chest)> AllChestsIn(ChestsBalance chests, RoomKind kind) =>
        Levels.Value.Select(level => ChestPlacement.Place(level, chests))
            .SelectMany(level => level.Chests!.Where(chest => level.Rooms[chest.Room].Kind == kind).Select(chest => (level, chest)))
            .ToList();

    /// <summary>Shares that give only <paramref name="tier"/>.</summary>
    private static ItemTierValues OnlyShare(ItemTier tier) => new()
    {
        Common = tier == ItemTier.Common ? 1f : 0f,
        Rare = tier == ItemTier.Rare ? 1f : 0f,
        Epic = tier == ItemTier.Epic ? 1f : 0f,
        Legendary = tier == ItemTier.Legendary ? 1f : 0f,
        Vampiric = tier == ItemTier.Vampiric ? 1f : 0f,
    };

    /// <summary>
    /// Only <paramref name="tier"/> can come up in any chest, locked or not. Vampiric only from a locked chest, so for it
    /// every chest is locked.
    /// </summary>
    private static ChestsBalance Only(ItemTier tier)
    {
        ChestPlaceBalance All(ChestPlaceBalance place) => place with
        {
            LockedChance = tier == ItemTier.Vampiric ? 1f : place.LockedChance,
            Open = OnlyShare(tier),
            Locked = OnlyShare(tier),
        };
        return ManyChests with { Treasure = All(Standard.Treasure), Secret = All(Standard.Secret) };
    }

    /// <summary>The share of each tier that the standard values give a chest in a room of <paramref name="kind"/>, locked or not.</summary>
    private static float ExpectedShare(RoomKind kind, ItemTier tier)
    {
        var place = Standard.Of(kind);
        static float Of(ItemTierValues shares, ItemTier tier, ItemTier highest) =>
            tier > highest ? 0f : shares.Of(tier) / Enum.GetValues<ItemTier>().Where(t => t <= highest).Sum(shares.Of);
        return ((1f - place.LockedChance) * Of(place.Open, tier, ChestPlan.HighestTierFor(false)))
            + (place.LockedChance * Of(place.Locked, tier, ChestPlan.HighestTierFor(true)));
    }

    private static double MeanTier(IEnumerable<ChestPlan> chests) => chests.Average(chest => (int)chest.Tier);

    /// <summary>All chests of all levels with the kind of their room.</summary>
    private static List<(RoomKind Kind, ChestPlan Chest)> EveryChest(ChestsBalance chests) =>
        Levels.Value.Select(level => ChestPlacement.Place(level, chests))
            .SelectMany(level => level.Chests!.Select(chest => (level.Rooms[chest.Room].Kind, chest)))
            .ToList();

    [Fact]
    public void Every_combat_template_has_a_chest_place()
    {
        Assert.All(Templates.Where(t => t.Kind == RoomKind.Combat), template => Assert.NotEmpty(template.ChestSlots));
    }

    [Fact]
    public void Chests_stand_only_on_chest_places_of_treasure_and_secret_rooms_and_stand_from_the_start()
    {
        // Issue #1568: never a combat room, never the start, the merchant's corridor, the antechamber or the boss room.
        var all = Levels.Value.Select(level => ChestPlacement.Place(level, ManyChests))
            .SelectMany(level => level.Chests!.Select(chest => (level, chest)))
            .ToList();

        foreach (var (level, chest) in all)
        {
            var room = level.Rooms[chest.Room];
            Assert.True(room.Kind is RoomKind.Treasure or RoomKind.Secret, $"Seed {level.Seed}: a chest in a {room.Kind} room.");
            Assert.Contains((chest.X, chest.Z), room.ChestSlots!);
            Assert.False(level.Level[chest.X, chest.Z].IsSolid);
            Assert.False(chest.RisesWhenCleared);
        }

        Assert.Contains(all, pair => pair.level.Rooms[pair.chest.Room].Kind == RoomKind.Treasure);
        Assert.Contains(all, pair => pair.level.Rooms[pair.chest.Room].Kind == RoomKind.Secret);
    }

    [Fact]
    public void Every_treasure_room_holds_as_many_chests_as_balanced_and_every_secret_room_one()
    {
        foreach (var level in Levels.Value.Select(level => ChestPlacement.Place(level, Standard)))
        {
            foreach (var room in level.Rooms)
            {
                var chests = level.Chests!.Count(chest => chest.Room == room.Index);
                var expected = room.Kind switch
                {
                    RoomKind.Treasure => Standard.TreasureChestsMin,
                    RoomKind.Secret => 1,
                    _ => 0,
                };
                Assert.Equal(Standard.TreasureChestsMin, Standard.TreasureChestsMax);
                Assert.Equal(expected, chests);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Good_chests_are_capped_by_turning_the_surplus_to_Common_contents_on_the_same_spot_with_the_same_lock(int most)
    {
        var capped = ManyChests with { GoodChestsMax = most };
        var uncapped = capped with { GoodChestsMax = int.MaxValue };
        var turned = 0;
        foreach (var level in Levels.Value)
        {
            var with = ChestPlacement.Place(level, capped).Chests!;
            var without = ChestPlacement.Place(level, uncapped).Chests!;
            var secretGood = with.Count(chest => level.Rooms[chest.Room].Kind == RoomKind.Secret);

            // No chest is lost, moved or locked differently; the chest of a secret room is never turned.
            Assert.Equal(without.Select(chest => (chest.X, chest.Z, chest.Room, chest.IsLocked)), with.Select(chest => (chest.X, chest.Z, chest.Room, chest.IsLocked)));
            Assert.True(with.Count(chest => chest.Tier != ItemTier.Common) <= Math.Max(most, secretGood));
            turned += with.Zip(without).Count(pair => pair.First.Tier != pair.Second.Tier);
            Assert.All(with.Zip(without).Where(pair => pair.First.Tier != pair.Second.Tier), pair =>
            {
                Assert.Equal(ItemTier.Common, pair.First.Tier);
                Assert.NotEqual(RoomKind.Secret, level.Rooms[pair.First.Room].Kind);
            });
        }

        Assert.True(turned > 0, "Nothing was turned - the cap proved nothing.");
    }

    [Fact]
    public void Without_treasure_chests_only_the_secret_rooms_have_one()
    {
        var chests = EveryChest(Standard with { TreasureChestsMin = 0, TreasureChestsMax = 0 });

        Assert.NotEmpty(chests);
        Assert.All(chests, pair => Assert.Equal(RoomKind.Secret, pair.Kind));
    }

    [Fact]
    public void The_tiers_of_treasure_chests_follow_the_shares_and_Vampiric_stands_there_only_behind_a_lock()
    {
        var chests = AllChestsIn(ManyChests, RoomKind.Treasure).Select(pair => pair.Chest).ToList();
        var tiers = chests.GroupBy(chest => chest.Tier).ToDictionary(group => group.Key, group => group.Count());

        // Each tier as often as the standard shares for unlocked and locked chests of a treasure room say, both together.
        foreach (var tier in Enum.GetValues<ItemTier>())
        {
            var expected = ExpectedShare(RoomKind.Treasure, tier);
            Assert.InRange(tiers.GetValueOrDefault(tier) / (float)chests.Count, expected - 0.05f, expected + 0.05f);
        }

        Assert.Equal(0f, Standard.Treasure.Open.Vampiric);
        Assert.All(chests.Where(chest => chest.Tier == ItemTier.Vampiric), chest => Assert.True(chest.IsLocked));
    }

    [Fact]
    public void Chests_get_better_from_treasure_to_secret_rooms()
    {
        // Issue #1306: the place decides the chances - a treasure room gives less, a secret room the most.
        var all = EveryChest(ManyChests);
        var treasure = all.Where(pair => pair.Kind == RoomKind.Treasure).Select(pair => pair.Chest).ToList();
        var secret = all.Where(pair => pair.Kind == RoomKind.Secret).Select(pair => pair.Chest).ToList();

        Assert.True(treasure.Count > 100 && secret.Count > 50, $"Too few chests: {treasure.Count} / {secret.Count}.");
        Assert.True(MeanTier(treasure) < MeanTier(secret), $"Treasure rooms ({MeanTier(treasure):0.00}) are not below secret rooms ({MeanTier(secret):0.00}).");
        foreach (var (kind, chests) in new[] { (RoomKind.Treasure, treasure), (RoomKind.Secret, secret) })
        {
            foreach (var tier in Enum.GetValues<ItemTier>())
            {
                var expected = ExpectedShare(kind, tier);
                Assert.InRange(chests.Count(chest => chest.Tier == tier) / (float)chests.Count, expected - 0.1f, expected + 0.1f);
            }
        }
    }

    [Fact]
    public void All_shares_at_zero_give_Common_contents()
    {
        var chests = ManyChests with
        {
            Treasure = Standard.Treasure with { Open = new(), Locked = new() },
            Secret = Standard.Secret with { Open = new(), Locked = new() },
        };

        Assert.All(EveryChest(chests), pair => Assert.Equal(ItemTier.Common, pair.Chest.Tier));
        Assert.Contains(EveryChest(chests), pair => pair.Chest.IsLocked);
    }

    [Theory]
    [InlineData(RoomKind.Treasure)]
    [InlineData(RoomKind.Secret)]
    public void Each_room_kind_locks_its_chests_as_often_as_balanced(RoomKind kind)
    {
        var chests = AllChestsIn(ManyChests, kind).Select(pair => pair.Chest).ToList();
        var chance = Standard.Of(kind).LockedChance;

        // Three standard deviations of the share over this many chests.
        var spread = 3f * MathF.Sqrt(chance * (1f - chance) / chests.Count);
        Assert.True(chests.Count > 50, $"Only {chests.Count} chests in {kind} rooms.");
        Assert.InRange(chests.Count(chest => chest.IsLocked) / (float)chests.Count, chance - spread, chance + spread);
    }

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void Each_tier_is_placed_by_its_share_and_holds_no_silver_or_vial_of_its_own(ItemTier tier)
    {
        // Issue #1304: a chest plan has no silver and no vial any more; what a chest gives is rolled when it is opened.
        var chests = EveryChest(Only(tier)).Select(pair => pair.Chest).ToList();

        Assert.NotEmpty(chests);
        Assert.All(chests, chest => Assert.Equal(tier, chest.Tier));
        Assert.DoesNotContain(typeof(ChestPlan).GetProperties(), property => property.Name is "Silver" or "HasBloodVial");
    }

    [Fact]
    public void The_same_seed_gives_the_same_chests()
    {
        var level = Levels.Value[7];

        Assert.Equal(ChestPlacement.Place(level, ManyChests).Chests!, ChestPlacement.Place(level, ManyChests).Chests!);
        Assert.NotEqual(ChestPlacement.Place(level, ManyChests).Chests!, ChestPlacement.Place(Levels.Value[8], ManyChests).Chests!);
    }

    [Fact]
    public void Chests_change_nothing_else_of_the_level()
    {
        var level = Levels.Value[3];

        var placed = ChestPlacement.Place(level, ManyChests);

        Assert.Same(level.Level, placed.Level);
        Assert.Same(level.Rooms, placed.Rooms);
        Assert.Same(level.Doors, placed.Doors);
    }

    /// <summary>The step each front takes from the cell of its chest.</summary>
    private static readonly IReadOnlyDictionary<ChestFront, (int X, int Z)> Steps = new Dictionary<ChestFront, (int X, int Z)>
    {
        [ChestFront.PlusZ] = (0, 1),
        [ChestFront.MinusZ] = (0, -1),
        [ChestFront.PlusX] = (1, 0),
        [ChestFront.MinusX] = (-1, 0),
    };

    /// <summary>
    /// The doors of <paramref name="room"/> with the shortest walk from the start to them that does not cross the room
    /// itself - usually one; a loop can give two ways in that are equally long.
    /// </summary>
    private static List<(int X, int Z)> NearestWaysIn(GeneratedLevel level, PlacedRoom room)
    {
        var floor = room.FloorCells.ToHashSet();
        var start = (X: level.Level.PlayerStartX, Z: level.Level.PlayerStartZ);
        var walked = new Dictionary<(int X, int Z), int> { [start] = 0 };
        var open = new Queue<(int X, int Z)>([start]);
        while (open.TryDequeue(out var cell))
        {
            foreach (var (x, z) in Steps.Values)
            {
                var next = (X: cell.X + x, Z: cell.Z + z);
                if (!level.Level[next.X, next.Z].IsSolid && !floor.Contains(next) && walked.TryAdd(next, walked[cell] + 1))
                {
                    open.Enqueue(next);
                }
            }
        }

        var doors = level.Doors.Where(door => door.Joins(room.Index)).SelectMany(door => door.Cells).Where(walked.ContainsKey).ToList();
        Assert.NotEmpty(doors);
        return doors.Where(door => walked[door] == doors.Min(other => walked[other])).ToList();
    }

    [Fact]
    public void Every_chest_looks_with_its_front_towards_the_entrance_of_its_room_or_shows_why_not()
    {
        // Issue #990, over the seeds of Levels.
        var all = Levels.Value.Select(level => ChestPlacement.Place(level, ManyChests))
            .SelectMany(level => level.Chests!.Select(chest => (level, chest)))
            .ToList();

        Assert.NotEmpty(all);
        var turnedAside = 0;
        foreach (var (level, chest) in all)
        {
            bool Walled(ChestFront front) => level.Level[chest.X + Steps[front].X, chest.Z + Steps[front].Z].IsSolid;
            List<ChestFront> BetterTowards((int X, int Z) entrance)
            {
                int Towards(ChestFront front) => (Steps[front].X * (entrance.X - chest.X)) + (Steps[front].Z * (entrance.Z - chest.Z));
                return Enum.GetValues<ChestFront>().Where(front => Towards(front) > Towards(chest.Front)).ToList();
            }

            // It never opens against a wall, and whatever points better to the entrance has a wall right in front.
            Assert.False(Walled(chest.Front), $"Seed {level.Seed}: the chest at ({chest.X}, {chest.Z}) opens against a wall.");
            var ways = NearestWaysIn(level, level.Rooms[chest.Room]).Select(BetterTowards).ToList();
            Assert.True(
                ways.Any(better => better.All(Walled)),
                $"Seed {level.Seed}: the chest at ({chest.X}, {chest.Z}) looks {chest.Front}, although a direction nearer the entrance is free.");
            turnedAside += ways.All(better => better.Count > 0) ? 1 : 0;
        }

        // All four ways come up, and some chests had to turn aside from a wall: both halves of the rule were put to work.
        Assert.All(Enum.GetValues<ChestFront>(), front => Assert.Contains(all, pair => pair.chest.Front == front));
        Assert.True(turnedAside > 0, "No chest had a wall where the entrance lies - the fallback proved nothing.");
    }

    [Fact]
    public void Where_the_entrance_lies_changes_only_the_fronts()
    {
        var turned = 0;
        foreach (var level in Levels.Value)
        {
            var with = ChestPlacement.Place(level, ManyChests).Chests!;
            var without = ChestPlacement.Place(level with { Doors = [] }, ManyChests).Chests!;

            Assert.Equal(without.Select(chest => chest with { Front = default }), with.Select(chest => chest with { Front = default }));
            turned += with.Zip(without).Count(pair => pair.First.Front != pair.Second.Front);
        }

        Assert.True(turned > 0, "No front followed the doors - the comparison proved nothing.");
    }

    [Fact]
    public void The_same_seed_gives_the_same_fronts()
    {
        var level = Levels.Value[11];

        var first = ChestPlacement.Place(level, ManyChests).Chests!.Select(chest => chest.Front);
        var again = ChestPlacement.Place(level, ManyChests).Chests!.Select(chest => chest.Front);

        Assert.Equal(first, again);
    }

    // Issue #1306: one kind of chest - the lock decides the chances besides the place, and Vampiric only from a locked one.

    [Fact]
    public void An_unlocked_chest_never_holds_Vampiric_over_many_seeds_even_if_its_shares_ask_for_it()
    {
        // The standard: Vampiric comes up, but only in locked chests.
        var standard = EveryChest(ManyChests).Select(pair => pair.Chest).ToList();
        Assert.Contains(standard, chest => chest.Tier == ItemTier.Vampiric);
        Assert.All(standard.Where(chest => chest.Tier == ItemTier.Vampiric), chest => Assert.True(chest.IsLocked));

        // A file that gives unlocked chests only Vampiric: they hold Common instead, locked ones Vampiric.
        static ChestPlaceBalance Greedy(ChestPlaceBalance place) => place with { LockedChance = 0.5f, Open = OnlyShare(ItemTier.Vampiric), Locked = OnlyShare(ItemTier.Vampiric) };
        var greedy = EveryChest(ManyChests with { Treasure = Greedy(Standard.Treasure), Secret = Greedy(Standard.Secret) })
            .Select(pair => pair.Chest).ToList();

        Assert.Contains(greedy, chest => !chest.IsLocked);
        Assert.Contains(greedy, chest => chest.IsLocked);
        Assert.All(greedy, chest => Assert.Equal(chest.IsLocked ? ItemTier.Vampiric : ItemTier.Common, chest.Tier));
    }

    [Theory]
    [InlineData(RoomKind.Treasure)]
    [InlineData(RoomKind.Secret)]
    public void A_locked_chest_holds_better_contents_than_an_unlocked_one_in_the_same_kind_of_room(RoomKind kind)
    {
        var chests = AllChestsIn(ManyChests, kind).Select(pair => pair.Chest).ToList();
        var locked = chests.Where(chest => chest.IsLocked).ToList();
        var unlocked = chests.Where(chest => !chest.IsLocked).ToList();

        Assert.True(locked.Count > 20 && unlocked.Count > 20, $"Too few chests: {locked.Count} locked, {unlocked.Count} unlocked.");
        Assert.True(MeanTier(locked) > MeanTier(unlocked) + 0.5, $"Locked {MeanTier(locked):0.00} is not clearly above unlocked {MeanTier(unlocked):0.00}.");
    }

    [Fact]
    public void The_highest_tier_of_a_chest_is_Vampiric_only_when_it_is_locked()
    {
        Assert.Equal(ItemTier.Vampiric, new ChestPlan(0, 0, 0, ItemTier.Common, IsLocked: true, RisesWhenCleared: false).HighestTier);
        Assert.Equal(ItemTier.Legendary, new ChestPlan(0, 0, 0, ItemTier.Common, IsLocked: false, RisesWhenCleared: false).HighestTier);
    }

    // Hand-made cases (issue #324): generated levels never have them, but Place must handle them.

    /// <summary>A generated level with a treasure room and a secret room, as a base for the hand-made cases.</summary>
    private static GeneratedLevel WithTreasureAndSecret() => Levels.Value.First(level =>
        level.Rooms.Any(room => room.Kind == RoomKind.Treasure) && level.Rooms.Any(room => room.Kind == RoomKind.Secret));

    /// <summary><paramref name="level"/> with each room that <paramref name="change"/> touches replaced.</summary>
    private static GeneratedLevel Changed(GeneratedLevel level, Func<PlacedRoom, PlacedRoom> change) =>
        level with { Rooms = level.Rooms.Select(change).ToList() };

    private static List<ChestPlan> ChestsIn(GeneratedLevel level, RoomKind kind) =>
        level.Chests!.Where(chest => level.Rooms[chest.Room].Kind == kind).ToList();

    [Fact]
    public void A_level_without_combat_rooms_still_gets_its_treasure_and_secret_chests()
    {
        var level = Changed(WithTreasureAndSecret(), room => room.Kind == RoomKind.Combat ? room with { Kind = RoomKind.Corridor } : room);

        var placed = ChestPlacement.Place(level, Standard);

        Assert.DoesNotContain(placed.Chests!, chest => chest.RisesWhenCleared);
        Assert.All(placed.Rooms.Where(room => room.Kind == RoomKind.Treasure), room => Assert.InRange(
            placed.Chests!.Count(chest => chest.Room == room.Index),
            Math.Min(Standard.TreasureChestsMin, room.ChestSlots!.Count),
            Math.Min(Standard.TreasureChestsMax, room.ChestSlots!.Count)));
        Assert.Single(ChestsIn(placed, RoomKind.Secret));
    }

    [Fact]
    public void A_level_without_treasure_and_secret_rooms_has_no_chest_at_all()
    {
        var level = Changed(
            WithTreasureAndSecret(),
            room => room.Kind is RoomKind.Treasure or RoomKind.Secret ? room with { Kind = RoomKind.Corridor } : room);
        Assert.Contains(level.Rooms, room => room.Kind == RoomKind.Combat && room.ChestSlots!.Count > 0);

        Assert.Empty(ChestPlacement.Place(level, ManyChests).Chests!);
    }

    [Fact]
    public void The_chest_places_of_combat_rooms_change_nothing()
    {
        var level = WithTreasureAndSecret();

        var without = ChestPlacement.Place(Changed(level, room => room.Kind == RoomKind.Combat ? room with { ChestSlots = null } : room), Standard);

        Assert.Equal(ChestPlacement.Place(level, Standard).Chests!, without.Chests!);
    }

    [Fact]
    public void A_chest_in_a_treasure_room_behind_a_locked_door_follows_the_shares_of_its_own_lock()
    {
        // Issue #1306: the locked door no longer counts - only the chest's own lock. Unlocked: only Rare; locked: only Epic.
        // The door is turned round and locked: the treasure room is room A.
        var chests = Standard with
        {
            Treasure = Standard.Treasure with { LockedChance = 0.5f, Open = OnlyShare(ItemTier.Rare), Locked = OnlyShare(ItemTier.Epic) },
        };
        var inTreasure = new List<ChestPlan>();
        foreach (var generated in Levels.Value.Where(level => level.Rooms.Any(room => room.Kind == RoomKind.Treasure)).Take(40))
        {
            var treasure = generated.Rooms.First(room => room.Kind == RoomKind.Treasure).Index;
            var level = generated with
            {
                Doors = generated.Doors.Select(door => door.RoomA == treasure || door.RoomB == treasure
                    ? door with { RoomA = treasure, RoomB = door.RoomA == treasure ? door.RoomB : door.RoomA, Kind = DoorKind.Locked }
                    : door).ToList(),
            };
            inTreasure.AddRange(ChestPlacement.Place(level, chests).Chests!.Where(chest => chest.Room == treasure));
        }

        Assert.Contains(inTreasure, chest => chest.IsLocked);
        Assert.Contains(inTreasure, chest => !chest.IsLocked);
        Assert.All(inTreasure, chest => Assert.Equal(chest.IsLocked ? ItemTier.Epic : ItemTier.Rare, chest.Tier));
    }

    [Fact]
    public void A_treasure_room_without_chest_places_gets_no_chest_and_rolls_like_one_with_none()
    {
        var level = WithTreasureAndSecret();
        var target = level.Rooms.First(room => room.Kind == RoomKind.Treasure).Index;

        var withoutList = ChestPlacement.Place(Changed(level, room => room.Index == target ? room with { ChestSlots = null } : room), Standard);
        var emptyList = ChestPlacement.Place(Changed(level, room => room.Index == target ? room with { ChestSlots = [] } : room), Standard);

        Assert.DoesNotContain(withoutList.Chests!, chest => chest.Room == target);
        Assert.Single(ChestsIn(withoutList, RoomKind.Secret));
        Assert.Equal(emptyList.Chests!, withoutList.Chests!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_secret_room_without_chest_places_gets_no_chest_and_the_others_stay(bool emptyList)
    {
        var level = WithTreasureAndSecret();
        var secret = level.Rooms.Single(room => room.Kind == RoomKind.Secret).Index;
        var withoutPlaces = Changed(level, room => room.Index == secret ? room with { ChestSlots = emptyList ? [] : null } : room);

        var before = ChestPlacement.Place(level, Standard).Chests!;
        var after = ChestPlacement.Place(withoutPlaces, Standard).Chests!;

        Assert.DoesNotContain(after, chest => chest.Room == secret);
        Assert.Equal(before.Where(chest => chest.Room != secret), after);
    }
}
