using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1416: one secret room is dug into the earth and propped up with timber. Every other room stays of stone, the
/// timber stands in the room and not in its walls, and nothing of it is in the way of whoever comes in.
/// </summary>
public class EarthRoomTests
{
    private const string Nook = "secret/nook.txt";
    private const float Near = 0.001f;

    // How deep a piece may reach into the wall, the floor or the ceiling it is set into, in metres: the boards of the ceiling
    // go 14 cm into the wall as in the sample. The wall is 2 m thick.
    private const float SetIn = 0.15f;

    // The same for a heap of earth and for roots: they come out of the earth, so their backs lie deeper in it.
    private const float GrownIn = 0.3f;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // Whole levels, as the game builds them. Generating is the slow part, so once.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() =>
        [.. Enumerable.Range(0, 40).Select(seed => new LevelZero(Templates).Build(seed, Balance.Default))]);

    // By file: the broken edge has one for each variant of the wall it belongs to.
    private static readonly Lazy<Dictionary<string, List<Vector3[]>>> Meshes = new(() => Template().Fittings!.Groups
        .SelectMany(group => group.Pieces).OfType<FittedModel>().SelectMany(FilesOf).Distinct()
        .ToDictionary(name => name, TrianglesOf));

    /// <summary>Every way a room can lie: not or once mirrored, then turned.</summary>
    public static TheoryData<bool, int> Ways => new()
    {
        { false, 0 }, { false, 1 }, { false, 2 }, { false, 3 }, { true, 0 }, { true, 1 }, { true, 2 }, { true, 3 },
    };

    [Fact]
    public void Only_the_dug_out_secret_room_is_of_earth_and_every_other_cell_of_a_level_is_of_stone()
    {
        var (dug, built) = (0, 0);
        foreach (var level in Levels.Value)
        {
            var surfaces = SurfaceVariants.For(level);
            var earth = level.Rooms.Where(room => room.TemplateName == Nook).SelectMany(room => room.FloorCells).ToHashSet();
            dug += level.Rooms.Count(room => room.TemplateName == Nook);
            built += level.Rooms.Count(room => room.Kind == RoomKind.Secret && room.TemplateName != Nook);
            for (var x = 0; x < level.Level.Width; x++)
            {
                for (var z = 0; z < level.Level.Depth; z++)
                {
                    foreach (var kind in Enum.GetValues<SurfaceKind>().Where(_ => !level.Level[x, z].IsSolid))
                    {
                        Assert.True(earth.Contains((x, z)) == (surfaces.At(x, z, kind) == TextureVariant.Earth), $"Seed {level.Seed}, cell {x}/{z}: the {kind} is {surfaces.At(x, z, kind)}.");
                    }
                }
            }
        }

        // Both kinds of secret room were really there.
        Assert.True(dug >= 5 && built >= 5, $"{dug} rooms of earth and {built} secret rooms of stone - too few to prove anything.");
    }

    [Theory]
    [InlineData(RoomKind.Combat)]
    [InlineData(RoomKind.Treasure)]
    [InlineData(RoomKind.Corridor)]
    [InlineData(RoomKind.Start)]
    [InlineData(RoomKind.Boss)]
    public void A_room_that_is_not_secret_cannot_ask_for_earth(RoomKind kind)
    {
        var room = Templates.First(template => template.Kind == kind);

        var problem = Assert.Throws<LevelFormatException>(() => RoomFittingsParser.Parse("\nlook earth earth earth", "a.fittings", room, _ => true));

        Assert.Equal(2, problem.LineNumber);
        Assert.Contains("secret", problem.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void All_its_pieces_stand_whichever_way_it_lies(bool mirrored, int turns)
    {
        var plan = Template().Fittings!.Groups.SelectMany(group => group.Pieces).OfType<FittedModel>().Select(model => model.Model);

        Assert.Equal(plan.Order(), Lying(mirrored, turns).Level.Fittings.Models.Select(model => model.Model).Order());
    }

    [Fact]
    public void In_the_levels_of_the_game_it_has_all_its_pieces_too()
    {
        var pieces = Template().Fittings!.Groups.SelectMany(group => group.Pieces).Count();

        foreach (var level in Levels.Value.Where(level => level.Rooms.Any(room => room.TemplateName == Nook)))
        {
            Assert.Equal(pieces, level.Fittings.Models.Count(model => model.Model.StartsWith("erde_", StringComparison.Ordinal)));
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Nothing_of_the_timber_reaches_through_the_walls_the_floor_or_the_ceiling(bool mirrored, int turns)
    {
        var (level, plan) = Lying(mirrored, turns);

        foreach (var model in level.Fittings.Models)
        {
            var corners = InPlan(model, plan).SelectMany(triangle => triangle).ToList();
            if (IsPassage(model))
            {
                // The hole in the wall: within the cell of the door (4 to 6 m, 2 m deep, 3.5 m high) - the wall that still
                // stands hides it - and a hand's breadth into the room, where the earth of the passage meets that of the wall.
                Assert.True(
                    corners.All(at => at.X >= 4f - Near && at.X <= 6f + Near && at.Z >= -2f && at.Z <= 0.1f && at.Y >= -Near && at.Y <= 3.5f + Near),
                    $"{model.Model} reaches from {Least(corners)} to {Most(corners)}.");
                continue;
            }

            var deep = model.Model is "erde_haufen" or "erde_wurzeln" ? GrownIn : SetIn;
            Assert.True(
                corners.All(at => at.X >= -deep && at.X <= plan.Width + deep && at.Z >= -deep && at.Z <= plan.Depth + deep
                    && at.Y >= -SetIn && at.Y <= 4f + SetIn),
                $"{model.Model} at {plan.PointInPlan(model.Position)} reaches from {Least(corners)} to {Most(corners)}.");
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Nothing_of_the_timber_hangs_in_the_air(bool mirrored, int turns)
    {
        var (level, plan) = Lying(mirrored, turns);
        foreach (var model in level.Fittings.Models)
        {
            var corners = InPlan(model, plan).SelectMany(triangle => triangle).ToList();
            var (least, most) = (Least(corners), Most(corners));

            // Posts, heaps and what is left of the wall stand on the floor, boards lie at a wall or - with the roots - under
            // the ceiling.
            var held = model.Model switch
            {
                "erde_joch" or "erde_haufen" or "erde_bruchkante" or "erde_stollen" => least.Y <= Near,
                "erde_wurzeln" => most.Y >= 4f - Near,
                _ when model.Model.StartsWith("erde_decke", StringComparison.Ordinal) => most.Y >= 4f - 0.03f,
                _ => least.Z <= 0.03f || most.Z >= plan.Depth - 0.03f,
            };
            Assert.True(held, $"{model.Model} at {plan.PointInPlan(model.Position)} reaches from {least} to {most} and touches nothing.");
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_way_in_is_free_of_timber_as_wide_as_a_body_and_as_high_as_a_jump(bool mirrored, int turns)
    {
        var (level, plan) = Lying(mirrored, turns);

        foreach (var model in level.Fittings.Models)
        {
            foreach (var at in InPlan(model, plan).SelectMany(Points))
            {
                Assert.False(IsInTheWay(model.Model, at), $"{model.Model} is in the way at {at}.");
            }
        }
    }

    // Issue #1416, rule "Lose Steine am Durchbruch": the loose stones of the broken edge, and nothing else, may lie up to
    // 0.4 m high from 0.45 m beside the middle of the way on.
    [Theory]
    [InlineData("erde_bruchkante", 0.40f, 0.30f, true)] // a stone too near the middle
    [InlineData("erde_bruchkante", 0.50f, 0.45f, true)] // a stone too high
    [InlineData("erde_bruchkante", 0.50f, 0.30f, false)]
    [InlineData("erde_bruchkante", 0.40f, 0.10f, false)]
    [InlineData("erde_stollen", 0.50f, 0.30f, true)] // no stone of the edge
    [InlineData("erde_haufen", 0.50f, 0.30f, true)]
    [InlineData("erde_haufen", 0.69f, 0.16f, true)]
    [InlineData("erde_haufen", 0.71f, 0.30f, false)]
    public void Only_the_loose_stones_may_lie_beside_the_middle_of_the_way_in(string model, float beside, float high, bool inTheWay)
    {
        Assert.Equal(inTheWay, IsInTheWay(model, new(5f + beside, high, -1f)));
        Assert.Equal(inTheWay, IsInTheWay(model, new(5f - beside, high, -1f)));
    }

    [Fact]
    public void The_loose_stones_hold_nobody_up()
    {
        foreach (var (level, plan) in Opened())
        {
            Assert.All(level.Fittings.Models.Where(IsPassage), model => Assert.Null(model.Body));

            // Along both sides of the hole, right through the stones, as near to the wall as a body gets (it is 0.35 m wide).
            foreach (var x in new[] { 4.4f, 4.55f, 5.45f, 5.6f })
            {
                var world = Entered(level, plan, new Vector3(x, 0f, -3f), []);
                PhotoStudio.Face(world.Player, plan.PointInLevel(new(x, world.Player.EyePosition.Y, 1f)));
                for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && plan.PointInPlan(world.Player.Position).Z < 0.5f; tick++)
                {
                    world.Tick(PlayerInput.None with { Move = Vector2.UnitY });
                    var at = plan.PointInPlan(world.Player.Position);
                    Assert.True(MathF.Abs(at.X - x) < 0.01f && MathF.Abs(at.Y) < 0.01f, $"Seed {level.Seed}: pushed from {x} to {at}.");
                }

                Assert.True(plan.PointInPlan(world.Player.Position).Z >= 0.5f, $"Seed {level.Seed}: stuck at {plan.PointInPlan(world.Player.Position)}.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_broken_edge_is_never_mirrored_and_the_passage_lies_as_the_room_does(bool mirrored, int turns)
    {
        // The stones of a level are never mirrored; the earth of this room is, with it (issue #1416).
        var (level, _) = Lying(mirrored, turns);
        var edge = level.Fittings.Models.Single(model => model.FollowsMasonry);
        var passage = level.Fittings.Models.Single(model => model.Model == "erde_stollen");

        Assert.Equal("erde_bruchkante", edge.Model);
        Assert.False(edge.IsMirrored);
        Assert.Equal(mirrored, passage.IsMirrored);
    }

    [Fact]
    public void The_broken_edge_shows_the_stones_of_the_wall_it_was_broken_out_of()
    {
        var seen = new HashSet<TextureVariant>();
        foreach (var (level, plan) in Opened())
        {
            var surfaces = SurfaceVariants.For(level);
            var edge = level.Fittings.Models.Single(model => model.FollowsMasonry);

            // The faces of the wall outside that meet the hole on its left and right, as the level draws them.
            var beside = LevelGeometry.Build(level.Level).Where(face => face.Kind == SurfaceKind.Wall && MeetsTheHole(face, plan)).ToList();
            Assert.NotEmpty(beside);
            foreach (var face in beside)
            {
                var (x, z) = LevelGeometry.CellOf(face);
                Assert.Equal(surfaces.At(x, z, SurfaceKind.Wall), MasonryLook.WallOf(edge, surfaces));
            }

            seen.Add(MasonryLook.WallOf(edge, surfaces));
        }

        Assert.True(seen.Count >= 3, $"Only the variants {string.Join(", ", seen)} - too few to prove a choice.");
    }

    [Theory]
    [InlineData(TextureVariant.A)]
    [InlineData(TextureVariant.B)]
    [InlineData(TextureVariant.C)]
    [InlineData(TextureVariant.D)]
    public void The_broken_edge_is_drawn_from_the_file_of_its_wall_and_of_the_one_a_missing_texture_falls_back_to(TextureVariant wall)
    {
        var (level, _) = Lying(mirrored: false, turns: 0);
        var surfaces = SurfaceVariants.For(level);
        var edge = level.Fittings.Models.Single(model => model.FollowsMasonry);
        var passage = level.Fittings.Models.Single(model => model.Model == "erde_stollen");
        var asked = new List<TextureVariant>();

        var file = MasonryLook.FileOf(edge, surfaces, variant =>
        {
            asked.Add(variant);
            return wall;
        });

        Assert.Equal($"erde_bruchkante_{wall.ToString().ToLowerInvariant()}", file);
        Assert.Equal(MasonryLook.WallOf(edge, surfaces), Assert.Single(asked));
        Assert.Equal("erde_stollen", MasonryLook.FileOf(passage, surfaces, _ => wall));
    }

    [Fact]
    public void A_player_dashes_through_the_hole_and_nothing_holds_them_up()
    {
        foreach (var (level, plan) in Opened())
        {
            foreach (var (from, to) in new[] { (-3f, 1f), (1f, -3f) })
            {
                var world = Entered(level, plan, new Vector3(5f, 0f, from), []);
                PhotoStudio.Face(world.Player, plan.PointInLevel(new(5f, world.Player.EyePosition.Y, to)));
                var way = 0f;
                for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
                {
                    var before = world.Player.Position;
                    world.Tick(PlayerInput.None with { Move = Vector2.UnitY, Dash = tick == 5 });
                    way = MathF.Max(way, Vector3.Distance(before, world.Player.Position));
                }

                var end = plan.PointInPlan(world.Player.Position);
                Assert.True(from < to ? end.Z > 0.5f : end.Z < -2.5f, $"Seed {level.Seed}: from {from} the player only came to {end}.");
                Assert.InRange(end.X, 4.9f, 5.1f);
                Assert.True(way > 0.15f, "They never dashed."); // 9 m/s, no walk is as fast
            }
        }
    }

    [Fact]
    public void A_player_walks_from_outside_through_the_opening_to_the_back_wall_and_out_again()
    {
        foreach (var (level, plan) in Opened())
        {
            var world = Entered(level, plan, new Vector3(5f, 0f, -3f), []);

            // In, round the chest in the middle and on to the back wall - then the same way back.
            Vector3[] way = [new(5f, 0f, 1f), new(3f, 0f, 3f), new(5f, 0f, 5.4f), new(7f, 0f, 3f), new(5f, 0f, 1f), new(5f, 0f, -3f)];
            foreach (var goal in way)
            {
                var place = plan.PointInLevel(goal);
                Assert.True(Walks(world, place), $"Seed {level.Seed}: the player is stuck at {plan.PointInPlan(world.Player.Position)} on the way to {goal}.");
            }
        }
    }

    [Fact]
    public void A_ghoul_that_came_in_reaches_a_player_in_every_corner()
    {
        // In a run enemies stay out of a secret room (GameWorld.EnemyLevel). If that ever changes, nothing holds them up.
        foreach (var (level, plan) in Opened().Take(3))
        {
            foreach (var corner in new Vector3[] { new(1f, 0f, 1.2f), new(9f, 0f, 1.2f), new(1f, 0f, 5f), new(9f, 0f, 5f) })
            {
                // It sees the player through the opening; then the player is in the corner.
                var outside = plan.PointInLevel(new(5f, 0f, -3f));
                var world = Entered(level, plan, new(5f, 0f, 1f), [Level.ToGrid(outside.X, outside.Z)]);
                Assert.True(
                    RunUntil(world, PlayerInput.None, SimulationClock.TicksPerSecond, run => run.Ghouls[0].State == GhoulState.Chasing),
                    $"Seed {level.Seed}: the ghoul does not see the player.");
                world.Player.PlaceAt(plan.PointInLevel(corner));
                var health = world.Player.Health;

                Assert.True(
                    RunUntil(world, PlayerInput.None, 25 * SimulationClock.TicksPerSecond, run => run.Player.Health < health),
                    $"Seed {level.Seed}: the ghoul is stuck at {plan.PointInPlan(world.Ghouls[0].Position)}, the player stands at {corner}.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_accepted_earth_lies_the_same_on_the_room_whichever_way_it_lies(bool mirrored, int turns)
    {
        var (level, plan) = Lying(mirrored, turns);
        var surfaces = SurfaceVariants.For(level);
        var faces = EarthFaces(level, surfaces);
        Assert.Equal(15 + 15 + 16, faces.Count); // 5 x 3 cells of floor and of ceiling, 16 pieces of wall round them

        foreach (var face in faces)
        {
            foreach (var corner in new[] { face.A, face.B, face.C, face.D })
            {
                // As the sample lays it (issue #1402): 8 m to a tile, from the corner of the inside.
                var at = plan.PointInPlan(corner);
                var alongZ = MathF.Abs(plan.DirectionInPlan(face.Normal).X) > 0.5f;
                var wanted = face.Kind == SurfaceKind.Wall ? new Vector2(alongZ ? at.Z : at.X, -at.Y) / 8f : new Vector2(at.X, -at.Z) / 8f;

                Assert.InRange(Vector2.Distance(wanted, surfaces.TexCoord(face, corner, TextureVariant.Earth, 2f)), 0f, Near);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Laid_round_the_room_the_earth_goes_over_every_corner_without_a_seam(bool mirrored, int turns)
    {
        var (level, plan) = Lying(mirrored, turns);
        var surfaces = SurfaceVariants.For(level).WithEarth(EarthLayout.Around);
        var coords = new Dictionary<(int, int), List<float>>();
        foreach (var face in EarthFaces(level, surfaces).Where(face => face.Kind == SurfaceKind.Wall))
        {
            foreach (var corner in new[] { face.A, face.B, face.C, face.D })
            {
                var at = plan.PointInPlan(corner);
                var key = ((int)MathF.Round(at.X), (int)MathF.Round(at.Z));
                coords.TryAdd(key, []);
                coords[key].Add(surfaces.TexCoord(face, corner, TextureVariant.Earth, 2f).X);
            }
        }

        Assert.Equal(16, coords.Count); // a column on every 2 m of 32 m of wall
        Assert.All(coords, pair => Assert.All(pair.Value, u =>
        {
            var apart = u - pair.Value[0];
            Assert.InRange(MathF.Abs(apart - MathF.Round(apart)), 0f, Near);
        }));

        // Five tiles of 6.4 m on 32 m.
        Assert.Equal(5f, coords.Values.SelectMany(each => each).Max() - coords.Values.SelectMany(each => each).Min(), Near);
    }

    [Fact]
    public void As_delivered_the_accepted_earth_is_used()
    {
        Assert.All(Levels.Value, level => Assert.Equal(EarthLayout.Mirrored, SurfaceVariants.For(level).Earth));
        Assert.Equal(8f, LevelTextureSet.Earth.TileSize);
        Assert.Equal("earth_wall.png", LevelTextureSet.Catacombs.FileFor(SurfaceKind.Wall, TextureVariant.Earth));
    }

    [Fact]
    public void Every_piece_keeps_to_the_triangles_of_a_prop()
    {
        // Art bible: 100 to 400 for a prop.
        Assert.Equal(13 + 4 + 1, Meshes.Value.Count); // timber, heap and roots; the broken edge for each wall; the passage
        Assert.All(Meshes.Value, mesh => Assert.InRange(mesh.Value.Count, 1, 400));
    }

    [Fact]
    public void The_broken_wall_keeps_its_stone_on_the_side_of_the_earth()
    {
        // The plates of a cracked wall exist in the stones only: on the side of the earth they take the stone of the other.
        var seen = 0;
        foreach (var level in Levels.Value.Where(level => level.Rooms.Any(room => room.TemplateName == Nook)))
        {
            var wall = level.Doors.Single(door => door.Kind == DoorKind.Cracked);
            var (front, back) = CrackedWallLook.Variants(SurfaceVariants.For(level), wall.X, wall.Z, wall.Side);

            Assert.Equal(front, back);
            Assert.Contains(front, TextureVariants.Of(SurfaceKind.Wall));
            seen++;
        }

        Assert.True(seen >= 5);
    }

    private static RoomTemplate Template() => Templates.Single(template => template.Name == Nook);

    // The room as a level of its own, and where its inside lies.
    private static (GeneratedLevel Level, RoomPlan Plan) Lying(bool mirrored, int turns)
    {
        var template = Template();
        var level = new RoomPreview((mirrored ? template.Mirrored() : template).Rotated(turns)).Build(1, Balance.Default);
        return (level, PlanOf(level));
    }

    private static RoomPlan PlanOf(GeneratedLevel level)
    {
        var room = level.Rooms.Single(room => room.Fittings?.Plan is not null && room.Kind == RoomKind.Secret);
        return room.Fittings!.Plan!.Moved(FittingMove.By(room.X, room.Z));
    }

    // Levels of the game with the room of earth in them, and 3 m of floor before its wall.
    private static List<(GeneratedLevel Level, RoomPlan Plan)> Opened()
    {
        var found = Levels.Value.Where(level => level.Rooms.Any(room => room.TemplateName == Nook)).Select(level => (level, PlanOf(level))).ToList();
        Assert.True(found.Count >= 5, $"Only {found.Count} levels with a room of earth.");
        Assert.Equal([false, true], found.Select(each => each.Item2.IsMirrored).Distinct().Order());
        return found;
    }

    // Two bodies wide, from a step above the floor (the sill) to the head of a player who jumps in the opening.
    private static bool IsInTheWay(string model, Vector3 at)
    {
        const float half = 2f * BodySizes.Player.Radius;
        const float head = BodySizes.Player.Height + 1f;
        var beside = MathF.Abs(at.X - 5f);
        var step = model == "erde_bruchkante" && beside >= 0.45f ? 0.4f : 0.15f;
        return beside < half && at.Z > -2f && at.Z < 2f && at.Y > step && at.Y < head;
    }

    private static bool IsPassage(FittedModel model) => model.Model is "erde_bruchkante" or "erde_stollen";

    private static IEnumerable<string> FilesOf(FittedModel model) => TextureVariants.Of(SurfaceKind.Wall).Select(model.FileFor).Distinct();

    // Lies in the wall outside (z = -2) and ends at the left or the right edge of the hole (x = 4 or 6).
    private static bool MeetsTheHole(Face face, RoomPlan plan)
    {
        var corners = new[] { face.A, face.B, face.C, face.D }.Select(plan.PointInPlan).ToList();
        return corners.All(at => MathF.Abs(at.Z + 2f) < Near)
            && corners.Any(at => MathF.Abs(at.X - 4f) < Near || MathF.Abs(at.X - 6f) < Near)
            && corners.Any(at => at.X < 4f - Near || at.X > 6f + Near);
    }

    // The level with the wall broken (no door stands in it), the player at a place of the plan.
    private static GameWorld Entered(GeneratedLevel level, RoomPlan plan, Vector3 at, (int X, int Z)[] ghouls)
    {
        var world = new GameWorld(level.Level.WithEnemies(ghouls, []), level.Seed, Tough, chests: level.Chests);
        world.Player.PlaceAt(plan.PointInLevel(at));
        return world;
    }

    // Straight towards a place, tick by tick as a player holds the key; arrived within a hand's breadth.
    private static bool Walks(GameWorld world, Vector3 goal)
    {
        for (var tick = 0; tick < 5 * SimulationClock.TicksPerSecond; tick++)
        {
            if (FlatDistance(world.Player.Position, goal) < 0.15f)
            {
                return true;
            }

            PhotoStudio.Face(world.Player, goal with { Y = world.Player.EyePosition.Y });
            world.Tick(PlayerInput.None with { Move = Vector2.UnitY });
        }

        return false;
    }

    private static List<Face> EarthFaces(GeneratedLevel level, SurfaceVariants surfaces)
    {
        var room = level.Rooms.Single(room => room.Kind == RoomKind.Secret).FloorCells.ToHashSet();
        return [.. LevelGeometry.Build(level.Level).Where(face =>
            LevelGeometry.CellOf(face) is var cell && room.Contains(cell) && surfaces.At(cell.X, cell.Z, face.Kind) == TextureVariant.Earth)];
    }

    private static List<Vector3[]> TrianglesOf(string model)
    {
        var mesh = GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model}.glb"))).Values.Single();
        return [.. mesh.Triangles.Chunk(3).Select(three => three.Select(corner => mesh.Corners[corner]).ToArray())];
    }

    // Of all its files at once: what holds for the broken edge holds for that of every wall.
    private static List<Vector3[]> InPlan(FittedModel model, RoomPlan plan) =>
        [.. FilesOf(model).SelectMany(file => Meshes.Value[file]).Select(triangle => triangle.Select(at => plan.PointInPlan(Vector3.Transform(at, model.Placement))).ToArray())];

    // Points on a triangle, at most 5 cm apart.
    private static IEnumerable<Vector3> Points(Vector3[] triangle)
    {
        var (a, b, c) = (triangle[0], triangle[1], triangle[2]);
        var steps = (int)MathF.Ceiling(MathF.Max(Vector3.Distance(a, b), MathF.Max(Vector3.Distance(b, c), Vector3.Distance(a, c))) / 0.05f);
        for (var i = 0; i <= steps; i++)
        {
            for (var j = 0; j <= steps - i; j++)
            {
                yield return a + ((b - a) * i / steps) + ((c - a) * j / steps);
            }
        }
    }

    private static Vector3 Least(List<Vector3> corners) => corners.Aggregate(Vector3.Min);

    private static Vector3 Most(List<Vector3> corners) => corners.Aggregate(Vector3.Max);
}
