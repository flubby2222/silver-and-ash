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
    /// <paramref name="ways"/>, the map its way is searched in, leaves open - or the position itself, if there is none or
    /// its middle does not hang over a floor lower than <paramref name="stepHeight"/>. Along X and along Z the point is at
    /// most <paramref name="radius"/> and <see cref="Inside"/> away, so at a corner a little more than the radius.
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
                var place = position with { X = Into(x, position.X), Z = Into(z, position.Z) };
                var away = EnemySteering.FlatDistance(place, position);
                if (!ways[x, z].IsSolid && level[x, z].FloorHeight == floor && away < nearest)
                {
                    (foothold, nearest) = (place, away);
                }
            }
        }

        return foothold;
    }

    // The nearest coordinate inside that column or row of cells.
    private static float Into(int cell, float at) =>
        Math.Clamp(at, (cell * Level.CellSize) + Inside, ((cell + 1) * Level.CellSize) - Inside);
}
