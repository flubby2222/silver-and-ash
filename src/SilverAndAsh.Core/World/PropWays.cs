namespace SilverAndAsh.Core.World;

/// <summary>
/// Which cells with props the grid search (<see cref="Pathfinder"/>) leaves out (issue #1007), so that enemies plan their
/// way round a prop's cell where there is room - and still find the way past it where there is none: in a corridor one cell
/// wide the cell stays open, and <see cref="Physics.BoxDetour"/> leads past the prop itself.
/// </summary>
internal static class PropWays
{
    // Round a cell, side by side, beginning at a straight neighbour: the even ones are straight, the odd ones diagonal.
    private static readonly (int X, int Z)[] Ring = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    /// <summary>The cells that a prop in the way of a walker reaches into, each once.</summary>
    public static IReadOnlyList<(int X, int Z)> CellsWithProps(Level level) => level.Props
        .Where(prop => prop.WayRoundBox(FloorUnder(level, prop), BodySizes.Player.Height, BodySizes.Player.StepHeight) is not null)
        .SelectMany(CellsUnder)
        .Distinct()
        .ToList();

    /// <summary>The cells <paramref name="prop"/> reaches into; one that ends exactly at a cell's edge does not reach into the next.</summary>
    public static IEnumerable<(int X, int Z)> CellsUnder(Prop prop) => prop.Ground.Cells(-0.001f);

    /// <summary>
    /// Those of <paramref name="cells"/> that can be closed one after the other without cutting a way through
    /// <paramref name="level"/>: whoever could walk through the cell can walk round it over its eight neighbours.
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

    private static bool CanWalkRound(Level level, HashSet<(int X, int Z)> closed, (int X, int Z) cell)
    {
        // The open straight neighbours must hang together over the ring. Going once round it, every one but the last may be
        // cut off from the next: two cuts or more part them.
        bool IsOpen(int i)
        {
            var at = At(cell, i);
            return !closed.Contains(at) && CanStep(level, cell, at);
        }

        var straight = new[] { 0, 2, 4, 6 }.Where(IsOpen).ToList();
        if (straight.Count < 2)
        {
            return true;
        }

        var cuts = 0;
        for (var i = 0; i < straight.Count; i++)
        {
            var next = i + 1 < straight.Count ? straight[i + 1] : straight[0] + Ring.Length;
            for (var step = straight[i]; step < next; step++)
            {
                if (closed.Contains(At(cell, step + 1)) || !CanStep(level, At(cell, step), At(cell, step + 1)))
                {
                    cuts++;
                    break;
                }
            }
        }

        return cuts < 2;
    }

    private static (int X, int Z) At((int X, int Z) cell, int i) =>
        (cell.X + Ring[i % Ring.Length].X, cell.Z + Ring[i % Ring.Length].Z);

    // Both ways: neither a wall nor a step too high in either direction.
    private static bool CanStep(Level level, (int X, int Z) from, (int X, int Z) to)
    {
        var (a, b) = (level[from.X, from.Z], level[to.X, to.Z]);
        return !a.IsSolid && !b.IsSolid && MathF.Abs(a.FloorHeight - b.FloorHeight) <= BodySizes.Player.StepHeight;
    }

    private static float FloorUnder(Level level, Prop prop) =>
        CellsUnder(prop).Min(cell => level[cell.X, cell.Z].FloorHeight);
}
