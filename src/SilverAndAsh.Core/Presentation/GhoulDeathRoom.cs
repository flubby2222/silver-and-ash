using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Keeps a dying ghoul out of the walls and of every solid of the level (issues #1264, #1501). The falls know nothing of the
/// room: next to a wall, head and hands would come to lie inside it. So the whole body is moved by one flat way out, worked out
/// once at death from the fall as it will be played, and taken over the first ticks - it then slides less far, or a little back.
/// Only for the picture: the ghoul's own place does not change. No randomness, no static state.
/// </summary>
public static class GhoulDeathRoom
{
    /// <summary>Over so many ticks the way out is taken.</summary>
    public const float PushTicks = 18f;

    // From here on the body has to be free; before that it is still on its way out.
    private const int FreeFrom = 16;

    // Every so many ticks of the fall are looked at.
    private const int Every = 3;

    // The body stays this far away from the stone, in metres.
    private const float Margin = 0.01f;

    // Where stone on two sides leaves no room, a free place for the whole body is looked for on rings this far apart
    // (metres), so many rings at most and so many places on each.
    private const float RingStep = 0.05f;
    private const int Rings = 60;
    private const int PlacesOnRing = 32;

    // The feet are moved to such a place only if nothing is in their straight way, tried so often (metres).
    private const float FootStep = 0.1f;

    /// <summary>How much of the way out is taken <paramref name="ticks"/> ticks after death, 0..1.</summary>
    public static float Share(float ticks)
    {
        var x = Math.Clamp(ticks / PushTicks, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>The flat way in metres that keeps <paramref name="fall"/> out of the stone, drawn with <paramref name="placeAt"/> (size, facing, place) in a tick.</summary>
    public static Vector3 WayOut(Level level, GhoulDeathPlay fall, Func<int, Matrix4x4> placeAt)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(fall);
        ArgumentNullException.ThrowIfNull(placeAt);
        var points = new List<Vector3>();
        var frames = new Matrix4x4[GhoulPose.Parts.Count];
        var floor = placeAt(0).M42;
        for (var tick = FreeFrom; tick < GhoulDeathTable.Samples; tick += Every)
        {
            fall.FramesAt(tick, frames);
            var place = placeAt(tick);
            for (var part = 0; part < frames.Length; part++)
            {
                var toWorld = frames[part] * place;
                var last = Vector3.Zero;
                for (var i = 0; i < fall.Points[part].Length; i++)
                {
                    var point = Vector3.Transform(fall.Points[part][i], toWorld);

                    // A corner a little under the floor is in the stone as one on it.
                    point.Y = MathF.Max(point.Y, floor);
                    points.Add(point);

                    // Also half way between two corners: a corner of the wall or a column can stick in between them.
                    if (i > 0)
                    {
                        points.Add((point + last) / 2f);
                    }

                    last = point;
                }
            }
        }

        var way = WayOut(level, new(placeAt(0).M41, placeAt(0).M43), points);
        return new(way.X, 0f, way.Y);
    }

    /// <summary>
    /// The flat way that brings all <paramref name="points"/> out of the walls and of every solid of the level
    /// (<see cref="Level.Solids"/>), towards <paramref name="feet"/>. A point over a solid or in its opening is free.
    /// Between the two sides of an opening narrower than the body - a boss portal - pushing out of one leads into the
    /// other: then it is the shortest way to a place where all of them are free.
    /// </summary>
    public static Vector2 WayOut(Level level, Vector2 feet, IReadOnlyList<Vector3> points)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(points);
        var way = Vector2.Zero;
        for (var round = 0; round < 8; round++)
        {
            var (deepest, step) = (0.0005f, Vector2.Zero);
            foreach (var point in points)
            {
                var needed = OutOf(level, feet, point + new Vector3(way.X, 0f, way.Y));
                if (needed.LengthSquared() > deepest * deepest)
                {
                    (deepest, step) = (needed.Length(), needed);
                }
            }

            if (step == Vector2.Zero)
            {
                return way;
            }

            way += step + (Vector2.Normalize(step) * Margin);
        }

        // Only for a solid with an opening: at walls, columns and stairs the way stays as the pushes left it.
        return IsAtOpenSolid(level, points, way) ? FreePlace(level, feet, points) ?? way : way;
    }

    // Whether a point lies, where it falls or pushed by way, in a solid that does not stop at every height alike: one that is
    // open somewhere.
    private static bool IsAtOpenSolid(Level level, IReadOnlyList<Vector3> points, Vector2 way) =>
        level.Solids.Any(solid => !solid.StopsAtEveryHeight
            && points.Any(point => solid.Contains(point) || solid.Contains(point + new Vector3(way.X, 0f, way.Y))));

    // The shortest way that frees all points and leads the feet through no stone; null if there is none near.
    private static Vector2? FreePlace(Level level, Vector2 feet, IReadOnlyList<Vector3> points)
    {
        var floor = points.Min(point => point.Y);
        var blocked = 0;
        for (var ring = 1; ring <= Rings; ring++)
        {
            for (var place = 0; place < PlacesOnRing; place++)
            {
                var (sin, cos) = MathF.SinCos(place * MathF.Tau / PlacesOnRing);
                var way = new Vector2(cos, sin) * (ring * RingStep);
                if (AreFree(level, points, way, ref blocked) && LeadsFree(level, feet, floor, way))
                {
                    return way;
                }
            }
        }

        return null;
    }

    // Whether no point is in the stone when moved by way. The point found there last is looked at first: it rules out most ways.
    private static bool AreFree(Level level, IReadOnlyList<Vector3> points, Vector2 way, ref int blocked)
    {
        var move = new Vector3(way.X, 0f, way.Y);
        if (IsStone(level, points[blocked] + move))
        {
            return false;
        }

        for (var i = 0; i < points.Count; i++)
        {
            if (IsStone(level, points[i] + move))
            {
                blocked = i;
                return false;
            }
        }

        return true;
    }

    private static bool LeadsFree(Level level, Vector2 feet, float floor, Vector2 way)
    {
        var steps = (int)MathF.Ceiling(way.Length() / FootStep);
        for (var step = 1; step <= steps; step++)
        {
            var at = feet + (way * ((float)step / steps));
            if (IsStone(level, new(at.X, floor, at.Y)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsStone(Level level, Vector3 point)
    {
        var (x, z) = Level.ToGrid(point.X, point.Z);
        if (level[x, z].IsSolid)
        {
            return true;
        }

        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].Contains(point))
            {
                return true;
            }
        }

        return false;
    }

    // The shortest way out of the stone a point is in, on the side of the feet; zero when it is free. The walls come first:
    // what stands in the cells of a wall - the jambs behind a closed boss door - is behind its face.
    private static Vector2 OutOf(Level level, Vector2 feet, Vector3 point)
    {
        var (x, z) = Level.ToGrid(point.X, point.Z);
        if (level[x, z].IsSolid)
        {
            return OutOfWall(level, feet, new(point.X, point.Z), x, z);
        }

        for (var i = 0; i < level.Solids.Count; i++)
        {
            var way = level.Solids[i].WayOut(feet, point);
            if (way != Vector2.Zero)
            {
                return way;
            }
        }

        return Vector2.Zero;
    }

    // Out of the wall cell (x, z): through the sides of the cell that face the feet; behind a side must be no further stone,
    // or it leads nowhere.
    private static Vector2 OutOfWall(Level level, Vector2 feet, Vector2 point, int x, int z)
    {
        var (sideX, sideZ) = (Side(feet.X, x), Side(feet.Y, z));
        var (freeX, freeZ) = (sideX != 0 && !level[x + sideX, z].IsSolid, sideZ != 0 && !level[x, z + sideZ].IsSolid);
        var (wayX, wayZ) = (Way(point.X, x, sideX), Way(point.Y, z, sideZ));
        return (freeX, freeZ) switch
        {
            (true, true) => MathF.Abs(wayX) < MathF.Abs(wayZ) ? new(wayX, 0f) : new(0f, wayZ),
            (true, false) => new(wayX, 0f),
            (false, true) => new(0f, wayZ),
            _ => new(wayX, wayZ),
        };

        static int Side(float foot, int cell) => foot <= cell * Level.CellSize ? -1 : foot >= (cell + 1) * Level.CellSize ? 1 : 0;

        static float Way(float at, int cell, int side) => side == 0 ? 0f : ((cell + (side > 0 ? 1 : 0)) * Level.CellSize) - at;
    }
}
