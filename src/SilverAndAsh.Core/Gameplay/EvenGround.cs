using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The ground a walker gets about on without ever coming over a high edge (issue #1871): the podium it stands on, with the steps
/// that lead off it. The search for ways (<see cref="Pathfinder"/>) goes down any edge, and a figure that only looks for a place
/// to shoot from could not get up again. On this map it finds no way down, and its body keeps clear of the edge as of a wall.
/// </summary>
internal static class EvenGround
{
    // No level has a floor this high (metres): no way leads up there.
    private const float OutOfReach = 1000f;

    /// <summary>
    /// <paramref name="ways"/>, the map a way is searched in, with only the cells left open that one gets to from
    /// <paramref name="from"/> over no floor more than <paramref name="stepHeight"/> higher or lower, nor past one. Where its own
    /// height and a lower one exclude each other (beside the steps of a podium), its own stays open. Without such an edge, as on
    /// level ground, it is <paramref name="ways"/> itself.
    /// </summary>
    public static Level Around(Level ways, Vector3 from, float stepHeight)
    {
        ArgumentNullException.ThrowIfNull(ways);
        var start = Level.ToGrid(from.X, from.Z);
        var height = ways[start.X, start.Z].FloorHeight;
        var ground = new HashSet<(int X, int Z)>();
        var known = new HashSet<(int X, int Z)> { start };
        var hasEdge = false;

        // The nearest to its own height first, of these the one found first.
        var open = new PriorityQueue<(int X, int Z), (float Away, int Order)>();
        open.Enqueue(start, (0f, 0));
        while (open.TryDequeue(out var cell, out _))
        {
            if (IsAtAnEdge(ways, ground, cell, stepHeight))
            {
                hasEdge = true;
                continue;
            }

            ground.Add(cell);
            ReadOnlySpan<(int X, int Z)> beside = [(cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1)];
            foreach (var next in beside)
            {
                if (!ways[next.X, next.Z].IsSolid && known.Add(next))
                {
                    open.Enqueue(next, (MathF.Abs(ways[next.X, next.Z].FloorHeight - height), known.Count));
                }
            }
        }

        return hasEdge ? WithOnly(ways, ground) : ways;
    }

    // True if the floor of the cell is a high step up or down from ground right beside it, also over the corner.
    private static bool IsAtAnEdge(Level ways, HashSet<(int X, int Z)> ground, (int X, int Z) cell, float stepHeight)
    {
        var floor = ways[cell.X, cell.Z].FloorHeight;
        for (var z = cell.Z - 1; z <= cell.Z + 1; z++)
        {
            for (var x = cell.X - 1; x <= cell.X + 1; x++)
            {
                if (ground.Contains((x, z)) && MathF.Abs(ways[x, z].FloorHeight - floor) > stepHeight)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // All other cells become wall. Only the player's start and the cells of the dummies may not, a level without them cannot be
    // built: their floor goes out of reach instead.
    private static Level WithOnly(Level ways, HashSet<(int X, int Z)> ground)
    {
        var kept = ways.DummyPositions.Select(position => Level.ToGrid(position.X, position.Z)).Append((ways.PlayerStartX, ways.PlayerStartZ)).ToHashSet();
        return ways.WithEnemies([], []).WithCells(
            from x in Enumerable.Range(0, ways.Width)
            from z in Enumerable.Range(0, ways.Depth)
            where !ground.Contains((x, z))
            select (x, z, kept.Contains((x, z)) ? new Cell(false, OutOfReach, OutOfReach + 1f) : Cell.Wall));
    }
}
