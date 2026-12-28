using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Which bodies a swing of a melee weapon (blade, club ...) hits: everything inside a cone in front of the eyes -
/// <see cref="MeleeBalance.Range"/> long (from the eyes), <see cref="MeleeBalance.Angle"/> wide, up and
/// down as well as left and right - and not behind a wall. The cone's tip lies
/// <see cref="MeleeBalance.ConeStartBehind"/> behind the eyes, so close to you it is already wide.
/// </summary>
public static class MeleeStrike
{
    /// <summary>
    /// True if a swing from <paramref name="eye"/> in <paramref name="direction"/> (length 1) hits <paramref name="body"/> -
    /// with the reach and cone of <paramref name="blade"/> (the standard values if none is given).
    /// </summary>
    public static bool Hits(Level level, Vector3 eye, Vector3 direction, CylinderBody body, MeleeBalance? blade = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        blade ??= Balance.Default.Blade;

        var axisPoint = AxisPoint(eye, body);
        var toBody = axisPoint - eye;
        var distance = toBody.Length();

        // Nothing wholly behind the eyes: the cone's tip lies behind them, and with a far tip a wide-enough cone would reach
        // bodies at your back. A body lying entirely behind the plane through the eyes (square to the looking direction)
        // does not count; like the range check below, this counts the body's radius.
        var forward = Vector3.Normalize(direction);
        if (Vector3.Dot(toBody, forward) < -body.Radius)
        {
            return false;
        }

        // Range counts to the body's surface, not its middle.
        if (distance - body.Radius > blade.Range)
        {
            return false;
        }

        // Inside the cone: the angle between the looking direction and the direction to the body is at most
        // half the blade angle - in any direction, so up and down count as well as left and right. The angle is
        // measured from the cone's tip BEHIND the eyes: so the cone is already wide right in front of you.
        var tip = eye - forward * blade.ConeStartBehind;
        var fromTip = axisPoint - tip;
        if (fromTip.Length() > 0.0001f)
        {
            var cosine = Vector3.Dot(forward, Vector3.Normalize(fromTip));
            if (cosine < MathF.Cos(blade.Angle / 2f * MathF.PI / 180f))
            {
                return false;
            }
        }

        // No hits through walls: check the line from the eye to the body's surface.
        var surface = distance > body.Radius ? eye + toBody / distance * (distance - body.Radius) : eye;
        return LineOfSight.IsClearForShots(level, eye, surface);
    }

    /// <summary>
    /// The share of its damage a blow of <paramref name="values"/> from <paramref name="eye"/> does to
    /// <paramref name="body"/> at that distance (issue #1044, the whip): <see cref="MeleeBalance.NearDamage"/> up close,
    /// rising evenly to <see cref="MeleeBalance.FarDamage"/> at the end of the reach. The distance is the one the reach
    /// counts: from the eyes to the body's surface, in all three directions. A weapon with both at 1 does the same
    /// damage everywhere.
    /// </summary>
    public static float DistanceFactor(Vector3 eye, CylinderBody body, MeleeBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var surface = Vector3.Distance(eye, AxisPoint(eye, body)) - body.Radius;
        var share = Math.Clamp(surface / values.Range, 0f, 1f);
        return values.NearDamage + ((values.FarDamage - values.NearDamage) * share);
    }

    // The point of the body's middle line (its axis) that is closest to the eye: at eye height if the body is that
    // tall, otherwise its top or bottom end.
    private static Vector3 AxisPoint(Vector3 eye, CylinderBody body) =>
        body.Position with { Y = Math.Clamp(eye.Y, body.Position.Y, body.Position.Y + body.Height) };
}
