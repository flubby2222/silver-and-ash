using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Finds a place for a dying ghoul clear of the solids <see cref="GhoulDeathRoom"/> does not push it out of (issue #1501):
/// the stone of a boss portal, a prop. Where there is stone on both sides, pushing out of one leads into the other - so places
/// on rings round the fall are tried instead, the nearest first. It asks a solid only <see cref="ILevelSolid.Contains"/>,
/// only the solids within reach, and only so often: it runs in the tick a ghoul dies. No randomness, no static state.
/// </summary>
internal static class GhoulDeathPlace
{
    // Rings this far apart (metres), so many at most - further than 2 m no body is moved - and so many places on each.
    private const float RingStep = 0.05f;
    private const int Rings = 40;
    private const int PlacesOnRing = 32;

    // The feet are moved to such a place only if nothing is in their straight way, tried so often (metres).
    private const float FootStep = 0.1f;

    // A first look is at one point of each cube of this width (metres) only.
    private const float FirstLook = 0.08f;

    /// <summary>
    /// The search gives up after it has asked solids this often, however many are near: a few milliseconds. A boss portal
    /// alone takes a fifth of it at most.
    /// </summary>
    internal const int MostAsks = 500_000;

    /// <summary>
    /// <paramref name="pushed"/> if none of <paramref name="points"/>, moved by it, lies in such a solid. Else the shortest
    /// way that frees all of them of walls and solids and leads the feet through none; <paramref name="pushed"/> if none is
    /// found (<see cref="MostAsks"/>).
    /// </summary>
    public static Vector2 Clear(Level level, Vector2 feet, IReadOnlyList<Vector3> points, Vector2 pushed)
    {
        if (points.Count == 0)
        {
            return pushed;
        }

        var (min, max) = (points[0], points[0]);
        for (var i = 1; i < points.Count; i++)
        {
            (min, max) = (Vector3.Min(min, points[i]), Vector3.Max(max, points[i]));
        }

        var middle = new Vector2(min.X + max.X, min.Z + max.Z) / 2f;
        var half = MathF.Max(max.X - min.X, max.Z - min.Z) / 2f;
        var others = WithinReach(level, middle + pushed, half).Where(solid => solid is not (Column or StairsBody)).ToArray();
        if (others.Length == 0 || FirstIn(others, points, pushed) < 0)
        {
            return pushed;
        }

        var near = WithinReach(level, middle, half + (Rings * RingStep));
        return Nearest(level, near, feet, min.Y, points) ?? pushed;
    }

    private static ILevelSolid[] WithinReach(Level level, Vector2 middle, float half) =>
        [.. level.Solids.Where(solid => solid.Covers(middle, half, 0.01f))];

    // Which point lies in one of the solids when all are moved by way; -1 if none.
    private static int FirstIn(ILevelSolid[] solids, IReadOnlyList<Vector3> points, Vector2 way)
    {
        var move = new Vector3(way.X, 0f, way.Y);
        for (var i = 0; i < points.Count; i++)
        {
            foreach (var solid in solids)
            {
                if (solid.Contains(points[i] + move))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static Vector2? Nearest(Level level, ILevelSolid[] near, Vector2 feet, float floor, IReadOnlyList<Vector3> points)
    {
        // A few points rule out most places; a point that rules one out is asked first from then on.
        var few = OnePerCube(points);
        var asks = MostAsks;
        for (var ring = 1; ring <= Rings; ring++)
        {
            for (var place = 0; place < PlacesOnRing; place++)
            {
                var (sin, cos) = MathF.SinCos(place * MathF.Tau / PlacesOnRing);
                var way = new Vector2(cos, sin) * (ring * RingStep);
                var blocked = FirstInStone(level, near, few, way, ref asks);
                if (asks <= 0)
                {
                    return null;
                }

                if (blocked >= 0)
                {
                    (few[0], few[blocked]) = (few[blocked], few[0]);
                    continue;
                }

                if (!LeadsFree(level, near, feet, floor, way, ref asks))
                {
                    continue;
                }

                var left = FirstInStone(level, near, points, way, ref asks);
                if (left < 0)
                {
                    return way;
                }

                if (asks <= 0)
                {
                    return null;
                }

                few.Insert(0, points[left]);
            }
        }

        return null;
    }

    private static List<Vector3> OnePerCube(IReadOnlyList<Vector3> points)
    {
        var cubes = new HashSet<(int, int, int)>();
        var few = new List<Vector3>();
        foreach (var point in points)
        {
            var cube = point / FirstLook;
            if (cubes.Add(((int)MathF.Floor(cube.X), (int)MathF.Floor(cube.Y), (int)MathF.Floor(cube.Z))))
            {
                few.Add(point);
            }
        }

        return few;
    }

    // Which point is in stone when all are moved by way; -1 if none. With no asks left, the point it stopped at.
    private static int FirstInStone(Level level, ILevelSolid[] near, IReadOnlyList<Vector3> points, Vector2 way, ref int asks)
    {
        var move = new Vector3(way.X, 0f, way.Y);
        for (var i = 0; i < points.Count; i++)
        {
            if (asks <= 0 || IsStone(level, near, points[i] + move, ref asks))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool LeadsFree(Level level, ILevelSolid[] near, Vector2 feet, float floor, Vector2 way, ref int asks)
    {
        var steps = (int)MathF.Ceiling(way.Length() / FootStep);
        for (var step = 1; step <= steps; step++)
        {
            var at = feet + (way * ((float)step / steps));
            if (IsStone(level, near, new(at.X, floor, at.Y), ref asks))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsStone(Level level, ILevelSolid[] near, Vector3 point, ref int asks)
    {
        var (x, z) = Level.ToGrid(point.X, point.Z);
        if (level[x, z].IsSolid)
        {
            return true;
        }

        foreach (var solid in near)
        {
            asks--;
            if (solid.Contains(point))
            {
                return true;
            }
        }

        return false;
    }
}
