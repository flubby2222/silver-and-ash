using System.Numerics;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// The ground plan of a round solid (issue #694): a circle on the ground plane with its middle at
/// <paramref name="Centre"/> (X, Z). What a <see cref="World.Column"/> and a <see cref="World.StairsBody"/> answer as
/// <see cref="ILevelSolid"/> is reckoned here once.
/// </summary>
/// <param name="Centre">Its middle on the ground plane (X, Z), in metres.</param>
/// <param name="Radius">Its radius in metres.</param>
public readonly record struct GroundCircle(Vector2 Centre, float Radius)
{
    /// <summary>The square around it (<see cref="ILevelSolid.Extent"/>).</summary>
    public GroundBox Extent => new(Centre - new Vector2(Radius), Centre + new Vector2(Radius));

    /// <summary>True if <paramref name="point"/> lies inside the circle (any height).</summary>
    public bool Contains(Vector3 point) =>
        Vector2.DistanceSquared(new Vector2(point.X, point.Z), Centre) < Radius * Radius;

    /// <summary>
    /// The direction from the middle out to <paramref name="free"/>, if <paramref name="blocked"/> lies inside
    /// (<see cref="ILevelSolid.SideNormal"/>).
    /// </summary>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked)
    {
        var outward = new Vector2(free.X, free.Z) - Centre;
        return Contains(blocked) && outward.LengthSquared() > 1e-12f
            ? Vector3.Normalize(new Vector3(outward.X, 0f, outward.Y))
            : null;
    }

    // A way that only touches the circle passes it: a body pressed against a column stands exactly its radius from it.
    private const float Touch = 0.001f;

    /// <summary>
    /// True if a round body of <paramref name="radius"/> going straight from <paramref name="from"/> to
    /// <paramref name="to"/> (X, Z) runs into the circle (<see cref="ILevelSolid.StraightWayCircle"/>). Where one end is
    /// nearer to the circle than the body is wide, only that near counts: a player leaning against a column is reached from
    /// the side they stand on, and from there a body sliding along the column gets away. An end inside the circle: always.
    /// </summary>
    public bool Bars(Vector2 from, Vector2 to, float radius)
    {
        var way = to - from;
        var along = way.LengthSquared();
        var share = along > 0f ? Math.Clamp(Vector2.Dot(Centre - from, way) / along, 0f, 1f) : 0f;
        var nearest = Vector2.DistanceSquared(from + (way * share), Centre);
        var most = Radius + radius;
        if (nearest >= most * most)
        {
            return false;
        }

        var ends = MathF.Sqrt(MathF.Min(Vector2.DistanceSquared(from, Centre), Vector2.DistanceSquared(to, Centre)));
        return ends < Radius || MathF.Sqrt(nearest) < MathF.Min(most, ends) - Touch;
    }

    /// <summary>True if the circle of <paramref name="radius"/> around <paramref name="position"/> reaches into this one.</summary>
    public bool Overlaps(Vector3 position, float radius) =>
        Radius + radius - Vector2.Distance(new Vector2(position.X, position.Z), Centre) > CharacterCollision.Epsilon;

    /// <summary>
    /// True if the square of half-width <paramref name="halfWidth"/> around <paramref name="point"/> lies less than
    /// <paramref name="gap"/> from the circle (<see cref="ILevelSolid.Covers"/>).
    /// </summary>
    public bool Covers(Vector2 point, float halfWidth, float gap)
    {
        var nearest = Vector2.Clamp(Centre, point - new Vector2(halfWidth), point + new Vector2(halfWidth));
        return Vector2.Distance(nearest, Centre) < Radius + gap;
    }
}
