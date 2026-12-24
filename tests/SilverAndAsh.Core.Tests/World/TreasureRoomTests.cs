using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

public class TreasureRoomTests
{
    private const int ManySeeds = 100;

    private static readonly IReadOnlyList<RoomTemplate> Rooms = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LayoutBalance Layout = Balance.Default.Layout;

    // The mechanism of placing chests, looked at without the standard's limits of issue #975 (at most 3 chests above the
    // Beggar's, one chest to a treasure room): those are tested in ChestPlacementTests and the loot tests.
    private static readonly ChestsBalance Standard = Balance.Default.Chests with { GoodChestsMax = int.MaxValue, TreasureChestsMax = 2 };

    // As in the game: level, then enemies, then chests.
    private static readonly Lazy<GeneratedLevel[]> ManyLevels = new(() => Enumerable.Range(0, ManySeeds)
        .Select(seed => ChestPlacement.Place(
            EnemyPlacement.Populate(LevelGenerator.Generate(Rooms, seed, Layout), Balance.Default.Difficulty), Standard))
        .ToArray());

    private static List<PlacedRoom> Treasures(GeneratedLevel level) => level.Rooms.Where(room => room.Kind == RoomKind.Treasure).ToList();

    private static List<LevelDoor> DoorsOf(GeneratedLevel level, PlacedRoom room) =>
        level.Doors.Where(door => door.RoomA == room.Index || door.RoomB == room.Index).ToList();

    private static bool IsLocked(GeneratedLevel level, PlacedRoom room) => DoorsOf(level, room).Any(door => door.Kind == DoorKind.Locked);

    [Fact]
    public void There_are_enough_treasure_templates_and_each_has_one_entrance_and_chest_places()
    {
        var treasures = Rooms.Where(room => room.Kind == RoomKind.Treasure).ToList();

        Assert.True(treasures.Count >= 3, $"Only {treasures.Count} treasure templates.");
        Assert.All(treasures, room =>
        {
            Assert.Single(room.DoorSlots);
            Assert.InRange(room.ChestSlots.Count, 1, 2);
            Assert.Empty(room.GhoulSlots);
            Assert.Empty(room.BatSlots);
        });
    }

    [Fact]
    public void Every_level_has_two_treasure_rooms_each_with_a_single_iron_door()
    {
        Assert.All(ManyLevels.Value, level =>
        {
            var treasures = Treasures(level);

            Assert.Equal(2, treasures.Count);
            Assert.All(treasures, room => Assert.True(Assert.Single(DoorsOf(level, room)).Kind is DoorKind.Iron or DoorKind.Locked));
        });
    }

    [Fact]
    public void Every_lock_leads_into_a_treasure_room()
    {
        var locks = ManyLevels.Value.SelectMany(level => level.Doors.Where(door => door.Kind == DoorKind.Locked).Select(door => level.Rooms[door.RoomB])).ToList();

        Assert.NotEmpty(locks);
        Assert.All(locks, room => Assert.Equal(RoomKind.Treasure, room.Kind));
    }

    [Fact]
    public void The_boss_is_reached_without_a_key_and_only_the_locked_treasure_rooms_need_one()
    {
        Assert.All(ManyLevels.Value, level =>
        {
            // Walk from the start through every door except locked ones.
            var reached = new HashSet<int> { 0 };
            var open = new Queue<int>([0]);
            while (open.TryDequeue(out var room))
            {
                foreach (var door in level.Doors.Where(door => door.Kind != DoorKind.Locked && (door.RoomA == room || door.RoomB == room)))
                {
                    var other = door.RoomA == room ? door.RoomB : door.RoomA;
                    if (reached.Add(other))
                    {
                        open.Enqueue(other);
                    }
                }
            }

            var behindLock = level.Rooms.Where(room => !reached.Contains(room.Index)).Select(room => room.Index);
            Assert.Equal(Treasures(level).Where(room => IsLocked(level, room)).Select(room => room.Index), behindLock);
        });
    }

    [Fact]
    public void Treasure_rooms_never_lie_at_the_start_room()
    {
        Assert.All(ManyLevels.Value, level => Assert.All(Treasures(level), room =>
        {
            var door = Assert.Single(DoorsOf(level, room));
            var outside = door.RoomA == room.Index ? door.RoomB : door.RoomA;
            Assert.NotEqual(0, outside);

            // Through a corridor: the corridor's other door is not at the start room either.
            if (level.Rooms[outside].Kind == RoomKind.Corridor)
            {
                Assert.All(DoorsOf(level, level.Rooms[outside]), corridorDoor =>
                    Assert.False(corridorDoor.RoomA == 0 || corridorDoor.RoomB == 0, $"Seed {level.Seed}: treasure room behind the start room."));
            }
        }));
    }

    [Fact]
    public void Treasure_rooms_hold_no_enemies()
    {
        Assert.All(ManyLevels.Value, level => Assert.All(Treasures(level), room =>
        {
            var floor = room.FloorCells.ToHashSet();
            var enemies = level.Level.GhoulPositions.Concat(level.Level.BatPositions)
                .Select(position => ((int)(position.X / Level.CellSize), (int)(position.Z / Level.CellSize)));
            Assert.DoesNotContain(enemies, floor.Contains);
        }));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(0, 2)]
    public void The_number_of_treasure_rooms_comes_from_the_layout(int ordinary, int locked)
    {
        // Every case is all without or all with a padlock, so the chance 0 or 1 gives exactly these numbers.
        var layout = Layout with { TreasureRooms = ordinary + locked, TreasureDoorLockedChance = locked > 0 ? 1f : 0f };

        foreach (var seed in Enumerable.Range(0, 20))
        {
            var level = LevelGenerator.Generate(Rooms, seed, layout);
            var treasures = Treasures(level);
            Assert.Equal(ordinary + locked, treasures.Count);
            Assert.Equal(locked, treasures.Count(room => IsLocked(level, room)));
        }
    }

    [Fact]
    public void Without_treasure_templates_a_level_is_built_without_treasure_rooms()
    {
        var level = LevelGenerator.Generate(Rooms.Where(room => room.Kind != RoomKind.Treasure).ToList(), 5, Layout);

        Assert.Empty(Treasures(level));
        Assert.DoesNotContain(level.Doors, door => door.Kind is DoorKind.Locked or DoorKind.Iron);
    }

    // ---- Chests in treasure rooms -----------------------------------------------------------------------------------

    [Fact]
    public void Treasure_rooms_hold_one_or_two_chests_on_their_chest_places_standing_from_the_start()
    {
        var counts = new HashSet<int>();
        Assert.All(ManyLevels.Value, level => Assert.All(Treasures(level), room =>
        {
            var chests = level.Chests!.Where(chest => chest.Room == room.Index).ToList();
            counts.Add(chests.Count);
            Assert.InRange(chests.Count, 1, 2);
            Assert.All(chests, chest =>
            {
                Assert.Contains((chest.X, chest.Z), room.ChestSlots!);
                Assert.False(chest.RisesWhenCleared);
            });
            Assert.Equal(chests.Count, chests.Select(chest => (chest.X, chest.Z)).Distinct().Count());
        }));

        Assert.Equal([1, 2], counts.Order());
    }

    [Fact]
    public void Each_treasure_chest_uses_the_shares_of_its_own_lock()
    {
        // Issue #1306: the chest's own lock decides, not the door of its room. Unlocked chests: only Epic; locked ones:
        // only Vampiric - in rooms behind a locked door and in ordinary ones alike.
        var standard = Standard;
        var chests = standard with
        {
            Treasure = standard.Treasure with
            {
                LockedChance = 0.5f,
                Open = new ItemTierValues { Epic = 1f },
                Locked = new ItemTierValues { Vampiric = 1f },
            },
        };

        var lockedChests = 0;
        var unlockedChests = 0;
        Assert.All(ManyLevels.Value.Take(30), generated =>
        {
            var level = ChestPlacement.Place(generated with { Chests = null }, chests);
            Assert.All(Treasures(level), room => Assert.All(
                level.Chests!.Where(chest => chest.Room == room.Index),
                chest =>
                {
                    Assert.Equal(chest.IsLocked ? ItemTier.Vampiric : ItemTier.Epic, chest.Tier);
                    _ = chest.IsLocked ? lockedChests++ : unlockedChests++;
                }));
        });
        Assert.True(lockedChests > 0 && unlockedChests > 0, "Only one kind of lock - the test would prove little.");
    }

    [Fact]
    public void Locked_treasure_chests_are_better_by_standard()
    {
        // Issue #1306: Epic or above in about 17 % of the unlocked treasure chests, 68 % of the locked ones (Standard,
        // each from balance.json); the tolerance is that of before.
        var unlocked = new List<ChestPlan>();
        var locked = new List<ChestPlan>();
        foreach (var level in ManyLevels.Value)
        {
            foreach (var room in Treasures(level))
            {
                foreach (var chest in level.Chests!.Where(chest => chest.Room == room.Index))
                {
                    (chest.IsLocked ? locked : unlocked).Add(chest);
                }
            }
        }

        static float HighShare(List<ChestPlan> chests) => chests.Count(chest => chest.Tier >= ItemTier.Epic) / (float)chests.Count;
        static float Expected(ItemTierValues shares) => shares.Epic + shares.Legendary + shares.Vampiric;
        var treasure = Standard.Treasure;
        Assert.InRange(HighShare(unlocked), Expected(treasure.Open) - 0.1f, Expected(treasure.Open) + 0.1f);
        Assert.InRange(HighShare(locked), Expected(treasure.Locked) - 0.1f, Expected(treasure.Locked) + 0.1f);
    }

    [Fact]
    public void Treasure_chests_do_not_change_the_chests_of_combat_rooms()
    {
        var level = ManyLevels.Value[4] with { Chests = null };
        var noTreasureChests = Balance.Default.Chests with { TreasureChestsMin = 0, TreasureChestsMax = 0 };

        var with = ChestPlacement.Place(level, Balance.Default.Chests).Chests!.Where(chest => level.Rooms[chest.Room].Kind == RoomKind.Combat);
        var without = ChestPlacement.Place(level, noTreasureChests).Chests!.Where(chest => level.Rooms[chest.Room].Kind == RoomKind.Combat);

        Assert.Equal(without, with);
    }
}
