using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>
/// Where a point of the world lands in the small picture, for the rings of the roar (issue #1240): the camera's eye,
/// its looking direction, the vertical angle of view and the picture's size. Pure arithmetic, the same as the camera of
/// the game (up is the world's up, the picture is as wide as it is tall times <c>Width / Height</c>).
/// </summary>
internal readonly record struct RoarProjection(Vector3 Eye, Vector3 Forward, float FovDegrees, int Width, int Height)
{
    /// <summary>Picture pixels per metre at a distance of one metre straight ahead: half the height over the tangent of half the angle.</summary>
    public float PixelsPerUnit => Height / 2f / MathF.Tan(FovDegrees * MathF.PI / 360f);

    /// <summary>
    /// The point in picture pixels (x to the right, y from the top, pixel centres at .5) and its distance along the looking
    /// direction; null if it lies behind the eye.
    /// </summary>
    public (Vector2 Pixel, float Depth)? Project(Vector3 point)
    {
        var forward = Vector3.Normalize(Forward);
        var right = Vector3.Cross(forward, Vector3.UnitY);
        right = right.LengthSquared() < 1e-8f ? Vector3.UnitX : Vector3.Normalize(right);
        var up = Vector3.Cross(right, forward);
        var offset = point - Eye;
        var depth = Vector3.Dot(offset, forward);
        if (depth <= 0.05f)
        {
            return null;
        }

        var scale = PixelsPerUnit / depth;
        return (new Vector2((Width / 2f) + (Vector3.Dot(offset, right) * scale), (Height / 2f) - (Vector3.Dot(offset, up) * scale)), depth);
    }

    /// <summary>
    /// A ring as the picture pass needs it: the centre in pixels, the radius, the thickness (at least 4 pixels, as in the trial
    /// piece), or null if the mouth is behind the eye.
    /// </summary>
    public (Vector2 Centre, float Radius, int Thickness)? Pixels(RoarRing ring)
    {
        if (Project(ring.Mouth) is not var (centre, depth))
        {
            return null;
        }

        var scale = PixelsPerUnit / depth;
        return (centre, ring.Radius * scale, Math.Max(4, (int)MathF.Round(ring.Thickness * scale)));
    }
}
