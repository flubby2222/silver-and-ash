using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #987: no enemy comes out nearer than <see cref="DifficultyBalance.PlayerDistance"/> to ANY player. The earlier
/// tests (issue #445) put the player by hand on an enemy's start cell; here the player really walks in through a door
/// of every combat room, tick by tick, and the distance of every enemy is measured in the tick it is out (before, the
/// distance held only in the tick the room sealed: whoever kept running in was in front of it when it came out).
/// </summary>
public class EnemyMinimumDistanceTests
{
    private const int Seeds = 100;

    private static readonly LevelZero LevelZero = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    private static readonly Balance Balance = Balance.Default;

    private static (int X, int Z) Cell(Vector3 position) => Level.ToGrid(position.X, position.Z);

    private static float FlatMetres(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    /// <summary>One way into a room: the cell in front of the door outside, and the direction in (a unit step).</summary>
    private static IEnumerable<((int X, int Z) Outside, (int X, int Z) Step, LevelDoor Door)> Entrances(GeneratedLevel generated, PlacedRoom room)
    {
        var floor = room.FloorCells.ToHashSet();
        foreach (var door in generated.Doors.Where(door => (door.RoomA == room.Index || door.RoomB == room.Index) && door.Kind == DoorKind.Normal))
        {
            foreach (var step in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var inside = (door.X + step.Item1, door.Z + step.Item2);
                var outside = (door.X - step.Item1, door.Z - step.Item2);
                if (floor.Contains(inside) && !floor.Contains(outside) && !generated.Level[outside.Item1, outside.Item2].IsSolid)
                {
                    yield return (outside, step, door);
                }
            }
        }
    }

    private static GameWorld WorldAt(GeneratedLevel generated, int seed, (int X, int Z) start, Balance balance)
    {
        var level = generated.Level;
        var cells = new Cell[level.Width, level.Depth];
        for (var x = 0; x < level.Width; x++)
        {
            for (var z = 0; z < level.Depth; z++)
            {
                cells[x, z] = level[x, z];
            }
        }

        var moved = new Level(
            cells, start.X, start.Z, level.DummyPositions.Select(Cell), level.GhoulPositions.Select(Cell),
            level.BatPositions.Select(Cell), level.BossPositions.Select(Cell), level.WardenPositions.Select(Cell));
        return new GameWorld(moved, seed, balance, generated.Doors, generated.Rooms, generated.Chests);
    }

    private static IEnumerable<IEnemy> InRoom(GameWorld world, RoomState room) =>
        world.Enemies.Where(enemy => room.Cells.Contains(Cell(enemy.Body.Position)));

    /// <summary>Walks a player in through the entrance; returns the world in the tick the room sealed, or null.</summary>
    private static GameWorld? WalkIn(GeneratedLevel generated, int seed, PlacedRoom plan, ((int X, int Z) Outside, (int X, int Z) Step, LevelDoor Door) way, Balance balance)
    {
        GameWorld world;
        try
        {
            world = WorldAt(generated, seed, way.Outside, balance);
        }
        catch (ArgumentException)
        {
            return null;
        }

        var yaw = MathF.Atan2(way.Step.X, way.Step.Z);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(-yaw / ControlSettings.MouseSensitivity, 0f) });
        var room = world.Rooms[plan.Index];
        world.Tick(PlayerInput.None with { Interact = true });
        for (var tick = 0; tick < 600 && !room.IsSealed; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }

        return room.IsSealed ? world : null;
    }

    private static readonly int EmergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);

    // Time enough for an enemy to give way a few times and still come out.
    private static readonly int Window = 10 * EmergeTicks;

    // Walks in at every combat room by its first way in and keeps on walking straight ahead. Returns, for every enemy of
    // the room, how near the nearest player is in the first tick it is out - and counts the rooms entered.
    private static (List<string> TooNear, int Entered, int Checked) WalkIntoEveryRoom(Balance balance)
    {
        var tooNear = new List<string>();
        var entered = 0;
        var checkedEnemies = 0;
        var least = balance.Difficulty.PlayerDistance;
        for (var seed = 0; seed < Seeds; seed++)
        {
            var generated = LevelZero.Build(seed, balance);
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, balance);
                    if (world is null)
                    {
                        continue;
                    }

                    entered++;
                    var room = world.Rooms[plan.Index];
                    var enemies = InRoom(world, room).Where(enemy => !enemy.IsDead).ToList();
                    var seen = new HashSet<int>();
                    for (var tick = 0; tick <= Window && seen.Count < enemies.Count; tick++)
                    {
                        foreach (var enemy in enemies.Where(enemy => enemy.IsOut && seen.Add(enemy.Id)))
                        {
                            checkedEnemies++;
                            var near = world.Players.Min(player => FlatMetres(enemy.Body.Position, player.Position));
                            if (near < least)
                            {
                                tooNear.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} is out {near:F2} m from a player.");
                            }
                        }

                        world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
                    }

                    // An enemy that never comes out would hide a violation - and softlock the room.
                    tooNear.AddRange(enemies.Where(enemy => !seen.Contains(enemy.Id))
                        .Select(enemy => $"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} never comes out."));
                }
            }
        }

        return (tooNear, entered, checkedEnemies);
    }

    [Fact]
    public void No_enemy_comes_out_nearer_than_the_player_distance_to_a_player_who_keeps_walking_in()
    {
        var (tooNear, entered, checkedEnemies) = WalkIntoEveryRoom(Balance);

        Assert.True(entered > 500, $"Only {entered} rooms entered.");
        Assert.True(checkedEnemies > 1000, $"Only {checkedEnemies} enemies measured.");
        Assert.True(tooNear.Count == 0, $"{tooNear.Count} of {checkedEnemies} enemies, in {tooNear.Select(line => line.Split(',')[0]).Distinct().Count()} of {Seeds} seeds: {string.Join(" | ", tooNear.Take(5))}");
    }

    [Fact]
    public void An_enemy_in_the_way_of_a_walking_player_gives_way_while_it_comes_out()
    {
        // The case really happens: while they come out, enemies of 20 seeds sink back and come out on another cell (counted
        // as: an enemy stands elsewhere when it is out than in the tick the room seals).
        var moved = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var generated = LevelZero.Build(seed, Balance);
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, Balance);
                    if (world is null)
                    {
                        continue;
                    }

                    var enemies = InRoom(world, world.Rooms[plan.Index]).Where(enemy => !enemy.IsDead).ToList();
                    var starts = enemies.ToDictionary(enemy => enemy.Id, enemy => enemy.Body.Position);
                    var seen = new HashSet<int>();
                    for (var tick = 0; tick <= Window && seen.Count < enemies.Count; tick++)
                    {
                        // Where each one is in the first tick it is out (after that a ghoul walks).
                        moved += enemies.Count(enemy => enemy.IsOut && seen.Add(enemy.Id) && enemy.Body.Position != starts[enemy.Id]);
                        world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
                    }
                }
            }
        }

        Assert.True(moved > 0, "No enemy ever gave way to the walking player.");
    }

    [Fact]
    public void Where_no_cell_keeps_the_distance_the_enemies_still_come_out_and_the_room_clears()
    {
        // The error branch: a player distance no room can keep. An enemy that cannot give way stays where it is - it must
        // not sink back again and again (then it would never come out and the sealed room never clear).
        var balance = Balance with { Difficulty = Balance.Difficulty with { PlayerDistance = 1000f } };
        var rooms = 0;
        for (var seed = 0; seed < 15; seed++)
        {
            var generated = LevelZero.Build(seed, balance);
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, balance);
                    if (world is null)
                    {
                        continue;
                    }

                    rooms++;
                    var room = world.Rooms[plan.Index];
                    var enemies = InRoom(world, room).Where(enemy => !enemy.IsDead).ToList();
                    for (var tick = 0; tick <= EmergeTicks + 1; tick++)
                    {
                        world.Tick(PlayerInput.None);
                    }

                    Assert.All(enemies, enemy => Assert.True(enemy.IsOut, $"Seed {seed}, room {plan.Index}: enemy {enemy.Id} never comes out."));
                    foreach (var enemy in enemies)
                    {
                        ((ITarget)enemy).TakeDamage(10_000, []);
                    }

                    world.Tick(PlayerInput.None);
                    Assert.True(room.IsCleared, $"Seed {seed}, room {plan.Index}: never cleared.");
                }
            }
        }

        Assert.True(rooms > 50, $"Only {rooms} rooms entered.");
    }
}
