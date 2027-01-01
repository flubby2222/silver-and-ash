using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// How the model of a <see cref="Prop"/> stands: turned about the upright axis (0 looks along +Z, 90 along +X), after
/// being mirrored across its own X in a mirrored room.
/// </summary>
/// <param name="Degrees">The turn, in degrees.</param>
/// <param name="IsMirrored">Mirrored first.</param>
public readonly record struct PropPose(float Degrees, bool IsMirrored = false);

/// <summary>
/// A prop standing in a level (issue #1007): a <see cref="PropKind"/> with its place. Like a column it is one of the
/// <see cref="Level.Solids"/>, but it has a top: one shoots and looks over a low one, jumps onto it and stands there. What
/// it stops is said by its kind alone. It never changes; a broken one is left out of the next copy of the level.
/// </summary>
public sealed record Prop : ILevelSolid
{
    // How far a head may reach past the bottom of a hanging prop and still only touch it - the rounding of "ceiling minus
    // height plus height", as at a boss portal's stone.
    private const float HeadTouch = 1e-4f;

    private readonly Vector2 _half;

    /// <summary>
    /// A prop of <paramref name="kind"/> with the middle of its foot at (<paramref name="x"/>, <paramref name="z"/>),
    /// <paramref name="foot"/> metres high (world height), turned by <paramref name="turns"/> quarter turns.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="turns"/> is not 0 to 3.</exception>
    public Prop(PropKind kind, float x, float z, float foot = 0f, int turns = 0)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentOutOfRangeException.ThrowIfNegative(turns);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(turns, 3);
        (Kind, Centre, Foot, Turns) = (kind, new Vector2(x, z), foot, turns);
        Pose = new PropPose(turns * 90f);
        _half = Vector2.Abs(Turn(kind.Body.HalfSize, turns));
    }

    /// <summary>Its line in the table.</summary>
    public PropKind Kind { get; }

    /// <summary>The middle of its foot on the ground plane (X, Z), in metres.</summary>
    public Vector2 Centre { get; }

    /// <summary>World height of its foot: the floor, or the top of what it stands on.</summary>
    public float Foot { get; }

    /// <summary>World height of its top.</summary>
    public float Top => Foot + Kind.Body.Height;

    /// <summary>Its quarter turns around the upright axis: 0 faces +Z, 1 +X, 2 -Z, 3 -X.</summary>
    public int Turns { get; }

    /// <summary>
    /// How its model is drawn: by its <see cref="Turns"/>, unless a room with fixed fittings set it freely (issue #1855).
    /// The body does not follow, so only a round prop can stand another way.
    /// </summary>
    public PropPose Pose { get; init; }

    /// <summary>The rectangle its body fills on the ground plane (around the circle of a round one).</summary>
    public GroundBox Ground => new(Centre - _half, Centre + _half);

    /// <summary>The same: a level full of props asks only those near a ray.</summary>
    public GroundBox? Extent => Ground;

    /// <summary><paramref name="offset"/> (X, Z) after <paramref name="turns"/> quarter turns: (0, 1) becomes (1, 0) after one.</summary>
    public static Vector2 Turn(Vector2 offset, int turns)
    {
        for (var i = 0; i < turns; i++)
        {
            offset = new Vector2(offset.Y, -offset.X);
        }

        return offset;
    }

    /// <summary>The light on it where it stands, or null if it does not shine.</summary>
    public RoomLight? Light => Kind.Light is { } light
        ? new RoomLight(At(light.Flame), light.Kind)
        : null;

    // A point of the piece's model in the level: turned with it and moved to where it stands.
    private Vector3 At(Vector3 inModel)
    {
        var ground = Centre + Turn(new Vector2(inModel.X, inModel.Z), Turns);
        return new Vector3(ground.X, Foot + inModel.Y, ground.Y);
    }

    /// <summary>True if <paramref name="point"/> lies in its body and it stops shots.</summary>
    public bool Contains(Vector3 point) => Kind.BlocksShots && Holds(point);

    /// <summary>The same, unless one walks through it: a blow swings past what nobody has to go round, such as a hanging chain (issue #1475).</summary>
    public bool StopsBlowAt(Vector3 point) => Kind.BlocksWay && Contains(point);

    /// <summary>True if <paramref name="point"/> lies in its body and it blocks sight.</summary>
    public bool HidesAt(Vector3 point) => Kind.BlocksSight && Holds(point);

    /// <summary>Up out of its top, down out of its bottom, or out of its side - whichever surface lies between the two points.</summary>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked)
    {
        if (!Contains(blocked))
        {
            return null;
        }

        // The surface crossed is the one the free point lies farthest outside of.
        var beside = Beside(free);
        var (above, below) = (free.Y - Top, Foot - free.Y);
        if (MathF.Max(above, below) >= beside)
        {
            return above >= below ? Vector3.UnitY : -Vector3.UnitY;
        }

        var offset = new Vector2(free.X, free.Z) - Centre;
        if (!Kind.Body.IsRound)
        {
            var beyond = Vector2.Abs(offset) - _half;
            offset = beyond.X >= beyond.Y ? new Vector2(offset.X, 0f) : new Vector2(0f, offset.Y);
        }

        return Vector3.Normalize(new Vector3(offset.X, 0f, offset.Y));
    }

    /// <summary>
    /// Pushes a body out sideways, with sliding - unless its top is at most a step above the feet, or it hangs over the
    /// head: the same rule as for boxes.
    /// </summary>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight)
    {
        if (!IsInTheWay(position.Y, height, stepHeight))
        {
            return false;
        }

        var ground = Ground;
        return Kind.Body.IsRound
            ? CharacterCollision.PushOutOfCircle(ref position, ref velocity, radius, Centre, _half.X)
            : CharacterCollision.PushOutOfRectangle(ref position, ref velocity, radius, ground.Min, ground.Max);
    }

    /// <summary>True if a body reaches into it so that <see cref="PushOut"/> pushes it out.</summary>
    public bool Overlaps(Vector3 position, float radius, float height, float stepHeight) =>
        IsInTheWay(position.Y, height, stepHeight) && Reaches(position, radius);

    /// <summary>Its top, if the body's circle is over it and it is not above the feet by more than a step.</summary>
    public float TopUnder(Vector3 position, float radius, float stepHeight) =>
        Kind.BlocksWay && Top <= position.Y + stepHeight && Reaches(position, radius) ? Top : float.NegativeInfinity;

    /// <summary>Its bottom, if the body's circle is under it and it is not below the head: a crate on another one juts out.</summary>
    public float BottomOver(Vector3 position, float radius, float height) =>
        Kind.BlocksWay && Foot >= position.Y + height - HeadTouch && Reaches(position, radius) ? Foot : float.PositiveInfinity;

    /// <summary>False: a body passes over a low one.</summary>
    public bool StopsAtEveryHeight => false;

    /// <summary>
    /// True if the square around <paramref name="point"/> lies less than <paramref name="gap"/> from it, at any height.
    /// </summary>
    public bool Covers(Vector2 point, float halfWidth, float gap) => Kind.Body.IsRound
        ? new GroundCircle(Centre, _half.X).Covers(point, halfWidth, gap)
        : new GroundBox(point - new Vector2(halfWidth), point + new Vector2(halfWidth)) is var square
            && (gap > 0f ? Ground.DistanceTo(square) < gap : Overlap(Ground, square));

    /// <summary>None: walkers go round its rectangle (<see cref="WayRoundBox"/>) - a table is no circle.</summary>
    public GroundCircle? WayRound => null;

    /// <summary>The rectangle it fills, if it blocks the way of such a body.</summary>
    public GroundBox? WayRoundBox(float feet, float height, float stepHeight) =>
        IsInTheWay(feet, height, stepHeight) ? Ground : null;

    /// <summary>Never: the walker goes round it.</summary>
    public bool BlocksStraightWay(Vector2 point) => false;

    // A flier (unbounded step) does not climb onto it, but meets it from its feet up - as at a boss portal's stone.
    private bool IsInTheWay(float feet, float height, float stepHeight) =>
        Kind.BlocksWay
        && Top > feet + (float.IsPositiveInfinity(stepHeight) ? 0f : stepHeight)
        && Foot < feet + height - HeadTouch;

    private bool Reaches(Vector3 position, float radius) => radius - Distance(position) > CharacterCollision.Epsilon;

    // The distance on the ground plane from the point to its body: 0 inside a box, negative inside a circle.
    private float Distance(Vector3 point)
    {
        var offset = new Vector2(point.X, point.Z) - Centre;
        return Kind.Body.IsRound
            ? offset.Length() - _half.X
            : Vector2.Max(Vector2.Zero, Vector2.Abs(offset) - _half).Length();
    }

    private bool Holds(Vector3 point) => point.Y > Foot && point.Y < Top && Beside(point) < 0f;

    // How far outside its side the point lies; negative inside.
    private float Beside(Vector3 point)
    {
        var offset = new Vector2(point.X, point.Z) - Centre;
        if (Kind.Body.IsRound)
        {
            return offset.Length() - _half.X;
        }

        var beyond = Vector2.Abs(offset) - _half;
        return MathF.Max(beyond.X, beyond.Y);
    }

    private static bool Overlap(GroundBox a, GroundBox b) =>
        a.Max.X > b.Min.X && b.Max.X > a.Min.X && a.Max.Y > b.Min.Y && b.Max.Y > a.Min.Y;
}
