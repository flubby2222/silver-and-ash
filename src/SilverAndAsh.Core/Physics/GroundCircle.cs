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

    /// <summary>
    /// The way straight away from the middle, on the side of <paramref name="towards"/>, that brings
    /// <paramref name="point"/> out of the circle; zero if it does not lie inside (<see cref="ILevelSolid.WayOut"/>).
    /// </summary>
    public Vector2 WayOut(Vector2 towards, Vector3 point)
    {
        if (!Contains(point))
        {
            return Vector2.Zero;
        }

        var (off, away) = (new Vector2(point.X, point.Z) - Centre, Vector2.Normalize(towards - Centre));
        var along = Vector2.Dot(off, away);
        return away * (MathF.Sqrt((Radius * Radius) - off.LengthSquared() + (along * along)) - along);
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
