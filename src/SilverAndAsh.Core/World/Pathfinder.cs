using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Finds a way through a level's grid of cells - for enemies that chase the player around walls and corners.
/// Uses A* ("A star"), the standard path search in games. Pure logic, no enemy-specific code: the ghoul uses it now,
/// other enemies can later.
/// </summary>
public static class Pathfinder
{
    // So many cells longer a step through a column counts (issue #1495): the way round one in the middle of a cell costs
    // less than one cell more. Not forbidden: a figure may stand in such a cell, or a way have no other.
    private const float ThroughSolidCost = 4f;

    /// <summary>
    /// The cells from <paramref name="start"/> to <paramref name="goal"/> (both included), or null if there is no way.
    /// A step to a neighbour (also diagonal) is allowed if the neighbour is not a wall and its floor is at most
    /// <paramref name="stepHeight"/> higher; going down is always allowed (into a pit, yes - out of it only by steps).
    /// Diagonal steps never cut across a wall's corner. A step from middle to middle through a column
    /// (<see cref="Physics.ILevelSolid.StraightWayCircle"/>) is only taken where the way round is far.
    /// </summary>
    public static IReadOnlyList<(int X, int Z)>? FindPath(
        Level level, (int X, int Z) start, (int X, int Z) goal, float stepHeight = BodySizes.Player.StepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (!IsWalkable(level, start) || !IsWalkable(level, goal))
        {
            return null;
        }

        // A*: always continue with the cell whose "way so far + estimated rest" is smallest. The estimate (octile
        // distance) never overestimates, so the first time the goal is taken from the queue, its way is the shortest.
        var open = new PriorityQueue<(int X, int Z), float>();
        var cameFrom = new Dictionary<(int X, int Z), (int X, int Z)>();
        var costSoFar = new Dictionary<(int X, int Z), float> { [start] = 0f };
        open.Enqueue(start, Estimate(start, goal));

        while (open.TryDequeue(out var current, out _))
        {
            if (current == goal)
            {
                return Rebuild(cameFrom, start, goal);
            }

            foreach (var (next, stepCost) in Neighbours(level, current, stepHeight))
            {
                var cost = costSoFar[current] + stepCost + (IsThroughSolid(level, current, next) ? ThroughSolidCost : 0f);
                if (!costSoFar.TryGetValue(next, out var known) || cost < known)
                {
                    costSoFar[next] = cost;
                    cameFrom[next] = current;
                    open.Enqueue(next, cost + Estimate(next, goal));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The cell nearest to <paramref name="target"/> (on the ground plane, to its nearest edge) of all a way leads to from
    /// <paramref name="start"/> under the rules of <see cref="FindPath"/> - for a walker whose target stands where none leads
    /// (issue #535). Only over ground it can come back over, too: in a pit without a way out it would be caught, and could not
    /// follow the target any more. Of several equally near ones the one with the fewest steps to it, and none of those in
    /// <paramref name="taken"/>; if there is no other, the start itself.
    /// </summary>
    internal static (int X, int Z) NearestReachable(
        Level level, (int X, int Z) start, Vector3 target, float stepHeight, HashSet<(int X, int Z)>? taken = null)
    {
        var nearest = start;
        var shortest = float.PositiveInfinity;
        var known = new HashSet<(int X, int Z)> { start };
        var open = new Queue<(int X, int Z)>(known);
        while (open.TryDequeue(out var current))
        {
            var distance = DistanceTo(current);
            if (distance < shortest && taken?.Contains(current) != true)
            {
                (nearest, shortest) = (current, distance);
            }

            foreach (var (next, _) in Neighbours(level, current, stepHeight))
            {
                if (CanGo(level, next, current, stepHeight) && known.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        return nearest;

        float DistanceTo((int X, int Z) cell)
        {
            var away = Vector2.Abs(Middle(cell) - new Vector2(target.X, target.Z)) - new Vector2(Level.CellSize / 2f);
            return Vector2.Max(away, Vector2.Zero).Length();
        }
    }

    /// <summary>
    /// Turns a cell path into the points to walk to: instead of stepping from cell centre to cell centre, it goes
    /// straight to the farthest point of the path that can be reached in a straight line by a body of
    /// <paramref name="radius"/>. Returns the world positions to walk to (the start itself is not included). A cell's
    /// point is its middle - in the doorway of a boss portal the middle of the opening (<see cref="Level.WayPoint"/>).
    /// </summary>
    public static IReadOnlyList<Vector3> Smooth(
        Level level, IReadOnlyList<(int X, int Z)> path, float radius, float stepHeight = BodySizes.Player.StepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(path);
        if (path.Count == 0)
        {
            return [];
        }

        if (path.Count == 1)
        {
            return [level.WayPoint(path[0].X, path[0].Z)];
        }

        // "String pulling": from where we are, look for the farthest cell of the path we can walk to in a straight line.
        var points = new List<Vector3>();
        var from = 0;
        while (from < path.Count - 1)
        {
            var origin = level.WayPoint(path[from].X, path[from].Z);
            var to = from + 1;
            for (var candidate = path.Count - 1; candidate > from + 1; candidate--)
            {
                if (CanWalkStraight(level, origin, level.WayPoint(path[candidate].X, path[candidate].Z), radius, stepHeight))
                {
                    to = candidate;
                    break;
                }
            }

            points.Add(level.WayPoint(path[to].X, path[to].Z));
            from = to;
        }

        return points;
    }

    /// <summary>
    /// True if a body of <paramref name="radius"/> can walk in a straight line from <paramref name="from"/> to
    /// <paramref name="to"/>: no wall and no solid that blocks it (<see cref="Physics.ILevelSolid.BlocksStraightWay"/>, the stone of a
    /// boss portal, and <see cref="Physics.ILevelSolid.StraightWayCircle"/>, a column) in the way and never a floor rising
    /// more than <paramref name="stepHeight"/>.
    /// </summary>
    public static bool CanWalkStraight(
        Level level, Vector3 from, Vector3 to, float radius, float stepHeight = BodySizes.Player.StepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        return !IsBarred(level, new Vector2(from.X, from.Z), new Vector2(to.X, to.Z), radius)
            && HasNoWallBetween(level, from, to, radius, stepHeight);
    }

    /// <summary>
    /// <see cref="CanWalkStraight"/> without the columns and the staircase (<see cref="Physics.ILevelSolid.StraightWayCircle"/>):
    /// for a bat, which circles round its target and not straight at it, a column between them is no reason to stop.
    /// </summary>
    internal static bool HasNoWallBetween(Level level, Vector3 from, Vector3 to, float radius, float stepHeight)
    {
        const float SampleStep = 0.1f;
        var flat = new Vector2(to.X - from.X, to.Z - from.Z);
        var samples = Math.Max(1, (int)MathF.Ceiling(flat.Length() / SampleStep));
        var floor = level.CellAt(from).FloorHeight;

        // The body's outline is checked at its middle and the four corners of a square around it.
        ReadOnlySpan<Vector3> corners =
        [
            Vector3.Zero, new(radius, 0f, radius), new(radius, 0f, -radius), new(-radius, 0f, radius), new(-radius, 0f, -radius),
        ];

        for (var i = 0; i <= samples; i++)
        {
            var point = Vector3.Lerp(from, to, (float)i / samples);
            foreach (var corner in corners)
            {
                var cell = level.CellAt(point + corner);
                if (cell.IsSolid || cell.FloorHeight - floor > stepHeight || IsBlockedBySolid(level, point + corner))
                {
                    return false;
                }
            }

            floor = level.CellAt(point).FloorHeight;
        }

        return true;
    }

    /// <summary>
    /// Like <see cref="CanWalkStraight"/>, but the body is the circle it collides as, not the square around it: a way
    /// past the corner of a wall the square would touch and the circle does not is free (issue #1611).
    /// </summary>
    public static bool CanWalkStraightRound(
        Level level, Vector3 from, Vector3 to, float radius, float stepHeight = BodySizes.Player.StepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (IsBarred(level, new Vector2(from.X, from.Z), new Vector2(to.X, to.Z), radius))
        {
            return false;
        }

        const float SampleStep = 0.1f;
        var flat = new Vector2(to.X - from.X, to.Z - from.Z);
        var samples = Math.Max(1, (int)MathF.Ceiling(flat.Length() / SampleStep));
        var floor = level.CellAt(from).FloorHeight;

        for (var i = 0; i <= samples; i++)
        {
            var point = Vector3.Lerp(from, to, (float)i / samples);
            if (ReachesIntoWall(level, point, radius, floor + stepHeight))
            {
                return false;
            }

            floor = level.CellAt(point).FloorHeight;
        }

        return true;
    }

    // True if the circle at the point reaches into a wall, onto a floor above highest, or a solid bars its way there.
    // Touching is free: a body pressed against a wall stands exactly its radius from it.
    private static bool ReachesIntoWall(Level level, Vector3 point, float radius, float highest)
    {
        const float Touch = 0.001f;
        var (minX, minZ) = Level.ToGrid(point.X - radius, point.Z - radius);
        var (maxX, maxZ) = Level.ToGrid(point.X + radius, point.Z + radius);
        for (var z = minZ; z <= maxZ; z++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var cell = level[x, z];
                var corner = new Vector2(x, z) * Level.CellSize;
                if ((cell.IsSolid || cell.FloorHeight > highest)
                    && Physics.CharacterCollision.RectanglePenetration(
                        point, radius, corner.X, corner.Y, corner.X + Level.CellSize, corner.Y + Level.CellSize, out _) > Touch)
                {
                    return true;
                }
            }
        }

        return IsBlockedBySolid(level, point)
            || IsBlockedBySolid(level, point + new Vector3(radius, 0f, 0f))
            || IsBlockedBySolid(level, point - new Vector3(radius, 0f, 0f))
            || IsBlockedBySolid(level, point + new Vector3(0f, 0f, radius))
            || IsBlockedBySolid(level, point - new Vector3(0f, 0f, radius));
    }

    // Whether a column or the staircase stands in the straight way of a body that wide (issue #1495).
    private static bool IsBarred(Level level, Vector2 from, Vector2 to, float radius)
    {
        var circles = level.StraightWayCircles;
        for (var i = 0; i < circles.Count; i++)
        {
            if (circles[i].Bars(from, to, radius))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsThroughSolid(Level level, (int X, int Z) from, (int X, int Z) to) =>
        level.StraightWayCircles.Count > 0 && IsBarred(level, Middle(from), Middle(to), 0f);

    private static Vector2 Middle((int X, int Z) cell) => new((cell.X + 0.5f) * Level.CellSize, (cell.Z + 0.5f) * Level.CellSize);

    // Where a solid lets no straight way pass, like the jambs and buttresses of a boss portal (issue #598).
    private static bool IsBlockedBySolid(Level level, Vector3 point)
    {
        var solids = level.SolidsAt(point.X, point.Z);
        for (var i = 0; i < solids.Count; i++)
        {
            if (solids[i].BlocksStraightWay(new Vector2(point.X, point.Z)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWalkable(Level level, (int X, int Z) cell) =>
        level.IsInside(cell.X, cell.Z) && !level[cell.X, cell.Z].IsSolid;

    /// <summary>
    /// The rule for one step, for the search here and for <see cref="PropWays"/>: whether one can go from
    /// <paramref name="from"/> to its neighbour <paramref name="to"/> (straight or diagonal) - in this direction, for one
    /// can jump down where one cannot climb up. Cells in <paramref name="closed"/> count as walls.
    /// </summary>
    internal static bool CanGo(
        Level level, (int X, int Z) from, (int X, int Z) to, float stepHeight, HashSet<(int X, int Z)>? closed = null)
    {
        // Diagonal: both straight neighbours on the way must be enterable too - no cutting across a corner.
        return CanEnter(to)
            && (from.X == to.X || from.Z == to.Z || (CanEnter((to.X, from.Z)) && CanEnter((from.X, to.Z))));

        // A neighbour can be entered if it is walkable and its floor is not too high above this one.
        bool CanEnter((int X, int Z) cell) => IsWalkable(level, cell) && closed?.Contains(cell) != true
            && level[cell.X, cell.Z].FloorHeight - level[from.X, from.Z].FloorHeight <= stepHeight;
    }

    /// <summary>The eight neighbours that can be entered, with the length of the step (1 straight, about 1.41 diagonal).</summary>
    private static IEnumerable<((int X, int Z) Cell, float Cost)> Neighbours(Level level, (int X, int Z) cell, float stepHeight)
    {
        for (var dz = -1; dz <= 1; dz++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var next = (cell.X + dx, cell.Z + dz);
                if (next != cell && CanGo(level, cell, next, stepHeight))
                {
                    yield return (next, dx != 0 && dz != 0 ? MathF.Sqrt(2f) : 1f);
                }
            }
        }
    }

    /// <summary>Octile distance: straight steps plus diagonal steps, as if there were no walls.</summary>
    private static float Estimate((int X, int Z) from, (int X, int Z) to)
    {
        var dx = Math.Abs(from.X - to.X);
        var dz = Math.Abs(from.Z - to.Z);
        return Math.Max(dx, dz) + (MathF.Sqrt(2f) - 1f) * Math.Min(dx, dz);
    }

    private static List<(int X, int Z)> Rebuild(
        Dictionary<(int X, int Z), (int X, int Z)> cameFrom, (int X, int Z) start, (int X, int Z) goal)
    {
        var path = new List<(int X, int Z)> { goal };
        var current = goal;
        while (current != start)
        {
            current = cameFrom[current];
            path.Add(current);
        }

        path.Reverse();
        return path;
    }
}
