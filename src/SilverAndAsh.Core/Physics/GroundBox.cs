using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// A rectangle on the ground plane (X, Z) with its edges along the axes, from <paramref name="Min"/> to
/// <paramref name="Max"/> in metres: what a walker goes round where the way is not a circle's
/// (<see cref="ILevelSolid.WayRoundBox"/>, <see cref="BoxDetour"/>).
/// </summary>
/// <param name="Min">Its corner with the smallest X and Z.</param>
/// <param name="Max">Its corner with the largest X and Z.</param>
public readonly record struct GroundBox(Vector2 Min, Vector2 Max)
{
    /// <summary>
    /// How far <paramref name="point"/> lies outside, along the axis on which it is farther out; negative inside: how deep.
    /// Grown by this much on every side, the edge of the rectangle runs through the point.
    /// </summary>
    public float Outside(Vector2 point)
    {
        var beyond = Vector2.Max(Min - point, point - Max);
        return MathF.Max(beyond.X, beyond.Y);
    }

    /// <summary>The smallest rectangle around this one and <paramref name="other"/>.</summary>
    public GroundBox Around(GroundBox other) => new(Vector2.Min(Min, other.Min), Vector2.Max(Max, other.Max));

    /// <summary>The distance to <paramref name="other"/>; 0 if they touch or overlap.</summary>
    public float DistanceTo(GroundBox other) =>
        Vector2.Max(Vector2.Zero, Vector2.Max(other.Min - Max, Min - other.Max)).Length();

    /// <summary>The cells of a level it reaches into, grown by <paramref name="growth"/> metres on every side.</summary>
    public IEnumerable<(int X, int Z)> Cells(float growth)
    {
        var (fromX, fromZ) = Level.ToGrid(Min.X - growth, Min.Y - growth);
        var (toX, toZ) = Level.ToGrid(Max.X + growth, Max.Y + growth);
        for (var z = fromZ; z <= toZ; z++)
        {
            for (var x = fromX; x <= toX; x++)
            {
                yield return (x, z);
            }
        }
    }

    /// <summary>
    /// Where (0 = start, 1 = end) the straight line from <paramref name="from"/> to <paramref name="to"/> enters the
    /// rectangle grown by <paramref name="growth"/> on every side, or null if it passes it by.
    /// </summary>
    public float? Entry(Vector2 from, Vector2 to, float growth)
    {
        var (enter, leave) = (0f, 1f);
        for (var axis = 0; axis < 2; axis++)
        {
            var (low, high) = (Min[axis] - growth, Max[axis] + growth);
            var way = to[axis] - from[axis];
            if (MathF.Abs(way) < 1e-8f)
            {
                if (from[axis] <= low || from[axis] >= high)
                {
                    return null;
                }

                continue;
            }

            var (first, second) = ((low - from[axis]) / way, (high - from[axis]) / way);
            enter = MathF.Max(enter, MathF.Min(first, second));
            leave = MathF.Min(leave, MathF.Max(first, second));
        }

        return enter < leave ? enter : null;
    }
}
