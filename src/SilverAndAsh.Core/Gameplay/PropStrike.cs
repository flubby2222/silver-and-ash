using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Which props a swing of a melee weapon reaches (issue #1443). A prop is low and may be wide, so the rule for bodies
/// (<see cref="MeleeStrike"/>) does not fit: a blow reaches a prop it is aimed at, or whose nearest point lies in its
/// cone - and nothing may stand in front of the spot.
/// </summary>
public static class PropStrike
{
    // The line of sight ends this far in front of the spot: the prop itself must not hide its own surface.
    private const float SurfaceGap = 0.02f;

    // Two props stand on each other if the foot of one is this close to the top of the other.
    private const float Touching = 0.01f;

    /// <summary>
    /// True if a swing of <paramref name="blade"/> from <paramref name="eye"/> in <paramref name="direction"/> reaches
    /// <paramref name="prop"/> in <paramref name="level"/>; <paramref name="spot"/> is where it lands. Never one that lets
    /// bodies and blows past: a hanging chain, an iron ball (issue #1475) and the candle group (issue #1544).
    /// </summary>
    public static bool Reaches(Level level, Vector3 eye, Vector3 direction, Prop prop, MeleeBalance blade, out Vector3 spot)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(prop);
        ArgumentNullException.ThrowIfNull(blade);
        spot = default;
        if (!prop.Kind.BlocksWay)
        {
            return false;
        }

        var forward = Vector3.Normalize(direction);
        if (AimedAt(eye, forward, prop) is { } aimed && aimed <= blade.Range)
        {
            spot = eye + (forward * aimed);
        }
        else
        {
            spot = Nearest(prop, eye);
            if (!IsInCone(eye, forward, spot, blade))
            {
                return false;
            }
        }

        var way = spot - eye;
        var length = way.Length();
        return length <= SurfaceGap || LineOfSight.IsClearForBlows(level, eye, spot - (way / length * SurfaceGap));
    }

    /// <summary>How far along the line of sight (length 1) it enters the prop's body, or null if it misses.</summary>
    public static float? AimedAt(Vector3 eye, Vector3 forward, Prop prop)
    {
        ArgumentNullException.ThrowIfNull(prop);
        if (prop.Kind.Body.IsRound)
        {
            var foot = new Vector3(prop.Centre.X, prop.Foot, prop.Centre.Y);
            return Raycast.AgainstCylinder(eye, forward, new CylinderBody(foot, prop.Kind.Body.HalfSize.X, prop.Kind.Body.Height));
        }

        var ground = prop.Ground;
        return Raycast.AgainstBox(
            eye, forward, new Vector3(ground.Min.X, prop.Foot, ground.Min.Y), new Vector3(ground.Max.X, prop.Top, ground.Max.Y));
    }

    /// <summary>The point of the prop's body closest to <paramref name="point"/>.</summary>
    public static Vector3 Nearest(Prop prop, Vector3 point)
    {
        ArgumentNullException.ThrowIfNull(prop);
        var height = Math.Clamp(point.Y, prop.Foot, prop.Top);
        var flat = new Vector2(point.X, point.Z);
        if (prop.Kind.Body.IsRound)
        {
            var offset = flat - prop.Centre;
            var radius = prop.Kind.Body.HalfSize.X;
            var near = offset.Length() > radius ? prop.Centre + (Vector2.Normalize(offset) * radius) : flat;
            return new Vector3(near.X, height, near.Y);
        }

        var clamped = Vector2.Clamp(flat, prop.Ground.Min, prop.Ground.Max);
        return new Vector3(clamped.X, height, clamped.Y);
    }

    /// <summary>True if <paramref name="upper"/> stands on <paramref name="lower"/>.</summary>
    public static bool RestsOn(Prop upper, Prop lower)
    {
        ArgumentNullException.ThrowIfNull(upper);
        ArgumentNullException.ThrowIfNull(lower);
        return MathF.Abs(upper.Foot - lower.Top) < Touching && Overlap(upper.Ground, lower.Ground);
    }

    /// <summary>True if the two rectangles share more than an edge.</summary>
    public static bool Overlap(GroundBox a, GroundBox b) =>
        a.Max.X > b.Min.X && b.Max.X > a.Min.X && a.Max.Y > b.Min.Y && b.Max.Y > a.Min.Y;

    // The cone of MeleeStrike: within reach of the eyes, not behind them, within the angle seen from its tip behind them.
    private static bool IsInCone(Vector3 eye, Vector3 forward, Vector3 spot, MeleeBalance blade)
    {
        var to = spot - eye;
        if (to.Length() > blade.Range || Vector3.Dot(to, forward) < 0f)
        {
            return false;
        }

        var fromTip = spot - (eye - (forward * blade.ConeStartBehind));
        return fromTip.Length() <= 0.0001f
            || Vector3.Dot(forward, Vector3.Normalize(fromTip)) >= MathF.Cos(blade.Angle / 2f * MathF.PI / 180f);
    }
}
