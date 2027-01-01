using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where a body at a high edge has its footing (issue #1772). It stands on the highest floor its circle still touches, so its
/// middle can hang over a much lower cell (the whip pulls it there). A search for ways asks for the floor under the middle: from
/// down there the floor the body stands on is a step too high, and no way leads anywhere. So the search begins at the foothold.
/// </summary>
internal static class Foothold
{
    // So far inside the cell it stands on, in metres: right on the line it would count as in the one below.
    private const float Inside = 0.01f;

    /// <summary>
    /// The nearest point to <paramref name="position"/> that lies over the floor the body stands on, in a cell that
    /// <paramref name="ways"/>, the map its way is searched in, leaves open, and where the body fits beside the closed cells
    /// next to it - or the position itself, if there is none or its middle does not hang over a floor lower than
    /// <paramref name="stepHeight"/>. It can be a little more than <paramref name="radius"/> away, beside a closed cell up to
    /// about twice that along X and along Z.
    /// </summary>
    public static Vector3 Of(Level level, Level ways, Vector3 position, float radius, float height, float stepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        var floor = CharacterCollision.FloorAndCeiling(level, position, radius, height, stepHeight).Floor;
        if (floor - level.CellAt(position).FloorHeight <= stepHeight)
        {
            return position;
        }

        var foothold = position;
        var nearest = float.PositiveInfinity;
        var (minX, minZ) = Level.ToGrid(position.X - radius, position.Z - radius);
        var (maxX, maxZ) = Level.ToGrid(position.X + radius, position.Z + radius);
        for (var z = minZ; z <= maxZ; z++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                if (ways[x, z].IsSolid || level[x, z].FloorHeight != floor)
                {
                    continue;
                }

                var place = PlaceIn(x, z, ways, position, radius, floor + stepHeight);
                var away = EnemySteering.FlatDistance(place, position);
                if (away < nearest)
                {
                    (foothold, nearest) = (place, away);
                }
            }
        }

        return foothold;
    }

    // The nearest point in that cell where the body fits: just inside it, or its radius away from the cells beside it along
    // one or both axes. With both it always fits.
    private static Vector3 PlaceIn(int x, int z, Level ways, Vector3 position, float radius, float highest)
    {
        var clear = radius + Inside;
        var best = position with { X = Into(x, position.X, clear), Z = Into(z, position.Z, clear) };
        ReadOnlySpan<(float X, float Z)> nearer = [(Inside, Inside), (clear, Inside), (Inside, clear)];
        foreach (var (fromX, fromZ) in nearer)
        {
            var place = position with { X = Into(x, position.X, fromX), Z = Into(z, position.Z, fromZ) };
            if (EnemySteering.FlatDistance(place, position) < EnemySteering.FlatDistance(best, position) && Fits(ways, place, radius, highest))
            {
                best = place;
            }
        }

        return best;
    }

    // The search for ways looks at the corners of the square around the body (Pathfinder.CanWalkStraight): with one of them in a
    // closed cell or one too high to step on, no straight way begins there.
    private static bool Fits(Level ways, Vector3 place, float radius, float highest)
    {
        ReadOnlySpan<Vector3> corners = [new(radius, 0f, radius), new(radius, 0f, -radius), new(-radius, 0f, radius), new(-radius, 0f, -radius)];
        foreach (var corner in corners)
        {
            var cell = ways.CellAt(place + corner);
            if (cell.IsSolid || cell.FloorHeight > highest)
            {
                return false;
            }
        }

        return true;
    }

    // The nearest coordinate inside that column or row of cells, so far from its edges.
    private static float Into(int cell, float at, float inside) =>
        Math.Clamp(at, (cell * Level.CellSize) + inside, ((cell + 1) * Level.CellSize) - inside);
}
