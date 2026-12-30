using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1813: in Gorm's hall the staircase rises at the place the fittings of the room name, through a hole in the vault.
/// Measured in the hall as the game builds it, in all eight ways it can lie, and through the real flow: Gorm falls, the
/// staircase rises, a player walks up to it and climbs it.
/// </summary>
public class StairsPlaceTests
{
    private const int Second = SimulationClock.TicksPerSecond;
    private const int Turns = 4;
    private const string Ring = "gewoelbe_loch_ring";

    private static readonly int RiseTicks = SimulationClock.SecondsToTicks(Balance.Default.Gorm.StairsRiseTime) + 1;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };

    private static readonly RoomTemplate Hall =
        RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")).Single(template => template.Kind == RoomKind.Boss && template.Fittings is not null);

    /// <summary>The hall as drawn and mirrored, each in all four quarter turns.</summary>
    public static TheoryData<bool, int> Ways => new()
    {
        { false, 0 }, { false, 1 }, { false, 2 }, { false, 3 }, { true, 0 }, { true, 1 }, { true, 2 }, { true, 3 },
    };

    private static RoomPreview Preview(bool mirrored, int turns) => new((mirrored ? Hall.Mirrored() : Hall).Rotated(turns));

    private static GeneratedLevel Build(bool mirrored, int turns) => Preview(mirrored, turns).Build(1, Balance.Default);

    private static Vector3 PlaceOf(GeneratedLevel hall) =>
        Stairs.PlaceIn(hall.Level, hall.Rooms.Single(room => room.Kind == RoomKind.Boss).FloorCells);

    // ---- Where it is ------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_place_lies_under_the_ring_of_masonry_however_the_hall_lies(bool mirrored, int turns)
    {
        var hall = Build(mirrored, turns);
        var place = PlaceOf(hall);

        Assert.Equal(hall.Fittings.Models.Single(model => model.Model == Ring).Position, place);

        // The same way from Gorm as in the file: 1 m to one side of the middle of his cell and 13 m towards the gate.
        var fromGorm = Vector3.Abs(place - hall.Level.BossPositions.Single());
        Assert.Equal((1f, 13f), (MathF.Min(fromGorm.X, fromGorm.Z), MathF.Max(fromGorm.X, fromGorm.Z)));
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_ceiling_is_open_over_the_four_cells_of_the_place_and_nowhere_else(bool mirrored, int turns)
    {
        var level = Build(mirrored, turns).Level;
        var place = level.StairsPlace!.Value;
        var closed = LevelGeometry.Build(level).Where(face => face.Kind == SurfaceKind.Ceiling)
            .Select(face => (face.A + face.C) / 2f).Select(middle => Level.ToGrid(middle.X, middle.Z)).ToHashSet();
        var missing = Enumerable.Range(0, level.Width).SelectMany(x => Enumerable.Range(0, level.Depth).Select(z => (X: x, Z: z)))
            .Where(cell => !level[cell.X, cell.Z].IsSolid && !closed.Contains(cell)).ToList();

        Assert.Equal(4, missing.Count);
        Assert.All(missing, cell => Assert.Equal(MathF.Sqrt(2f), Vector2.Distance(new Vector2(cell.X + 0.5f, cell.Z + 0.5f) * Level.CellSize, place), 0.001f));
        Assert.Equal(missing.Order(), Stairs.CellsAt(place).Order());
    }

    [Fact]
    public void A_staircase_fills_its_one_cell_in_the_middle_of_it_and_all_four_at_a_corner()
    {
        Assert.Equal([(3, 6)], Stairs.CellsAt(new Vector2(7f, 13f)));
        Assert.Equal([(2, 5), (3, 5), (2, 6), (3, 6)], Stairs.CellsAt(new Vector2(6f, 12f)));
    }

    [Fact]
    public void Without_a_place_among_the_fittings_the_staircase_rises_in_the_middle_cell_under_a_closed_ceiling()
    {
        var bare = WithoutFittings([Hall]).Single();
        var hall = new RoomPreview(bare).Build(1, Balance.Default);
        var cells = hall.Rooms.Single().FloorCells;
        var (x, z) = Stairs.CellIn(cells);

        Assert.Null(hall.Level.StairsPlace);
        Assert.Equal(hall.Level.CellCenter(x, z), PlaceOf(hall));

        // One ceiling for every floor.
        var faces = LevelGeometry.Build(hall.Level);
        Assert.Equal(faces.Count(face => face.Kind == SurfaceKind.Floor), faces.Count(face => face.Kind == SurfaceKind.Ceiling));
    }

    [Fact]
    public void Every_copy_of_a_level_keeps_the_place()
    {
        var level = Build(false, 0).Level;
        var place = level.StairsPlace;
        Assert.NotNull(place);

        Level[] copies =
        [
            level.WithCells([(2, 2, level[2, 2])]), level.WithWallCutouts([]), level.WithSolids([]), level.WithColumns([]), level.WithPortals([]),
            level.WithStairs([]), level.WithProps([]), level.WithLights([]), level.WithLayers([]), level.WithEnemies([], [], [], []),
        ];
        Assert.All(copies, copy => Assert.Equal(place, copy.StairsPlace));
    }

    // ---- What stands around it --------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Ways))]
    public void Nothing_stands_or_lies_where_the_staircase_rises_and_a_player_walks_round_it(bool mirrored, int turns)
    {
        const float Round = Stairs.Radius + (2f * BodySizes.Player.Radius);
        var hall = Build(mirrored, turns);
        var place = PlaceOf(hall);
        Assert.True(hall.Level.Solids.Count > 10, "Hardly anything stands in the hall - the test would prove nothing.");

        Assert.False(CharacterCollision.Overlaps(hall.Level, place, Round), "A column, a chest or a piece of the fittings stands in the way.");

        // The worn path on the floor (weg_1 to 4, 4 mm thick) may run under the foot of the staircase.
        string[] mayBeThere = ["gewoelbe", "weg_"];
        Assert.All(
            hall.Fittings.Models.Where(model => model.Position.Y < Stairs.Height && !mayBeThere.Any(name => model.Model.StartsWith(name, StringComparison.Ordinal))),
            model => Assert.True(FlatDistance(model.Position, place) > Round, $"{model.Model} lies at {model.Position}, the staircase rises at {place}."));
        Assert.DoesNotContain(
            hall.Level.GhoulPositions.Concat(hall.Level.BatPositions).Concat(hall.Level.BossPositions), start => FlatDistance(start, place) < Round);
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void With_the_staircase_standing_every_place_of_the_hall_and_the_way_out_stay_within_reach(bool mirrored, int turns)
    {
        const float Step = 0.2f;
        var (world, stairs) = Standing(mirrored, turns);
        var level = world.Level;
        var open = new HashSet<(int X, int Z)>();
        for (var x = 0; x * Step < level.Width * Level.CellSize; x++)
        {
            for (var z = 0; z * Step < level.Depth * Level.CellSize; z++)
            {
                if (!CharacterCollision.Overlaps(level, new Vector3(x * Step, 0f, z * Step), BodySizes.Player.Radius))
                {
                    open.Add((x, z));
                }
            }
        }

        // From the doorway he came in by.
        var door = level.CellCenter(level.PlayerStartX, level.PlayerStartZ);
        var start = ((int)MathF.Round(door.X / Step), (int)MathF.Round(door.Z / Step));
        var reached = new HashSet<(int X, int Z)> { start };
        var queue = new Queue<(int X, int Z)>([start]);
        while (queue.TryDequeue(out var at))
        {
            foreach (var next in ((int X, int Z)[])[(at.X + 1, at.Z), (at.X - 1, at.Z), (at.X, at.Z + 1), (at.X, at.Z - 1)])
            {
                if (open.Contains(next) && reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        Assert.True(open.Count > 10_000, "Hardly any open floor - the test would prove nothing.");
        Assert.DoesNotContain(open, at => FlatDistance(new Vector3(at.X * Step, 0f, at.Z * Step), stairs.Position) < Stairs.Radius);
        Assert.Empty(open.Except(reached).Select(at => $"{at.X * Step}/{at.Z * Step}"));
    }

    // ---- The real flow ----------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Ways))]
    public void When_gorm_falls_the_staircase_rises_and_a_player_walks_up_to_it_and_climbs_it(bool mirrored, int turns)
    {
        var world = EnterHall(mirrored, turns);
        var gorm = Assert.IsType<Gorm>(world.Gorm);

        gorm.TakeDamage(gorm.Health, []);
        world.Tick(PlayerInput.None);

        Assert.Contains(new StairsRose(), world.Events);
        var stairs = Assert.IsType<Stairs>(world.Stairs);
        var place = world.Level.StairsPlace!.Value;
        Assert.Equal(new Vector3(place.X, 0f, place.Y), stairs.Position);
        Assert.False(stairs.CanInteract);
        Assert.False(world.IsWon);

        RunTicks(world, PlayerInput.None, RiseTicks);
        Assert.True(stairs.CanInteract, "The staircase does not stand.");

        // From behind Gorm, on foot, until F offers the way up.
        world.Player.PlaceAt(gorm.Position + (Vector3.Normalize(stairs.Position - gorm.Position) * 2f));
        LookAt(world, stairs.Position with { Y = world.Player.EyePosition.Y });
        var began = FlatDistance(world.Player.Position, stairs.Position);
        Assert.True(RunUntil(world, Forward, 10 * Second, w => w.InteractionTarget(w.Player) is Stairs), $"The player is stuck at {world.Player.Position}.");
        Assert.True(began - FlatDistance(world.Player.Position, stairs.Position) > 4f, "The player hardly walked - the test would prove nothing.");

        world.Tick(PlayerInput.None with { Interact = true });
        Assert.Contains(new StairsClimbed(world.Player.Id), world.Events);
        Assert.True(world.IsWon);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.9f, 0f)]
    [InlineData(-0.5f, 0.5f)]
    [InlineData(0f, -1.4f)]
    public void A_player_who_stands_on_the_place_is_pushed_beside_the_staircase_and_walks_on(float dx, float dz)
    {
        var world = EnterHall(false, 0);
        var place = world.Level.StairsPlace!.Value;
        world.Player.PlaceAt(new Vector3(place.X + dx, 0f, place.Y + dz));
        var health = world.Player.Health;

        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        RunTicks(world, PlayerInput.None, 2);

        var middle = world.Stairs!.Position;
        Assert.True(
            FlatDistance(world.Player.Position, middle) >= Stairs.Radius + BodySizes.Player.Radius - 0.02f,
            $"The player stands at {world.Player.Position} in the staircase at {middle}.");
        Assert.False(CharacterCollision.Overlaps(world.Level, world.Player.Position, BodySizes.Player.Radius));
        Assert.Equal(health, world.Player.Health);

        LookAt(world, world.Player.EyePosition + (world.Player.Position - middle));
        RunTicks(world, Forward, Second);
        Assert.True(FlatDistance(world.Player.Position, middle) > 4f, $"The player is stuck at {world.Player.Position}.");
    }

    [Fact]
    public void Gorm_dying_round_the_place_lies_with_all_he_drops_clear_of_the_staircase()
    {
        var cases = 0;
        var wrong = new List<string>();
        foreach (var turns in (int[])[0, 1])
        {
            for (var step = 0; step < 24; step++)
            {
                var world = EnterHall(turns == 1, turns);
                var gorm = world.Gorm!;
                var place = world.Level.StairsPlace!.Value;
                // Not on the very place: a body whose feet are there stays, the staircase rises through him.
                var aside = new Vector3(MathF.Sin(step), 0f, MathF.Cos(step)) * (1.5f + (step % 4));
                var fell = new Vector3(place.X, 0f, place.Y) + aside;

                // He looks at the player, who stands somewhere else every time.
                ((IEnemy)gorm).PlaceAt(fell);
                world.Player.PlaceAt(new Vector3(place.X, 0f, place.Y) + (new Vector3(MathF.Cos(step * 2f), 0f, MathF.Sin(step * 2f)) * 4.5f));
                RunTicks(world, PlayerInput.None, 5);
                gorm.TakeDamage(gorm.Health, []);
                world.Tick(PlayerInput.None);
                var events = world.Events.ToList();

                cases++;
                var middle = world.Stairs!.Position;
                var inside = GormDeadBody.Drawn(gorm).Count(corner => FlatDistance(corner, middle) < Stairs.Radius);
                if (inside > 0)
                {
                    wrong.Add($"Gorm at {gorm.Position}: {inside} corners of his body in the staircase");
                }

                (Vector3 Position, float Half)[] pieces =
                [
                    .. events.OfType<EquipmentDropped>().Select(drop => (drop.Position, EquipmentDrop.BoxRadius)),
                    .. events.OfType<PickupDropped>().Select(drop => (drop.Position, BodySizes.Pickup.Radius)),
                    .. events.OfType<SilverDropped>().Select(drop => (drop.Position, BodySizes.Pickup.Radius)),
                ];
                Assert.True(pieces.Length > 2, "Gorm dropped hardly anything - the test would prove nothing.");
                wrong.AddRange(pieces.Where(piece => world.Stairs.Body.Covers(new Vector2(piece.Position.X, piece.Position.Z), piece.Half, 0f))
                    .Select(piece => $"Gorm at {gorm.Position}: a piece at {piece.Position} in the staircase"));
            }
        }

        Assert.Equal(48, cases);
        Assert.True(wrong.Count == 0, string.Join('\n', wrong.Take(20)));
    }

    // The small boss hall of the kit with a ghoul in the cell (1, 3), which belongs to no room: the ghoul is awake.
    private const string SmallHall = "##.P.##\n###.###\n#.....#\n#G....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#..T..#\n#.....#";

    // Metres from the middle of the staircase: where the ghoul stands and where the player does. The first pair lies on the
    // line between two cells; each of the others has one lane of cells between them - every one of the four cells lies in
    // two of these lanes, so with any one of them alone as a wall the ghoul would walk straight into the steps.
    [Theory]
    [InlineData(0f, -4f, 0f, 4f)]
    [InlineData(-1f, -5f, -1f, 5f)]
    [InlineData(1f, -5f, 1f, 5f)]
    [InlineData(-3f, -1f, 5f, -1f)]
    [InlineData(-3f, 1f, 5f, 1f)]
    public void A_ghoul_hunting_a_player_goes_round_the_staircase_at_the_corner_of_four_cells(float fromX, float fromZ, float toX, float toZ)
    {
        var place = new Vector3(3f, 0f, 7f) * Level.CellSize;
        var world = GormHallWorld(
            LevelParser.Parse(SmallHall).WithStairsPlace(new Vector2(place.X, place.Z)), balance: Tough, inHall: cell => cell != (1, 3));
        EnterGormHall(world);
        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        RunTicks(world, PlayerInput.None, RiseTicks);
        Assert.Equal(place, world.Stairs!.Position);

        // The staircase stands right between the two.
        var ghoul = Assert.Single(world.Ghouls);
        var (from, to) = (new Vector3(fromX, 0f, fromZ), new Vector3(toX, 0f, toZ));
        var ahead = Vector3.Normalize(to - from);
        world.Player.TeleportTo(place + to);
        ghoul.PlaceAt(place + from);

        var nearest = float.MaxValue;
        Assert.True(
            RunUntil(world, PlayerInput.None, 8 * Second, _ =>
            {
                nearest = MathF.Min(nearest, FlatDistance(ghoul.Position, place));
                return Vector3.Dot(ghoul.Position - place, ahead) > Stairs.Radius;
            }),
            $"The ghoul is stuck at {ghoul.Position}.");

        // It plans its way round all four cells (2.7 m); feeling its way along the steps it would come within 1.6 m.
        Assert.True(
            nearest >= Stairs.Radius + BodySizes.Ghoul.Radius + 0.5f, $"The ghoul came within {nearest} m of the middle: it pushed against the staircase.");
    }

    [Fact]
    public void After_a_restart_the_staircase_rises_at_the_same_place()
    {
        var world = EnterHall(true, 1).Restarted();

        Assert.NotNull(world.Level.StairsPlace);
        Assert.Equal(Build(true, 1).Level.StairsPlace, world.Level.StairsPlace);
    }

    // ---- What is seen -----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Through_the_hole_a_player_sees_stone_everywhere_and_never_the_void(bool mirrored, int turns)
    {
        var hall = Build(mirrored, turns);
        var place = PlaceOf(hall);
        var stone = Drawn(hall);
        var (rays, lost) = (0, new List<string>());

        // Eyes on a grid round the place, from right under it to the far wall, standing and ducked; aims all over the open cells.
        foreach (var height in (float[])[BodySizes.Player.EyeHeight, 0.6f])
        {
            foreach (var (ex, ez) in Around(12f, 3.1f))
            {
                var eye = place + new Vector3(ex, height, ez);
                if (hall.Level.CellAt(eye).IsSolid)
                {
                    continue;
                }

                foreach (var (ax, az) in Around(2.05f, 0.17f))
                {
                    var direction = Vector3.Normalize(place + new Vector3(ax, 6f, az) - eye);
                    rays++;
                    if (!SeesStone(stone, eye, direction))
                    {
                        lost.Add($"from {eye} to {ax:F2}/{az:F2}");
                    }
                }
            }
        }

        Assert.True(rays > 50_000, $"Only {rays} rays - the test would prove nothing.");
        Assert.True(lost.Count == 0, $"{lost.Count} of {rays} looks end in the void, first {string.Join("; ", lost.Take(5))}");
    }

    [Fact]
    public void A_shot_into_the_hole_leaves_no_mark_in_the_air_and_one_beside_it_does()
    {
        var world = Preview(false, 0).NewWorld(1, Balance.Default);
        var place = world.Level.StairsPlace!.Value;
        var drawn = new DrawnWorld(world.Doors, DoorMarksTests.Drawn, world.Level, world.WallTiles, _ => new DrawnSurface());
        BulletImpact At(float dx) => new(new Vector3(place.X + dx, 6f, place.Y + 0.3f), -Vector3.UnitY);

        Assert.Null(ShotMarks.Place(At(0f), drawn));
        Assert.Null(ShotMarks.Place(At(1.9f), drawn));
        Assert.NotNull(ShotMarks.Place(At(2.1f), drawn));

        // The floor under the hole is as solid as any other.
        var floor = new BulletImpact(new Vector3(place.X, 0f, place.Y), Vector3.UnitY);
        Assert.NotNull(ShotMarks.Place(floor, drawn));
    }

    // ---- Helpers ----------------------------------------------------------------------------------------------------

    private static GameWorld EnterHall(bool mirrored, int turns)
    {
        var world = Preview(mirrored, turns).NewWorld(1, Tough);
        Assert.True(RunUntil(world, Forward, 5 * Second, w => w.Rooms.Single().IsSealed), "The hall never sealed - the test would prove nothing.");
        return world;
    }

    private static (GameWorld World, Stairs Stairs) Standing(bool mirrored, int turns)
    {
        var world = EnterHall(mirrored, turns);
        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        RunTicks(world, PlayerInput.None, RiseTicks);
        return (world, Assert.IsType<Stairs>(world.Stairs));
    }

    private static void LookAt(GameWorld world, Vector3 point) => PhotoStudio.Face(world.Player, point);

    private static IEnumerable<(float X, float Z)> Around(float reach, float step)
    {
        for (var x = -reach; x <= reach; x += step)
        {
            for (var z = -reach; z <= reach; z += step)
            {
                yield return (x, z);
            }
        }
    }

    // The triangles of the hall near the hole as they are drawn: only their front is seen (a mirrored model runs the other way).
    private static List<(Vector3 A, Vector3 B, Vector3 C)> Drawn(GeneratedLevel hall)
    {
        var triangles = new List<(Vector3, Vector3, Vector3)>();
        foreach (var model in hall.Fittings.Models.Where(model => model.Model.StartsWith("gewoelbe", StringComparison.Ordinal)))
        {
            foreach (var mesh in GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model.Model}.glb"))).Values)
            {
                foreach (var corners in mesh.Triangles.Select(index => Vector3.Transform(mesh.Corners[index], model.Placement)).Chunk(3))
                {
                    triangles.Add(model.IsMirrored ? (corners[0], corners[2], corners[1]) : (corners[0], corners[1], corners[2]));
                }
            }
        }

        foreach (var face in LevelGeometry.Build(hall.Level))
        {
            triangles.Add((face.A, face.B, face.C));
            triangles.Add((face.A, face.C, face.D));
        }

        return triangles;
    }

    private static bool SeesStone(List<(Vector3 A, Vector3 B, Vector3 C)> triangles, Vector3 eye, Vector3 direction)
    {
        foreach (var (a, b, c) in triangles)
        {
            var (ab, ac) = (b - a, c - a);
            var across = Vector3.Cross(direction, ac);
            var determinant = Vector3.Dot(ab, across);

            // Below zero: the ray comes from behind.
            if (determinant < 1e-9f)
            {
                continue;
            }

            var from = eye - a;
            var u = Vector3.Dot(from, across) / determinant;
            var side = Vector3.Cross(from, ab);
            var v = Vector3.Dot(direction, side) / determinant;
            if (u >= -1e-4f && v >= -1e-4f && u + v <= 1f + 1e-4f && Vector3.Dot(ac, side) > 0f)
            {
                return true;
            }
        }

        return false;
    }
}
