using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The way a dying ghoul is moved as a whole (issue #1480): out of walls, columns and stairs, and out of the speed it had.
/// The depth in stone is measured with all corners of the models and the cells of the level, not with the code that is tested.
/// </summary>
public partial class GhoulDeathWayTests
{
    private const int Size = 11;
    private const float Middle = Size * Level.CellSize / 2f;

    // Air between the round body the ghoul walks with and the stone, in metres, and where it looks (0: at the stone).
    private static readonly float[] Airs = [0f, 0.25f, 0.5f, 1f];
    private static readonly int[] Turns = [0, 45, 90, 135, 180, 225, 270, 315];

    public enum Stone
    {
        Wall,
        InnerCorner,
        OuterCorner,
        Column,
        Stairs,
    }

    public static TheoryData<Stone, GhoulDeathStyle, bool> Places
    {
        get
        {
            var data = new TheoryData<Stone, GhoulDeathStyle, bool>();
            foreach (var stone in Enum.GetValues<Stone>())
            {
                foreach (var row in DyingGhoul.Deaths())
                {
                    data.Add(stone, (GhoulDeathStyle)row[0], (bool)row[1]);
                }
            }

            return data;
        }
    }

    public static TheoryData<GhoulDeathStyle, bool> Deaths => DyingGhoul.Deaths();

    [Theory]
    [MemberData(nameof(Places))]
    public void At_the_end_the_body_lies_outside_of_the_stone(Stone stone, GhoulDeathStyle style, bool strong)
    {
        // A jutting corner is a point: the body may lap over it a little where the way out is worked out coarsely (the measured most is 67 mm).
        var most = stone == Stone.OuterCorner ? 70f : 1f;
        var level = Hall(stone);
        var body = DyingGhoul.Of(strong);
        var untouched = 0f;
        foreach (var (name, motion) in DyingGhoul.MainPoses)
        {
            var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, body.Pose(motion));
            foreach (var air in Airs)
            {
                foreach (var turn in Turns)
                {
                    var place = Place(stone, strong, air, turn);
                    var way = new GhoulDeathWay(level, play, place, BeginsWith(play, place));

                    var depth = body.DepthInStone(level, End(play, place * Matrix4x4.CreateTranslation(way.At(GhoulDeathTable.Samples))));

                    Assert.True(depth <= most, $"{name}, {air} m away, turned by {turn}: {depth:0} mm in the stone.");
                    untouched = MathF.Max(untouched, body.DepthInStone(level, End(play, place)));
                }
            }
        }

        Assert.True(untouched > 100f, "Without the way out it would lie in the stone - otherwise this test shows nothing.");
    }

    [Theory]
    [MemberData(nameof(Deaths))]
    public void In_the_open_it_is_not_moved(GhoulDeathStyle style, bool strong)
    {
        var level = Hall(Stone.Wall);
        var place = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(Middle, 0f, Middle);

        Assert.All(DyingGhoul.MainPoses, pose =>
        {
            var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, DyingGhoul.Of(strong).Pose(pose.Motion));
            var way = new GhoulDeathWay(level, play, place, BeginsWith(play, place));

            Assert.All(Enumerable.Range(0, GhoulDeathTable.Samples), tick => Assert.Equal(Vector3.Zero, way.At(tick)));
        });
    }

    [Theory]
    [MemberData(nameof(Deaths))]
    public void Its_trunk_keeps_the_speed_the_ghoul_had(GhoulDeathStyle style, bool strong)
    {
        // At rest it runs at full speed from one tick to the next, and at full crawl it can be standing already.
        var level = Hall(Stone.Wall);
        var place = Matrix4x4.CreateScale(strong ? 1.3f : 1f) * Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(Middle, 0f, Middle);
        var forward = Vector3.TransformNormal(Vector3.UnitZ, Matrix4x4.CreateRotationY(0.7f));
        var full = forward * (Balance.Default.Ghoul.Speed * SimulationClock.SecondsPerTick);

        Assert.All(DyingGhoul.MainPoses.Concat(DyingGhoul.PosesBetween), pose =>
        {
            var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, DyingGhoul.Of(strong).Pose(pose.Motion));
            foreach (var step in new[] { Vector3.Zero, full * pose.Motion.Crawl, full })
            {
                var way = new GhoulDeathWay(level, play, place, step);

                var jump = ((BeginsWith(play, place) + way.At(1f) - step) with { Y = 0f }).Length() * 1000f;

                Assert.True(jump <= 25f, $"{pose.Name}, {step.Length() * 1000f:0} mm per tick: jumps by {jump:0} mm.");
            }
        });
    }

    // A hall with nothing, a jutting corner, a column or a staircase in its middle.
    private static Level Hall(Stone stone)
    {
        var rows = Enumerable.Range(0, Size).Select(z => new string([.. Enumerable.Range(0, Size).Select(x =>
            x is 0 or Size - 1 || z is 0 or Size - 1 || (stone == Stone.OuterCorner && x >= Size / 2 && z >= Size / 2) ? '#'
            : (x, z) == (1, 1) ? 'P' : '.')]));
        var level = LevelParser.Parse(string.Join('\n', rows));
        return stone switch
        {
            Stone.Column => level.WithColumns([new Column(Middle, Middle)]),
            Stone.Stairs => level.WithStairs([new StairsBody(Middle, Middle)]),
            _ => level,
        };
    }

    private static Matrix4x4 Place(Stone stone, bool strong, float air, int turn)
    {
        var (size, inside, edge) = (strong ? 1.3f : 1f, (Size - 1) * Level.CellSize, Size / 2 * Level.CellSize);
        var away = (BodySizes.Ghoul.Radius * size) + air;
        var diagonal = away / MathF.Sqrt(2f);
        var (at, toStone) = stone switch
        {
            Stone.Wall => (new Vector3(9f, 0f, inside - away), 0),
            Stone.InnerCorner => (new Vector3(inside - away, 0f, inside - away), 45),
            Stone.OuterCorner => (new Vector3(edge - diagonal, 0f, edge - diagonal), 45),
            Stone.Column => (new Vector3(Middle, 0f, Middle - Column.Radius - away), 0),
            _ => (new Vector3(Middle, 0f, Middle - StairsBody.Radius - away), 0),
        };
        return Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY((toStone + turn) * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at);
    }

    // The way of the trunk in the first tick of the fall itself.
    private static Vector3 BeginsWith(GhoulDeathPlay play, Matrix4x4 place)
    {
        var (now, next) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
        play.FramesAt(0, now);
        play.FramesAt(1, next);
        return Vector3.TransformNormal(next[0].Translation - now[0].Translation, place);
    }

    private static Matrix4x4[] End(GhoulDeathPlay play, Matrix4x4 place)
    {
        var frames = new Matrix4x4[GhoulPose.Parts.Count];
        play.FramesAt(GhoulDeathTable.Samples - 1, frames);
        return [.. frames.Select(frame => frame * place)];
    }
}
