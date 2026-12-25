using System.Numerics;
using System.Runtime.CompilerServices;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The push that keeps a body out of the stone of a level: walls, columns and staircases (issue #1264). A dying figure is
/// drawn moved by it, and Gorm's loot keeps clear of where his body comes to lie by it (issue #1530). No state.
/// </summary>
public static class StoneWayOut
{
    // The body stays this far away from the stone, in metres.
    private const float Margin = 0.01f;

    /// <summary>
    /// The flat way that pushes all <paramref name="points"/> out of the walls, columns and staircases, on the side of
    /// <paramref name="feet"/>.
    /// </summary>
    public static Vector2 Pushed(Level level, Vector2 feet, IReadOnlyList<Vector3> points)
    {
        ArgumentNullException.ThrowIfNull(level);
        return Pushed(level, level.Stairs, feet, points);
    }

    /// <summary>
    /// The same, with <paramref name="stairs"/> as the staircases - for one that is not (yet) part of the level.
    /// </summary>
    public static Vector2 Pushed(Level level, IReadOnlyList<StairsBody> stairs, Vector2 feet, IReadOnlyList<Vector3> points)
    {
        var way = Vector2.Zero;
        for (var round = 0; round < 8; round++)
        {
            var (deepest, step) = (0.0005f, Vector2.Zero);
            for (var i = 0; i < points.Count; i++)
            {
                var needed = OutOf(level, stairs, feet, new Vector2(points[i].X, points[i].Z) + way);
                if (needed.LengthSquared() > deepest * deepest)
                {
                    (deepest, step) = (needed.Length(), needed);
                }
            }

            if (step == Vector2.Zero)
            {
                break;
            }

            way += step + (Vector2.Normalize(step) * Margin);
        }

        return way;
    }

    /// <summary>
    /// The same way as <see cref="Pushed(Level, Vector2, IReadOnlyList{Vector3})"/> gives for all points of
    /// <paramref name="runs"/>, to the last bit (issue #1633), looking only at the runs that can hold the deepest point.
    /// </summary>
    internal static Vector2 Pushed(Level level, Vector2 feet, PointRuns runs)
    {
        var way = Vector2.Zero;
        var bounds = new List<(float Most, int Group, int Run)>();
        for (var round = 0; round < 8; round++)
        {
            var step = DeepestStep(level, feet, runs, way, bounds);
            if (step == Vector2.Zero)
            {
                break;
            }

            way += step + (Vector2.Normalize(step) * Margin);
        }

        return way;
    }

    // What the deepest of the points, moved by way, needs to get out; zero if all are free. First how deep it is is found,
    // looking into the boxes that promise most; then the runs that can reach that depth are gone through in their order,
    // as the point by point reckoning does, so that of equally deep points the same one wins.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Vector2 DeepestStep(
        Level level, Vector2 feet, PointRuns runs, Vector2 way, List<(float Most, int Group, int Run)> found)
    {
        // Rounding of a bound against the point by point reckoning.
        const float Spare = 0.0001f;
        const float Free = 0.0005f;
        found.Clear();
        for (var group = 0; group < runs.Count; group++)
        {
            if (Bound(runs.Box(group)) <= Free)
            {
                continue;
            }

            for (var run = 0; run < runs.RunsIn(group); run++)
            {
                var most = Bound(runs.Box(group, run));
                if (most > Free)
                {
                    found.Add((most, group, run));
                }
            }
        }

        found.Sort(static (one, other) => other.Most.CompareTo(one.Most));
        var depth = Free;
        for (var i = 0; i < found.Count && found[i].Most > depth; i++)
        {
            var points = runs.Points(found[i].Group, found[i].Run);
            var most = 0f;
            for (var j = 0; j < points.Length; j++)
            {
                most = MathF.Max(most, OutOf(level, level.Stairs, feet, new Vector2(points[j].X, points[j].Z) + way).Length());
            }

            // From here on it is what the run really needs.
            found[i] = (most, found[i].Group, found[i].Run);
            depth = MathF.Max(depth, most);
        }

        found.RemoveAll(entry => entry.Most < depth - Spare);
        found.Sort(static (one, other) => one.Group != other.Group ? one.Group - other.Group : one.Run - other.Run);
        var (deepest, step) = (Free, Vector2.Zero);
        foreach (var (_, group, run) in found)
        {
            var points = runs.Points(group, run);
            for (var i = 0; i < points.Length; i++)
            {
                var needed = OutOf(level, level.Stairs, feet, new Vector2(points[i].X, points[i].Z) + way);
                if (needed.LengthSquared() > deepest * deepest)
                {
                    (deepest, step) = (needed.Length(), needed);
                }
            }
        }

        return step;

        // What a box, moved by way, can need at most; 0 if it touches no stone.
        float Bound((Vector3 Min, Vector3 Max) box)
        {
            var most = MostNeed(level, feet, new Vector2(box.Min.X, box.Min.Z) + way, new Vector2(box.Max.X, box.Max.Z) + way);
            return most > 0f ? most + Spare : 0f;
        }
    }

    // The most OutOf can need for a point of the rectangle from min to max; 0 if it touches no stone.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float MostNeed(Level level, Vector2 feet, Vector2 min, Vector2 max)
    {
        var most = 0f;
        for (var i = 0; i < level.Columns.Count; i++)
        {
            most = MathF.Max(most, RoundNeed(level.Columns[i].Centre, Column.Radius, feet, min, max));
        }

        for (var i = 0; i < level.Stairs.Count; i++)
        {
            most = MathF.Max(most, RoundNeed(level.Stairs[i].Centre, StairsBody.Radius, feet, min, max));
        }

        var (fromX, fromZ) = Level.ToGrid(min.X, min.Y);
        var (toX, toZ) = Level.ToGrid(max.X, max.Y);
        for (var x = fromX; x <= toX; x++)
        {
            for (var z = fromZ; z <= toZ; z++)
            {
                if (level[x, z].IsSolid)
                {
                    most = MathF.Max(most, CellNeed(level, feet, min, max, x, z));
                }
            }
        }

        return most;
    }

    // The same for a column or a staircase: out of it away from its middle, at most to its rim on that side.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float RoundNeed(Vector2 centre, float radius, Vector2 feet, Vector2 min, Vector2 max)
    {
        if (Vector2.DistanceSquared(Vector2.Clamp(centre, min, max), centre) >= radius * radius)
        {
            return 0f;
        }

        var away = Vector2.Normalize(feet - centre);
        var along = Vector2.Dot(((min + max) / 2f) - centre, away) - Vector2.Dot((max - min) / 2f, Vector2.Abs(away));
        return float.IsNaN(along) ? 2f * radius : MathF.Min(2f * radius, radius - along);
    }

    // The most OutOf can need for a point of the rectangle that lies in the wall cell (x, z).
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float CellNeed(Level level, Vector2 feet, Vector2 min, Vector2 max, int x, int z)
    {
        var (sideX, sideZ) = (Side(feet.X, x), Side(feet.Y, z));
        var (freeX, freeZ) = (sideX != 0 && !level[x + sideX, z].IsSolid, sideZ != 0 && !level[x, z + sideZ].IsSolid);
        var (needX, needZ) = (Need(min.X, max.X, x, sideX), Need(min.Y, max.Y, z, sideZ));
        return (freeX, freeZ) switch
        {
            (true, true) => MathF.Min(needX, needZ),
            (true, false) => needX,
            (false, true) => needZ,
            _ => new Vector2(needX, needZ).Length(),
        };

        static float Need(float min, float max, int cell, int side) => side switch
        {
            > 0 => ((cell + 1) * Level.CellSize) - MathF.Max(min, cell * Level.CellSize),
            < 0 => MathF.Min(max, (cell + 1) * Level.CellSize) - (cell * Level.CellSize),
            _ => 0f,
        };
    }

    // Which side of cell number `cell` the foot is on: -1 before it, 1 behind it, 0 within.
    private static int Side(float foot, int cell) => foot <= cell * Level.CellSize ? -1 : foot >= (cell + 1) * Level.CellSize ? 1 : 0;

    /// <summary>True if none of the <paramref name="points"/>, moved by <paramref name="way"/>, lies in a wall, a column or one of the <paramref name="stairs"/>.</summary>
    public static bool IsFree(Level level, IReadOnlyList<StairsBody> stairs, IReadOnlyList<Vector3> points, Vector2 way)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(stairs);
        ArgumentNullException.ThrowIfNull(points);
        for (var i = 0; i < points.Count; i++)
        {
            var point = new Vector2(points[i].X, points[i].Z) + way;
            var (x, z) = Level.ToGrid(point.X, point.Y);
            if (level[x, z].IsSolid)
            {
                return false;
            }

            for (var j = 0; j < level.Columns.Count; j++)
            {
                if (Vector2.DistanceSquared(point, level.Columns[j].Centre) < Column.Radius * Column.Radius)
                {
                    return false;
                }
            }

            for (var j = 0; j < stairs.Count; j++)
            {
                if (Vector2.DistanceSquared(point, stairs[j].Centre) < StairsBody.Radius * StairsBody.Radius)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // The shortest way out of the stone a point is in, on the side of the feet; zero when it is free.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Vector2 OutOf(Level level, IReadOnlyList<StairsBody> stairs, Vector2 feet, Vector2 point)
    {
        for (var i = 0; i < level.Columns.Count; i++)
        {
            if (Vector2.DistanceSquared(point, level.Columns[i].Centre) < Column.Radius * Column.Radius)
            {
                return OutOfRound(level.Columns[i].Centre, Column.Radius, feet, point);
            }
        }

        for (var i = 0; i < stairs.Count; i++)
        {
            if (Vector2.DistanceSquared(point, stairs[i].Centre) < StairsBody.Radius * StairsBody.Radius)
            {
                return OutOfRound(stairs[i].Centre, StairsBody.Radius, feet, point);
            }
        }

        var (x, z) = Level.ToGrid(point.X, point.Y);
        if (!level[x, z].IsSolid)
        {
            return Vector2.Zero;
        }

        // The sides of the cell that face the feet; behind a side must be no further stone, or it leads nowhere.
        var (sideX, sideZ) = (Side(feet.X, x), Side(feet.Y, z));
        var (freeX, freeZ) = (sideX != 0 && !level[x + sideX, z].IsSolid, sideZ != 0 && !level[x, z + sideZ].IsSolid);
        var (wayX, wayZ) = (Way(point.X, x, sideX), Way(point.Y, z, sideZ));
        return (freeX, freeZ) switch
        {
            (true, true) => MathF.Abs(wayX) < MathF.Abs(wayZ) ? new(wayX, 0f) : new(0f, wayZ),
            (true, false) => new(wayX, 0f),
            (false, true) => new(0f, wayZ),
            _ => new(wayX, wayZ),
        };

        static float Way(float at, int cell, int side) => side == 0 ? 0f : ((cell + (side > 0 ? 1 : 0)) * Level.CellSize) - at;
    }

    // Out of a column or a staircase: straight away from its middle on the side of the feet.
    private static Vector2 OutOfRound(Vector2 centre, float radius, Vector2 feet, Vector2 point)
    {
        var (off, away) = (point - centre, Vector2.Normalize(feet - centre));
        var along = Vector2.Dot(off, away);
        return away * (MathF.Sqrt((radius * radius) - off.LengthSquared() + (along * along)) - along);
    }
}
