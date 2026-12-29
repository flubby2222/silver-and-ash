using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1530: where Gorm's dead body comes to lie is fixed in the tick he dies (<see cref="Gorm.CorpseSlide"/>), with
/// the door of his room still shut and the staircase not yet risen. His loot and his view use that one value. These
/// tests die him through the real tick and hold what the tick drops against the body as his view draws it.
/// </summary>
public class GormCorpseSlideTests
{
    // The boss door of the portal world: the middle of its passage and the plane of its wall.
    private const float MiddleX = 10f;
    private const float DoorPlaneZ = 9f;
    private const float Round = BodySizes.Pickup.Radius * 0.7f;

    // The cell of the boss door in each of the two worlds.
    private static readonly (int X, int Z) PortalDoor = (4, 4);
    private static readonly (int X, int Z) HallDoor = (3, 1);

    /// <summary>
    /// Before the shut boss door with its stone portal, every way he can face there: no piece lies under the drawn body,
    /// and nothing of the body is in a wall or in the portal stone. Worked out again after the tick - the door open then -
    /// the body would often lie elsewhere.
    /// </summary>
    [Fact]
    public void Dying_before_the_boss_door_the_drawn_body_lies_over_no_piece_and_in_no_stone()
    {
        var wrong = new List<string>();
        var (cases, elsewhereLater) = (0, 0);
        foreach (var x in new[] { 6.5f, 8.5f, 10f, 11.5f, 13.5f })
        {
            foreach (var z in new[] { 11.25f, 12.25f, 13.25f, 14.25f })
            {
                for (var step = 0; step < 16; step++)
                {
                    var world = PortalWorld();
                    var portal = Assert.Single(world.Level.Portals);
                    EnterThePortalDoor(world);
                    if (!DiesThroughTheTick(world, PortalDoor, new Vector3(x, 0f, z), step, out var events))
                    {
                        continue;
                    }

                    cases++;
                    var gorm = world.Gorm!;
                    elsewhereLater += Vector3.Distance(gorm.CorpseSlide, GormCorpse.Slide(world.Level, null, gorm.Position, gorm.Facing)) > 0.1f ? 1 : 0;
                    var body = GormDeadBody.Drawn(gorm);
                    var stone = body.Count(corner => world.Level.CellAt(corner).IsSolid || portal.Contains(corner));
                    if (stone > 0)
                    {
                        wrong.Add($"({x}|{z}) facing {step * 22.5f}°: {stone} corners in the stone");
                    }

                    wrong.AddRange(UnderTheBody(body, events).Select(name => $"({x}|{z}) facing {step * 22.5f}°: the body lies over the {name}"));
                }
            }
        }

        Assert.True(cases > 250, $"Only {cases} cases - the test would prove nothing.");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {cases}:\n{string.Join('\n', wrong.Take(20))}");
        Assert.True(elsewhereLater > 20, $"Only {elsewhereLater} bodies would lie elsewhere after the tick - the test would prove nothing.");
    }

    /// <summary>
    /// Beside the place where the staircase rises with his death: it rises neither through the drawn body nor does the
    /// body lie over a piece.
    /// </summary>
    [Fact]
    public void Dying_beside_the_coming_staircase_the_drawn_body_lies_clear_of_it_and_of_every_piece()
    {
        var wrong = new List<string>();
        var cases = 0;
        foreach (var dx in new[] { -2.5f, -1.5f, 0f, 1.5f, 2.5f })
        {
            foreach (var dz in new[] { -3f, -1.75f, 1.75f, 3f })
            {
                for (var step = 0; step < 8; step++)
                {
                    var world = GormHallWorld(seed: 1, balance: Tough);
                    EnterGormHall(world);
                    var (cellX, cellZ) = Stairs.CellIn(world.Rooms[1].Cells);
                    var stairs = world.Level.CellCenter(cellX, cellZ);
                    if (!DiesThroughTheTick(world, HallDoor, stairs + new Vector3(dx, 0f, dz), step * 2, out var events))
                    {
                        continue;
                    }

                    cases++;
                    var risen = Assert.Single(world.Level.Stairs);
                    var body = GormDeadBody.Drawn(world.Gorm!);
                    var inside = body.Count(corner => Vector2.Distance(new Vector2(corner.X, corner.Z), risen.Centre) < StairsBody.Radius);
                    if (inside > 0)
                    {
                        wrong.Add($"({dx}|{dz}) facing {step * 45}°: {inside} corners in the staircase");
                    }

                    wrong.AddRange(UnderTheBody(body, events).Select(name => $"({dx}|{dz}) facing {step * 45}°: the body lies over the {name}"));
                }
            }
        }

        Assert.True(cases > 100, $"Only {cases} cases - the test would prove nothing.");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {cases}:\n{string.Join('\n', wrong.Take(20))}");
    }

    /// <summary>
    /// Burnt to death at the end of a tick, after the loot's turn: the room clears in that tick, the loot falls in the
    /// next - and the body lies where it was laid with the door still shut.
    /// </summary>
    [Fact]
    public void Burnt_to_death_the_body_is_laid_before_the_door_opens()
    {
        var world = PortalWorld();
        var gorm = world.Gorm!;
        EnterThePortalDoor(world);
        Assert.True(TurnedInTheShutRoom(world, PortalDoor, new Vector3(8.5f, 0f, 11.25f), Way(6)));
        var shut = GormCorpse.Slide(world.Level, null, gorm.Position, gorm.Facing);
        gorm.TakeDamage(gorm.Health - 1, new List<GameEvent>());
        world.ApplyStatus(gorm, StatusKind.CleansingFlame, world.Player);

        for (var tick = 0; tick < 600 && !gorm.IsDead; tick++)
        {
            ((IEnemy)gorm).PlaceAt(new Vector3(8.5f, 0f, 11.25f));
            world.Tick(PlayerInput.None);
        }

        Assert.True(gorm.IsDead, "He never burnt to death.");
        Assert.False(world.Rooms[1].IsSealed, "The room did not clear in the tick he died.");
        Assert.True(
            Vector3.Distance(shut, GormCorpse.Slide(world.Level, null, gorm.Position, gorm.Facing)) > 0.1f,
            "With the door open he would lie in the same place - the test would prove nothing.");
        Assert.Equal(shut, gorm.CorpseSlide);
    }

    [Fact]
    public void A_living_Gorm_lies_nowhere_and_a_dead_one_is_laid_down_once()
    {
        var level = LevelParser.Parse("#####\n#P..#\n#...#\n#####");
        var gorm = new Gorm(1, new Vector3(5f, 0f, 5f), new Random(1));
        gorm.LayDown(level, null);
        Assert.Equal(Vector3.Zero, gorm.CorpseSlide);

        gorm.TakeDamage(gorm.Health, new List<GameEvent>());
        gorm.LayDown(level, null);
        var laid = gorm.CorpseSlide;
        gorm.LayDown(LevelParser.Parse("P....\n.....\n.....\n....."), null);

        Assert.NotEqual(Vector3.Zero, laid);
        Assert.Equal(laid, gorm.CorpseSlide);
    }

    private static Vector3 Way(int step)
    {
        var turn = step * MathF.Tau / 16f;
        return new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn));
    }

    // In the sealed boss room he turns to a player a step away in one of 16 ways and dies in the next tick. False if no
    // player can stand there or he does not turn to them.
    private static bool DiesThroughTheTick(
        GameWorld world, (int X, int Z) door, Vector3 fell, int step, out IReadOnlyList<GameEvent> events)
    {
        events = [];
        if (!TurnedInTheShutRoom(world, door, fell, Way(step)))
        {
            return false;
        }

        var gorm = world.Gorm!;
        gorm.TakeDamage(gorm.Health, new List<GameEvent>());
        world.Tick(PlayerInput.None);
        events = [.. world.Events];
        return true;
    }

    // Three metres before the door: F opens it, walking on takes the player in and the room seals.
    private static void EnterThePortalDoor(GameWorld world)
    {
        world.Player.PlaceAt(new Vector3(MiddleX, 0f, DoorPlaneZ - 3f));
        world.Tick(PlayerInput.None with { Interact = true });
        for (var tick = 0; tick < 5 * SimulationClock.TicksPerSecond && !world.Rooms[1].IsSealed; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }

        Assert.True(world.Rooms[1].IsSealed, "The boss room never sealed - the test would prove nothing.");
    }

    private static bool TurnedInTheShutRoom(GameWorld world, (int X, int Z) door, Vector3 fell, Vector3 way)
    {
        // The boss door only swings shut once the room seals, and blocks from its hard stop on.
        for (var tick = 0; tick < 5 * SimulationClock.TicksPerSecond && !world.Level[door.X, door.Z].IsSolid; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.True(world.Level[door.X, door.Z].IsSolid, "The door never shut - the test would prove nothing.");
        var spot = fell + (way * 1.3f);
        if (world.Level.CellAt(spot).IsSolid)
        {
            return false;
        }

        var gorm = world.Gorm!;
        for (var tick = 0; tick < 3 * SimulationClock.TicksPerSecond && Vector3.Dot(gorm.Facing, way) < 0.999f; tick++)
        {
            ((IEnemy)gorm).PlaceAt(fell);
            world.Player.PlaceAt(spot);
            world.Tick(PlayerInput.None);
        }

        ((IEnemy)gorm).PlaceAt(fell);
        return Vector3.Dot(gorm.Facing, way) >= 0.999f;
    }

    // The names of the pieces the tick dropped that the body lies over, seen from above.
    private static IEnumerable<string> UnderTheBody(Vector3[] body, IReadOnlyList<GameEvent> events)
    {
        (string Name, Vector3 Position, float Footprint)[] pieces =
        [
            ("silver", Assert.Single(events.OfType<SilverDropped>()).Position, Round),
            ("vial", Assert.Single(events.OfType<PickupDropped>()).Position, Round),
            .. events.OfType<EquipmentDropped>().Select(drop => ("piece", drop.Position, EquipmentDrop.BoxRadius)),
        ];
        Assert.True(pieces.Length > 2, "Gorm dropped no equipment - the test would prove nothing.");
        return [.. pieces.Where(piece => GormDeadBody.LiesOver(body, piece.Position, piece.Footprint)).Select(piece => piece.Name)];
    }

    // A start room and a boss room behind a boss door with its stone portal (as in BossPortalNeighbourTests).
    private static GameWorld PortalWorld()
    {
        var map = string.Join('\n',
            "#....P...#",
            "#........#",
            "#........#",
            "#........#",
            "####..####",
            "#........#",
            "#....T...#",
            "#........#",
            "#........#",
            "#........#",
            "#........#",
            "#........#",
            "##########");
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 10, 4, 0, Rows(0, 3), [], []),
            new(1, RoomKind.Boss, "boss", 0, 5, 10, 7, 1, Rows(5, 11), [], []),
        ];
        LevelDoor[] doors = [new(4, 4, 0, 1, RoomSide.South, DoorKind.Boss) { MoreCells = [(5, 4)] }];
        var world = new GameWorld(LevelParser.Parse(map), 1, Tough, doors, rooms);
        Assert.Equal(new Vector2(MiddleX, DoorPlaneZ), Assert.Single(world.Level.Portals).Middle);
        return world;

        static List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => Enumerable.Range(1, 8).Select(x => (x, z))).ToList();
    }
}
