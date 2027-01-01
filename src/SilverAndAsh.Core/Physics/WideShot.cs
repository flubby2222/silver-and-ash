using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>Where a shot passes a body without meeting it: how far along its line it is nearest, and the point of the body nearest to it there.</summary>
public readonly record struct Graze(float Distance, Vector3 Point);

/// <summary>
/// A shot that is wider than a line (issue #1028), with one radius for bodies and one for the stone of the level: wide for
/// enemies, so a shot close beside one still counts, narrow for the level, so it does not catch on a corner.
/// </summary>
public static class WideShot
{
    // Lines along the rim of the shot, evenly round its middle.
    private const int RimLines = 8;

    // Halvings by thirds of the way to the nearest point: after them 80 m have shrunk below a millimetre.
    private const int Narrowings = 30;

    // Distance between two checked points of a short line, in metres: thinner than any bar or edge.
    private const float ShortStep = 0.01f;

    // A point on the skin of a body that touches stone counts as free of it up to here (metres).
    private const float SkinGap = 0.01f;

    /// <summary>
    /// Like <see cref="Raycast.AgainstLevel"/> for a shot of <paramref name="radius"/>: the first stone its middle or its rim
    /// meets. With radius 0 it is that ray. A part of the rim that starts behind or in stone does not count: a shot begins
    /// where its middle is free.
    /// </summary>
    public static RayHit? AgainstLevel(Level level, Vector3 origin, Vector3 direction, float maxDistance, float radius)
    {
        var nearest = Raycast.AgainstLevel(level, origin, direction, maxDistance);
        for (var line = 0; radius > 0f && line < RimLines; line++)
        {
            var start = origin + RimOffset(direction, radius, line);
            if (IsOpenClose(level, origin, start)
                && Raycast.AgainstLevel(level, start, direction, nearest?.Distance ?? maxDistance) is { } hit
                && (nearest is null || hit.Distance < nearest.Value.Distance))
            {
                nearest = hit;
            }
        }

        return nearest;
    }

    /// <summary>True if a ball of <paramref name="radius"/> round <paramref name="point"/>, flying in <paramref name="direction"/>, is in stone with its middle or its rim.</summary>
    public static bool IsInStone(Level level, Vector3 point, Vector3 direction, float radius)
    {
        if (LineOfSight.IsInsideGeometry(level, point))
        {
            return true;
        }

        for (var line = 0; radius > 0f && line < RimLines; line++)
        {
            if (LineOfSight.IsInsideGeometry(level, point + RimOffset(direction, radius, line)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Where the line from <paramref name="origin"/> in <paramref name="direction"/> (length 1) is nearest to
    /// <paramref name="body"/> within <paramref name="reach"/> metres, if that is no more than <paramref name="radius"/>
    /// metres from it; else null.
    /// </summary>
    public static Graze? Past(Vector3 origin, Vector3 direction, float reach, CylinderBody body, float radius)
    {
        if (radius <= 0f)
        {
            return null;
        }

        if (Vector3.Distance(origin, body.Position) > reach + body.Radius + body.Height + radius)
        {
            return null;
        }

        // The distance to a body without hollows falls up to one place along a line and rises after it.
        var from = 0f;
        var to = reach;
        for (var i = 0; i < Narrowings; i++)
        {
            var third = (to - from) / 3f;
            if (Gap(from + third) > Gap(to - third))
            {
                from += third;
            }
            else
            {
                to -= third;
            }
        }

        // The ends themselves are never reached by narrowing.
        var distance = (from + to) / 2f;
        distance = Gap(0f) <= Gap(distance) ? 0f : Gap(reach) < Gap(distance) ? reach : distance;
        return Gap(distance) <= radius ? new Graze(distance, NearestPoint(body, origin + (direction * distance))) : null;

        float Gap(float along)
        {
            var point = origin + (direction * along);
            return Vector3.Distance(point, NearestPoint(body, point));
        }
    }

    /// <summary>The point of <paramref name="body"/> nearest to <paramref name="point"/>: itself if it lies in the body.</summary>
    public static Vector3 NearestPoint(CylinderBody body, Vector3 point)
    {
        var flat = new Vector2(point.X - body.Position.X, point.Z - body.Position.Z);
        var length = flat.Length();
        if (length > body.Radius)
        {
            flat *= body.Radius / length;
        }

        return new Vector3(
            body.Position.X + flat.X, Math.Clamp(point.Y, body.Position.Y, body.Position.Y + body.Height), body.Position.Z + flat.Y);
    }

    /// <summary>True if an exact shot from <paramref name="from"/> would get to <paramref name="to"/>, a point on the skin of a body.</summary>
    public static bool IsOpen(Level level, Vector3 from, Vector3 to)
    {
        var way = to - from;
        var length = way.Length();
        return length <= SkinGap || Raycast.AgainstLevel(level, from, way / length, length - SkinGap) is null;
    }

    /// <summary>
    /// True if no stone lies between two points close to each other, <paramref name="from"/> included: checked so closely
    /// that no thin bar stands unseen between them.
    /// </summary>
    public static bool IsOpenClose(Level level, Vector3 from, Vector3 to)
    {
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(from, to) / ShortStep));
        for (var step = 0; step <= steps; step++)
        {
            if (LineOfSight.IsInsideGeometry(level, Vector3.Lerp(from, to, (float)step / steps)))
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 RimOffset(Vector3 direction, float radius, int line)
    {
        var helper = MathF.Abs(direction.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
        var side = Vector3.Normalize(Vector3.Cross(helper, direction));
        var up = Vector3.Normalize(Vector3.Cross(direction, side));
        var (sin, cos) = MathF.SinCos(2f * MathF.PI * line / RimLines);
        return ((side * cos) + (up * sin)) * radius;
    }
}
