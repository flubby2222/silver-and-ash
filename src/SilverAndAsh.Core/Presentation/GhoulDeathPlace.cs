using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Finds a place for a dying ghoul clear of the solids <see cref="GhoulDeathRoom"/> does not push it out of (issue #1501):
/// the stone of a boss portal, a prop. Where there is stone on both sides, pushing out of one leads into the other - so places
/// on rings round the fall are tried instead, the nearest first; where none is quite free, the one with the fewest points in
/// stone and none in a wall is taken. It asks a solid only <see cref="ILevelSolid.Contains"/> and
/// only the solids within reach, and the search has a cap: it runs in the tick a ghoul dies. No randomness, no static state.
/// </summary>
internal static class GhoulDeathPlace
{
    // Rings this far apart (metres), so many at most - the search moves no body further than 1.2 m: a corpse gliding away
    // is worse to see than one that sticks in a crate - and so many places on each.
    private const float RingStep = 0.05f;
    private const int Rings = 24;
    private const int PlacesOnRing = 32;

    // The feet are moved to such a place only if nothing is in their straight way, tried so often (metres) ...
    private const float FootStep = 0.1f;

    // ... and this high above the floor: what stands on it need not count its lower face as inside.
    private const float FootLift = 0.05f;

    // A first look is at one point of each cube of this width (metres) only.
    private const float FirstLook = 0.08f;

    // Where no place is quite free, the points in stone are counted by one per cube of this size.
    private const float CountedPer = 0.2f;

    /// <summary>
    /// The search gives up after it has asked solids this often, however many are near: a few milliseconds. A boss portal
    /// alone takes well under half of it. Before the search, the points are looked through once for whether it is needed.
    /// </summary>
    internal const int MostAsks = 500_000;

    /// <summary>
    /// <paramref name="pushed"/> if, moved by it, none of <paramref name="points"/> lies in such a solid and the feet pass
    /// through none. Else the shortest way that frees all of them of walls and solids and leads the feet through none. If there
    /// is none, the way that leaves the fewest of them in stone and none in a wall, <paramref name="pushed"/> among equals.
    /// </summary>
    public static Vector2 Clear(Level level, Vector3 feet, IReadOnlyList<Vector3> points, Vector2 pushed)
    {
        // The box round the body and its feet: what the fall and the way of the feet can meet lies within reach of it.
        var (min, max) = (feet, feet);
        for (var i = 0; i < points.Count; i++)
        {
            (min, max) = (Vector3.Min(min, points[i]), Vector3.Max(max, points[i]));
        }

        var middle = new Vector2(min.X + max.X, min.Z + max.Z) / 2f;
        var half = MathF.Max(max.X - min.X, max.Z - min.Z) / 2f;

        // Round the box where it is and where the push takes it.
        var reach = half + (MathF.Max(MathF.Abs(pushed.X), MathF.Abs(pushed.Y)) / 2f);
        var others = WithinReach(level, middle + (pushed / 2f), reach).Where(solid => solid is not (Column or StairsBody)).ToArray();
        var asks = MostAsks;
        if (others.Length == 0 || (FirstIn(others, points, pushed) < 0 && LeadsFree(level, others, feet, pushed, ref asks)))
        {
            return pushed;
        }

        var near = WithinReach(level, middle, half + (Rings * RingStep));
        return Nearest(level, near, feet, points, ref asks) ?? LeastInStone(level, near, feet, points, pushed, ref asks);
    }

    /// <summary>
    /// The same as <see cref="Clear(Level, Vector3, IReadOnlyList{Vector3}, Vector2)"/> for all points of
    /// <paramref name="runs"/> (issue #1633), but the points are only worked out where a solid is at their run's box.
    /// </summary>
    public static Vector2 Clear(Level level, Vector3 feet, PointRuns runs, Vector2 pushed)
    {
        var (min, max) = (feet, feet);
        for (var group = 0; group < runs.Count; group++)
        {
            var box = runs.Box(group);
            (min, max) = (Vector3.Min(min, box.Min), Vector3.Max(max, box.Max));
        }

        var middle = new Vector2(min.X + max.X, min.Z + max.Z) / 2f;
        var half = MathF.Max(max.X - min.X, max.Z - min.Z) / 2f;
        var reach = half + (MathF.Max(MathF.Abs(pushed.X), MathF.Abs(pushed.Y)) / 2f);
        var others = Others(level, middle + (pushed / 2f), reach);
        var asks = MostAsks;
        if (others.Length == 0 || (!AnyIn(others, runs, pushed) && LeadsFree(level, others, feet, pushed, ref asks)))
        {
            return pushed;
        }

        return Clear(level, feet, runs.All(), pushed);
    }

    private static ILevelSolid[] Others(Level level, Vector2 middle, float half) =>
        [.. WithinReach(level, middle, half).Where(solid => solid is not (Column or StairsBody))];

    // True if one of the points lies in one of the solids when all are moved by way.
    private static bool AnyIn(ILevelSolid[] solids, PointRuns runs, Vector2 way)
    {
        var move = new Vector3(way.X, 0f, way.Y);
        for (var group = 0; group < runs.Count; group++)
        {
            if (!solids.Any(solid => Reaches(solid, runs.Box(group), way)))
            {
                continue;
            }

            for (var run = 0; run < runs.RunsIn(group); run++)
            {
                var box = runs.Box(group, run);
                foreach (var solid in solids)
                {
                    if (Reaches(solid, box, way) && Array.Exists(runs.Points(group, run), point => solid.Contains(point + move)))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool Reaches(ILevelSolid solid, (Vector3 Min, Vector3 Max) box, Vector2 way)
    {
        var (min, max) = box;
        var middle = new Vector2(min.X + max.X, min.Z + max.Z) / 2f;
        return solid.Covers(middle + way, MathF.Max(max.X - min.X, max.Z - min.Z) / 2f, 0.01f);
    }

    // The places tried, the nearest first, on every ring or on every so manyth one.
    private static IEnumerable<Vector2> Places(int every)
    {
        for (var ring = every; ring <= Rings; ring += every)
        {
            for (var place = 0; place < PlacesOnRing; place++)
            {
                var (sin, cos) = MathF.SinCos(place * MathF.Tau / PlacesOnRing);
                yield return new Vector2(cos, sin) * (ring * RingStep);
            }
        }
    }

    // No place is quite free, and less care is enough - every second ring: the one that leaves the fewest points in stone, pushed unless another one leaves fewer or pushed
    // takes the feet through a solid. The walls are not part of the bargain: no other way than pushed leaves a point in one.
    // It asks what the search has left.
    private static Vector2 LeastInStone(
        Level level, ILevelSolid[] near, Vector3 feet, IReadOnlyList<Vector3> points, Vector2 pushed, ref int asks)
    {
        var few = OnePerCube(points, CountedPer);
        var fewest = LeadsFree(level, near, feet, pushed, ref asks)
            ? InStone(level, near, few, pushed, int.MaxValue, ref asks)
            : int.MaxValue;
        var best = pushed;
        foreach (var way in Places(every: 2))
        {
            if (!LeadsFree(level, near, feet, way, ref asks))
            {
                continue;
            }

            var count = InStone(level, near, few, way, fewest, ref asks);

            // Without asks left the count is not a whole one.
            if (asks <= 0)
            {
                break;
            }

            if (count < fewest && !InWall(level, points, way))
            {
                (best, fewest) = (way, count);
            }
        }

        return best;
    }

    private static bool InWall(Level level, IReadOnlyList<Vector3> points, Vector2 way)
    {
        for (var i = 0; i < points.Count; i++)
        {
            var (x, z) = Level.ToGrid(points[i].X + way.X, points[i].Z + way.Y);
            if (level[x, z].IsSolid)
            {
                return true;
            }
        }

        return false;
    }

    // How many of the points are in stone when all are moved by way, counted up to enough.
    private static int InStone(
        Level level, ILevelSolid[] near, List<Vector3> points, Vector2 way, int enough, ref int asks)
    {
        var (move, count) = (new Vector3(way.X, 0f, way.Y), 0);
        for (var i = 0; i < points.Count && count < enough && asks > 0; i++)
        {
            if (IsStone(level, near, points[i] + move, ref asks))
            {
                count++;
            }
        }

        return count;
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

    private static Vector2? Nearest(
        Level level, ILevelSolid[] near, Vector3 feet, IReadOnlyList<Vector3> points, ref int asks)
    {
        // A few points rule out most places; a point that rules one out is asked first from then on.
        var few = OnePerCube(points, FirstLook);
        foreach (var way in Places(every: 1))
        {
            var blocked = FirstInStone(level, near, few, way, ref asks);
            if (asks <= 0)
            {
                break;
            }

            if (blocked >= 0)
            {
                (few[0], few[blocked]) = (few[blocked], few[0]);
                continue;
            }

            if (!LeadsFree(level, near, feet, way, ref asks))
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
                break;
            }

            few.Insert(0, points[left]);
        }

        return null;
    }

    private static List<Vector3> OnePerCube(IReadOnlyList<Vector3> points, float size)
    {
        var cubes = new HashSet<(int, int, int)>();
        var few = new List<Vector3>();
        foreach (var point in points)
        {
            var cube = point / size;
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

    private static bool LeadsFree(Level level, ILevelSolid[] near, Vector3 feet, Vector2 way, ref int asks)
    {
        var (from, move) = (feet + new Vector3(0f, FootLift, 0f), new Vector3(way.X, 0f, way.Y));
        var steps = (int)MathF.Ceiling(way.Length() / FootStep);
        for (var step = 1; step <= steps; step++)
        {
            if (IsStone(level, near, from + (move * ((float)step / steps)), ref asks))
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
