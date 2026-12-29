using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Which way a figure on foot backs away from players who are too near (the crossbow skeleton, issue #334): straight away
/// from them if it can, else slanting or sideways along the wall. It only ever says a direction in which the figure gets
/// farther away - without one the figure stands with its back to the wall.
/// </summary>
internal static class EscapeRoute
{
    /// <summary>It looks this far ahead (metres) ...</summary>
    public const float LookAhead = 2f;

    /// <summary>... and, if that is blocked everywhere, at least this far.</summary>
    public const float ShortLookAhead = 1f;

    /// <summary>It never runs past a player closer than this, in metres.</summary>
    public const float PassingDistance = 1.4f;

    /// <summary>A way must take it at least this much farther away, in metres.</summary>
    public const float LeastGain = 0.25f;

    private const float SampleStep = 0.25f;

    // Metres of getting away that a turn of 90 degrees is worth, and that keeping the last direction is worth.
    private const float TurnCost = 1f;
    private const float KeepBonus = 0.35f;

    private static readonly float[] Turns = [0f, 40f, -40f, 70f, -70f, 95f, -95f, 115f, -115f];

    /// <summary>
    /// The flat direction (length 1) to back away in, or null if there is none. <paramref name="threats"/> are the feet of
    /// the players to get away from (at least one), <paramref name="bodies"/> what else stands in the way,
    /// <paramref name="last"/> the direction it took a tick ago (so it does not dither between two equal ways).
    /// </summary>
    public static Vector3? Find(
        Level level, Vector3 position, float radius, float stepHeight, IReadOnlyList<Vector3> threats,
        IReadOnlyList<CylinderBody> bodies, Vector3? last = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(threats);
        ArgumentNullException.ThrowIfNull(bodies);
        var away = AwayFrom(position, threats);
        return Best(level, position, radius, stepHeight, threats, bodies, away, last, LookAhead)
            ?? Best(level, position, radius, stepHeight, threats, bodies, away, last, ShortLookAhead);
    }

    private static Vector3? Best(
        Level level, Vector3 position, float radius, float stepHeight, IReadOnlyList<Vector3> threats,
        IReadOnlyList<CylinderBody> bodies, Vector3 away, Vector3? last, float length)
    {
        Vector3? best = null;
        var bestWorth = float.NegativeInfinity;
        var now = Nearest(position, threats);
        foreach (var degrees in Turns)
        {
            var direction = Vector3.Transform(away, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f));
            var goal = position + (direction * length);
            var gain = Nearest(goal, threats) - now;
            var worth = gain - (MathF.Abs(degrees) / 90f * TurnCost) + (last is { } kept && Vector3.Dot(kept, direction) > 0.9f ? KeepBonus : 0f);
            if (gain < LeastGain || worth <= bestWorth || PassesTooNear(position, goal, threats)
                || !IsFree(level, position, goal, radius, stepHeight) || bodies.Any(body => Blocks(body, position, goal, radius)))
            {
                continue;
            }

            (best, bestWorth) = (direction, worth);
        }

        return best;
    }

    // Away from everybody at once: the nearer a player, the more he counts.
    private static Vector3 AwayFrom(Vector3 position, IReadOnlyList<Vector3> threats)
    {
        var sum = Vector3.Zero;
        foreach (var threat in threats)
        {
            var flat = (position - threat) with { Y = 0f };
            var square = flat.LengthSquared();
            sum += square > 0.0001f ? flat / square : Vector3.UnitZ;
        }

        // Exactly between two players the pushes cancel out: sideways from the first one.
        if (sum.LengthSquared() < 0.0001f)
        {
            var first = (position - threats[0]) with { Y = 0f };
            sum = new Vector3(first.Z, 0f, -first.X);
        }

        return sum.LengthSquared() > 0f ? Vector3.Normalize(sum) : Vector3.UnitZ;
    }

    private static float Nearest(Vector3 point, IReadOnlyList<Vector3> threats) =>
        threats.Min(threat => EnemySteering.FlatDistance(point, threat));

    private static bool PassesTooNear(Vector3 from, Vector3 to, IReadOnlyList<Vector3> threats) =>
        threats.Any(threat => DistanceToWay(threat, from, to) < MathF.Min(PassingDistance, EnemySteering.FlatDistance(from, threat) - 0.01f));

    /// <summary>True if <paramref name="body"/> is in the straight way of a body as wide as <paramref name="radius"/>.</summary>
    internal static bool Blocks(CylinderBody body, Vector3 from, Vector3 to, float radius)
    {
        var room = body.Radius + radius;

        // One it already touches only blocks a way that leads into it.
        return DistanceToWay(body.Position, from, to) < MathF.Min(room, EnemySteering.FlatDistance(from, body.Position) - 0.01f);
    }

    /// <summary>How near the straight way between the two passes by <paramref name="point"/>, flat, in metres.</summary>
    internal static float DistanceToWay(Vector3 point, Vector3 from, Vector3 to)
    {
        var way = new Vector2(to.X - from.X, to.Z - from.Z);
        var toPoint = new Vector2(point.X - from.X, point.Z - from.Z);
        var share = Math.Clamp(Vector2.Dot(toPoint, way) / MathF.Max(way.LengthSquared(), 0.000001f), 0f, 1f);
        return (toPoint - (way * share)).Length();
    }

    // No wall, column or high step in the way - and no edge either: it does not jump into a pit to get away. Props are not
    // looked at: it slides past one.
    private static bool IsFree(Level level, Vector3 from, Vector3 to, float radius, float stepHeight)
    {
        if (!Pathfinder.CanWalkStraight(level, from, to, radius, stepHeight))
        {
            return false;
        }

        var floor = level.CellAt(from).FloorHeight;
        var samples = (int)MathF.Ceiling(EnemySteering.FlatDistance(from, to) / SampleStep);
        for (var i = 1; i <= samples; i++)
        {
            var next = level.CellAt(Vector3.Lerp(from, to, (float)i / samples)).FloorHeight;
            if (floor - next > stepHeight)
            {
                return false;
            }

            floor = next;
        }

        return true;
    }
}
