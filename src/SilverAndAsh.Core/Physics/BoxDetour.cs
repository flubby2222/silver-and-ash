using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// The way round a solid that says which rectangle to go round (<see cref="ILevelSolid.WayRoundBox"/>, issue #1007) for
/// an enemy walking straight at a point: past the rectangle's corners, on the shorter side where the body has room. Solids
/// so close together that the body does not fit between them - or to one of which it would only find its way through such a
/// gap - count as one rectangle. The grid search (<see cref="Pathfinder"/>) leads through rooms; this leads the last
/// metres. The counterpart of <see cref="ColumnDetour"/>, which goes round circles and is not changed by it.
/// </summary>
public static class BoxDetour
{
    /// <summary>Room in metres kept between the body and the rectangle at its corners.</summary>
    public const float Margin = 0.1f;

    // A line that only grazes the rectangle, by less than this, passes it.
    private const float Graze = 0.001f;

    // A corner nearer than this counts as reached: from there the next one is already in plain view.
    private const float CornerReached = 0.05f;

    /// <summary>
    /// Where a body of <paramref name="radius"/> and <paramref name="height"/> with its feet at <paramref name="from"/>
    /// should head to reach <paramref name="to"/>: <paramref name="to"/> itself if no such solid stands in the way or
    /// there is no room to pass it, otherwise the first corner of the way round the nearest one. The height is always that
    /// of <paramref name="to"/>.
    /// </summary>
    public static Vector3 Around(Level level, Vector3 from, Vector3 to, float radius, float height, float stepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        var body = new Body(level, from.Y, radius, height, stepHeight);
        var (start, goal) = (new Vector2(from.X, from.Z), new Vector2(to.X, to.Z));
        if (NearestInTheWay(body, start, goal) is not { } nearest)
        {
            return to;
        }

        // Together with its neighbours first; if there is no way round them all, round it alone.
        var together = WithNeighbours(body, nearest, start, goal);
        var corner = FirstCorner(body, together, start, goal) ?? (together == nearest ? null : FirstCorner(body, nearest, start, goal));
        return corner is { } point ? new Vector3(point.X, to.Y, point.Y) : to;
    }

    /// <summary>
    /// True if a body with its feet at <paramref name="feet"/> could stand there without touching a solid that has a
    /// <see cref="ILevelSolid.WayRoundBox"/>, a graze aside.
    /// </summary>
    public static bool CanStandAt(Level level, Vector3 feet, float radius, float height, float stepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        var flat = new Vector2(feet.X, feet.Z);
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].WayRoundBox(feet.Y, height, stepHeight) is { } box && box.Outside(flat) < radius - Graze)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The place nearest to <paramref name="feet"/>, which lies in a solid that has a <see cref="ILevelSolid.WayRoundBox"/>
    /// or too close to one, where the body has room beside those solids and that <paramref name="suits"/>: straight out of
    /// a side or at a corner, <see cref="Margin"/> away. Null if there is none.
    /// </summary>
    public static Vector3? PlaceBeside(Level level, Vector3 feet, float radius, float height, float stepHeight, Predicate<Vector3> suits)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(suits);
        var body = new Body(level, feet.Y, radius, height, stepHeight);
        var flat = new Vector2(feet.X, feet.Z);
        Vector3? nearest = null;
        var shortest = float.MaxValue;
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (body.InItsWay(i) is not { } box || box.Outside(flat) >= radius - Graze)
            {
                continue;
            }

            var reach = new Vector2(radius + Margin);
            var (min, max) = (box.Min - reach, box.Max + reach);
            ReadOnlySpan<Vector2> places =
            [
                new(min.X, flat.Y), new(max.X, flat.Y), new(flat.X, min.Y), new(flat.X, max.Y),
                min, new(max.X, min.Y), max, new(min.X, max.Y),
            ];
            foreach (var place in places)
            {
                var distance = Vector2.Distance(flat, place);
                var at = new Vector3(place.X, feet.Y, place.Y);
                if (distance < shortest && body.HasRoomAt(place) && suits(at))
                {
                    nearest = at;
                    shortest = distance;
                }
            }
        }

        return nearest;
    }

    // The walking body: how big it is and what its feet stand on.
    private readonly record struct Body(Level Level, float Feet, float Radius, float Height, float StepHeight)
    {
        public GroundBox? InItsWay(int solid) => Level.Solids[solid].WayRoundBox(Feet, Height, StepHeight);

        public bool HasRoomAt(Vector2 point) =>
            !CharacterCollision.Overlaps(Level, new Vector3(point.X, Feet, point.Y), Radius, Height, StepHeight);
    }

    private static GroundBox? NearestInTheWay(Body body, Vector2 start, Vector2 goal)
    {
        GroundBox? nearest = null;
        var nearestEntry = float.MaxValue;
        for (var i = 0; i < body.Level.Solids.Count; i++)
        {
            if (body.InItsWay(i) is { } box && Entry(box, start, goal, body.Radius) is { } entry && entry < nearestEntry)
            {
                nearest = box;
                nearestEntry = entry;
            }
        }

        return nearest;
    }

    // Where the body's way from start to goal runs into the box, or null. The box is grown by the body's radius - but by
    // less where the start or the goal is nearer than that: a player leaning against a barrel is reached from the front, and
    // a body sliding along it is not in it. A goal in the box itself (a player standing on it) is walked at.
    private static float? Entry(GroundBox box, Vector2 start, Vector2 goal, float radius)
    {
        var growth = MathF.Min(radius, MathF.Min(box.Outside(start), box.Outside(goal))) - Graze;
        return growth < -Graze ? null : box.Entry(start, goal, growth);
    }

    // The box grown around every other one that leaves no room for the body between them - as long as neither the start nor
    // the goal lies in it then (in the nook of an L of props).
    private static GroundBox WithNeighbours(Body body, GroundBox box, Vector2 start, Vector2 goal)
    {
        var gap = 2f * (body.Radius + Margin);
        for (var grown = true; grown;)
        {
            grown = false;
            for (var i = 0; i < body.Level.Solids.Count; i++)
            {
                if (body.InItsWay(i) is not { } other || box.DistanceTo(other) >= gap)
                {
                    continue;
                }

                var both = box.Around(other);
                if (both != box && both.Outside(start) > 0f && both.Outside(goal) > 0f)
                {
                    box = both;
                    grown = true;
                }
            }
        }

        return box;
    }

    // The corner to head for on the shortest way round the box, or null if the body has no room to get round.
    private static Vector2? FirstCorner(Body body, GroundBox box, Vector2 start, Vector2 goal)
    {
        var reach = new Vector2(body.Radius + Margin);
        var (min, max) = (box.Min - reach, box.Max + reach);
        ReadOnlySpan<Vector2> corners = [min, new(max.X, min.Y), max, new(min.X, max.Y)];

        // From each corner the rest of the way to the goal: straight, or along the sides over the next corners.
        Span<float> rest = stackalloc float[4];
        for (var i = 0; i < 4; i++)
        {
            rest[i] = !body.HasRoomAt(corners[i]) ? float.NaN
                : Entry(box, corners[i], goal, body.Radius) is null ? Vector2.Distance(corners[i], goal)
                : float.PositiveInfinity;
        }

        // Three rounds: the longest way passes all four corners.
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < 4; i++)
            {
                foreach (var next in (ReadOnlySpan<int>)[(i + 1) % 4, (i + 3) % 4])
                {
                    var over = Vector2.Distance(corners[i], corners[next]) + rest[next];
                    if (over < rest[i])
                    {
                        rest[i] = over;
                    }
                }
            }
        }

        Vector2? first = null;
        var shortest = float.PositiveInfinity;
        for (var i = 0; i < 4; i++)
        {
            var distance = Vector2.Distance(start, corners[i]);
            if (distance > CornerReached && distance + rest[i] < shortest && Entry(box, start, corners[i], body.Radius) is null)
            {
                first = corners[i];
                shortest = distance + rest[i];
            }
        }

        return first;
    }
}
