using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1408: "Ring B" and "Two Chambers A", the first rooms drawn by the rules of docs/design/levelbaukasten.md. They
/// lie under tests/rooms/ until the human has played them (<c>--room</c>): the generator only reads assets/rooms/.
/// </summary>
public class ConceptRoomTests
{
    private const string Ring = "combat/ring-b.txt";
    private const string Chambers = "combat/zwei-kammern-a.txt";

    // The quiet entrance zone behind a door: 6 m wide and 4 m deep (in cells). Proposed with the drafts of #1408.
    private const int ZoneWidth = 3;
    private const int ZoneDepth = 2;

    // The free field every combat room needs: 6 x 6 m, in cells.
    private const int FreeField = 3;

    private const int Seeds = 20;

    // A player as good as immortal: the walks ask where bodies get to, not who wins.
    private static readonly Balance Unkillable = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };

    // The most enemies a combat room of level 0 buys, crossbow skeletons among them (a room on its own has distance 0).
    private static readonly Balance Crowded = Unkillable with
    {
        Difficulty = Balance.Default.Difficulty with
        {
            BudgetNear = Balance.Default.Difficulty.BudgetFar,
            BudgetFar = Balance.Default.Difficulty.BudgetFar,
            CrossbowSkeletonFromShare = 0f,
        },
    };

    public static TheoryData<string> BothRooms => [Ring, Chambers];

    [Theory]
    [InlineData(Ring, RoomLayout.Concentric, "split-ring")]
    [InlineData(Chambers, RoomLayout.Nodes, "two-chambers")]
    public void It_is_a_combat_room_of_todays_format_with_a_door_on_every_side(string file, RoomLayout layout, string concept)
    {
        var room = Room(file);

        Assert.Equal(RoomKind.Combat, room.Kind);
        Assert.Equal(layout, room.Layout);
        Assert.Equal(concept, room.Concept);
        Assert.NotNull(room.Idea);
        Assert.Equal(RoomTemplate.RoomCeilingHeight, room.CeilingHeight);
        Assert.Equal(Enum.GetValues<RoomSide>(), room.DoorSlots.Select(slot => slot.Side).Order());

        // What the shipped combat rooms have too (RoomTemplateTests): the size, one chest place, no enemy places.
        Assert.InRange(room.Width, 10, 18);
        Assert.InRange(room.Depth, 10, 18);
        Assert.Single(room.ChestSlots);
        Assert.Empty(room.GhoulSlots);
        Assert.Empty(room.BatSlots);

        // Played without props first (levelbaukasten).
        Assert.Empty(room.PropSlots);
    }

    [Theory]
    [MemberData(nameof(BothRooms))]
    public void Behind_every_door_lies_an_entrance_zone_of_6_by_4_metres_with_nothing_in_it(string file)
    {
        var room = Room(file);

        foreach (var slot in room.DoorSlots)
        {
            var zone = Zone((slot.X, slot.Z), Inwards(slot.Side)).ToList();
            Assert.Equal(ZoneWidth * ZoneDepth, zone.Count);
            Assert.All(zone, cell =>
            {
                Assert.True(IsFloor(room, cell), $"{file}: the zone of the {slot.Side} door has wall at {cell}.");
                Assert.DoesNotContain(cell, room.ChestSlots);
            });
        }
    }

    [Theory]
    [MemberData(nameof(BothRooms))]
    public void A_free_field_of_6_by_6_metres_lies_outside_the_entrance_zones(string file)
    {
        var room = Room(file);
        var taken = room.DoorSlots.SelectMany(slot => Zone((slot.X, slot.Z), Inwards(slot.Side)))
            .Concat(room.ChestSlots)
            .ToHashSet();

        var fields = AllCells(room).Where(corner => Square(corner, FreeField).All(cell => IsFloor(room, cell) && !taken.Contains(cell)));

        Assert.NotEmpty(fields);
    }

    /// <summary>No way is narrower than 4 m: every floor cell is part of a free square of 2 x 2 cells.</summary>
    [Theory]
    [MemberData(nameof(BothRooms))]
    public void No_way_is_narrower_than_4_metres(string file)
    {
        var room = Room(file);

        Assert.All(Floor(room), cell => Assert.True(
            Enumerable.Range(-1, 2).SelectMany(dx => Enumerable.Range(-1, 2).Select(dz => (cell.X + dx, cell.Z + dz)))
                .Any(corner => Square(corner, 2).All(other => IsFloor(room, other))),
            $"{file}: the floor at {cell} is only one cell wide."));
    }

    /// <summary>The blocks one can walk round: the two halves of the split core; the middle wall and the two pillars.</summary>
    [Theory]
    [InlineData(Ring, 2)]
    [InlineData(Chambers, 3)]
    public void It_has_its_blocks_to_walk_around(string file, int blocks)
    {
        var room = Room(file);
        var solid = AllCells(room).Where(cell => !IsFloor(room, cell)).ToHashSet();
        var freeStanding = 0;
        while (solid.Count > 0)
        {
            var block = Flood(solid.First(), solid.Contains, withDiagonals: true);
            solid.ExceptWith(block);
            var atTheEdge = block.Any(cell => cell.X == 0 || cell.Z == 0 || cell.X == room.Width - 1 || cell.Z == room.Depth - 1);
            freeStanding += atTheEdge ? 0 : 1;
        }

        Assert.Equal(blocks, freeStanding);
    }

    [Fact]
    public void The_two_chambers_are_joined_by_exactly_two_passages()
    {
        var room = Room(Chambers);
        (int X, int Z)[] west = [(3, 5), (4, 5)];
        (int X, int Z)[] east = [(9, 5), (10, 5)];
        var north = (X: 7, Z: 1);
        var south = (X: 4, Z: 14);

        bool Joined(params (int X, int Z)[] shut) =>
            Flood(north, cell => IsFloor(room, cell) && !shut.Contains(cell)).Contains(south);

        Assert.True(Joined(west), "Only the eastern passage left.");
        Assert.True(Joined(east), "Only the western passage left.");
        Assert.False(Joined([.. west, .. east]), "With both passages shut there is still a way.");
    }

    /// <summary>The real movement, tick by tick: from each door a player gets to every cell of the floor and back.</summary>
    [Theory]
    [MemberData(nameof(BothRooms))]
    public void A_player_can_walk_from_every_door_to_every_cell_and_every_other_door(string file)
    {
        var template = Room(file);
        foreach (var turned in FourWays(template))
        {
            var preview = new RoomPreview(turned, withEnemies: false);
            var world = preview.NewWorld(0, Unkillable);
            var level = world.Level;
            var inFrontOfDoors = turned.DoorSlots
                .Select(slot => (X: slot.X + Inwards(slot.Side).X + 1, Z: slot.Z + Inwards(slot.Side).Z + 1))
                .ToList();
            var goals = Floor(turned).Select(cell => (X: cell.X + 1, Z: cell.Z + 1)).Concat(inFrontOfDoors).Append(inFrontOfDoors[0]);

            // The doorway first: the way starts there.
            Walk(world, (preview.Entrance.X + preview.Inwards.X, preview.Entrance.Z + preview.Inwards.Z));
            foreach (var goal in goals)
            {
                foreach (var step in Way(level, CellOf(world.Player.Position), goal))
                {
                    Walk(world, step);
                }

                Assert.Equal(goal, CellOf(world.Player.Position));
            }
        }
    }

    /// <summary>
    /// The entrance stays quiet in the real flow: a player walks in through each of the four doors (the room turned and
    /// mirrored), and in the tick the room shuts no enemy comes out within the entrance zone of that door.
    /// </summary>
    [Theory]
    [MemberData(nameof(BothRooms))]
    public void Walking_in_no_enemy_comes_out_in_the_entrance_zone(string file)
    {
        var doorsTried = new HashSet<string>();
        foreach (var turned in EightWays(Room(file)))
        {
            var preview = new RoomPreview(turned);
            var zone = Zone(preview.Entrance, preview.Inwards).ToHashSet();
            var slot = turned.DoorSlots[0];
            doorsTried.Add($"{slot.Side} {slot.X}/{slot.Z} {turned.Width}");
            for (var seed = 0; seed < Seeds; seed++)
            {
                var world = preview.NewWorld(seed, Crowded);

                WalkInUntilSealed(world);

                var enemies = world.Rooms[0].Enemies;
                Assert.NotEmpty(enemies);
                Assert.All(enemies, enemy => Assert.False(
                    zone.Contains(CellOf(enemy.Body.Position)),
                    $"{file}, seed {seed}, {slot.Side} door: an enemy comes out at {CellOf(enemy.Body.Position)}."));
            }
        }

        Assert.True(doorsTried.Count > 4, "The turned and mirrored rooms were all entered by the same door.");
    }

    /// <summary>
    /// A ground enemy that is after a player at the door gets there from wherever in the room it comes out - one enemy
    /// at a time, starting on every second floor cell each way, without the rule that moves it away from players. It is hit once: an enemy that
    /// cannot see a player (a block in between) waits where it is until it is hit.
    /// </summary>
    [Theory]
    [InlineData(Ring, GroundEnemy.Ghoul)]
    [InlineData(Ring, GroundEnemy.StrongGhoul)]
    [InlineData(Ring, GroundEnemy.CryptWarden)]
    [InlineData(Chambers, GroundEnemy.Ghoul)]
    [InlineData(Chambers, GroundEnemy.StrongGhoul)]
    [InlineData(Chambers, GroundEnemy.CryptWarden)]
    public void A_ground_enemy_gets_to_the_player_from_all_over_the_room(string file, GroundEnemy kind)
    {
        var balance = Unkillable with
        {
            Difficulty = Balance.Default.Difficulty with { PlayerDistance = 0f },
            Variants = kind == GroundEnemy.StrongGhoul
                ? new VariantsBalance { Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } }
                : Balance.Default.Variants,
        };
        var stuck = new List<string>();
        foreach (var turned in FourWays(Room(file)))
        {
            var built = new RoomPreview(turned, withEnemies: false).Build(0, balance);
            var preview = new RoomPreview(turned);
            foreach (var start in built.Rooms[0].FloorCells.Where(cell => cell.X % 2 == 0 && cell.Z % 2 == 0))
            {
                var level = kind == GroundEnemy.CryptWarden
                    ? built.Level.WithEnemies([], [], wardenCells: [start])
                    : built.Level.WithEnemies([start], []);
                var world = new GameWorld(level, 0, balance, [], built.Rooms);
                var inside = (X: preview.Entrance.X + preview.Inwards.X, Z: preview.Entrance.Z + preview.Inwards.Z);
                PhotoStudio.Face(world.Player, Middle(inside, world.Player.EyePosition.Y));

                WalkInUntilSealed(world);

                var enemy = world.Rooms[0].Enemies[0];
                var arrived = false;
                var hit = false;
                for (var tick = 0; tick < SimulationClock.SecondsToTicks(30f) && !arrived; tick++)
                {
                    world.Tick(PlayerInput.None);
                    if (!hit && enemy.IsOut)
                    {
                        enemy.TakeDamage(1, []);
                        hit = true;
                    }

                    var gap = enemy.Body.Position - world.Player.Position;
                    arrived = new Vector2(gap.X, gap.Z).Length() < 2.5f;
                }

                if (!arrived)
                {
                    stuck.Add($"door {turned.DoorSlots[0].Side}: from {start} it ends at {CellOf(enemy.Body.Position)}, player at {CellOf(world.Player.Position)}, noticed: {enemy.HasNoticed(world.Player)}");
                }
            }
        }

        Assert.True(stuck.Count == 0, $"{file}: a {kind} never got to the player {stuck.Count} times.\n{string.Join('\n', stuck.Take(40))}");
    }

    /// <summary>
    /// Every kind of normal enemy - and the elites - can turn up: levels of level 0 whose only combat rooms are these two,
    /// so the generator accepts them and treats them like any other. The game itself does not read tests/rooms/.
    /// </summary>
    [Fact]
    public void Built_into_levels_each_room_gets_every_kind_of_enemy()
    {
        var shipped = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
        var zero = new LevelZero([.. shipped.Where(room => room.Kind != RoomKind.Combat), Room(Ring), Room(Chambers)]);
        var met = new Dictionary<string, HashSet<string>> { [Ring] = [], [Chambers] = [] };

        for (var seed = 0; seed < 60; seed++)
        {
            var world = zero.NewRun(seed, Balance.Default);

            foreach (var room in world.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                met[room.TemplateName].UnionWith(room.Enemies.Select(KindOf));
            }
        }

        Assert.All(met.Values, kinds => Assert.Equal(
            ["Bat", "CrossbowSkeleton", "CryptWarden", "Ghoul", "strong Ghoul"], kinds.Order(StringComparer.Ordinal)));
    }

    public enum GroundEnemy
    {
        Ghoul,
        StrongGhoul,
        CryptWarden,
    }

    private static string KindOf(IEnemy enemy) =>
        enemy is Ghoul { IsVariant: true } ? "strong Ghoul" : enemy.GetType().Name;

    private static RoomTemplate Room(string file) => RoomPreview.Load(RepositoryFiles.Find($"tests/rooms/{file}"));

    // In four turns each of the four doors is once the first one, the one a preview opens.
    private static IEnumerable<RoomTemplate> FourWays(RoomTemplate room) => Enumerable.Range(0, 4).Select(room.Rotated);

    private static IEnumerable<RoomTemplate> EightWays(RoomTemplate room) => FourWays(room).Concat(FourWays(room.Mirrored()));

    private static (int X, int Z) Inwards(RoomSide side) => side switch
    {
        RoomSide.North => (0, 1),
        RoomSide.South => (0, -1),
        RoomSide.West => (1, 0),
        _ => (-1, 0),
    };

    // The cells of the entrance zone behind a door: ZoneDepth cells inwards, ZoneWidth cells side by side.
    private static IEnumerable<(int X, int Z)> Zone((int X, int Z) door, (int X, int Z) inwards) =>
        from deep in Enumerable.Range(1, ZoneDepth)
        from side in Enumerable.Range(-(ZoneWidth / 2), ZoneWidth)
        select (door.X + (inwards.X * deep) + (inwards.Z * side), door.Z + (inwards.Z * deep) + (inwards.X * side));

    private static IEnumerable<(int X, int Z)> AllCells(RoomTemplate room) =>
        Enumerable.Range(0, room.Width).SelectMany(x => Enumerable.Range(0, room.Depth).Select(z => (x, z)));

    private static bool IsFloor(RoomTemplate room, (int X, int Z) cell) =>
        cell.X >= 0 && cell.Z >= 0 && cell.X < room.Width && cell.Z < room.Depth && !room.CellAt(cell.X, cell.Z).IsSolid;

    private static IEnumerable<(int X, int Z)> Floor(RoomTemplate room) => AllCells(room).Where(cell => IsFloor(room, cell));

    private static IEnumerable<(int X, int Z)> Square((int X, int Z) corner, int size) =>
        Enumerable.Range(0, size).SelectMany(dx => Enumerable.Range(0, size).Select(dz => (corner.X + dx, corner.Z + dz)));

    private static HashSet<(int X, int Z)> Flood((int X, int Z) start, Func<(int X, int Z), bool> open, bool withDiagonals = false)
    {
        var seen = new HashSet<(int X, int Z)> { start };
        var next = new Queue<(int X, int Z)>([start]);
        while (next.TryDequeue(out var cell))
        {
            foreach (var neighbour in Neighbours(cell, withDiagonals).Where(open).Where(seen.Add))
            {
                next.Enqueue(neighbour);
            }
        }

        return seen;
    }

    private static IEnumerable<(int X, int Z)> Neighbours((int X, int Z) cell, bool withDiagonals) =>
        from dx in Enumerable.Range(-1, 3)
        from dz in Enumerable.Range(-1, 3)
        where (dx != 0 || dz != 0) && (withDiagonals || dx == 0 || dz == 0)
        select (cell.X + dx, cell.Z + dz);

    // The shortest way over floor cells from one cell to another, without the first.
    private static IEnumerable<(int X, int Z)> Way(Level level, (int X, int Z) from, (int X, int Z) to)
    {
        var before = new Dictionary<(int X, int Z), (int X, int Z)> { [to] = to };
        var next = new Queue<(int X, int Z)>([to]);
        while (next.TryDequeue(out var cell))
        {
            foreach (var neighbour in Neighbours(cell, withDiagonals: false)
                .Where(other => !level[other.X, other.Z].IsSolid && !before.ContainsKey(other)))
            {
                before[neighbour] = cell;
                next.Enqueue(neighbour);
            }
        }

        Assert.True(before.ContainsKey(from), $"There is no way from {from} to {to}.");
        for (var at = from; at != to; at = before[at])
        {
            yield return before[at];
        }
    }

    // Walks the player, turned towards it, to the middle of the next cell.
    private static void Walk(GameWorld world, (int X, int Z) cell)
    {
        for (var tick = 0; tick < SimulationClock.TicksPerSecond * 2; tick++)
        {
            var target = Middle(cell, world.Player.EyePosition.Y);
            var gap = target - world.Player.EyePosition;
            if (new Vector2(gap.X, gap.Z).Length() < 0.3f)
            {
                return;
            }

            PhotoStudio.Face(world.Player, target);
            world.Tick(PlayerInput.None with { Move = new(0f, 1f) });
        }

        Assert.Fail($"The player did not get to the cell {cell}; he stands at {world.Player.Position}.");
    }

    // Straight ahead through the doorway until the grates fall.
    private static void WalkInUntilSealed(GameWorld world)
    {
        for (var tick = 0; tick < SimulationClock.TicksPerSecond * 2; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new(0f, 1f) });
            if (world.Events.OfType<RoomSealed>().Any())
            {
                return;
            }
        }

        Assert.Fail("The room never shut.");
    }

    private static (int X, int Z) CellOf(Vector3 position) => Level.ToGrid(position.X, position.Z);

    private static Vector3 Middle((int X, int Z) cell, float height) =>
        new((cell.X + 0.5f) * Level.CellSize, height, (cell.Z + 0.5f) * Level.CellSize);
}
