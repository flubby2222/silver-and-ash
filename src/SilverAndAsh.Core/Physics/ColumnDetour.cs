using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// The smallest way round a free-standing column (issue #539) - or any other solid of the level with a
/// <see cref="ILevelSolid.WayRound"/>, "column" stands for them all here - for an enemy walking straight at a point.
/// The grid search (<see cref="Pathfinder"/>) plans round a column (<see cref="ILevelSolid.StraightWayCircle"/>, issue
/// #1495), but only from middle to middle of the cells, and leaves its cell open; where the body is too wide for the middle
/// beside a column, or walks at a point next to it, it would push against the column and stand still. Instead it heads
/// past the column's edge - on the side away from it, or always the same side if it stands exactly in line - until the
/// way is clear. The mirrors of a teleporter are known here alone.
/// </summary>
public static class ColumnDetour
{
    /// <summary>Room in metres kept between the body and the column while going round it.</summary>
    public const float Margin = 0.1f;

    // How far beyond the widened circle the mouth of an open side lies, and how far round from its middle a walker may
    // still head straight in (25 degrees; the rounded edges of the sides guide it).
    private const float MouthGap = 0.05f;
    private const float InFrontCosine = 0.906f;

    // Radians between the places looked at on the way round a solid with open sides.
    private const float ArcStep = 0.1f;

    // Radians before the goal from which on a walker has left the circle: a wall there is not in the way round it.
    private const float LeaveArc = MathF.PI / 4f;

    // Height above the floor at which a walker looks past the parts of a solid with open sides.
    private const float ViewHeight = 1f;

    private const float Epsilon = 1e-5f;

    /// <summary>
    /// Where a body of <paramref name="bodyRadius"/> at <paramref name="from"/> should head to reach
    /// <paramref name="to"/>: <paramref name="to"/> itself if no column stands in the way (on the ground plane, widened
    /// by the body and <see cref="Margin"/>), otherwise a point as far away as <paramref name="to"/> past the edge of the
    /// nearest column in the way. The height is always that of <paramref name="to"/>. Into a solid with open sides, or out
    /// of it (<see cref="ILevelSolid.Openings"/>: a teleporter), the way leads through one of them.
    /// </summary>
    public static Vector3 Around(Level level, Vector3 from, Vector3 to, float bodyRadius)
    {
        ArgumentNullException.ThrowIfNull(level);
        to = ThroughOpening(level, from, to, bodyRadius);
        var start = new Vector2(from.X, from.Z);
        var way = new Vector2(to.X, to.Z) - start;
        var length = way.Length();
        if (length < Epsilon || NearestInTheWay(level, from, to, bodyRadius) is not var (column, hasOpenSides))
        {
            return to;
        }

        var reach = Reach(column, bodyRadius);
        var toCentre = column.Centre - start;
        var distance = toCentre.Length();
        var towards = distance > Epsilon ? toCentre / distance : way / length;

        // The side to pass on: away from the column's middle; exactly in line, always the same (clockwise) side.
        var side = Cross(way, toCentre) >= 0f ? -1f : 1f;

        // Round a solid with open sides the other way where a wall is in this one - it stands near walls, and a way into
        // one would end there for good.
        var goal = new Vector2(to.X, to.Z);
        if (hasOpenSides && !IsFreeRound(level, column, bodyRadius, start, goal, side)
            && IsFreeRound(level, column, bodyRadius, start, goal, -side))
        {
            side = -side;
        }

        // Outside the widened circle: along the tangent past its edge. Already in it: round it, across the radius.
        var angle = distance > reach ? MathF.Asin(reach / distance) : MathF.PI / 2f;
        var heading = Rotate(towards, side * angle);
        var point = start + (heading * length);
        return new Vector3(point.X, to.Y, point.Y);
    }

    /// <summary>
    /// True if a body of <paramref name="bodyRadius"/> could stand with its middle at <paramref name="point"/> without
    /// touching a column (widened by <see cref="Margin"/>) - a waypoint where this is false can never be reached.
    /// </summary>
    public static bool CanStandAt(Level level, Vector3 point, float bodyRadius)
    {
        ArgumentNullException.ThrowIfNull(level);
        var flat = new Vector2(point.X, point.Z);
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].WayRound is { } column && IsWithin(Reach(column, bodyRadius), flat, column))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Drops the waypoints at the front of <paramref name="waypoints"/> where a body of <paramref name="bodyRadius"/>
    /// cannot stand (<see cref="CanStandAt"/>: a cell's middle under a column), so it heads for the next one instead of
    /// circling the column. The last one stays - near the goal the enemy walks straight at its target.
    /// </summary>
    public static void SkipUnreachable(List<Vector3> waypoints, Level level, float bodyRadius)
    {
        ArgumentNullException.ThrowIfNull(waypoints);
        while (waypoints.Count > 1 && !CanStandAt(level, waypoints[0], bodyRadius))
        {
            waypoints.RemoveAt(0);
        }
    }

    // Where to head where one end of the way lies inside a solid with open sides and the other one outside: to the mouth
    // of an open side - of those from which the walker sees where it wants to be, the one nearest to the outer end -, and
    // straight on once the outer end is in front of that side and nothing of the solid is between. So also a walker too
    // wide for the sides ends up where its blow lands. A side whose mouth is in a wall is no way in.
    private static Vector3 ThroughOpening(Level level, Vector3 from, Vector3 to, float bodyRadius)
    {
        for (var i = 0; i < level.Solids.Count; i++)
        {
            var solid = level.Solids[i];
            if (solid.Openings.Count == 0 || solid.WayRound is not { } circle || circle.Contains(from) == circle.Contains(to))
            {
                continue;
            }

            var outer = circle.Contains(from) ? to : from;
            var towards = Vector2.Normalize(new Vector2(outer.X, outer.Z) - circle.Centre);
            var best = float.NegativeInfinity;
            var bestSees = false;
            var mouth = to;
            foreach (var opening in solid.Openings)
            {
                var point = circle.Centre + (opening * (Reach(circle, bodyRadius) + MouthGap));
                if (!HasRoom(level, point, bodyRadius))
                {
                    continue;
                }

                var along = Vector2.Dot(opening, towards);
                var spot = new Vector3(point.X, to.Y, point.Y);
                var sees = InView(solid, spot, to);
                if ((sees && !bestSees) || (sees == bestSees && along > best))
                {
                    (best, bestSees, mouth) = (along, sees, spot);
                }
            }

            return best >= InFrontCosine && (!bestSees || InView(solid, from, to)) ? to : mouth;
        }

        return to;
    }

    // True if no part of the solid stands between the two places (on the ground plane), looked at above the floor of to.
    private static bool InView(ILevelSolid solid, Vector3 from, Vector3 to)
    {
        var end = to with { Y = to.Y + ViewHeight };
        var start = new Vector3(from.X, end.Y, from.Z);
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(start, end) / LineOfSight.StepLength));
        for (var step = 0; step <= steps; step++)
        {
            if (solid.Contains(Vector3.Lerp(start, end, (float)step / steps)))
            {
                return false;
            }
        }

        return true;
    }

    // True if no wall reaches under a body of that radius at the point.
    private static bool HasRoom(Level level, Vector2 point, float radius) =>
        !level.CellAt(new Vector3(point.X - radius, 0f, point.Y - radius)).IsSolid
        && !level.CellAt(new Vector3(point.X + radius, 0f, point.Y - radius)).IsSolid
        && !level.CellAt(new Vector3(point.X - radius, 0f, point.Y + radius)).IsSolid
        && !level.CellAt(new Vector3(point.X + radius, 0f, point.Y + radius)).IsSolid;

    // True if no wall is in the way of a body going round the circle from start to goal, passing it on that side (the
    // sign the heading is turned by - which goes round the other way about). The places looked at do not move with the
    // walker: else a wall would be seen in one step and not in the next, and the walker would step to and fro.
    private static bool IsFreeRound(Level level, GroundCircle circle, float bodyRadius, Vector2 start, Vector2 goal, float side)
    {
        var (first, last) = (start - circle.Centre, goal - circle.Centre);
        var from = MathF.Atan2(first.Y, first.X);
        var arc = (MathF.Atan2(last.Y, last.X) - from) * -side;
        arc = (arc + MathF.Tau) % MathF.Tau;
        for (var angle = 0f; angle < MathF.Tau; angle += ArcStep)
        {
            var turned = (((angle - from) * -side) + (2f * MathF.Tau)) % MathF.Tau;
            var (sin, cos) = MathF.SinCos(angle);
            if (turned < arc - LeaveArc && !HasRoom(level, circle.Centre + (new Vector2(cos, sin) * Reach(circle, bodyRadius)), bodyRadius))
            {
                return false;
            }
        }

        return true;
    }

    // The column nearest along the way whose widened circle the way runs into, ahead of the start; or null. A solid with
    // open sides is not walked round by a way that begins or ends in it.
    private static (GroundCircle Circle, bool HasOpenSides)? NearestInTheWay(Level level, Vector3 from, Vector3 to, float bodyRadius)
    {
        var start = new Vector2(from.X, from.Z);
        var way = new Vector2(to.X, to.Z) - start;
        var length = way.Length();
        var direction = way / length;
        (GroundCircle Circle, bool HasOpenSides)? nearest = null;
        var nearestAlong = float.MaxValue;
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].WayRound is not { } column
                || (level.Solids[i].Openings.Count > 0 && (column.Contains(from) || column.Contains(to))))
            {
                continue;
            }

            var along = Vector2.Dot(column.Centre - start, direction);
            if (along <= 0f)
            {
                continue;
            }

            var closest = start + (direction * MathF.Min(along, length));
            if (IsWithin(Reach(column, bodyRadius), closest, column) && along < nearestAlong)
            {
                nearest = (column, level.Solids[i].Openings.Count > 0);
                nearestAlong = along;
            }
        }

        return nearest;
    }

    // How far from the column's middle a body goes round it.
    private static float Reach(GroundCircle column, float bodyRadius) => column.Radius + bodyRadius + Margin;

    private static bool IsWithin(float reach, Vector2 point, GroundCircle column) =>
        Vector2.DistanceSquared(point, column.Centre) < reach * reach;

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return new Vector2((v.X * cos) - (v.Y * sin), (v.X * sin) + (v.Y * cos));
    }
}
