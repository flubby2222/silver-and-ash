using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

// Issue #1041: silver in a cleared room flies to the nearest living player.
public class SilverCollectTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    // Room 0 (start) in row 0, door A in row 1, room 1 (combat) in rows 2-5, door B in row 6, room 2 (corridor) in rows 7-8.
    private const string OneGhoul = "#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#\n##.##\n#...#\n#...#";
    private const string TwoGhouls = "#.P.#\n##.##\n#...#\n#G..#\n#.G.#\n#...#\n##.##\n#...#\n#...#";

    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    // Every ghoul drops exactly 2 silver; nothing else drops.
    private static readonly Balance TwoSilverPerGhoul = Balance.Default with
    {
        // Issue #978: the walk to the chest keeps its timing - the faster pace of a cleared level is not what is tested here.
        Player = Balance.Default.Player with { EmptyLevelSpeedFactor = 1f },
        Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
        Silver = Balance.Default.Silver with { GhoulChance = 1f, GhoulMin = 2, GhoulMax = 2 },
        Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f },
    };

    private static List<(int X, int Z)> Rows(int from, int to) =>
        Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();

    private static GameWorld World(string map, Balance balance, params ChestPlan[] chests) => World(map, balance, true, chests);

    private static GameWorld World(string map, Balance balance, bool cannotDie, params ChestPlan[] chests)
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 4, 1, Rows(2, 5), [(2, 4)], []),
            new(2, RoomKind.Corridor, "corridor", 0, 7, 5, 2, 2, Rows(7, 8), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South)];
        return new GameWorld(LevelParser.Parse(map), 1, balance, doors, rooms, chests: chests) { PlayersCannotDie = cannotDie };
    }

    // Opens door A and walks in until the room seals.
    private static void Enter(GameWorld world)
    {
        Run(world, PressF, 1);
        Run(world, Forward, 3 * Second, () => world.Rooms[1].IsEntered);
        Assert.True(world.Rooms[1].IsSealed);
    }

    private static void Kill(ITarget target) => target.TakeDamage(1_000_000, []);

    // Ticks until the world has no silver on the floor any more (at most 10 s) and returns the events.
    private static List<GameEvent> RunUntilNoSilverLies(GameWorld world, int maxTicks = 10 * 60) =>
        Run(world, PlayerInput.None, maxTicks, () => world.SilverPiles.Count == 0);

    [Fact]
    public void When_the_last_enemy_dies_all_silver_of_the_room_is_credited_in_finite_time()
    {
        var world = World(OneGhoul, TwoSilverPerGhoul);
        Enter(world);
        var ghoulPlace = world.Ghouls[0].Position;
        Kill(world.Ghouls[0]);

        var events = Run(world, PlayerInput.None, 1);
        Assert.Contains(events, e => e is RoomCleared);
        var pile = Assert.Single(world.SilverPiles);
        Assert.Equal(2, pile.Amount);
        Assert.True(Vector3.Distance(ghoulPlace, world.Player.Position) > 1.5f, "The test needs silver that is out of reach at first.");
        events.AddRange(RunUntilNoSilverLies(world));

        Assert.Empty(world.SilverPiles);
        Assert.Equal(2, world.Player.Silver);
        Assert.Single(events.OfType<SilverTaken>(), taken => taken.PileId == pile.Id && taken.PlayerId == world.Player.Id && taken.Amount == 2);
    }

    [Fact]
    public void The_silver_of_every_enemy_of_the_room_is_credited_with_the_right_sum()
    {
        var world = World(TwoGhouls, TwoSilverPerGhoul);
        Enter(world);
        foreach (var ghoul in world.Ghouls)
        {
            Kill(ghoul);
        }

        var events = Run(world, PlayerInput.None, 1);
        Assert.Contains(events, e => e is RoomCleared);
        Assert.Equal(2, world.SilverPiles.Count);
        RunUntilNoSilverLies(world);

        Assert.Equal(4, world.Player.Silver);
    }

    [Fact]
    public void Silver_flies_only_after_the_delay_and_moves_in_a_straight_line_at_the_balanced_speed()
    {
        var world = World(OneGhoul, TwoSilverPerGhoul);
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        var pile = world.SilverPiles.Single();
        var delay = SimulationClock.SecondsToTicks(Balance.Default.Silver.CollectDelay);
        Assert.True(delay > 3);

        // Until the delay is over it lies still.
        Run(world, PlayerInput.None, delay - 3);
        Assert.False(pile.IsFlying);

        Run(world, PlayerInput.None, 3);
        Assert.True(pile.IsFlying);
        var step = Balance.Default.Silver.FlySpeed * SimulationClock.SecondsPerTick;
        Assert.Equal(step, Vector3.Distance(pile.PreviousPosition, pile.Position), 0.001f);
        var wanted = Vector3.Normalize(world.Player.Position - pile.PreviousPosition);
        Assert.True(Vector3.Dot(wanted, Vector3.Normalize(pile.Position - pile.PreviousPosition)) > 0.999f);
    }

    [Fact]
    public void Silver_in_a_room_that_is_not_cleared_stays_where_it_is()
    {
        var world = World(TwoGhouls, TwoSilverPerGhoul);
        Enter(world);
        Kill(world.Ghouls[0]);

        var events = Run(world, PlayerInput.None, 1);
        var pile = world.SilverPiles.Single();
        Run(world, PlayerInput.None, 1);
        var place = pile.Position;
        events.AddRange(Run(world, PlayerInput.None, 8 * Second, () => world.Rooms[1].IsCleared));

        Assert.DoesNotContain(events, e => e is RoomCleared);
        Assert.False(pile.IsFlying);
        Assert.Equal(place, pile.Position);
        Assert.Equal(0, world.Player.Silver);
    }

    [Fact]
    public void A_chest_opened_in_a_cleared_room_drops_no_silver_at_all()
    {
        var noEnemySilver = TwoSilverPerGhoul with { Silver = TwoSilverPerGhoul.Silver with { GhoulChance = 0f } };
        var world = World(OneGhoul, noEnemySilver, new ChestPlan(2, 3, 1, ItemTier.Rare, false, false));
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        Assert.True(world.Rooms[1].IsCleared);

        Run(world, Forward, 3 * Second, () => world.Player.Position.Z >= 5.4f);
        Run(world, PlayerInput.None, Second / 2);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        var events = Run(world, PressF, 1);

        Assert.Contains(events, e => e is ChestOpened);
        Assert.DoesNotContain(events, e => e is SilverDropped);
        Assert.Empty(world.SilverPiles);
    }

    [Fact]
    public void A_chest_opened_later_in_a_cleared_room_leaves_no_silver_to_collect()
    {
        // The chest stands in the middle of the combat room (cell 2,3); nothing else drops silver.
        var noEnemySilver = TwoSilverPerGhoul with { Silver = TwoSilverPerGhoul.Silver with { GhoulChance = 0f } };
        var world = World(OneGhoul, noEnemySilver, new ChestPlan(2, 3, 1, ItemTier.Rare, false, false));
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        Assert.True(world.Rooms[1].IsCleared);

        Run(world, Forward, 3 * Second, () => world.Player.Position.Z >= 5.4f);
        Run(world, PlayerInput.None, Second / 2);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        var events = Run(world, PressF, 1);
        Assert.Contains(events, e => e is ChestOpened);
        events.AddRange(RunUntilNoSilverLies(world));

        Assert.Equal(0, world.Player.Silver);
        Assert.DoesNotContain(events, e => e is SilverTaken);
    }

    [Fact]
    public void Silver_that_falls_far_from_the_player_in_a_cleared_room_flies_to_them()
    {
        // A real chest drops its silver in front of the opener, who takes it in the same tick (it never flies); no real
        // way makes silver fall out of reach in a cleared room, so the drop is made far away with GameWorld.Drop (internal).
        var noEnemySilver = TwoSilverPerGhoul with { Silver = TwoSilverPerGhoul.Silver with { GhoulChance = 0f } };
        var world = World(OneGhoul, noEnemySilver);
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        Assert.True(world.Rooms[1].IsCleared);
        world.Drop(LootKind.Silver, 7, world.Level.CellCenter(3, 5));

        var pile = world.SilverPiles.Single();
        Assert.True(Vector3.Distance(pile.Position, world.Player.Position) > 2f);
        Run(world, PlayerInput.None, Second, () => pile.IsFlying);
        Assert.True(pile.IsFlying);
        RunUntilNoSilverLies(world);

        Assert.Equal(7, world.Player.Silver);
    }

    [Fact]
    public void Silver_that_has_started_to_fly_follows_the_player_out_of_the_cleared_room()
    {
        // Once the silver has started in the cleared room it must keep flying through the door cell, which belongs to
        // no cleared room, instead of dropping there.
        var world = World(OneGhoul, TwoSilverPerGhoul);
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        var pile = world.SilverPiles.Single();

        // The player leaves the room at once (placed in the corridor) before the silver starts.
        var corridor = world.Level.CellCenter(2, 8);
        world.Player.TeleportTo(corridor);
        var doorZ = world.Level.CellCenter(2, 6).Z;
        var leftTheRoom = false;
        var events = Run(world, PlayerInput.None, 8 * Second, () =>
        {
            leftTheRoom |= pile.IsFlying && pile.Position.Z >= doorZ - 0.25f;
            return world.SilverPiles.Count == 0;
        });

        Assert.True(leftTheRoom, "The silver has to fly out of the cleared room for this test to mean anything.");
        Assert.Empty(world.SilverPiles);
        Assert.Equal(2, world.Player.Silver);
        Assert.Single(events.OfType<SilverTaken>());
    }

    [Fact]
    public void Only_silver_flies_a_key_in_the_cleared_room_stays_where_it_lies()
    {
        var keysToo = TwoSilverPerGhoul with { Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 1f } };
        var world = World(OneGhoul, keysToo);
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        var key = Assert.Single(world.Loot, loot => loot.Kind == LootKind.Key);
        var place = key.Position;

        Run(world, PlayerInput.None, 3 * Second);

        Assert.False(key.IsFlying);
        Assert.Equal(place, key.Position);
        Assert.Equal(0, world.Player.Keys);
        Assert.Equal(2, world.Player.Silver);
    }

    [Fact]
    public void Silver_does_not_fly_when_nobody_lives()
    {
        var world = World(OneGhoul, TwoSilverPerGhoul, false);
        Enter(world);
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        var pile = world.SilverPiles.Single();

        world.Player.TakeDamage(10_000, []);
        Assert.True(world.Player.IsDead);
        Run(world, PlayerInput.None, 3 * Second);

        Assert.False(pile.IsFlying);
        Assert.Single(world.SilverPiles);
    }

    private static Player PlayerAt(float x, float z, int id)
    {
        var player = new Player(LevelParser.Parse("P.........\n..........\n..........\n..........\n.........."), new Random(0)) { Id = id };
        player.TeleportTo(new Vector3(x, 0f, z));
        return player;
    }

    [Fact]
    public void Silver_flies_to_the_nearest_living_player()
    {
        var near = PlayerAt(4f, 0f, 1);
        var far = PlayerAt(9f, 0f, 0);

        Assert.Same(near, SilverMagnet.Nearest(new Vector3(2f, 0f, 0f), [far, near]));
        Assert.Same(far, SilverMagnet.Nearest(new Vector3(8f, 0f, 0f), [near, far]));
    }

    [Fact]
    public void At_equal_distance_the_player_with_the_smaller_id_gets_it()
    {
        var first = PlayerAt(0f, 3f, 0);
        var second = PlayerAt(0f, -3f, 1);

        Assert.Same(first, SilverMagnet.Nearest(Vector3.Zero, [second, first]));
        Assert.Same(first, SilverMagnet.Nearest(Vector3.Zero, [first, second]));
    }

    [Fact]
    public void When_the_target_dies_on_the_way_the_silver_turns_to_the_next_living_player_and_none_means_no_target()
    {
        var near = PlayerAt(4f, 0f, 0);
        var far = PlayerAt(9f, 0f, 1);
        var from = new Vector3(2f, 0f, 0f);
        Assert.Same(near, SilverMagnet.Nearest(from, [near, far]));

        near.TakeDamage(10_000, []);
        Assert.Same(far, SilverMagnet.Nearest(from, [near, far]));

        far.TakeDamage(10_000, []);
        Assert.Null(SilverMagnet.Nearest(from, [near, far]));
    }
}
