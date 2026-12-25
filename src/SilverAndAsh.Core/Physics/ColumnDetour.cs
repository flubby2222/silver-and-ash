using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// The smallest way round a free-standing column (issue #539) - or any other solid of the level with a
/// <see cref="ILevelSolid.WayRound"/>, "column" stands for them all here - for an enemy walking straight at a point.
/// The grid search (<see cref="Pathfinder"/>) knows only cells; a column leaves its cell open, so an enemy heading straight
/// through it would push against its middle and stand still. Instead it heads past the column's edge - on the side away from it, or
/// always the same side if it stands exactly in line - until the way is clear. Proper way-finding round obstacles is
/// issue #535.
/// </summary>
public static class ColumnDetour
{
    /// <summary>Room in metres kept between the body and the column while going round it.</summary>
    public const float Margin = 0.1f;

    // How far beyond the widened circle the mouth of an open side lies, and how far round from its middle a walker may
    // still head straight in (25 degrees; the rounded edges of the sides guide it).
    private const float MouthGap = 0.05f;
    private const float InFrontCosine = 0.906f;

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
        if (length < Epsilon || NearestInTheWay(level, from, to, bodyRadius) is not { } column)
        {
            return to;
        }

        var reach = Reach(column, bodyRadius);
        var toCentre = column.Centre - start;
        var distance = toCentre.Length();
        var towards = distance > Epsilon ? toCentre / distance : way / length;

        // The side to pass on: away from the column's middle; exactly in line, always the same (clockwise) side.
        var side = Cross(way, toCentre) >= 0f ? -1f : 1f;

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

    // Where to head where one end of the way lies inside a solid with open sides and the other one outside: straight on
    // if the outer end is in front of an open side, else to the mouth of the open side nearest to it. A side whose mouth
    // is in a wall is no way in.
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
            var mouth = to;
            foreach (var opening in solid.Openings)
            {
                var point = circle.Centre + (opening * (Reach(circle, bodyRadius) + MouthGap));
                var along = Vector2.Dot(opening, towards);
                if (along > best && HasRoom(level, point, bodyRadius))
                {
                    best = along;
                    mouth = new Vector3(point.X, to.Y, point.Y);
                }
            }

            return best >= InFrontCosine ? to : mouth;
        }

        return to;
    }

    // True if no wall reaches under a body of that radius at the point.
    private static bool HasRoom(Level level, Vector2 point, float radius) =>
        !level.CellAt(new Vector3(point.X - radius, 0f, point.Y - radius)).IsSolid
        && !level.CellAt(new Vector3(point.X + radius, 0f, point.Y - radius)).IsSolid
        && !level.CellAt(new Vector3(point.X - radius, 0f, point.Y + radius)).IsSolid
        && !level.CellAt(new Vector3(point.X + radius, 0f, point.Y + radius)).IsSolid;

    // The column nearest along the way whose widened circle the way runs into, ahead of the start; or null. A solid with
    // open sides is not walked round by a way that begins or ends in it.
    private static GroundCircle? NearestInTheWay(Level level, Vector3 from, Vector3 to, float bodyRadius)
    {
        var start = new Vector2(from.X, from.Z);
        var way = new Vector2(to.X, to.Z) - start;
        var length = way.Length();
        var direction = way / length;
        GroundCircle? nearest = null;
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
                nearest = column;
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
