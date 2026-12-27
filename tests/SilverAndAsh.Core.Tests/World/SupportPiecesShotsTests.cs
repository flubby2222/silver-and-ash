using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1532: bullet holes and thrown knives sit on the drawn stone of the pillars, the stump and the corbels, not on the
/// wider body people walk round - and nobody walks otherwise for it.
/// </summary>
public class SupportPiecesShotsTests
{
    // What was asked for: a mark lies at most this far from the drawn stone, in metres.
    private const float Allowed = 0.03f;

    // Near the stone a ray goes in steps of 1 cm: what it crosses for less than that it may miss, as at a portal. A
    // millimetre more, for LeavesWithin asks in millimetres.
    private const float Thin = Raycast.PortalStepLength + 0.001f;

    private static readonly RoomTemplate[] Templates =
        [.. ((string[])["pillars-60", "pillars-80"]).Select(room => RoomPreview.Load(RepositoryFiles.Find($"tests/rooms/combat/{room}.txt")))];

    // As they are drawn, and mirrored and turned: the stone has to stand as the model does.
    private static readonly Lazy<GeneratedLevel[]> Rooms = new(() =>
        [.. Templates.SelectMany(room => (RoomTemplate[])[room, room.Mirrored().Rotated(1)]).Select(room => new RoomPreview(room, withEnemies: false).Build(1, Balance.Default))]);

    public static TheoryData<int> EveryRoom => [0, 1, 2, 3];

    public static TheoryData<string> MarkScenes =>
        ["pillar-squat-marks", "pillar-square-3-marks", "pillar-stump-marks", "pillar-stump-break", "corbel-bell-marks", "corbel-face-marks"];

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void A_shot_from_anywhere_ends_where_it_meets_the_drawn_stone(int room)
    {
        var generated = Rooms.Value[room];
        foreach (var model in generated.Fittings.Models.DistinctBy(model => model.Model))
        {
            var drawn = Drawn(model);
            var (hits, thin) = (0, 0);
            foreach (var (from, along) in Shots(model))
            {
                var hit = Raycast.AgainstLevel(generated.Level, from, along, 4f);
                if (drawn.Cast(from, along, 4f) is not { } first || (hit is { } before && before.Distance < first.Distance - Allowed && !IsOn(model, before.Point)))
                {
                    // Beside the stone, or the wall comes first: the shot does not end in the air before it.
                    Assert.True(hit is null || !NearBody(model, hit.Value.Point), $"{model.Model}: a shot from {from} along {along} ends in the air at {hit?.Point}.");
                    continue;
                }

                if (hit is { } wall && wall.Distance < first.Distance && IsAtWall(model, wall.Point))
                {
                    continue; // Slanting along the wall a corbel hangs on: the wall comes first, right beside the stone.
                }

                if (LeavesWithin(Thin, model, from + (along * first.Distance), along))
                {
                    thin++;
                    continue;
                }

                hits++;
                Assert.NotNull(hit);
                Assert.True(
                    MathF.Abs(hit.Value.Distance - first.Distance) <= Allowed,
                    $"{model.Model}: a shot from {from} along {along} ends after {hit.Value.Distance} m, the stone is drawn at {first.Distance} m.");
                Assert.True(Vector3.Dot(hit.Value.Normal, along) < 0.01f, $"{model.Model}: the stone at {hit.Value.Point} looks to {hit.Value.Normal}, away from the shot.");
            }

            Assert.True(hits > 400 && thin < hits / 20, $"{model.Model}: {hits} shots on the stone, {thin} through a thin edge.");
        }
    }

    [Fact]
    public void All_six_pieces_are_shot_at()
    {
        Assert.Equal(
            ["konsole_kelch", "konsole_neidkopf", "pfeiler_eckig_3", "pfeiler_eckig_5", "saeule_gedrungen_3", "stumpf_buendel"],
            Rooms.Value.SelectMany(room => room.Fittings.Models).Select(model => model.Model).Distinct().Order(StringComparer.Ordinal));
    }

    // Every single piece, square to the room: near the floor, at the eyes, just under and just over its top, and across
    // its whole body, from 2 cm beside one edge to 2 cm beside the other. SupportPiecesTests asks the sight there.
    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void A_shot_square_to_the_room_ends_on_the_stone_of_every_piece_or_goes_past_it(int room)
    {
        const float Edge = 0.02f;
        var generated = Rooms.Value[room];
        var level = generated.Level;
        foreach (var model in generated.Fittings.Models)
        {
            var drawn = Drawn(model);
            var shape = FittingSolid.Of(model)!.Shape;
            var onWall = model.Position.Y > 0f;
            var middle = (shape.Ground.Min + shape.Ground.Max) / 2f;
            var size = (shape.Ground.Max - shape.Ground.Min) / 2f;
            var half = MathF.Max(size.X, size.Y);
            var reach = (2f * half) + 2f;
            float[] heights = onWall
                ? [shape.Foot - Edge, shape.Foot + Edge, (shape.Foot + shape.Top) / 2f, shape.Top - Edge, shape.Top + Edge]
                : [0.1f, 1.6f, shape.Top - Edge, shape.Top + Edge];
            foreach (var height in heights)
            {
                var hits = 0;
                foreach (var along in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ])
                {
                    var across = new Vector3(along.Z, 0f, -along.X);
                    foreach (var beside in (float[])[-half - Edge, -half + Edge, -0.7f * half, -0.35f * half, 0.013f, 0.35f * half, 0.7f * half, half - Edge, half + Edge])
                    {
                        var from = new Vector3(middle.X, height, middle.Y) + (across * beside) - (along * (half + 1f));
                        if (LineOfSight.IsInsideGeometry(level, from))
                        {
                            continue; // From behind the wall a corbel hangs on.
                        }

                        var what = $"{model.Model} at {model.Position}: a shot from {from} along {along}";
                        var first = drawn.Cast(from, along, reach);
                        var hit = Raycast.AgainstLevel(level, from, along, reach);
                        if (hit is { } wall && IsAtWall(model, wall.Point) && !(first?.Distance < wall.Distance))
                        {
                            continue; // Past the stone of a corbel, to the wall.
                        }

                        if (first is not { } stone)
                        {
                            Assert.True(hit is null, $"{what} ends at {hit?.Point}, where nothing is drawn.");
                            Assert.True(LineOfSight.IsClearForShots(level, from, from + (along * reach)), $"{what} does not go past.");
                            continue;
                        }

                        var entry = from + (along * stone.Distance);
                        if (LeavesWithin(Thin, model, entry, along))
                        {
                            continue;
                        }

                        hits++;
                        Assert.True(hit is not null, $"{what} goes through the stone.");
                        Assert.True(MathF.Abs(hit.Value.Distance - stone.Distance) <= Allowed, $"{what} ends after {hit.Value.Distance} m, the stone is drawn at {stone.Distance} m.");
                        Assert.True(Vector3.Dot(hit.Value.Normal, along) < 0.01f, $"{what} ends on a face that looks to {hit.Value.Normal}.");
                        if (!LeavesWithin(LineOfSight.StepLength + 0.001f, model, entry, along))
                        {
                            Assert.False(LineOfSight.IsClearForShots(level, from, from + (along * reach)), $"{what} goes through the stone.");
                        }
                    }
                }

                // Not passed because nothing was hit: wherever stone is drawn at this height, shots end on it.
                var isDrawnHere = height > model.Position.Y + model.Body!.Stone!.Min.Y && height < model.Position.Y + model.Body.Stone.Max.Y;
                Assert.True(isDrawnHere ? hits > 0 : hits == 0, $"{model.Model} at {model.Position}: {hits} shots end on it at a height of {height} m.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(MarkScenes))]
    public void Every_bullet_and_every_knife_of_a_player_ends_on_the_drawn_stone(string scene)
    {
        var (impacts, knives, stone) = Played(scene, StoneOf);

        Assert.Equal(6, impacts.Count);
        Assert.Equal(2, knives.Count);
        Assert.All(impacts.Concat(knives), point => Assert.True(stone.DistanceTo(point) <= Allowed, $"{scene}: {stone.DistanceTo(point)} m before the stone at {point}."));
    }

    // Without 'shots drawn' the same shots hang in the air: the test above would see it.
    [Theory]
    [MemberData(nameof(MarkScenes))]
    public void Without_the_drawn_stone_the_same_shots_end_before_it(string scene)
    {
        var (impacts, _, stone) = Played(scene, stoneOf: null);

        Assert.Contains(impacts, point => stone.DistanceTo(point) > 2f * Allowed);
    }

    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void The_drawn_stone_changes_nothing_for_those_who_walk_or_look(int room)
    {
        foreach (var model in Rooms.Value[room].Fittings.Models)
        {
            var solid = FittingSolid.Of(model)!;
            var body = FittingSolid.Of(model with { Body = model.Body! with { Stone = null } })!;
            var middle = (body.Shape.Ground.Min + body.Shape.Ground.Max) / 2f;
            Assert.Equal(body.WayRoundBox(0f, 6f, 0.4f), solid.WayRoundBox(0f, 6f, 0.4f));
            for (var x = -1f; x <= 1f; x += 0.1f)
            {
                for (var z = -1f; z <= 1f; z += 0.1f)
                {
                    foreach (var height in (float[])[0f, 0.6f, 1.95f, body.Shape.Foot + 0.3f, body.Shape.Top - 0.1f, body.Shape.Top + 0.1f])
                    {
                        var at = new Vector3(middle.X + x, height, middle.Y + z);
                        var (position, velocity, other, otherVelocity) = (at, Vector3.UnitX, at, Vector3.UnitX);
                        Assert.Equal(body.PushOut(ref other, ref otherVelocity, 0.4f, 1.8f, 0.4f), solid.PushOut(ref position, ref velocity, 0.4f, 1.8f, 0.4f));
                        Assert.Equal((other, otherVelocity), (position, velocity));
                        Assert.Equal(body.Overlaps(at, 0.4f, 1.8f, 0.4f), solid.Overlaps(at, 0.4f, 1.8f, 0.4f));
                        Assert.Equal(body.HidesAt(at), solid.HidesAt(at));
                        Assert.Equal(body.TopUnder(at, 0.4f, 0.4f), solid.TopUnder(at, 0.4f, 0.4f));
                        Assert.Equal(body.BottomOver(at, 0.4f, 1.8f), solid.BottomOver(at, 0.4f, 1.8f));
                        Assert.Equal(body.Covers(new Vector2(at.X, at.Z), 0.3f, 0.1f), solid.Covers(new Vector2(at.X, at.Z), 0.3f, 0.1f));
                    }
                }
            }
        }
    }

    // Beside the shaft, over the base and under the cover slab: a shot goes past, though nobody walks there.
    [Theory]
    [InlineData("pfeiler_eckig_3", 0.43f)]
    [InlineData("saeule_gedrungen_3", 0.595f)]
    [InlineData("stumpf_buendel", 0.47f)]
    public void A_shot_goes_past_the_shaft_where_the_body_is_wider(string name, float beside)
    {
        var generated = Rooms.Value[0];
        var model = generated.Fittings.Models.First(model => model.Model == name);
        var start = Vector3.Transform(new Vector3(beside, 1.2f, 1f), model.Placement);
        var end = Vector3.Transform(new Vector3(beside, 1.2f, -1f), model.Placement);

        Assert.True(LineOfSight.IsClearForShots(generated.Level, start, end));
        Assert.False(LineOfSight.IsClear(generated.Level, start, end));
        Assert.False(LineOfSight.IsClearForShots(generated.Level, start with { Y = 0.1f }, end with { Y = 0.1f }));
    }

    // Straight up under the middle of a corbel: the head stops at its underside, and nothing pushes the body aside.
    [Theory]
    [InlineData("konsole_kelch")]
    [InlineData("konsole_neidkopf")]
    public void Who_jumps_right_under_a_corbel_bumps_the_head_and_comes_down_on_the_spot(string name)
    {
        var generated = Rooms.Value[0];
        var corbel = generated.Fittings.Models.First(model => model.Model == name);
        var spot = Vector3.Transform(new Vector3(0f, 0f, BodySizes.Player.Radius + 0.02f), corbel.Placement) with { Y = 0f };
        var underside = corbel.Position.Y + corbel.Body!.Bottom;
        var world = RoomFittingsWaysTests.Fight(generated, spot, null, spot, Balance.Default);
        var highest = 0f;
        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None with { Jump = tick < 5 });
            highest = MathF.Max(highest, world.Player.Position.Y + BodySizes.Player.Height);
            Assert.True(Vector3.Distance(world.Player.Position with { Y = 0f }, spot) < 0.001f, $"Tick {tick}: pushed from {spot} to {world.Player.Position}.");
        }

        Assert.InRange(highest, underside - 0.01f, underside + 0.001f);
        Assert.Equal(0f, world.Player.Position.Y, 0.001f);
    }

    // A flier pressed against a piece may climb over it: it does not stop a body at every height, as a column does.
    [Theory]
    [MemberData(nameof(EveryRoom))]
    public void A_piece_stops_a_flier_only_at_its_own_heights(int room)
    {
        var (radius, height, step) = (BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
        var level = Rooms.Value[room].Level;
        foreach (var shape in level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape))
        {
            var middle = (shape.Ground.Min + shape.Ground.Max) / 2f;
            bool Blocked(float feet) => CharacterCollision.BlockedAtHeight(level, new Vector3(middle.X, feet, middle.Y), radius, height, step);

            Assert.True(Blocked((shape.Foot + shape.Top - height) / 2f));
            Assert.False(Blocked(shape.Top + 0.05f));
            Assert.Equal(shape.Foot < height, Blocked(shape.Foot - height - 0.05f + (shape.Foot < height ? height + 0.1f : 0f)));
        }
    }

    // From every side, at every height and past every edge of a piece: level, and from a player's eyes up or down.
    private static IEnumerable<(Vector3 From, Vector3 Along)> Shots(FittedModel model)
    {
        var onWall = model.Position.Y > 0f;
        var stone = model.Body!.Stone!;
        for (var degrees = onWall ? -60 : 0; degrees < (onWall ? 61 : 360); degrees += 20)
        {
            // Not along the axes of the stone: 3 degrees off, no edge lies in the way of a whole row of shots.
            var (sine, cosine) = MathF.SinCos((degrees + 3) * MathF.PI / 180f);
            var (out_, across) = (new Vector3(sine, 0f, cosine), new Vector3(cosine, 0f, -sine));
            for (var height = stone.Min.Y + 0.03f; height < stone.Max.Y; height += (stone.Max.Y - stone.Min.Y) / 16f)
            {
                for (var beside = -0.6f; beside <= 0.61f; beside += 0.1f)
                {
                    var aim = (across * beside) + new Vector3(0f, height, 0f);
                    foreach (var rise in (float[])[0f, 0.35f])
                    {
                        // Away from the middle height, so a slanting shot neither starts under the floor nor over the ceiling.
                        var slant = height > (stone.Min.Y + stone.Max.Y) / 2f ? -rise : rise;
                        var from = Vector3.Transform(aim + (out_ * 1.5f) + new Vector3(0f, 1.5f * slant, 0f), model.Placement);
                        yield return (from, Vector3.Normalize(Vector3.Transform(aim, model.Placement) - from));
                    }
                }
            }
        }
    }

    private static bool IsOn(FittedModel model, Vector3 point) =>
        Matrix4x4.Invert(model.Placement, out var toModel) && model.Body!.Stone!.DistanceTo(Vector3.Transform(point, toModel)) <= Allowed;

    // True if the ray is out of the stone again so soon after it came in: it only grazes an edge.
    private static bool LeavesWithin(float metres, FittedModel model, Vector3 entry, Vector3 along)
    {
        Assert.True(Matrix4x4.Invert(model.Placement, out var toModel));
        for (var further = 0.001f; further <= metres; further += 0.001f)
        {
            if (!model.Body!.Stone!.Contains(Vector3.Transform(entry + (along * further), toModel)))
            {
                return true;
            }
        }

        return false;
    }

    // On the wall behind a corbel, whose model begins at that wall.
    private static bool IsAtWall(FittedModel model, Vector3 point) =>
        model.Position.Y > 0f && Matrix4x4.Invert(model.Placement, out var toModel) && Vector3.Transform(point, toModel).Z < 0.001f;

    // In the body people walk round, and not on the stone, the floor or the wall behind.
    private static bool NearBody(FittedModel model, Vector3 point) =>
        FittingSolid.Of(model with { Body = model.Body! with { Stone = null } })!.Shape is var shape
        && point.X > shape.Ground.Min.X + 0.001f && point.X < shape.Ground.Max.X - 0.001f
        && point.Z > shape.Ground.Min.Y + 0.001f && point.Z < shape.Ground.Max.Y - 0.001f
        && point.Y > shape.Foot + 0.001f && point.Y < shape.Top - 0.001f
        && !IsOn(model, point);

    // What the picture draws, reckoned apart from the stone the shots end on.
    private static DrawnSurface Drawn(FittedModel model)
    {
        var surface = new DrawnSurface();
        foreach (var part in GlbMeshes.Read(File.ReadAllBytes(ModelFile(model.Model))).Values)
        {
            surface.Add(part.Corners, part.Triangles, model.Placement, moves: false);
        }

        return surface;
    }

    private static (List<Vector3> Impacts, List<Vector3> Knives, DrawnStone Stone) Played(string scene, Func<string, DrawnStone>? stoneOf)
    {
        var studio = new PhotoStudio(Templates) { StoneOf = stoneOf };
        var setup = PhotoScenes.All.Single(one => one.Name == scene).Build(studio);
        var model = setup.World.Fittings.Models.Single();
        Assert.True(Matrix4x4.Invert(model.Placement, out var toModel));
        var impacts = new List<Vector3>();
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            setup.World.Tick(setup.Input!(tick));
            impacts.AddRange(setup.World.Events.OfType<BulletImpact>().Select(impact => Vector3.Transform(impact.Point, toModel)));
        }

        return (impacts, [.. setup.World.StuckKnives.Select(knife => Vector3.Transform(knife.Point, toModel))], StoneOf(model.Model));
    }

    private static DrawnStone StoneOf(string model) => DrawnStone.Read(File.ReadAllBytes(ModelFile(model)));

    private static string ModelFile(string model) => RepositoryFiles.Find($"assets/models/{model}.glb");
}
