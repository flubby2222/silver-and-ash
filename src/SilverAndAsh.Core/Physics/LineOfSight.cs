using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>Can one point "see" another, or is a wall, floor or ceiling in between?</summary>
public static class LineOfSight
{
    /// <summary>Distance between two checked points on the line, in metres. Much thinner than any wall.</summary>
    public const float StepLength = 0.05f;

    /// <summary>
    /// True if one sees from <paramref name="from"/> to <paramref name="to"/>: the straight line does not pass through
    /// a wall, below a floor, above a ceiling or through a solid that hides what is behind it
    /// (<see cref="ILevelSolid.HidesAt"/>). The line is checked in small steps of <see cref="StepLength"/>.
    /// </summary>
    public static bool IsClear(Level level, Vector3 from, Vector3 to) => IsClear(level, from, to, static (solid, point) => solid.HidesAt(point));

    /// <summary>
    /// The same line for what flies and has a body - a hook, a shot: true if nothing stops a shot between the two points
    /// (<see cref="IsInsideGeometry"/>). Issue #1007: a solid may stop shots and not sight, or the other way round.
    /// </summary>
    public static bool IsClearForShots(Level level, Vector3 from, Vector3 to) => IsClear(level, from, to, static (solid, point) => solid.Contains(point));

    /// <summary>
    /// The same line for a blow (<see cref="ILevelSolid.StopsBlowAt"/>, issue #1475): stopped by a grille one sees through,
    /// but not by a curtain nobody sees through, and not by a chain that hangs in the way.
    /// </summary>
    public static bool IsClearForBlows(Level level, Vector3 from, Vector3 to) =>
        IsClear(level, from, to, static (solid, point) => solid.StopsBlowAt(point));

    /// <summary>
    /// True if a shot ends at <paramref name="point"/>: it is inside a wall or a solid of the level
    /// (<see cref="Level.Solids"/>: a column, the stone of a boss portal, a spiral staircase, a prop), below the floor or
    /// above the ceiling.
    /// </summary>
    public static bool IsInsideGeometry(Level level, Vector3 point) => IsBlocked(level, point, static (solid, point) => solid.Contains(point));

    private static bool IsClear(Level level, Vector3 from, Vector3 to, Func<ILevelSolid, Vector3, bool> stops)
    {
        ArgumentNullException.ThrowIfNull(level);
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(from, to) / StepLength));
        for (var step = 1; step <= steps; step++)
        {
            if (IsBlocked(level, Vector3.Lerp(from, to, (float)step / steps), stops))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsBlocked(Level level, Vector3 point, Func<ILevelSolid, Vector3, bool> stops)
    {
        ArgumentNullException.ThrowIfNull(level);
        var cell = level.CellAt(point);
        return cell.IsSolid || point.Y < cell.FloorHeight || point.Y > cell.CeilingHeight || IsInsideSolid(level, point, stops);
    }

    // A plain loop over the list: every step of a ray asks here, and foreach over the interface would make a new
    // enumerator each time (issue #642). For the same reason the questions above are static: they are made only once.
    private static bool IsInsideSolid(Level level, Vector3 point, Func<ILevelSolid, Vector3, bool> stops)
    {
        var solids = level.SolidsAt(point.X, point.Z);
        for (var i = 0; i < solids.Count; i++)
        {
            if (stops(solids[i], point))
            {
                return true;
            }
        }

        return false;
    }
}
