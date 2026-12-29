using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The marks of hits at the wall pieces (issue #1629) and the knives that stick there (issue #1613): for Core the wall
/// behind a piece is flat, the picture shows a niche in it and stone before it. A mark lies on what is seen. The drawn
/// surface is made of the model files in assets/models and the faces of the level with its hole.
/// </summary>
public class WallTileMarksTests
{
    // The piece stands in the north wall of cell (2,1), whose face is at z = 2 m; the field is x = 4..6 m.
    private const float FaceZ = 2f;
    private const float MiddleX = 5f;
    private const float Near = 0.02f;

    private static readonly Dictionary<string, GlbMesh> Meshes = WallTileLook.Modules.ToDictionary(
        module => module,
        module => GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + WallTileLook.FileName(module))))[WallTileLook.Part]);

    public static TheoryData<WallTileKind> Kinds() => [.. Enum.GetValues<WallTileKind>()];

    // Shots from near and far, straight, slanted and steep, at the hole, the wall beside it, the foot of the wall and the
    // floor before it: every mark is the first stone seen along the shot - not before it in the air, not hidden behind it.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_mark_at_a_wall_piece_lies_on_the_stone_that_is_seen(WallTileKind kind)
    {
        var (world, tile, drawn) = Room(kind);
        var seen = Seen(world.Level, tile);
        var marks = 0;
        var moved = 0;
        var wrong = new List<string>();
        foreach (var (eye, direction, impact) in Shots(world.Level, tile))
        {
            if (ShotMarks.Place(impact, drawn) is not { } mark)
            {
                continue;
            }

            marks++;
            if (Vector3.Distance(mark.Point, impact.Point) > Near)
            {
                moved++;
            }

            var first = seen.Cast(eye, direction, 40f)!.Value.Distance;
            var off = Vector3.Distance(eye, mark.Point) - first;
            if (MathF.Abs(off) > Near)
            {
                wrong.Add($"eye {eye} at {impact.Point}: {mark.Point} is {off:F3} m along the shot off the stone");
            }
        }

        Assert.True(marks > 1500, $"only {marks} shots left a mark");
        Assert.True(moved > 200, $"only {moved} marks moved - the piece would hardly be tested");
        Assert.True(wrong.Count <= marks / 200, $"{wrong.Count} of {marks} marks are off the stone, first {string.Join("; ", wrong.Take(5))}");
    }

    // The hole of a bullet's strike is many small squares: none of them hangs over the edge of the stone.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_square_of_a_hole_at_a_wall_piece_lies_on_drawn_stone(WallTileKind kind)
    {
        var (world, tile, drawn) = Room(kind);
        var seen = Seen(world.Level, tile);
        Span<StrikeSquare> squares = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
        var all = 0;
        var floating = 0;
        foreach (var (_, _, impact) in Shots(world.Level, tile).Where((_, index) => index % 5 == 0))
        {
            if (ShotMarks.Place(impact, drawn) is not { } mark || Vector3.Distance(mark.Point, impact.Point) <= Near)
            {
                continue;
            }

            var strike = new BulletStrike(mark, 7);
            strike.Step(0f);
            strike.Step(BulletStrike.HoleFirstTick * (float)SimulationClock.SecondsPerTick);
            var count = strike.HoleSquares(squares);
            for (var i = 0; i < count; i++)
            {
                all++;
                var onSurface = squares[i].Centre - (mark.Normal * Vector3.Dot(squares[i].Centre - mark.Point, mark.Normal));
                if (seen.Cast(onSurface + (mark.Normal * Near), -mark.Normal, 2f * Near) is null)
                {
                    floating++;
                }
            }
        }

        Assert.True(all > 200, $"only {all} squares - the test would prove little");
        Assert.True(floating == 0, $"{floating} of {all} squares hang more than {Near} m off the stone");
    }

    [Fact]
    public void A_shot_at_the_niche_goes_on_into_it_along_its_line()
    {
        var (world, _, drawn) = Room(WallTileKind.TombHigh);
        var eye = new Vector3(MiddleX - 0.5f, 1.6f, FaceZ + 3f);
        var direction = Vector3.Normalize(new Vector3(MiddleX + 0.3f, 1.5f, FaceZ) - eye);
        var impact = Shot(world.Level, eye, direction);

        var mark = ShotMarks.Place(impact, drawn);

        Assert.NotNull(mark);
        Assert.True(mark.Point.Z < FaceZ - 0.1f, $"the mark stays in the plane of the wall: {mark.Point}");
        var along = Vector3.Dot(mark.Point - eye, direction);
        Assert.True(Vector3.Distance(mark.Point, eye + (direction * along)) < 0.001f, $"the mark left the line of the shot: {mark.Point}");
    }

    // Rubble stands out over the floor: Core ends on the floor under it.
    [Fact]
    public void A_shot_at_the_floor_under_rubble_marks_the_rubble()
    {
        var (world, _, drawn) = Room(WallTileKind.CollapseHigh);
        var moved = 0;
        for (var x = MiddleX - 0.9f; x < MiddleX + 0.9f; x += 0.05f)
        {
            var eye = new Vector3(x, 1.6f, FaceZ + 1.5f);
            var impact = Shot(world.Level, eye, Vector3.Normalize(new Vector3(x, 0f, FaceZ + 0.05f) - eye));
            Assert.Equal(Vector3.UnitY, impact.Normal);

            if (ShotMarks.Place(impact, drawn)! is var mark && mark.Point.Y > 0.02f)
            {
                moved++;
            }
        }

        Assert.True(moved > 10, $"only {moved} marks sit on the rubble");
    }

    [Fact]
    public void A_shot_at_the_plain_wall_beside_a_piece_stays_as_core_says()
    {
        var (world, _, drawn) = Room(WallTileKind.FanTower);
        var impact = Shot(world.Level, new Vector3(2.9f, 1.6f, FaceZ + 2f), -Vector3.UnitZ);

        var mark = ShotMarks.Place(impact, drawn)!;

        Assert.Equal(impact.Point, mark.Point);
        Assert.Equal(impact.Normal, mark.Normal);
        Assert.True(mark.Supports(mark.Point + new Vector3(0.5f, 0f, 0f)));
    }

    // A piece whose model did not load is not drawn and leaves no hole.
    [Fact]
    public void A_piece_that_is_not_drawn_leaves_the_mark_on_the_wall()
    {
        var (world, _, drawn) = Room(WallTileKind.FanTower);
        var impact = Shot(world.Level, new Vector3(MiddleX, 1.6f, FaceZ + 2f), -Vector3.UnitZ);

        var mark = ShotMarks.Place(impact, drawn with { DrawnTile = _ => new DrawnSurface() })!;

        Assert.Equal(impact.Point, mark.Point);
    }

    // As in the game: the knives are thrown in the world, its events go to the places, tick by tick.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_thrown_knife_sticks_in_the_stone_of_a_wall_piece(WallTileKind kind)
    {
        var shape = WallTileShape.Of(kind);
        var (world, tile, drawn) = Room(kind, NoRicochets());
        var seen = Seen(world.Level, tile);
        var places = new StuckKnifePlaces();
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        world.Player.PlaceAt(new Vector3(MiddleX, 0f, FaceZ + 3f));
        Aim(world, new Vector3(MiddleX + 0.2f, MathF.Min(1.8f, (shape.Bottom + shape.Top) / 2f), FaceZ));

        Throw(world, places, drawn);

        Assert.NotEmpty(world.StuckKnives);
        Assert.All(world.StuckKnives, knife =>
        {
            Assert.Equal(FaceZ, knife.Point.Z, 0.001f); // Core keeps it on the flat wall
            var point = places.PointOf(knife);
            Assert.NotNull(point);
            Assert.True(seen.Cast(point.Value - (knife.Direction * Near), knife.Direction, 2f * Near) is not null, $"the knife hangs in the air at {point}");
        });
    }

    [Theory]
    [InlineData(DoorKind.Normal, false)]
    [InlineData(DoorKind.Locked, false)]
    [InlineData(DoorKind.Iron, false)]
    [InlineData(DoorKind.Normal, true)]
    [InlineData(DoorKind.Iron, true)]
    public void A_knife_in_a_shut_door_sticks_in_it_and_is_gone_once_the_door_moves(DoorKind kind, bool grate)
    {
        var shown = 0;
        var moved = 0;
        foreach (var x in (float[])[4.3f, 4.6f, 5f, 5.33f, 5.55f, 5.7f])
        {
            var world = DoorMarksTests.World(kind, grate, NoRicochets());
            var door = world.Doors[0];
            var drawn = new DrawnWorld(world.Doors, DoorMarksTests.Drawn);
            var places = new StuckKnifePlaces();
            if (grate)
            {
                door.Open(new Vector3(MiddleX, 0f, 3f));
                door.Bar();
                Run(world, PlayerInput.None, 600);
            }

            world.Player.Equip(0, WeaponKind.ThrowingKnives);
            world.Player.PlaceAt(new Vector3(MiddleX, 0f, 3f));
            Aim(world, new Vector3(x, 1.2f, 6f));
            Throw(world, places, drawn);

            foreach (var knife in world.StuckKnives.Where(knife => places.PointOf(knife) is not null))
            {
                shown++;
                var point = places.PointOf(knife)!.Value;
                var on = DoorMarksTests.Drawn(door).Cast(point - (knife.Direction * 0.05f), knife.Direction, 0.07f);
                Assert.True(on is not null, $"{x}: the knife hangs before the door at {point}");
                moved += point.Z > 6.2f ? 1 : 0;
            }

            var held = world.StuckKnives.Where(knife => places.PointOf(knife) is { Z: > 6.2f }).ToList();
            if (grate)
            {
                door.Lift();
            }
            else
            {
                door.Open(new Vector3(MiddleX, 0f, 3f));
            }

            Run(world, PlayerInput.None, 60);
            var onParts = held.Where(knife => places.PointOf(knife) is null).ToList();
            Assert.All(held.Except(onParts), knife => Assert.True(
                DoorMarksTests.Drawn(door).Cast(places.PointOf(knife)!.Value - (knife.Direction * Near), knife.Direction, 2f * Near) is { Moves: false },
                $"{x}: a knife stays in the air of the open doorway at {places.PointOf(knife)}"));
        }

        Assert.True(shown > 5, $"only {shown} knives shown");
        Assert.True(moved > 0, "no knife went past the face of the cell - the test would prove nothing");
    }

    // The boss portal swings open: who stands in the doorway has a leaf behind them.
    [Fact]
    public void No_mark_at_the_opening_boss_portal_lies_behind_the_shooter()
    {
        var wrong = new List<string>();
        var marks = 0;
        foreach (var ticks in (int[])[10, 30, 60, 600])
        {
            var world = Gameplay.BossDoorTests.World();
            var door = world.Doors[Gameplay.BossDoorTests.BossDoor];
            var middle = (door.BoxMin.X + door.BoxMax.X) / 2f;
            var open = LevelParser.Parse(Gameplay.BossDoorTests.Map);
            door.Open(new Vector3(middle, 0f, door.BoxMin.Z - 1f));
            for (var i = 0; i < ticks; i++)
            {
                door.Tick();
            }

            var drawn = new DrawnWorld(world.Doors, DoorMarksTests.Drawn);
            var surface = DoorMarksTests.Drawn(door);
            foreach (var eyeX in (float[])[middle - 1.2f, middle, middle + 1.2f])
            {
                foreach (var eyeZ in (float[])[door.BoxMin.Z + 0.4f, door.BoxMin.Z + 1f, door.BoxMin.Z + 1.6f])
                {
                    foreach (var side in (float[])[door.BoxMin.X, door.BoxMax.X])
                    {
                        for (var z = door.BoxMin.Z + 0.1f; z < door.BoxMax.Z; z += 0.2f)
                        {
                            for (var y = 0.2f; y < 4f; y += 0.4f)
                            {
                                var eye = new Vector3(eyeX, 1.6f, eyeZ);
                                var direction = Vector3.Normalize(new Vector3(side, y, z) - eye);
                                var hit = Raycast.AgainstLevel(open, eye, direction, 30f)!.Value;
                                var impact = new BulletImpact(hit.Point, hit.Normal) { Direction = direction, Flown = hit.Distance };
                                if (DoorMarks.DoorAt(world.Doors, impact.Point) is null || ShotMarks.Place(impact, drawn) is not { } mark
                                    || Vector3.Distance(mark.Point, impact.Point) < 0.01f)
                                {
                                    continue;
                                }

                                marks++;
                                var onStone = surface.Cast(mark.Point - (direction * 0.01f), direction, 0.02f) is { Moves: false };
                                if (!onStone && Vector3.Dot(mark.Point - eye, direction) <= 0f)
                                {
                                    wrong.Add($"{ticks} ticks, eye {eye} at {impact.Point}: {mark.Point}");
                                }
                            }
                        }
                    }
                }
            }
        }

        Assert.True(marks > 20, $"only {marks} marks moved - the test would prove little");
        Assert.True(wrong.Count == 0, $"{wrong.Count} marks on a leaf behind the shooter, first {string.Join("; ", wrong.Take(4))}");
    }

    // The pistol's shot in the game carries how far it flew: from a doorway no mark lands on the leaf behind the shooter.
    [Theory]
    [InlineData(DoorKind.Normal, 10)]   // the leaves still swinging
    [InlineData(DoorKind.Iron, 10)]
    [InlineData(DoorKind.Iron, 600)]
    public void A_shot_from_inside_a_doorway_marks_nothing_behind_the_shooter(DoorKind kind, int ticksSinceItOpened)
    {
        var shots = 0;
        foreach (var eyeX in (float[])[4.4f, 5f, 5.6f])
        {
            foreach (var y in (float[])[0.4f, 1.4f, 2f, 2.8f])
            {
                // Each side wall of the doorway, a little back and a little on: a leaf may hang behind the one and the other.
                foreach (var (side, z) in ((float, float)[])[(4f, 6.7f), (4f, 7.2f), (6f, 6.7f), (6f, 7.2f)])
                {
                    var world = DoorMarksTests.World(kind);
                    var door = world.Doors[0];
                    world.Player.AddKeys(1);
                    world.Player.PlaceAt(new Vector3(MiddleX, 0f, 5f));
                    Aim(world, new Vector3(MiddleX, 1.2f, 7f));
                    Run(world, PlayerInput.None with { Interact = true }, 1);
                    Run(world, PlayerInput.None, ticksSinceItOpened);
                    world.Player.PlaceAt(new Vector3(eyeX, 0f, 6.8f));
                    Aim(world, new Vector3(side, y, z));
                    var eye = world.Player.EyePosition;
                    world.Tick(PlayerInput.None with { Shoot = true });
                    var impact = Assert.Single(world.Events.OfType<BulletImpact>());

                    Assert.Equal(Vector3.Distance(eye, impact.Point), impact.Flown, 0.001f);
                    if (ShotMarks.Place(impact, new DrawnWorld(world.Doors, DoorMarksTests.Drawn)) is { } mark)
                    {
                        shots++;
                        Assert.True(Vector3.Dot(mark.Point - eye, impact.Direction) > 0f, $"eye {eye} at {impact.Point}: {mark.Point} is behind");
                    }
                }
            }
        }

        Assert.True(shots > 15, $"only {shots} marks");
    }

    // A knife says how far it flew, over its ticks and its ricochets.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_knife_that_sticks_says_how_far_it_flew(int ricochets)
    {
        var (world, _, _) = Room(WallTileKind.FanTower, Balance.Default with
        {
            KnifeFlight = Balance.Default.KnifeFlight with { Ricochets = ricochets },
        });
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        world.Player.PlaceAt(new Vector3(MiddleX, 0f, FaceZ + 5f));
        Aim(world, new Vector3(MiddleX + 0.2f, 1.6f, FaceZ));
        Run(world, PlayerInput.None, 60);
        var path = new List<Vector3> { world.Player.EyePosition };
        var events = new List<GameEvent>();
        for (var tick = 0; tick < 90; tick++)
        {
            world.Tick(tick == 0 ? PlayerInput.None with { Shoot = true } : PlayerInput.None);
            events.AddRange(world.Events);
        }

        path.AddRange(events.OfType<KnifeRicocheted>().Select(bounce => bounce.Point));
        var impact = Assert.Single(events.OfType<BulletImpact>());
        path.Add(impact.Point);
        var length = path.Zip(path.Skip(1), Vector3.Distance).Sum();

        Assert.Equal(ricochets + 2, path.Count);
        Assert.True(length > 4f, $"only {length} m - less than a few ticks of flight");
        Assert.Equal(length, impact.Flown, 0.01f);
    }

    private static Balance NoRicochets() => Balance.Default with
    {
        KnifeFlight = Balance.Default.KnifeFlight with { Ricochets = 0 },
    };

    // One throw, tick by tick: the events of each tick go to the places as the game hands them on.
    private static void Throw(GameWorld world, StuckKnifePlaces places, DrawnWorld drawn)
    {
        Run(world, PlayerInput.None, 60);
        for (var tick = 0; tick < 90; tick++)
        {
            world.Tick(tick == 0 ? PlayerInput.None with { Shoot = true } : PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                places.OnEvent(gameEvent);
                if (gameEvent is BulletImpact impact)
                {
                    places.Put(impact, ShotMarks.Place(impact, drawn), drawn);
                }
            }

            places.Keep(world.StuckKnives);
        }
    }

    private static void Aim(GameWorld world, Vector3 target)
    {
        var aim = Vector3.Normalize(target - world.Player.EyePosition);
        var view = world.Player.View;
        view.ApplyMouse(new Vector2(view.YawRadians - MathF.Atan2(aim.X, aim.Z), view.PitchRadians - MathF.Asin(aim.Y)), 1f);
    }

    private static BulletImpact Shot(Level level, Vector3 eye, Vector3 direction)
    {
        var hit = Raycast.AgainstLevel(level, eye, direction, 30f)!.Value;
        return new BulletImpact(hit.Point, hit.Normal) { Direction = direction };
    }

    private static IEnumerable<(Vector3 Eye, Vector3 Direction, BulletImpact Impact)> Shots(Level level, WallTile tile)
    {
        var top = tile.Shape.Top + 0.3f;
        Vector3[] eyes =
        [
            new(MiddleX, 1.6f, FaceZ + 2.5f), new(MiddleX - 1.3f, 1.6f, FaceZ + 1.5f), new(MiddleX + 1.6f, 1.6f, FaceZ + 5f),
            new(MiddleX + 0.4f, 1.6f, FaceZ + 0.9f),
        ];
        foreach (var eye in eyes)
        {
            for (var x = MiddleX - 1.2f; x < MiddleX + 1.2f; x += 0.07f)
            {
                for (var y = 0.01f; y < top; y += 0.11f)
                {
                    var direction = Vector3.Normalize(new Vector3(x, y, FaceZ) - eye);
                    yield return (eye, direction, Shot(level, eye, direction));
                }

                for (var z = FaceZ + 0.03f; z < FaceZ + 0.6f; z += 0.11f)
                {
                    var direction = Vector3.Normalize(new Vector3(x, 0f, z) - eye);
                    yield return (eye, direction, Shot(level, eye, direction));
                }
            }
        }
    }

    // The room of the piece: a hall of three by four fields, 6 m high for the high pieces and 3.5 m for the low ones.
    private static (GameWorld World, WallTile Tile, DrawnWorld Drawn) Room(WallTileKind kind, Balance? balance = null)
    {
        var ceiling = float.IsFinite(WallTileShape.Of(kind).ClearBelow) ? Cell.DefaultCeilingHeight : 6f;
        var map = new StringBuilder("#####\n");
        for (var z = 1; z <= 4; z++)
        {
            map.Append(z == 4 ? "#.P.#\n" : "#...#\n");
        }

        map.Append("#####");
        var parsed = LevelParser.Parse(map.ToString());
        var level = parsed.WithCells(
            from x in Enumerable.Range(0, parsed.Width)
            from z in Enumerable.Range(0, parsed.Depth)
            where !parsed[x, z].IsSolid
            select (x, z, parsed[x, z] with { CeilingHeight = ceiling }));
        var tile = new WallTile(2, 1, RoomSide.North, kind);
        var world = new GameWorld(level, 1, balance ?? Balance.Default) { WallTiles = [tile] };
        return (world, tile, new DrawnWorld(world.Doors, _ => new DrawnSurface(), world.Level, world.WallTiles, piece => Model(world.Level, piece)));
    }

    // What the view of the wall pieces draws of one.
    private static DrawnSurface Model(Level level, WallTile tile)
    {
        var drawn = new DrawnSurface();
        var (position, facing) = WallTileLook.Place(level, tile);
        var frame = Matrix4x4.CreateRotationY(MathF.Atan2(facing.X, facing.Z)) * Matrix4x4.CreateTranslation(position);
        foreach (var module in tile.Shape.Modules)
        {
            drawn.Add(Meshes[module].Corners, Meshes[module].Triangles, frame, moves: false);
        }

        return drawn;
    }

    // All the picture shows of the room: the faces of the level with the hole of the piece, and the piece in it.
    private static DrawnSurface Seen(Level level, WallTile tile)
    {
        var seen = Model(level, tile);
        foreach (var face in LevelGeometry.Build(WallTileLook.WithHoles(level, [tile])))
        {
            seen.Add([face.A, face.B, face.C, face.D], [0, 1, 2, 0, 2, 3], Matrix4x4.Identity, moves: false);
        }

        return seen;
    }
}
