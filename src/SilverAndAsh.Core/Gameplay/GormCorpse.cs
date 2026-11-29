using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Gorm's dead body (issue #833): he falls onto his back and stays there for the rest of the level. How he falls is
/// what his views draw; the floor he covers then is what his loot has to keep clear of
/// (<see cref="BossLootPlacement"/>). Pure geometry from his body's size - no state, no random numbers.
/// </summary>
public static class GormCorpse
{
    /// <summary>How far he tips back from standing, in radians - not quite flat, his shoulders hold him up.</summary>
    public const float FallAngle = 1.45f;

    /// <summary>How far his feet's end of the body rises while he tips, in metres - so his back lies on the floor, not in it.</summary>
    public const float Lift = 0.45f;

    /// <summary>How long he takes to fall, in seconds.</summary>
    public const float FallSeconds = 1.2f;

    /// <summary>
    /// How far the floor he covers reaches behind where he stood, in metres: his height tipped back by
    /// <see cref="FallAngle"/>, plus what of his body's radius then still points backwards.
    /// </summary>
    public static float Behind =>
        (BodySizes.Gorm.Height * MathF.Sin(FallAngle)) + (BodySizes.Gorm.Radius * MathF.Cos(FallAngle));

    /// <summary>
    /// How far it reaches in front of where he stood, in metres: what of his body's radius still points forwards when he
    /// lies - his soles.
    /// </summary>
    public static float InFront => BodySizes.Gorm.Radius * MathF.Cos(FallAngle);

    /// <summary>How far it reaches to each side of him, in metres: his body's radius.</summary>
    public const float HalfWidth = BodySizes.Gorm.Radius;

    /// <summary>How far he has fallen (0 standing .. 1 on his back) after the share <paramref name="time"/> of <see cref="FallSeconds"/>: fast at first, then settling.</summary>
    public static float Eased(float time) => 1f - ((1f - time) * (1f - time));

    /// <summary>
    /// True if a piece at <paramref name="place"/> that reaches <paramref name="reach"/> metres from its middle (a round
    /// one its radius, a square one as far as its corners) lies on the floor his body covers: the rectangle from
    /// <see cref="InFront"/> before to <see cref="Behind"/> behind where he stood (<paramref name="position"/>, looking
    /// along <paramref name="facing"/>), <see cref="HalfWidth"/> to each side. Touching the edge is not covered.
    /// </summary>
    public static bool Covers(Vector3 position, Vector3 facing, Vector3 place, float reach)
    {
        var forward = new Vector2(facing.X, facing.Z);
        if (forward.LengthSquared() < 1e-6f)
        {
            return false;
        }

        forward = Vector2.Normalize(forward);
        var offset = new Vector2(place.X - position.X, place.Z - position.Z);
        var along = Vector2.Dot(offset, forward);
        var across = (offset.X * forward.Y) - (offset.Y * forward.X);

        // The nearest point of the rectangle to the place; covered if it is closer than the piece reaches.
        var nearest = new Vector2(Math.Clamp(along, -Behind, InFront), Math.Clamp(across, -HalfWidth, HalfWidth));
        return Vector2.Distance(nearest, new Vector2(along, across)) < reach - 1e-4f;
    }
}
