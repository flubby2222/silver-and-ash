using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1009: every treasure room has an iron door, and the seed decides whether it has a padlock. Levels are built as
/// the game builds them (<see cref="LevelZero"/>).
/// </summary>
public class TreasureDoorTests
{
    private const int ManySeeds = 200;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Zero = new(Templates);

    private static readonly Lazy<GeneratedLevel[]> ManyLevels =
        new(() => Enumerable.Range(0, ManySeeds).Select(seed => Zero.Build(seed, Balance.Default)).ToArray());

    private static List<LevelDoor> TreasureDoors(GeneratedLevel level) => level.Doors
        .Where(door => level.Rooms[door.RoomA].Kind == RoomKind.Treasure || level.Rooms[door.RoomB].Kind == RoomKind.Treasure)
        .ToList();

    private static Balance Chance(float chance) =>
        Balance.Default with { Layout = Balance.Default.Layout with { TreasureDoorLockedChance = chance } };

    [Fact]
    public void Treasure_rooms_have_iron_doors_locked_in_about_half_of_the_cases()
    {
        var kinds = ManyLevels.Value.SelectMany(TreasureDoors).Select(door => door.Kind).ToList();

        Assert.Equal(ManySeeds * Balance.Default.Layout.TreasureRooms, kinds.Count);
        Assert.All(kinds, kind => Assert.True(kind is DoorKind.Iron or DoorKind.Locked, $"A treasure room behind a {kind} door."));

        // 400 rolls: the share of the standard chance, give or take four standard deviations.
        var share = kinds.Count(kind => kind == DoorKind.Locked) / (float)kinds.Count;
        var chance = Balance.Default.Layout.TreasureDoorLockedChance;
        Assert.InRange(share, chance - 0.1f, chance + 0.1f);
    }

    [Fact]
    public void Each_door_is_rolled_for_itself_so_a_level_has_none_one_or_both_locked()
    {
        var locks = ManyLevels.Value.Select(level => TreasureDoors(level).Count(door => door.Kind == DoorKind.Locked)).ToList();

        Assert.Equal([0, 1, 2], locks.Distinct().Order());

        // Both doors of a level are independent: a level with one of each is about as frequent as the two others together.
        Assert.InRange(locks.Count(count => count == 1), ManySeeds * 35 / 100, ManySeeds * 65 / 100);
    }

    [Fact]
    public void The_chance_of_a_lock_moves_no_room_no_door_and_no_grate()
    {
        foreach (var seed in Enumerable.Range(0, 100))
        {
            var never = Zero.Build(seed, Chance(0f));
            var always = Zero.Build(seed, Chance(1f));

            Assert.Equal(never.Rooms.Select(room => room.TemplateName), always.Rooms.Select(room => room.TemplateName));
            Assert.Equal(
                never.Doors.Select(door => (door.X, door.Z, door.RoomA, door.RoomB, door.HasGrate, Kind: door.Kind == DoorKind.Iron ? DoorKind.Locked : door.Kind)),
                always.Doors.Select(door => (door.X, door.Z, door.RoomA, door.RoomB, door.HasGrate, door.Kind)));
            Assert.DoesNotContain(never.Doors, door => door.Kind == DoorKind.Locked);
            Assert.DoesNotContain(always.Doors, door => door.Kind == DoorKind.Iron);
        }
    }

    [Fact]
    public void An_iron_door_of_an_arena_has_a_portcullis_like_any_other()
    {
        // The arena seals with its grates whatever door stands in them (issue #558).
        var iron = ManyLevels.Value
            .SelectMany(level => level.Doors.Where(door => door.Kind == DoorKind.Iron).Select(door => (level, door)))
            .Where(pair => pair.level.Rooms[pair.door.RoomA].Kind == RoomKind.Combat)
            .ToList();

        Assert.NotEmpty(iron);
        Assert.All(iron, pair => Assert.True(pair.door.HasGrate, $"Seed {pair.level.Seed}: an iron door of an arena without a portcullis."));
    }

    [Fact]
    public void The_sure_keys_of_the_cleared_arenas_open_every_locked_treasure_door_and_leave_one_for_every_locked_chest_there()
    {
        // No key by chance: only the sure ones of issue #974. A player clears every arena, takes its keys, opens both
        // iron doors with F - the unlocked one without a key - and still has a key for every locked treasure chest.
        var variants = Balance.Default.Variants;
        var sureOnly = Balance.Default with
        {
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f, CryptWardenChance = 0f, CrossbowSkeletonChance = 0f },
            Variants = variants with { Ghoul = variants.Ghoul with { KeyChance = 0f } },   // the strong ghoul has its own
        };
        var opened = new List<DoorKind>();

        foreach (var seed in Enumerable.Range(0, 100))
        {
            var world = Zero.NewRun(seed, sureOnly);
            foreach (var enemy in world.Enemies.Where(enemy => !ReferenceEquals(enemy, world.Gorm)).ToList())
            {
                enemy.TakeDamage(1_000_000, new List<GameEvent>());
            }

            foreach (var room in world.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                var (x, z) = PlacementMath.MiddleCell(room.Cells);
                world.Player.PlaceAt(world.Level.CellCenter(x, z));
                Tick(world, 30);
            }

            var treasure = world.Rooms.Where(room => room.Kind == RoomKind.Treasure).ToList();
            foreach (var room in treasure)
            {
                var door = Assert.Single(world.Doors, door => door.RoomA == room.Index || door.RoomB == room.Index);
                var keys = world.Player.Keys;

                StandBefore(world, door, room);
                world.Tick(PlayerInput.None with { Interact = true });

                Assert.True(door.IsOpen, $"Seed {seed}: the {door.Kind} door of a treasure room stays shut with {keys} key(s).");
                Assert.Equal(door.Kind == DoorKind.Locked ? keys - 1 : keys, world.Player.Keys);
                opened.Add(door.Kind);
            }

            // What is left: a key for every locked treasure chest, and one for every locked chest elsewhere that holds
            // promised loot (issue #1490).
            var lockedChests = world.Chests.Count(chest => chest.Plan.IsLocked && treasure.Any(room => room.Index == chest.Plan.Room));
            var promised = Gameplay.GuaranteedLootKeyTests.LockedPromisedChests(Zero.Build(seed, sureOnly), sureOnly);
            Assert.Equal(lockedChests + promised, world.Player.Keys);
        }

        Assert.Contains(DoorKind.Iron, opened);
        Assert.Contains(DoorKind.Locked, opened);
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(1f, false)]
    public void Without_a_key_the_iron_door_opens_and_the_padlocked_one_stays_shut(float chance, bool opens)
    {
        var world = Zero.NewRun(3, Chance(chance));
        var room = world.Rooms.First(room => room.Kind == RoomKind.Treasure);
        var door = Assert.Single(world.Doors, door => door.RoomA == room.Index || door.RoomB == room.Index);

        StandBefore(world, door, room);
        world.Tick(PlayerInput.None with { Interact = true });

        Assert.Equal(0, world.Player.Keys);
        Assert.Equal(opens, door.IsOpen);
    }

    [Fact]
    public void The_iron_door_swings_as_heavily_as_the_locked_one()
    {
        Assert.Equal(Balance.Default.Doors.OpenTime(DoorKind.Locked), Balance.Default.Doors.OpenTime(DoorKind.Iron));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public void The_balance_file_takes_a_chance_from_never_to_always(string chance)
    {
        var result = BalanceFile.Parse($$$"""{ "layout": { "treasureDoorLockedChance": {{{chance}}} } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(float.Parse(chance, System.Globalization.CultureInfo.InvariantCulture), result.Balance.Layout.TreasureDoorLockedChance);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-0.5")]
    public void The_balance_file_refuses_a_chance_outside_of_it(string chance)
    {
        var result = BalanceFile.Parse($$$"""{ "layout": { "treasureDoorLockedChance": {{{chance}}} } }""");

        Assert.NotEmpty(result.Warnings);
        Assert.Equal(Balance.Default.Layout.TreasureDoorLockedChance, result.Balance.Layout.TreasureDoorLockedChance);
    }

    private static void Tick(GameWorld world, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            world.Tick(PlayerInput.None);
        }
    }

    // Puts the player a step before the door, on the side away from the treasure room, looking at it.
    private static void StandBefore(GameWorld world, Door door, RoomState treasure)
    {
        var middle = (door.BoxMin + door.BoxMax) / 2f;
        var along = door.Side is RoomSide.East or RoomSide.West ? Vector3.UnitX : Vector3.UnitZ;
        var floor = new Vector3(middle.X, door.BoxMin.Y, middle.Z);
        var feet = new[] { floor + (along * 1.5f), floor - (along * 1.5f) }
            .Single(at => !treasure.Cells.Contains(Level.ToGrid(at.X, at.Z)));

        world.Player.PlaceAt(feet);
        PhotoStudio.Face(world.Player, new Vector3(floor.X, feet.Y + 1.4f, floor.Z));
        Assert.Same(door, world.InteractionTarget(world.Player));
    }
}
