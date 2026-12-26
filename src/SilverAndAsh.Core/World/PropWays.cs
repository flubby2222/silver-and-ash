using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Which cells with props the grid search (<see cref="Pathfinder"/>) leaves out (issue #1007), so that enemies plan their
/// way round a prop's cell where there is room - and still find the way past it where there is none: in a corridor one cell
/// wide the cell stays open, and <see cref="BoxDetour"/> leads past the prop itself.
/// </summary>
internal static class PropWays
{
    // How far round a cell a way past it is looked for, in cells. Its eight neighbours are not enough: with other closed
    // cells beside it the way round is longer, the cell would stay open, and the search would lead Gorm through a gap he
    // does not fit into. The whole level would cost too much with hundreds of props.
    private const int Reach = 6;

    // The straight ones first.
    private static readonly (int X, int Z)[] Around = [(0, -1), (1, 0), (0, 1), (-1, 0), (1, -1), (1, 1), (-1, 1), (-1, -1)];

    /// <summary>
    /// The cells that a prop in the way of a walker reaches into, each once - the most covered ones first: where not all
    /// can be closed (<see cref="CellsToClose"/>), the one with the most room beside the prop stays open.
    /// </summary>
    public static IReadOnlyList<(int X, int Z)> CellsWithProps(Level level) => level.Props
        .Concat(level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape))
        .Where(prop => prop.WayRoundBox(FloorUnder(level, prop), BodySizes.Player.Height, BodySizes.Player.StepHeight) is not null)
        .SelectMany(prop => CellsUnder(prop).Select(cell => (Cell: cell, Covered: Covered(cell, prop.Ground))))
        .GroupBy(part => part.Cell, part => part.Covered)
        .OrderByDescending(cell => cell.Sum())
        .Select(cell => cell.Key)
        .ToList();

    /// <summary>The cells <paramref name="prop"/> reaches into; one that ends exactly at a cell's edge does not reach into the next.</summary>
    public static IEnumerable<(int X, int Z)> CellsUnder(Prop prop) => prop.Ground.Cells(-0.001f);

    /// <summary>
    /// Those of <paramref name="cells"/> that can be closed one after the other without cutting a way through
    /// <paramref name="level"/>: whoever could walk through the cell can walk round it close by.
    /// </summary>
    public static IReadOnlyList<(int X, int Z)> CellsToClose(Level level, IEnumerable<(int X, int Z)> cells)
    {
        var closed = new HashSet<(int X, int Z)>();
        foreach (var cell in cells)
        {
            if (!level[cell.X, cell.Z].IsSolid && !CutsOffAWay(level, closed, cell))
            {
                closed.Add(cell);
            }
        }

        return [.. closed];
    }

    // Whoever could go from one neighbour of the cell to another - through the cell, or diagonally past it, for which the
    // cell must be open too - must still get there over cells close by. In that direction: down from a platform there is
    // often no way back. Asked for every cell with a prop in the tick in which a player steps into one, so without LINQ.
    private static bool CutsOffAWay(Level level, HashSet<(int X, int Z)> closed, (int X, int Z) cell)
    {
        var neighbours = new List<(int X, int Z)>(Around.Length);
        foreach (var (x, z) in Around)
        {
            var next = (X: cell.X + x, Z: cell.Z + z);
            if (level.IsInside(next.X, next.Z) && !level[next.X, next.Z].IsSolid && !closed.Contains(next))
            {
                neighbours.Add(next);
            }
        }

        // Mostly they all reach each other, there and back: one search instead of up to eight.
        if (neighbours.Count < 2 || ReachesAll(level, closed, cell, neighbours[0], [.. neighbours], thereAndBack: true))
        {
            return false;
        }

        var goals = new List<(int X, int Z)>(Around.Length);
        foreach (var from in neighbours)
        {
            goals.Clear();
            foreach (var to in neighbours)
            {
                if (to != from && ((CanGo(from, cell) && CanGo(cell, to)) || (IsNextTo(from, to) && CanGo(from, to))))
                {
                    goals.Add(to);
                }
            }

            if (!ReachesAll(level, closed, cell, from, goals, thereAndBack: false))
            {
                return true;
            }
        }

        return false;

        bool CanGo((int X, int Z) from, (int X, int Z) to) =>
            Pathfinder.CanGo(level, from, to, BodySizes.Player.StepHeight, closed);

        static bool IsNextTo((int X, int Z) a, (int X, int Z) b) => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Z - b.Z) <= 1;
    }

    // Whether all of the goals can be reached from the start with the cell closed, over cells at most Reach away from it -
    // or, there and back, over straight steps that can be gone in both directions.
    private static bool ReachesAll(
        Level level, HashSet<(int X, int Z)> closed, (int X, int Z) cell, (int X, int Z) start, List<(int X, int Z)> goals, bool thereAndBack)
    {
        const int Width = (2 * Reach) + 1;
        Span<bool> reached = stackalloc bool[Width * Width];
        reached[((start.Z - cell.Z + Reach) * Width) + start.X - cell.X + Reach] = true;
        var ahead = new Queue<(int X, int Z)>();
        ahead.Enqueue(start);
        goals.Remove(start);
        closed.Add(cell);
        while (goals.Count > 0 && ahead.TryDequeue(out var from))
        {
            foreach (var (x, z) in thereAndBack ? Around.AsSpan(0, 4) : Around)
            {
                var to = (X: from.X + x, Z: from.Z + z);
                var (column, row) = (to.X - cell.X + Reach, to.Z - cell.Z + Reach);
                if (column is >= 0 and < Width && row is >= 0 and < Width && !reached[(row * Width) + column]
                    && CanGo(from, to) && (!thereAndBack || CanGo(to, from)))
                {
                    reached[(row * Width) + column] = true;
                    ahead.Enqueue(to);
                    goals.Remove(to);
                }
            }
        }

        closed.Remove(cell);
        return goals.Count == 0;

        bool CanGo((int X, int Z) from, (int X, int Z) to) =>
            Pathfinder.CanGo(level, from, to, BodySizes.Player.StepHeight, closed);
    }

    // How much of the cell the rectangle covers, in square metres.
    private static float Covered((int X, int Z) cell, GroundBox ground)
    {
        var corner = new Vector2(cell.X, cell.Z) * Level.CellSize;
        var part = Vector2.Min(ground.Max, corner + new Vector2(Level.CellSize)) - Vector2.Max(ground.Min, corner);
        return part.X * part.Y;
    }

    private static float FloorUnder(Level level, Prop prop) =>
        CellsUnder(prop).Min(cell => level[cell.X, cell.Z].FloorHeight);
}
