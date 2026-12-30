using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// One hurl of an enemy (issue #1035): the push of a blow that throws it back - the club, a counter; not the whip's pull and
/// not the shove it gets when another one flies into it. It lives with the push (<see cref="Gameplay.Knockback"/>) and ends
/// with it: it remembers who threw and what the flight has hit already.
/// </summary>
internal sealed class Hurl(Player by, IReadOnlySet<int> struckTogether)
{
    /// <summary>The player who hurled it: a death of what it hits counts for them (online co-op: not "the player").</summary>
    public Player By { get; } = by;

    /// <summary>Stone hurts once a flight.</summary>
    public bool HasHitStone { get; set; }

    /// <summary>The enemies it has collided with, by number: each once a flight.</summary>
    public HashSet<int> Struck { get; } = [];

    /// <summary>Whether the blow that hurled it struck <paramref name="enemy"/> as well: the two never hurt each other.</summary>
    public bool SharesItsBlowWith(int enemy) => struckTogether.Contains(enemy);
}

/// <summary>The geometry of the impacts of a flight (issue #1035), on the ground plane.</summary>
internal static class ImpactGeometry
{
    /// <summary>Metres: what is this near has met - the collision leaves bodies and walls just touching.</summary>
    public const float Touch = 0.02f;

    /// <summary>
    /// Whether the body <paramref name="one"/>, on its way to <paramref name="oneEnd"/>, met the body <paramref name="other"/>,
    /// on its way to <paramref name="otherEnd"/>: their ways came as near as their radii - and they are at the same height
    /// (a bat above a ghoul is not met). Either may act first in a tick: the answer is the same both ways round.
    /// </summary>
    public static bool Met(CylinderBody one, Vector3 oneEnd, CylinderBody other, Vector3 otherEnd)
    {
        if (!(oneEnd.Y < otherEnd.Y + other.Height && otherEnd.Y < oneEnd.Y + one.Height))
        {
            return false;
        }

        var reach = one.Radius + other.Radius + Touch;
        return Distance(Flat(one.Position), Flat(oneEnd), Flat(other.Position), Flat(otherEnd)) <= reach;
    }

    /// <summary>
    /// The moment two bodies meet on the ways their pushes take them in this tick: <paramref name="apart"/> is the way from the
    /// first to the second at its start, <paramref name="closing"/> how far the pushes bring the first towards the second in
    /// it, <paramref name="reach"/> the two radii. Returns the direction from the first to the second then (flat, length 1; a
    /// glancing blow gives one well off the flight's) and in <paramref name="time"/> the share of the tick that has passed.
    /// </summary>
    public static Vector2 Meeting(Vector2 apart, Vector2 closing, float reach, out float time)
    {
        var at = apart;
        time = 0f;
        var a = closing.LengthSquared();
        var c = apart.LengthSquared() - (reach * reach);
        if (a > 0f && c > 0f)
        {
            var b = -2f * Vector2.Dot(apart, closing);
            var discriminant = (b * b) - (4f * a * c);

            // The first moment they are `reach` apart - or, if the ways pass each other, the nearest one.
            var t = discriminant >= 0f ? (-b - MathF.Sqrt(discriminant)) / (2f * a) : -b / (2f * a);
            time = Math.Clamp(t, 0f, 1f);
            at = apart - (closing * time);
        }

        return at.LengthSquared() > 1e-8f ? Vector2.Normalize(at) : Vector2.Zero;
    }

    /// <summary>
    /// Whether stone - a wall, a column, the jamb of a boss portal - stands against <paramref name="body"/> on the side
    /// <paramref name="towards"/>. Props, chests and bodies are no stone.
    /// </summary>
    public static bool StoneAt(Level level, CylinderBody body, Vector3 towards, float stepHeight)
    {
        var there = body.Position + (towards * Touch);
        return CharacterCollision.OverlapsCells(level, there, body.Radius, body.Height, stepHeight)
            || level.Solids.Any(solid => solid is Column or BossPortal && solid.Overlaps(there, body.Radius, body.Height, stepHeight));
    }

    /// <summary>A point on the ground plane.</summary>
    public static Vector2 Flat(Vector3 point) => new(point.X, point.Z);

    // How near the ways a-b and c-d of one tick come, measured from their four ends. Ways that cross need no case of their
    // own: then an end of the shorter one lies within half its length of the other one. A hurled enemy flies 0.6 m a tick at
    // the very most (a bat under the charged club), half of that is 0.3 m, and the reach is at least two bats' radii (0.7 m).
    // A test holds this against the standard balance.
    private static float Distance(Vector2 a, Vector2 b, Vector2 c, Vector2 d) =>
        MathF.Min(MathF.Min(ToSegment(c, a, b), ToSegment(d, a, b)), MathF.Min(ToSegment(a, c, d), ToSegment(b, c, d)));

    private static float ToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        var way = to - from;
        var t = way.LengthSquared() > 0f ? Math.Clamp(Vector2.Dot(point - from, way) / way.LengthSquared(), 0f, 1f) : 0f;
        return Vector2.Distance(point, from + (way * t));
    }
}
