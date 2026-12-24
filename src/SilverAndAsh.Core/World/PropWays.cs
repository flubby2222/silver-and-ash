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

    private static readonly (int X, int Z)[] Straight = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>
    /// The cells that a prop in the way of a walker reaches into, each once - the most covered ones first: where not all
    /// can be closed (<see cref="CellsToClose"/>), the one with the most room beside the prop stays open.
    /// </summary>
    public static IReadOnlyList<(int X, int Z)> CellsWithProps(Level level) => level.Props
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
            if (!level[cell.X, cell.Z].IsSolid && CanWalkRound(level, closed, cell))
            {
                closed.Add(cell);
            }
        }

        return [.. closed];
    }

    // Every open neighbour of the cell must still be reached from the first one, over open cells close by. Asked for every
    // cell with a prop in the tick in which a player steps into one, so without LINQ.
    private static bool CanWalkRound(Level level, HashSet<(int X, int Z)> closed, (int X, int Z) cell)
    {
        bool IsOpen((int X, int Z) from, (int X, int Z) to) => !closed.Contains(to) && CanStep(level, from, to);

        var left = new List<(int X, int Z)>(Straight.Length);
        foreach (var (x, z) in Straight)
        {
            if (IsOpen(cell, (cell.X + x, cell.Z + z)))
            {
                left.Add((cell.X + x, cell.Z + z));
            }
        }

        if (left.Count < 2)
        {
            return true;
        }

        const int Width = (2 * Reach) + 1;
        Span<bool> reached = stackalloc bool[Width * Width];
        reached[(Reach * Width) + Reach] = true;   // the cell itself is no way
        var ahead = new Queue<(int X, int Z)>();
        ahead.Enqueue(left[0]);
        while (ahead.TryDequeue(out var from))
        {
            if (left.Remove(from) && left.Count == 0)
            {
                return true;
            }

            foreach (var (x, z) in Straight)
            {
                var to = (X: from.X + x, Z: from.Z + z);
                var (column, row) = (to.X - cell.X + Reach, to.Z - cell.Z + Reach);
                if (column is >= 0 and < Width && row is >= 0 and < Width && !reached[(row * Width) + column] && IsOpen(from, to))
                {
                    reached[(row * Width) + column] = true;
                    ahead.Enqueue(to);
                }
            }
        }

        return false;
    }

    // How much of the cell the rectangle covers, in square metres.
    private static float Covered((int X, int Z) cell, GroundBox ground)
    {
        var corner = new Vector2(cell.X, cell.Z) * Level.CellSize;
        var part = Vector2.Min(ground.Max, corner + new Vector2(Level.CellSize)) - Vector2.Max(ground.Min, corner);
        return part.X * part.Y;
    }

    // Both ways: neither a wall nor a step too high in either direction.
    private static bool CanStep(Level level, (int X, int Z) from, (int X, int Z) to)
    {
        var (a, b) = (level[from.X, from.Z], level[to.X, to.Z]);
        return !a.IsSolid && !b.IsSolid && MathF.Abs(a.FloorHeight - b.FloorHeight) <= BodySizes.Player.StepHeight;
    }

    private static float FloorUnder(Level level, Prop prop) =>
        CellsUnder(prop).Min(cell => level[cell.X, cell.Z].FloorHeight);
}
