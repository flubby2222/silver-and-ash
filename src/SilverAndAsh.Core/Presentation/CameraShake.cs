using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The one place where the setting "camera shake" scales the shake of the camera (issue #1329). Every source of shaking
/// (a hit, Gorm's roar, a stone that falls, a wall that breaks) hands in its turn at full strength; this adds them and
/// multiplies the sum with the setting once. A new source goes into the parameters of <see cref="Offset"/>, never gets a
/// scale of its own. At strength 0 the turn is exactly zero.
/// </summary>
public static class CameraShake
{
    /// <summary>
    /// The turn of the camera as (right, up) in radians: the sum of the shakes at full strength times
    /// <paramref name="strength"/>, the setting of the player, 0 to 1 (outside is clamped).
    /// </summary>
    public static Vector2 Offset(float strength, Vector2 hit, Vector2 roar, Vector2 groundQuake)
    {
        strength = Math.Clamp(strength, 0f, 1f);
        return strength <= 0f ? Vector2.Zero : (hit + roar + groundQuake) * strength;
    }

    /// <summary>
    /// The vertical field of view in degrees at <paramref name="strength"/>, the same setting: <paramref name="fieldOfView"/> made
    /// narrower or wider so that the middle of the picture is <paramref name="magnification"/> times as big (issue #1087). At
    /// strength 0 or without a zoom exactly <paramref name="fieldOfView"/>.
    /// </summary>
    public static float Zoom(float strength, float fieldOfView, float magnification)
    {
        var zoom = 1f + ((magnification - 1f) * Math.Clamp(strength, 0f, 1f));
        return zoom == 1f ? fieldOfView : 2f * MathF.Atan(MathF.Tan(fieldOfView * MathF.PI / 360f) / zoom) * 180f / MathF.PI;
    }
}
