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
    // How far round a cell a way past it is looked for, in cells. One is not enough: of a prop on the edge of two cells the
    // second would stay open as soon as the first is closed, and the search would lead through it.
    private const int Reach = 2;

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

    // Every open neighbour of the cell must still be reached from the first one, over open cells close by.
    private static bool CanWalkRound(Level level, HashSet<(int X, int Z)> closed, (int X, int Z) cell)
    {
        IEnumerable<(int X, int Z)> OpenNextTo((int X, int Z) from) => Straight
            .Select(step => (X: from.X + step.X, Z: from.Z + step.Z))
            .Where(to => !closed.Contains(to) && CanStep(level, from, to));

        var neighbours = OpenNextTo(cell).ToList();
        if (neighbours.Count < 2)
        {
            return true;
        }

        var reached = new HashSet<(int X, int Z)> { cell, neighbours[0] };
        var ahead = new Queue<(int X, int Z)>([neighbours[0]]);
        while (ahead.TryDequeue(out var from))
        {
            foreach (var to in OpenNextTo(from))
            {
                if (Math.Abs(to.X - cell.X) <= Reach && Math.Abs(to.Z - cell.Z) <= Reach && reached.Add(to))
                {
                    ahead.Enqueue(to);
                }
            }
        }

        return neighbours.All(reached.Contains);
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
