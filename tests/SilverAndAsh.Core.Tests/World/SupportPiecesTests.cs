using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1532: the squat pillar, the square pillars, the stump and the corbels stand in the way of sight and of everybody
/// who walks, and hold nobody up. Measured in the test rooms of tests/rooms/. Shots: <see cref="SupportPiecesShotsTests"/>.
/// </summary>
public class SupportPiecesTests
{
    private const int Second = SimulationClock.TicksPerSecond;
    private const float Edge = 0.02f;
    private const float Near = 0.001f;

    private static readonly string[] Pillars = ["saeule_gedrungen_3", "pfeiler_eckig_3", "pfeiler_eckig_5"];
    private static readonly string[] Corbels = ["konsole_kelch", "konsole_neidkopf"];

    /// <summary>A player who outlives any fight: what counts is who reaches them.</summary>
    private static readonly Balance Tough = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
        Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f },
    };

    private static readonly RoomTemplate Low = TestRoom("combat/pillars-60.txt");
    private static readonly RoomTemplate High = TestRoom("combat/pillars-80.txt");

    // As they are drawn, and mirrored and turned: no way may depend on the direction the ticks are reckoned in.
    private static readonly Lazy<GeneratedLevel[]> Rooms = new(() =>
    [
        Built(Low), Built(Low.Mirrored().Rotated(1)), Built(High), Built(High.Mirrored().Rotated(1)),
    ]);

    public static TheoryData<int> EveryRoom => [0, 1, 2, 3];

    public static TheoryData<string, int> EnemiesInRooms
    {
        get
        {
            var cases = new TheoryData<string, int>();
            foreach (var enemy in (string[])["ghoul", "warden", "Gorm"])
            {
                for (var room = 0; room < 4; room++)
                {
                    cases.Add(enemy, room);
                }
            }

            return cases;
        }
    }

    [Fact]
    public void Every_piece_stands_in_a_test_room_and_all_of_them_are_solid()
    {
        var models = Rooms.Value.SelectMany(room => room.Fittings.Models).ToList();

        Assert.Equal([.. Pillars.Concat(Corbels).Append("stumpf_buendel").Order()], models.Select(model => model.Model).Distinct().Order());
        Assert.All(models, model => Assert.NotNull(model.Body));
    }

    [Theory]
    [InlineData("saeule_gedrungen_3", 3f)]
    [InlineData("pfeiler_eckig_3", 3f)]
    [InlineData("pfeiler_eckig_5", 5f)]
    public void A_pillar_is_as_wide_and_as_high_as_it_is_drawn(string model, float height)
    {
        var body = BodyOf(model);
        var (min, max) = Drawn(model);

        Assert.False(body.IsRound);
        Assert.Equal(height, max.Y, Near);
        AssertClose(new Vector3(body.Min.X, body.Bottom, body.Min.Y), min);
        AssertClose(new Vector3(body.Max.X, body.Top, body.Max.Y), max);
    }

    [Fact]
    public void The_stump_is_solid_up_to_its_break_and_its_rubble_is_not()
    {
        var body = BodyOf("stumpf_buendel");
        var (min, max) = Drawn("stumpf_buendel");

        Assert.True(body.IsRound);
        Assert.InRange(body.Top, max.Y, max.Y + 0.05f);

        // Its base is an octagon 1 m across its faces and 1.08 m across its corners.
        Assert.InRange(body.Max.X, 0.54f, 0.58f);

        // The rubble reaches farther out than the body.
        Assert.True(max.X > body.Max.X + 0.1f && min.Z < body.Min.Y - 0.1f, $"The model reaches from {min} to {max}.");
    }

    [Fact]
    public void A_corbel_is_solid_within_what_is_drawn_and_above_the_heads_of_all_but_gorm()
    {
        foreach (var corbel in Corbels)
        {
            var body = BodyOf(corbel);
            var (min, max) = Drawn(corbel);

            Assert.True(body.Min.X >= min.X && body.Max.X <= max.X && body.Min.Y >= min.Z && body.Max.Y <= max.Z, $"{corbel}: {body}");
            Assert.True(body.Bottom >= min.Y && body.Top <= max.Y + Near, $"{corbel}: {body}");
            var lowest = Built(Low).Fittings.Models.First(model => model.Model == corbel).Position.Y + body.Bottom;
            Assert.True(lowest > BodySizes.CryptWarden.Height, $"{corbel} hangs {lowest} m up.");
            Assert.True(lowest < BodySizes.Gorm.Height);
        }
    }

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void Sight_ends_at_the_edge_of_every_pillar_and_stump(int room)
    {
        var level = Rooms.Value[room].Level;
        var standing = level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape).Where(shape => shape.Foot == 0f).ToList();
        Assert.True(standing.Count >= 4);
        foreach (var shape in standing)
        {
            var middle = (shape.Ground.Min + shape.Ground.Max) / 2f;
            var half = (shape.Ground.Max.X - shape.Ground.Min.X) / 2f;
            foreach (var along in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ])
            {
                var across = new Vector3(along.Z, 0f, -along.X);
                foreach (var height in (float[])[0.1f, 1.6f, shape.Top - Edge])
                {
                    var centre = new Vector3(middle.X, height, middle.Y);

                    // Straight at it: nobody sees through, and nobody is hidden before it. Shots end on the drawn stone and no
                    // longer here (changed rule in the acceptance criteria of issue #1532): SupportPiecesShotsTests,
                    // A_shot_square_to_the_room_ends_on_the_stone_of_every_piece_or_goes_past_it, at the same heights and edges.
                    var before = centre - (along * (half + 1f));
                    Assert.False(LineOfSight.IsClear(level, before, before + (along * 1.1f)));
                    Assert.True(LineOfSight.IsClear(level, before, before + (along * 0.9f)));

                    foreach (var side in (float[])[-1f, 1f])
                    {
                        // A box as wide as it is hides what comes just inside its edge; a cylinder hides it a little later.
                        var inside = centre + (across * side * (half - Edge)) - (along * (half + 1f));
                        Assert.False(LineOfSight.IsClear(level, inside, inside + (along * ((2f * half) + 2f))), $"{shape.Kind.Name}: seen through at {inside}.");

                        var outside = centre + (across * side * (half + Edge)) - (along * (half + 1f));
                        Assert.True(LineOfSight.IsClear(level, outside, outside + (along * ((2f * half) + 2f))), $"{shape.Kind.Name}: hides what lies beside it, seen from {outside}.");
                    }
                }

                // Over its top there is nothing: it ends where it is drawn, not at the ceiling.
                var above = new Vector3(middle.X, shape.Top + Edge, middle.Y) - (along * (half + 1f));
                AssertFree(level, above, along, (2f * half) + 2f, shape.Kind.Name);
            }
        }
    }

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void Shots_end_at_a_corbel_and_pass_below_and_beside_it_to_the_wall(int room)
    {
        var generated = Rooms.Value[room];
        var level = generated.Level;
        var corbels = generated.Fittings.Models.Where(model => Corbels.Contains(model.Model)).ToList();
        Assert.True(corbels.Count >= 9);
        foreach (var corbel in corbels)
        {
            var body = corbel.Body!;
            Vector3 Place(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), corbel.Placement);
            var inwards = Vector3.Normalize(Place(0f, 0f, 0f) - Place(0f, 0f, 1f));

            var (min, max) = Drawn(corbel.Model);

            // On its cornice, which stands half a metre out of the wall, and somewhere on what it hangs down to.
            AssertHit(level, Place(0.02f, -0.06f, 2f), inwards, 2f - max.Z);
            var low = Raycast.AgainstLevel(level, Place(0.02f, min.Y + 0.08f, 2f), inwards, 10f);
            Assert.InRange(low!.Value.Distance, 2f - max.Z, 1.95f);

            // Below, beside and over the drawn stone there is only the wall.
            AssertHit(level, Place(0f, min.Y - Edge, 2f), inwards, 2f);
            AssertHit(level, Place(max.X + Edge, body.Bottom / 2f, 2f), inwards, 2f);
            AssertHit(level, Place(min.X - Edge, body.Bottom / 2f, 2f), inwards, 2f);
            AssertHit(level, Place(0f, Edge, 2f), inwards, 2f);
        }
    }

    [Theory]
    [MemberData(nameof(EnemiesInRooms))]
    public void An_enemy_comes_to_a_player_who_stands_at_any_piece(string enemy, int room)
    {
        var generated = Rooms.Value[room];
        var spots = RoomFittingsWaysTests.Spots(generated.Level);
        Assert.True(spots.Count > 50, $"Only {spots.Count} spots - the test would prove nothing.");

        // From both ends of the room, so that pillars and stump lie on the way.
        foreach (var start in Ends(generated.Level))
        {
            foreach (var spot in spots.Where(spot => FlatDistance(spot, start) > 4f))
            {
                var world = RoomFittingsWaysTests.Fight(generated, spot, enemy, start, Tough);
                var health = world.Player.Health;

                var arrived = RunUntil(world, PlayerInput.None, 25 * Second, w => enemy == "Gorm"
                    ? FlatDistance(Feet(w), w.Player.Position) <= w.Balance.Gorm.StopDistance + 0.1f
                    : w.Player.Health < health);

                Assert.True(arrived, $"The {enemy} is stuck at {Feet(world)}, the player stands at {spot}.");
            }
        }
    }

    /// <summary>
    /// Asks for less than of the walkers: a bat that circles does not go round a box as high as it flies. It presses against
    /// the pillar until it happens to turn round, and between a corbel and a pillar it may fly to and fro for good while a
    /// player stands still behind that pillar (issue #1694 cures this only at the mirrors of a teleporter). So it must never
    /// be in the stone and must find all but one in twenty players in time - measured are 13 late of 414 in the lower room.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void A_bat_is_never_in_a_piece_and_finds_nearly_every_player(int room)
    {
        var generated = Rooms.Value[room];
        var (cases, late) = (0, 0);
        foreach (var start in Ends(generated.Level))
        {
            foreach (var spot in RoomFittingsWaysTests.Spots(generated.Level).Where(spot => FlatDistance(spot, start) > 4f))
            {
                var world = RoomFittingsWaysTests.Fight(generated, spot, "bat", start, Tough);
                var health = world.Player.Health;
                for (var tick = 0; tick < 25 * Second && world.Player.Health == health; tick++)
                {
                    world.Tick(PlayerInput.None);
                    var bat = Assert.Single(world.Enemies).Body;
                    Assert.False(
                        CharacterCollision.Overlaps(world.Level, bat.Position, bat.Radius, bat.Height, BodySizes.Bat.StepHeight),
                        $"The bat is in a piece at {bat.Position}, the player stands at {spot}.");
                }

                cases++;
                late += world.Player.Health == health ? 1 : 0;
            }
        }

        Assert.True(cases > 50, $"Only {cases} cases - the test would prove nothing.");
        Assert.True(late * 20 <= cases, $"In {late} of {cases} cases the bat did not reach the player within 25 s.");
    }

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void Gorm_gets_free_again_after_he_charged_at_a_player_before_a_piece(int room)
    {
        var generated = Rooms.Value[room];
        var charges = 0;
        var gormsOwn = Tough with { Gorm = Balance.Default.Gorm };
        foreach (var spot in RoomFittingsWaysTests.Spots(generated.Level).Where((_, index) => index % 5 == 0))
        {
            var world = RoomFittingsWaysTests.Fight(generated, spot, "Gorm", Ends(generated.Level)[0], gormsOwn);
            var gorm = Assert.IsType<Gorm>(Assert.Single(world.Enemies));
            gorm.BeginPhase2([]);
            var hits = 0;
            for (var tick = 0; tick < 30 * Second; tick++)
            {
                // Pushed away or not: the player goes back to the piece, so he comes to it again and again.
                if (tick % (5 * Second) == 0)
                {
                    world.Player.PlaceAt(spot);
                }

                var health = world.Player.Health;
                world.Tick(PlayerInput.None);
                charges += world.Events.OfType<GormChargeStarted>().Count();
                hits += world.Player.Health < health && tick > 15 * Second ? 1 : 0;
                Assert.False(CharacterCollision.Overlaps(world.Level, gorm.Position, BodySizes.Gorm.Radius), $"Gorm stands in something at {gorm.Position}.");
            }

            Assert.True(hits > 0, $"Gorm no longer reaches the player at {spot}: he stands at {gorm.Position}.");
        }

        Assert.True(charges > 5, $"Only {charges} charges - the test would prove nothing.");
    }

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void A_player_gets_away_from_every_piece_walking_and_jumping(int room)
    {
        var generated = Rooms.Value[room];
        foreach (var spot in RoomFittingsWaysTests.Spots(generated.Level))
        {
            var world = RoomFittingsWaysTests.Fight(generated, spot, null, spot, Tough);
            foreach (var jump in (bool[])[false, true])
            {
                var ways = 0;
                foreach (var way in (Vector2[])[Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY])
                {
                    world.Player.PlaceAt(spot);
                    RunTicks(world, PlayerInput.None with { Move = way, Jump = jump }, Second);
                    ways += FlatDistance(world.Player.Position, spot) > 2f ? 1 : 0;
                    Assert.False(CharacterCollision.Overlaps(world.Level, world.Player.Position, BodySizes.Player.Radius), $"In a piece at {world.Player.Position}.");
                }

                Assert.True(ways >= 1, $"No way leads away from {spot} (jumping: {jump}).");
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Nobody_who_jumps_at_a_wall_has_their_eyes_in_a_corbel(int room)
    {
        var generated = Rooms.Value[room];
        var highest = 0f;
        foreach (var corbel in generated.Fittings.Models.Where(model => Corbels.Contains(model.Model)))
        {
            Assert.True(Matrix4x4.Invert(corbel.Placement, out var toModel));
            for (var across = -1.2f; across <= 1.2f; across += 0.1f)
            {
                var spot = Vector3.Transform(new Vector3(across, 0f, BodySizes.Player.Radius + Edge), corbel.Placement) with { Y = 0f };
                if (CharacterCollision.Overlaps(generated.Level, spot, BodySizes.Player.Radius))
                {
                    continue;
                }

                var world = RoomFittingsWaysTests.Fight(generated, spot, null, spot, Tough);

                // Pressed against the wall and along it, towards the corbel.
                var aim = Vector3.Transform(new Vector3(0f, 0f, 0.2f), corbel.Placement) - world.Player.Position;
                PhotoFace(world, aim);
                for (var tick = 0; tick < Second; tick++)
                {
                    world.Tick(PlayerInput.None with { Move = Vector2.UnitY, Jump = tick < 5 });
                    var eye = Vector3.Transform(world.Player.EyePosition, toModel);
                    highest = MathF.Max(highest, eye.Y);
                    Assert.False(
                        MathF.Abs(eye.X) < 0.4f && eye.Z is > 0f and < 0.4f && eye.Y is > -0.6f and < 0f,
                        $"{corbel.Model}: the eyes are in the stone, at {eye} from its middle.");
                }
            }
        }

        Assert.True(highest > -0.3f, $"The eyes came only to {highest} - the test would prove nothing.");
    }

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void Pillars_bear_at_the_height_of_the_corbels_and_the_stump_lies_inside_a_bay(int room)
    {
        const float Bay = 4f;
        var models = Rooms.Value[room].Fittings.Models;
        var springing = models.Where(model => Corbels.Contains(model.Model)).Select(model => model.Position.Y).Distinct().ToList();

        Assert.All(models.Where(model => Pillars.Contains(model.Model)), pillar => Assert.Equal(Assert.Single(springing), pillar.Body!.Top, Near));
        Assert.Single(models, model => model.Model == "konsole_neidkopf");
        var corner = models.First(model => Pillars.Contains(model.Model)).Position;
        Assert.All(models.Where(model => model.Model == "stumpf_buendel"), stump =>
        {
            var away = stump.Position - corner;
            Assert.True(
                MathF.Abs(MathF.IEEERemainder(away.X, Bay)) + MathF.Abs(MathF.IEEERemainder(away.Z, Bay)) > 1f, $"The stump stands on the corner of a bay at {stump.Position}.");
        });
    }

    [Fact]
    public void A_model_that_is_not_there_is_refused_in_a_test_room_too()
    {
        var folder = Directory.CreateTempSubdirectory("test-room");
        try
        {
            var room = Path.Combine(folder.FullName, "tests", "rooms", "combat", "trial.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(room)!);
            Directory.CreateDirectory(Path.Combine(folder.FullName, "assets", "models"));
            File.Copy(RepositoryFiles.Find("tests/rooms/combat/pillars-60.txt"), room);
            File.WriteAllText(Path.ChangeExtension(room, ".fittings"), "model barrel 6 0 6 0");

            var problem = Assert.Throws<LevelFormatException>(() => RoomPreview.Load(room));
            Assert.Contains("no model assets/models/barrel.glb", problem.Message, StringComparison.Ordinal);

            File.WriteAllText(Path.Combine(folder.FullName, "assets", "models", "barrel.glb"), string.Empty);
            Assert.NotNull(RoomPreview.Load(room).Fittings);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // ---- Helpers ------------------------------------------------------------------------------------------------------

    private static RoomTemplate TestRoom(string file) => RoomPreview.Load(RepositoryFiles.Find($"tests/rooms/{file}"));

    private static GeneratedLevel Built(RoomTemplate template) => new RoomPreview(template, withEnemies: false).Build(1, Balance.Default);

    private static FittedBody BodyOf(string model) =>
        Rooms.Value.SelectMany(room => room.Fittings.Models).First(placed => placed.Model == model).Body!;

    // The corners of the box round everything the file draws.
    private static (Vector3 Min, Vector3 Max) Drawn(string model)
    {
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model}.glb")));
        return (
            parts.Select(part => part.Pivot + part.PositionMin).Aggregate(Vector3.Min),
            parts.Select(part => part.Pivot + part.PositionMax).Aggregate(Vector3.Max));
    }

    // A place on the floor in the middle of the first and of the last row of the room, whichever way it lies.
    private static Vector3[] Ends(Level level)
    {
        var (width, depth) = (level.Width * Level.CellSize, level.Depth * Level.CellSize);
        const float In = 3f * Level.CellSize;
        return width > depth
            ? [new Vector3(In, 0f, depth / 2f), new Vector3(width - In, 0f, depth / 2f)]
            : [new Vector3(width / 2f, 0f, In), new Vector3(width / 2f, 0f, depth - In)];
    }

    private static void AssertClose(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 0.01f, $"Expected {expected}, drawn is {actual}.");

    private static void AssertHit(Level level, Vector3 from, Vector3 along, float distance)
    {
        var hit = Raycast.AgainstLevel(level, from, along, 10f);
        Assert.NotNull(hit);
        Assert.True(MathF.Abs(hit.Value.Distance - distance) < 0.02f, $"From {from} along {along}: {hit.Value.Distance} m, expected {distance} m.");
        Assert.True(Vector3.Dot(hit.Value.Normal, along) < -0.9f, $"The face at {hit.Value.Point} looks to {hit.Value.Normal}.");
        Assert.False(LineOfSight.IsClear(level, from, from + (along * (distance + 0.1f))));
        Assert.True(LineOfSight.IsClear(level, from, from + (along * (distance - 0.1f))));
    }

    private static void AssertFree(Level level, Vector3 from, Vector3 along, float distance, string piece)
    {
        Assert.True(LineOfSight.IsClear(level, from, from + (along * distance)), $"{piece}: hides what lies beside it, seen from {from}.");
        Assert.Null(Raycast.AgainstLevel(level, from, along, distance));
    }

    private static void PhotoFace(GameWorld world, Vector3 direction) =>
        SilverAndAsh.Core.Photos.PhotoStudio.Face(world.Player, world.Player.EyePosition + (direction with { Y = 0f }));

    private static Vector3 Feet(GameWorld world) => Assert.Single(world.Enemies).ShownPosition;
}
