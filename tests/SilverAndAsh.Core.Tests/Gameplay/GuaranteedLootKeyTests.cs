using System.Numerics;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1490: the loot promised to a level (issue #1042) may lie in a locked chest outside the treasure rooms - then
/// that lock gets a sure key too, so the promise never fails for want of one. Without any chance keys, so only the sure
/// ones are counted.
/// </summary>
public class GuaranteedLootKeyTests
{
    // The issue asks for 1000 at least; 1500 give enough levels whose only lock is a promised chest (27 of them).
    private const int ManySeeds = 1500;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Zero = new(Templates);

    /// <summary>No key by chance: only the sure ones are dropped.</summary>
    internal static readonly Balance SureKeysOnly = Balance.Default with
    {
        Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f, CryptWardenChance = 0f, CrossbowSkeletonChance = 0f },
        Variants = Balance.Default.Variants with { Ghoul = Balance.Default.Variants.Ghoul with { KeyChance = 0f } },   // the strong ghoul has its own
    };

    /// <summary>
    /// The locked chests outside treasure rooms that hold the promised loot of <paramref name="level"/>, counted here
    /// and not with the loot plan's own count.
    /// </summary>
    internal static int LockedPromisedChests(GeneratedLevel level, Balance balance)
    {
        var chests = level.Chests ?? [];
        var giving = LootPlan.ChestsGivingEquipment(level.Seed, chests, level.Rooms, level.Level.BossPositions.Count > 0, balance);
        var guarantee = LootPlan.Guarantee(level.Seed, chests, level.Rooms, giving, balance);
        return guarantee.ChestKinds.Keys.Count(index => chests[index].IsLocked && level.Rooms[chests[index].Room].Kind != RoomKind.Treasure);
    }

    private static PlacedRoom Room(int index, RoomKind kind) => new(index, kind, "test", 0, 0, 1, 1, 0, [], [], []);

    private static ChestPlan Chest(int room, bool locked) => new(0, 0, room, ItemTier.Rare, locked, false);

    // Rooms 0 .. 5: start, combat, combat, combat, treasure, secret.
    private static readonly IReadOnlyList<PlacedRoom> Rooms =
    [
        Room(0, RoomKind.Start), Room(1, RoomKind.Combat), Room(2, RoomKind.Combat), Room(3, RoomKind.Combat),
        Room(4, RoomKind.Treasure), Room(5, RoomKind.Secret),
    ];

    private static LootGuarantee Promising(params int[] chests) =>
        new(chests.ToDictionary(index => index, index => index % 2 == 0), null);

    [Theory]
    [InlineData(1, true, 1)]    // a locked chest of an arena with promised loot: one more key
    [InlineData(1, false, 0)]   // unlocked: none needed
    [InlineData(4, true, 0)]    // a treasure room's locked chest is counted already
    public void A_promised_chest_adds_a_lock_only_if_it_is_locked_and_outside_the_treasure_rooms(int room, bool locked, int expected)
    {
        IReadOnlyList<ChestPlan> chests = [Chest(room, locked)];

        Assert.Equal(expected, LootPlan.GuaranteedLootLocks(chests, Rooms, Promising(0)));
    }

    [Fact]
    public void A_locked_chest_without_promised_loot_adds_no_lock()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, locked: true), Chest(2, locked: true), Chest(5, locked: true)];

        Assert.Equal(1, LootPlan.GuaranteedLootLocks(chests, Rooms, Promising(1)));
        Assert.Equal(0, LootPlan.GuaranteedLootLocks(chests, Rooms, Promising()));
    }

    [Fact]
    public void The_sure_keys_cover_the_treasure_locks_and_the_promised_ones_and_keep_the_rooms_of_the_first()
    {
        IReadOnlyList<LevelDoor> doors = [new(0, 0, 4, 1, RoomSide.North, DoorKind.Locked)];
        IReadOnlyList<ChestPlan> chests = [Chest(4, locked: true), Chest(1, locked: true), Chest(2, locked: true)];

        for (var seed = 0; seed < 20; seed++)
        {
            var before = LootPlan.GuaranteedKeys(seed, chests, Rooms, doors);
            var with = LootPlan.GuaranteedKeys(seed, chests, Rooms, doors, Promising(0, 1));

            // Door and treasure chest, then the promised chest of an arena: the treasure one counts once.
            Assert.Equal(2, before.Values.Sum());
            Assert.Equal(3, with.Values.Sum());
            Assert.All(before, key => Assert.True(with.GetValueOrDefault(key.Key) >= key.Value, $"Seed {seed}: room {key.Key} lost a key."));
            Assert.All(with, key => Assert.Equal(RoomKind.Combat, Rooms[key.Key].Kind));
        }
    }

    [Fact]
    public void Without_a_treasure_lock_a_promised_locked_chest_still_gets_its_key()
    {
        IReadOnlyList<ChestPlan> chests = [Chest(1, locked: true)];

        Assert.Empty(LootPlan.GuaranteedKeys(1, chests, Rooms, []));
        Assert.Equal(1, LootPlan.GuaranteedKeys(1, chests, Rooms, [], Promising(0)).Values.Sum());
    }

    // Issue #1568: a generated level has no chest in an arena any more, so the case of issue #1490 is laid out by hand - the
    // chest that holds the promised weapon is moved into an arena and locked, every other chest is unlocked.
    private static GameWorld WithThePromisedWeaponLockedInAnArena(int seed)
    {
        var level = Zero.Build(seed, SureKeysOnly);
        var chests = level.Chests!.Select(chest => chest with { IsLocked = false }).ToList();
        var giving = LootPlan.ChestsGivingEquipment(seed, chests, level.Rooms, level.Level.BossPositions.Count > 0, SureKeysOnly);
        var weapon = LootPlan.Guarantee(seed, chests, level.Rooms, giving, SureKeysOnly).ChestKinds.Single(kind => !kind.Value).Key;
        var arena = level.Rooms.First(room => room.Kind == RoomKind.Combat && room.ChestSlots is { Count: > 0 });
        var (x, z) = arena.ChestSlots![0];
        chests[weapon] = chests[weapon] with { X = x, Z = z, Room = arena.Index, IsLocked = true, RisesWhenCleared = true };
        return new GameWorld(level.Level, seed, SureKeysOnly, level.Doors, level.Rooms, chests, level.Well, level.Teleporters);
    }

    // The seeds of the tester's report (PR #1485): the promised weapon lies in a locked chest of an arena, and nothing else
    // of the level is locked in a treasure room, so before issue #1490 the run had no key.
    [Theory]
    [InlineData(356)]
    [InlineData(664)]
    public void A_cleared_run_of_a_named_seed_has_a_key_that_opens_the_locked_chest_with_the_promised_weapon(int seed)
    {
        var world = WithThePromisedWeaponLockedInAnArena(seed);
        var chest = Assert.Single(world.Chests, chest => chest.Plan.IsLocked && world.Rooms[chest.Plan.Room].Kind == RoomKind.Combat);
        ClearArenas(world);
        Assert.Equal(1, world.Player.Keys);

        StandInFront(world, chest);
        world.Tick(PlayerInput.None with { Interact = true });

        Assert.True(chest.IsOpen, $"Seed {seed}: the locked chest stays shut.");
        Assert.Equal(0, world.Player.Keys);
        var dropped = new List<EquipmentDropped>();
        for (var tick = 0; tick < SilverAndAsh.Core.Gameplay.Chest.TotalOpeningTicks(true); tick++)
        {
            world.Tick(PlayerInput.None);
            dropped.AddRange(world.Events.OfType<EquipmentDropped>());
        }

        Assert.True(Assert.Single(dropped).Piece.IsWeapon, $"Seed {seed}: not the promised weapon.");
    }

    [Fact]
    public void In_the_seeds_1_to_1500_every_treasure_lock_and_every_locked_promised_chest_has_a_sure_key()
    {
        var runs = LootReport.Run(Templates, SureKeysOnly, 1, ManySeeds, withPropsAndWell: false);

        Assert.Equal(ManySeeds, runs.Count);
        Assert.All(runs, run =>
        {
            var level = Zero.Build(run.Seed, SureKeysOnly);
            var promised = LockedPromisedChests(level, SureKeysOnly);

            // Issue #1568: chests stand only in treasure and secret rooms, and the promise never takes a secret room's chest.
            Assert.Equal(0, promised);
            Assert.Equal(run.TreasureLocks + promised, run.BySource[LootReport.ClearedRooms].Keys);
            Assert.Equal(run.TreasureLocks + promised, run.Total.Keys);
        });
        Assert.True(runs.Count(run => run.TreasureLocks > 0) > 20, "Hardly any level has a lock - the test would prove nothing.");
    }

    [Fact]
    public void Every_arena_that_leaves_a_sure_key_is_reached_without_a_key()
    {
        foreach (var seed in Enumerable.Range(1, ManySeeds))
        {
            var level = Zero.Build(seed, Balance.Default);
            var reached = new HashSet<int> { level.Rooms.Single(room => room.Kind == RoomKind.Start).Index };
            var open = level.Doors.Where(door => door.Kind is not (DoorKind.Locked or DoorKind.Cracked)).ToList();
            while (open.Any(door => reached.Contains(door.RoomA) != reached.Contains(door.RoomB)))
            {
                foreach (var door in open.Where(door => reached.Contains(door.RoomA) || reached.Contains(door.RoomB)))
                {
                    reached.Add(door.RoomA);
                    reached.Add(door.RoomB);
                }
            }

            Assert.All(level.Rooms.Where(room => room.Kind == RoomKind.Combat),
                room => Assert.True(reached.Contains(room.Index), $"Seed {seed}: arena {room.Index} lies behind a lock."));
        }
    }

    // Kills every enemy but Gorm and walks into every arena, as TreasureDoorTests does, so their keys drop and are taken.
    private static void ClearArenas(GameWorld world)
    {
        foreach (var enemy in world.Enemies.Where(enemy => !ReferenceEquals(enemy, world.Gorm)).ToList())
        {
            enemy.TakeDamage(1_000_000, new List<GameEvent>());
        }

        foreach (var room in world.Rooms.Where(room => room.Kind == RoomKind.Combat))
        {
            var (x, z) = PlacementMath.MiddleCell(room.Cells);
            world.Player.PlaceAt(world.Level.CellCenter(x, z));
            for (var tick = 0; tick < 120; tick++)
            {
                world.Tick(PlayerInput.None);
            }
        }
    }

    // 0.9 m in front of the chest, on the first side from which F would use it, looking at it.
    private static void StandInFront(GameWorld world, Chest chest)
    {
        var player = world.Player;
        foreach (var step in new[] { new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, -0.9f), new Vector3(0.9f, 0f, 0f), new Vector3(-0.9f, 0f, 0f) })
        {
            player.PlaceAt(chest.Position + step);
            var to = chest.Position + new Vector3(0f, SilverAndAsh.Core.Gameplay.Chest.Height / 2f, 0f) - player.EyePosition;
            var turn = MathF.IEEERemainder(player.View.YawRadians - MathF.Atan2(to.X, to.Z), MathF.Tau);
            var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
            player.Look(PlayerInput.None with { Look = new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity });
            if (ReferenceEquals(world.InteractionTarget(player), chest))
            {
                return;
            }
        }

        Assert.Fail("No side of the chest is free to stand on.");
    }
}
