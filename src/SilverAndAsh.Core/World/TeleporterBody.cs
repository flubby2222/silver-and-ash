using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The solid body of a teleporter (issue #1611): its three mirrors, where the model has them
/// (assets/models/teleporter_*.glb). Seen from above a mirror is a row of small circles close together - the round
/// ground plan of a column, several times -, so it stands aslant without unseen corners. It reaches from the floor to the
/// top of its frame. Between the mirrors are three open sides, one of them the front; the floor plate stays walkable.
/// </summary>
public sealed class TeleporterBody : ILevelSolid
{
    /// <summary>How far from the middle of the teleporter the middle of a mirror stands, in metres.</summary>
    public const float MirrorDistance = 0.75f;

    /// <summary>Half the width of a mirror, in metres.</summary>
    public const float MirrorHalfWidth = 0.34f;

    /// <summary>Half the thickness of a mirror, the radius of its circles, in metres.</summary>
    public const float CircleRadius = 0.1f;

    /// <summary>Top of the frame of the two lower mirrors above the floor, in metres.</summary>
    public const float Height = 2.36f;

    /// <summary>Top of the frame of the tall mirror at the back, in metres.</summary>
    public const float TallHeight = 2.69f;

    /// <summary>Radius in metres of the circle round all three mirrors.</summary>
    public const float OuterRadius = MirrorDistance + CircleRadius;

    private const int CirclesPerMirror = 5;

    // The mirrors as the model has them, turned from its show side (the front): degrees and the top of the frame.
    private static readonly (float Degrees, float Top)[] Mirrors = [(180f, TallHeight), (60f, Height), (300f, Height)];

    // The open sides lie halfway between the mirrors.
    private static readonly float[] OpenDegrees = [0f, 120f, 240f];

    private readonly (GroundCircle Circle, float Top)[] _circles;
    private readonly Vector2[] _openings;

    /// <summary>
    /// The mirrors of a teleporter with its middle at (<paramref name="x"/>, <paramref name="z"/>) on the floor at
    /// <paramref name="floor"/>, its show side along <paramref name="front"/> (X, Z; zero: not turned, +Z as it is drawn).
    /// </summary>
    public TeleporterBody(float x, float z, float floor, Vector2 front)
    {
        X = x;
        Z = z;
        Floor = floor;
        Front = front.LengthSquared() > 1e-6f ? Vector2.Normalize(front) : Vector2.UnitY;
        _openings = [.. OpenDegrees.Select(Turned)];
        _circles = [.. Mirrors.SelectMany(mirror => CirclesOf(mirror.Degrees).Select(circle => (circle, mirror.Top)))];

        // All three open sides are alike: the narrowest way between a circle of one mirror and one of another.
        var apart = from a in Enumerable.Range(0, _circles.Length)
            from b in Enumerable.Range(a + 1, _circles.Length - a - 1)
            where a / CirclesPerMirror != b / CirclesPerMirror
            select Vector2.Distance(_circles[a].Circle.Centre, _circles[b].Circle.Centre);
        OpenWidth = apart.Min() - (2f * CircleRadius);
    }

    /// <summary>World X of its middle, in metres.</summary>
    public float X { get; }

    /// <summary>World Z of its middle, in metres.</summary>
    public float Z { get; }

    /// <summary>Height of the floor it stands on, in metres.</summary>
    public float Floor { get; }

    /// <summary>The direction (X, Z; length 1) its front looks.</summary>
    public Vector2 Front { get; }

    /// <summary>Its middle on the ground plane (X, Z).</summary>
    public Vector2 Centre => new(X, Z);

    /// <summary>The directions (X, Z; length 1) from the middle to its three open sides, the front first.</summary>
    public IReadOnlyList<Vector2> Openings => _openings;

    /// <summary>How wide an open side is, in metres: a body of a smaller diameter walks through it.</summary>
    public float OpenWidth { get; }

    /// <summary>An enemy walks round all of it, or in through an open side (<see cref="ColumnDetour"/>).</summary>
    public GroundCircle? WayRound => new(Centre, OuterRadius);

    /// <summary>Never: it has a <see cref="WayRound"/>.</summary>
    public bool BlocksStraightWay(Vector2 point) => false;

    /// <summary>It ends above: a flier passes over it.</summary>
    public bool StopsAtEveryHeight => false;

    /// <summary>True if <paramref name="point"/> lies in a mirror.</summary>
    public bool Contains(Vector3 point) => MirrorAt(point) >= 0;

    /// <summary>Out of the side of the circle the ray ran into - or up, if it came down on the top.</summary>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked)
    {
        var index = MirrorAt(blocked);
        if (index < 0)
        {
            return null;
        }

        var (circle, top) = _circles[index];
        return free.Y >= Floor + top ? Vector3.UnitY : circle.SideNormal(free, blocked);
    }

    /// <summary>True if a body reaches into a mirror.</summary>
    public bool Overlaps(Vector3 position, float radius, float height, float stepHeight)
    {
        foreach (var (circle, top) in _circles)
        {
            if (InTheWay(position, height, stepHeight, top) && circle.Overlaps(position, radius))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True if the square around <paramref name="point"/> lies less than <paramref name="gap"/> from a mirror.</summary>
    public bool Covers(Vector2 point, float halfWidth, float gap)
    {
        foreach (var (circle, _) in _circles)
        {
            if (circle.Covers(point, halfWidth, gap))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Pushes a body out of the mirrors and lets it slide along them and round their edges: always out of the circle it is
    /// deepest in first, so a body that runs straight into a mirror is not turned aside by the circle next to it.
    /// </summary>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight)
    {
        var pushed = false;
        for (var pass = 0; pass < CharacterCollision.ResolveIterations; pass++)
        {
            var deepest = -1;
            var nearest = float.MaxValue;
            for (var i = 0; i < _circles.Length; i++)
            {
                var (circle, top) = _circles[i];
                var distance = Vector2.DistanceSquared(new Vector2(position.X, position.Z), circle.Centre);
                if (distance < nearest && InTheWay(position, height, stepHeight, top) && circle.Overlaps(position, radius))
                {
                    (deepest, nearest) = (i, distance);
                }
            }

            if (deepest < 0)
            {
                break;
            }

            var hit = _circles[deepest].Circle;
            pushed |= CharacterCollision.PushOutOfCircle(ref position, ref velocity, radius, hit.Centre, hit.Radius);
        }

        return pushed;
    }

    /// <summary>The top of the frame of a mirror under the body that is not above the feet by more than a step.</summary>
    public float TopUnder(Vector3 position, float radius, float stepHeight)
    {
        var highest = float.NegativeInfinity;
        foreach (var (circle, top) in _circles)
        {
            if (Floor + top <= position.Y + StepOnto(stepHeight) && circle.Overlaps(position, radius))
            {
                highest = MathF.Max(highest, Floor + top);
            }
        }

        return highest;
    }

    /// <summary>A mirror is thinner than a ray's step where it is grazed.</summary>
    public bool HasThinEdgesNear(Vector3 point, float distance) =>
        point.Y < Floor + TallHeight + distance
        && Vector2.Distance(new Vector2(point.X, point.Z), Centre) < OuterRadius + distance;

    // Which of the circles holds the point, or -1.
    private int MirrorAt(Vector3 point)
    {
        for (var i = 0; i < _circles.Length; i++)
        {
            var (circle, top) = _circles[i];
            if (point.Y >= Floor && point.Y < Floor + top && circle.Contains(point))
            {
                return i;
            }
        }

        return -1;
    }

    private bool InTheWay(Vector3 position, float height, float stepHeight, float top) =>
        position.Y + StepOnto(stepHeight) < Floor + top && position.Y + height > Floor;

    // A flier (unbounded step, see Bat) does not climb a mirror - it flies over floors, but meets the frame.
    private static float StepOnto(float stepHeight) => float.IsPositiveInfinity(stepHeight) ? 0f : stepHeight;

    // The direction that lies these degrees from the front, turned as the model is turned (ModelPlacement).
    private Vector2 Turned(float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return new Vector2((Front.X * cos) + (Front.Y * sin), (Front.Y * cos) - (Front.X * sin));
    }

    private IEnumerable<GroundCircle> CirclesOf(float degrees)
    {
        var outwards = Turned(degrees);
        var sideways = new Vector2(outwards.Y, -outwards.X);
        const float Span = MirrorHalfWidth - CircleRadius;   // the middles of the outer circles, from the middle of the mirror
        for (var i = 0; i < CirclesPerMirror; i++)
        {
            var across = (2f * Span * i / (CirclesPerMirror - 1)) - Span;
            yield return new GroundCircle(Centre + (outwards * MirrorDistance) + (sideways * across), CircleRadius);
        }
    }
}
