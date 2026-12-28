using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// The way of a walking body through a place where the grid search (<see cref="Pathfinder"/>) is too coarse (issue #1510):
/// the middle of a cell it leads to or through lies in a prop, although the body fits past beside it. Searched on a fine raster, and
/// every point of it is one where the body, as wide as it is, stands free of walls and solids. So one walks along it straight
/// from point to point, without <see cref="BoxDetour"/> - which would lead round the props the way runs between.
/// </summary>
internal static class FittedWay
{
    /// <summary>Metres between two points of the raster: a gap this much wider than the body is always found.</summary>
    public const float Step = 0.1f;

    /// <summary>How far from the start a way is looked for, in metres. Beyond, the grid search leads on.</summary>
    public const float Reach = 10f;

    // So many points of the raster are looked at before the search gives up, about 2 ms. A way that is there took 5,100 at
    // most in some 2,600 searches, half of them under 160; a target walled in by props would otherwise take three times that.
    private const int MostPoints = 6_000;

    // Metres between the places looked at along a straight piece of the way.
    private const float SampleStep = 0.05f;

    private const int Half = (int)(Reach / Step);
    private const int Width = (2 * Half) + 1;

    private static readonly (int X, int Z, float Length)[] Around =
    [
        (0, -1, 1f), (1, 0, 1f), (0, 1, 1f), (-1, 0, 1f),
        (1, -1, MathF.Sqrt(2f)), (1, 1, MathF.Sqrt(2f)), (-1, 1, MathF.Sqrt(2f)), (-1, -1, MathF.Sqrt(2f)),
    ];

    /// <summary>True if <paramref name="to"/> is near enough to look for a way there.</summary>
    public static bool IsInReach(Vector3 from, Vector3 to) =>
        MathF.Max(MathF.Abs(from.X - to.X), MathF.Abs(from.Z - to.Z)) <= Reach;

    /// <summary>
    /// The points to walk to from <paramref name="from"/> (not included), the last one <paramref name="to"/>, or null if
    /// the body does not get there within <see cref="Reach"/>. "There" is at most <paramref name="near"/> metres away, with
    /// no prop in between. <paramref name="memory"/> is what the search writes in, to be used again by the next one.
    /// </summary>
    public static List<Vector3>? Find(in Ground ground, Vector3 from, Vector3 to, float near, Memory? memory = null)
    {
        if (!IsInReach(from, to))
        {
            return null;
        }

        memory ??= new Memory();
        memory.Clear();
        return Search(ground, from, to, near, memory);
    }

    // A*, as over the cells (Pathfinder), only finer.
    private static List<Vector3>? Search(in Ground ground, Vector3 from, Vector3 to, float near, Memory memory)
    {
        var (nodes, ahead) = (memory.Nodes, memory.Ahead);
        var start = (Half * Width) + Half;
        nodes[start] = new Node(from.Y, 0f, -1, false, float.NaN);
        ahead.Enqueue(start, 0f);
        for (var looked = 0; looked < MostPoints && ahead.TryDequeue(out var index, out _);)
        {
            var node = nodes[index];
            if (node.IsDone)
            {
                continue;
            }

            looked++;
            nodes[index] = node with { IsDone = true };
            var at = PointAt(from, index, node.Feet);
            if (Flat(at, to) <= near && ground.IsOpenBetween(at, to))
            {
                return Straightened(ground, from, to, memory, index);
            }

            foreach (var (x, z, length) in Around)
            {
                var (column, row) = ((index % Width) + x, (index / Width) + z);
                if (column is < 0 or >= Width || row is < 0 or >= Width)
                {
                    continue;
                }

                var next = (row * Width) + column;
                var cost = node.Cost + (length * Step);
                var known = nodes[next];
                if (known.IsDone || cost >= known.Cost || known.BlockedFrom == node.Feet)
                {
                    continue;
                }

                if (ground.StepTo(at, PointAt(from, next, node.Feet)) is not { } floor)
                {
                    nodes[next] = known with { BlockedFrom = node.Feet };
                    continue;
                }

                nodes[next] = known with { Feet = floor, Cost = cost, CameFrom = index };
                ahead.Enqueue(next, cost + MathF.Max(0f, Flat(PointAt(from, next, floor), to) - near));
            }
        }

        return null;
    }

    /// <summary>True if the body can walk straight from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool IsFree(in Ground ground, Vector3 from, Vector3 to)
    {
        var samples = Math.Max(1, (int)MathF.Ceiling(Flat(from, to) / SampleStep));
        var at = from;
        for (var i = 1; i <= samples; i++)
        {
            var next = Vector3.Lerp(from, to, (float)i / samples);
            if (ground.StepTo(at, next) is not { } floor)
            {
                return false;
            }

            at = next with { Y = floor };
        }

        return true;
    }

    // From the end back to the start, then only the points where the way bends: always the farthest corner of the raster
    // way that can be walked to straight.
    private static List<Vector3> Straightened(
        in Ground ground, Vector3 from, Vector3 to, Memory memory, int end)
    {
        var (nodes, corners) = (memory.Nodes, memory.Corners);
        for (var (index, last) = (end, 0); index >= 0; index = nodes[index].CameFrom)
        {
            var step = nodes[index].CameFrom - index;
            if (step != last)
            {
                corners.Add(PointAt(from, index, nodes[index].Feet));
                last = step;
            }
        }

        corners.Reverse();
        var points = new List<Vector3>();
        for (var at = 0; at < corners.Count - 1;)
        {
            var next = corners.Count - 1;
            while (next > at + 1 && !IsFree(ground, corners[at], corners[next]))
            {
                next--;
            }

            points.Add(corners[next]);
            at = next;
        }

        points.Add(to);
        return points;
    }

    private static Vector3 PointAt(Vector3 from, int index, float feet) =>
        new(from.X + (((index % Width) - Half) * Step), feet, from.Z + (((index / Width) - Half) * Step));

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    // A point of the raster: the height of the feet there, the metres from the start, the point before it (-1: none), and
    // the height from which it was last found blocked (NaN: from none).
    internal readonly record struct Node(float Feet, float Cost, int CameFrom, bool IsDone, float BlockedFrom);

    /// <summary>
    /// What a search writes in: 800 KB for the raster alone, too much to make anew for each. A world keeps one for all its
    /// searches (<see cref="FittedWaySearches"/>).
    /// </summary>
    internal sealed class Memory
    {
        internal Node[] Nodes { get; } = new Node[Width * Width];

        internal PriorityQueue<int, float> Ahead { get; } = new();

        internal List<Vector3> Corners { get; } = [];

        internal void Clear()
        {
            Array.Fill(Nodes, new Node(0f, float.PositiveInfinity, -1, false, float.NaN));
            Ahead.Clear();
            Corners.Clear();
        }
    }

    /// <summary>
    /// What the body walks on: the real <paramref name="Level"/>, and <paramref name="Ways"/>, the map of the grid search, in
    /// which more cells are walls. Those of a chest, a well or a teleporter it keeps out of; those of props it does not, for
    /// they are what it finds its way between.
    /// </summary>
    internal readonly record struct Ground(Level Ways, Level Level, float Radius, float Height, float StepHeight)
    {
        /// <summary>
        /// The height of the feet after a small step from <paramref name="from"/> to the place of <paramref name="to"/>, or
        /// null if the body does not fit there.
        /// </summary>
        public float? StepTo(Vector3 from, Vector3 to)
        {
            // CharacterCollision.Overlaps and FloorAndCeiling in one, and only over the solids of the cells it touches: a
            // search asks this some thousand times, in a level with hundreds of props.
            var at = to with { Y = from.Y };
            if (IsClosed(at))
            {
                return null;
            }

            var floor = float.NegativeInfinity;
            var (minX, minZ) = Level.ToGrid(at.X - Radius, at.Z - Radius);
            var (maxX, maxZ) = Level.ToGrid(at.X + Radius, at.Z + Radius);
            for (var z = minZ; z <= maxZ; z++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    var (cell, corner) = (Level[x, z], new Vector2(x, z) * Level.CellSize);
                    var depth = CharacterCollision.RectanglePenetration(
                        at, Radius, corner.X, corner.Y, corner.X + Level.CellSize, corner.Y + Level.CellSize, out _);
                    if (depth <= CharacterCollision.Epsilon)
                    {
                        continue;
                    }

                    if (CharacterCollision.BlocksMovement(cell, at.Y, Height, StepHeight)
                        || IsInSolid(at, corner + new Vector2(Level.CellSize / 2f)))
                    {
                        return null;
                    }

                    floor = MathF.Max(floor, cell.FloorHeight);
                }
            }

            return floor;
        }

        /// <summary>True if the body can stand on the floor at <paramref name="point"/> (its height does not count).</summary>
        public bool HasRoomAt(Vector3 point)
        {
            var feet = point with { Y = Level.CellAt(point).FloorHeight };
            return StepTo(feet, feet) is not null;
        }

        /// <summary>True if no prop the body has to go round lies between the two points - one the target stands on does not count.</summary>
        public bool IsOpenBetween(Vector3 from, Vector3 to)
        {
            var (start, end) = (new Vector2(from.X, from.Z), new Vector2(to.X, to.Z));
            foreach (var prop in Level.Props)
            {
                if (prop.WayRoundBox(from.Y, Height, StepHeight) is { } box && box.Outside(end) > 0f && box.Entry(start, end, 0f) is not null)
                {
                    return false;
                }
            }

            return Pathfinder.CanWalkStraight(Level, from, to, 0f, StepHeight);
        }

        /// <summary>True if a prop keeps the body more than <paramref name="gap"/> away from the point: it never gets there.</summary>
        public bool IsKeptFrom(Vector3 point, float gap)
        {
            foreach (var prop in Level.Props)
            {
                if (prop.Overlaps(point, Radius - gap, Height, StepHeight))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True if the body, going straight between the two points, runs more than <paramref name="gap"/> deep into a prop whose
        /// cell the grid search left open: it takes the way for free there, and what leads round one prop
        /// (<see cref="BoxDetour"/>) need not find the gap beside it.
        /// </summary>
        public bool IsLedThroughProp(Vector3 from, Vector3 to, float gap)
        {
            var (start, end) = (new Vector2(from.X, from.Z), new Vector2(to.X, to.Z));
            foreach (var prop in Level.Props)
            {
                if (prop.WayRoundBox(from.Y, Height, StepHeight) is not { } box || box.Outside(end) <= 0f)
                {
                    continue;
                }

                var middle = (box.Min + box.Max) / 2f;
                if (!Ways.CellAt(new Vector3(middle.X, 0f, middle.Y)).IsSolid && box.Entry(start, end, Radius - gap) is not null)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsInSolid(Vector3 feet, Vector2 cell)
        {
            var solids = Level.SolidsAt(cell.X, cell.Y);
            for (var i = 0; i < solids.Count; i++)
            {
                if (solids[i].Overlaps(feet, Radius, Height, StepHeight))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsClosed(Vector3 point)
        {
            if (!Ways.CellAt(point).IsSolid)
            {
                return false;
            }

            var solids = Level.CellAt(point).IsSolid ? [] : Level.SolidsAt(point.X, point.Z);
            for (var i = 0; i < solids.Count; i++)
            {
                if (solids[i] is Prop)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
