using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// What the tests of the ghoul's deaths (issue #1480) measure with: the two models as they are in the game with all their corners, the poses
/// a ghoul can die in, and how deep a corner is in stone. None of it uses the code that keeps the body out of the walls.
/// </summary>
internal sealed class DyingGhoul
{
    private const float ArmsLunge = 0.25f;

    private static readonly Dictionary<bool, DyingGhoul> Bodies = new()
    {
        [false] = new DyingGhoul("ghoul.glb"),
        [true] = new DyingGhoul("ghoul_strong.glb"),
    };

    private DyingGhoul(string model)
    {
        var file = File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + model));
        var (corners, triangles) = (GlbVertices.Read(file), GlbVertices.TrianglesOfParts(file));
        var pivots = GlbScene.Read(file).ToDictionary(part => part.Name, part => part.Pivot);
        Corners = [.. GhoulPose.Parts.Select(part => corners[part.Name])];
        Triangles = [.. GhoulPose.Parts.Select(part => triangles[part.Name])];
        Pivots = [.. GhoulPose.Parts.Select(part => pivots[part.Name])];
    }

    public static GhoulDeathTable Table { get; } = GhoulDeathTable.Read(new MemoryStream(File.ReadAllBytes(TablePath)));

    public static string TablePath => RepositoryFiles.Find("assets/models/" + GhoulDeathTable.FileName);

    public Vector3[][] Corners { get; }

    public Vector3[][] Triangles { get; }

    public Vector3[] Pivots { get; }

    /// <summary>Every death with both bodies.</summary>
    public static TheoryData<GhoulDeathStyle, bool> Deaths()
    {
        var data = new TheoryData<GhoulDeathStyle, bool>();
        foreach (var style in Enum.GetValues<GhoulDeathStyle>())
        {
            data.Add(style, false);
            data.Add(style, true);
        }

        return data;
    }

    /// <summary>The body of the ordinary or the stronger ghoul.</summary>
    public static DyingGhoul Of(bool strong) => Bodies[strong];

    /// <summary>Poses the table was made for: at rest, four moments of crawling, half and fully wound up, the blow.</summary>
    public static IReadOnlyList<(string Name, GhoulMotion Motion)> MainPoses { get; } =
    [
        ("at rest", new(0f, 0f, 0f, 0f)),
        ("crawling 0", new(0f, 0f, 0f, 1f)),
        ("crawling 1", new(0f, 0f, MathF.PI / 2f, 1f)),
        ("crawling 2", new(0f, 0f, MathF.PI, 1f)),
        ("crawling 3", new(0f, 0f, 3f * MathF.PI / 2f, 1f)),
        ("half wound up", new(0.5f, 0f, 0f, 0f)),
        ("wound up", new(1f, 0f, 0f, 0f)),
        ("blow", new(0f, 1f, 0f, 0f)),
    ];

    /// <summary>Poses half way between those of the table, numbered as in the measurement of the probe (#1264).</summary>
    public static IReadOnlyList<(string Name, GhoulMotion Motion)> PosesBetween { get; } =
    [
        .. new[]
        {
            Enumerable.Range(0, 24).Select(i => new GhoulMotion(0f, 0f, (i + 0.5f) * MathF.Tau / 24f, 1f)),
            Enumerable.Range(0, 12).Select(i => new GhoulMotion(0f, 0f, (i + 0.25f) * MathF.Tau / 12f, 0.75f)),
            new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f }.Select(windUp => new GhoulMotion(windUp, 0f, 0f, 0f)),
            new[] { 0.85f, 0.55f, 0.2f }.Select(lunge => new GhoulMotion(0f, lunge, 0f, 0f)),
        }.SelectMany(motions => motions).Select((motion, i) => ($"between {i}", motion)),
    ];

    /// <summary>The frames as the game draws the living ghoul, in the figure's space.</summary>
    public Matrix4x4[] Pose(GhoulMotion motion)
    {
        var (turns, frames) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
        GhoulPose.Turns(motion, turns);
        var sway = GhoulPose.Sway(motion);
        var figure = Matrix4x4.CreateRotationY(sway.RootYaw * MathF.PI / 180f) *
            Matrix4x4.CreateTranslation(0f, sway.RootLift, ArmsLunge * motion.Lunge);
        new Rig(GhoulPose.Parts, Pivots).Pose(turns, figure, frames);
        return frames;
    }

    /// <summary>The frames of the whole fall, tick by tick, and some ticks after it.</summary>
    public static IReadOnlyList<Matrix4x4[]> Fall(GhoulDeathStyle style, bool strong, Matrix4x4[] start)
    {
        var play = new GhoulDeathPlay(Table, style, strong, start);
        var ticks = new List<Matrix4x4[]>();
        for (var tick = 0; tick < GhoulDeathTable.Samples + 5; tick++)
        {
            var frames = new Matrix4x4[start.Length];
            play.Frames(frames);
            ticks.Add(frames);
            play.Step();
        }

        return ticks;
    }

    /// <summary>All corners of a part with these frames.</summary>
    public Vector3[] CornersAt(int part, Matrix4x4 frame) => [.. Corners[part].Select(corner => Vector3.Transform(corner, frame))];

    /// <summary>How deep the body is in walls, columns, stairs or the stone of a boss portal, in millimetres, at its corners and half way along its edges.</summary>
    public float DepthInStone(Level level, ReadOnlySpan<Matrix4x4> toWorld)
    {
        var deepest = 0f;
        for (var part = 0; part < toWorld.Length; part++)
        {
            var triangles = Triangles[part];
            for (var i = 0; i < triangles.Length; i++)
            {
                var next = triangles[i % 3 == 2 ? i - 2 : i + 1];
                deepest = MathF.Max(deepest, Depth(level, Vector3.Transform(triangles[i], toWorld[part])));
                deepest = MathF.Max(deepest, Depth(level, Vector3.Transform((triangles[i] + next) / 2f, toWorld[part])));
            }
        }

        return deepest * 1000f;
    }

    internal static float Depth(Level level, Vector3 point) => MathF.Max(DepthInWallOrRound(level, point), DepthInPortal(level, point));

    // In the stone of a portal: the shortest flat way - tried in 16 directions, 5 mm by 5 mm - to where is neither its stone
    // nor a wall. A point over its stone or between it is not in it.
    private static float DepthInPortal(Level level, Vector3 point)
    {
        const float Step = 0.005f;
        if (!IsPortalStone(level, point))
        {
            return 0f;
        }

        var least = 3f;
        for (var turn = 0; turn < 16; turn++)
        {
            var direction = new Vector3(MathF.Cos(turn * MathF.Tau / 16f), 0f, MathF.Sin(turn * MathF.Tau / 16f));
            for (var way = Step; way < least; way += Step)
            {
                var at = point + (direction * way);
                var (x, z) = Level.ToGrid(at.X, at.Z);
                if (!level[x, z].IsSolid && !IsPortalStone(level, at))
                {
                    least = way;
                    break;
                }
            }
        }

        return least;
    }

    private static bool IsPortalStone(Level level, Vector3 point)
    {
        for (var i = 0; i < level.Portals.Count; i++)
        {
            if (level.Portals[i].Contains(point))
            {
                return true;
            }
        }

        return false;
    }

    private static float DepthInWallOrRound(Level level, Vector3 point)
    {
        var flat = new Vector2(point.X, point.Z);
        var round = MathF.Max(
            level.Columns.Select(column => Column.Radius - Vector2.Distance(flat, column.Centre)).Append(0f).Max(),
            level.Stairs.Select(stairs => StairsBody.Radius - Vector2.Distance(flat, stairs.Centre)).Append(0f).Max());
        var (x, z) = Level.ToGrid(point.X, point.Z);
        if (round > 0f || !level[x, z].IsSolid)
        {
            return round;
        }

        // In a wall: the way to the closest cell that is free.
        var least = float.MaxValue;
        for (var cellX = x - 1; cellX <= x + 1; cellX++)
        {
            for (var cellZ = z - 1; cellZ <= z + 1; cellZ++)
            {
                if (!level[cellX, cellZ].IsSolid)
                {
                    var (low, high) = (new Vector2(cellX, cellZ) * Level.CellSize, new Vector2(cellX + 1, cellZ + 1) * Level.CellSize);
                    least = MathF.Min(least, Vector2.Distance(flat, Vector2.Clamp(flat, low, high)));
                }
            }
        }

        return least;
    }
}
