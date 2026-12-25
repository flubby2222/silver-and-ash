using System.Numerics;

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

        static int Side(float foot, int cell) => foot <= cell * Level.CellSize ? -1 : foot >= (cell + 1) * Level.CellSize ? 1 : 0;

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
