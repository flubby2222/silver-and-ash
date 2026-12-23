using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Keeps a dying ghoul out of the walls (probe of issue #1264). The falls know nothing of the room: next to a wall, head and hands
/// would come to lie inside it. So the whole body is moved by one flat way out, worked out once at death from the fall as it will
/// be played, and taken over the first ticks - it then slides less far, or a little back. Only for the picture: the ghoul's own
/// place does not change. No randomness, no static state.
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

    /// <summary>How much of the way out is taken <paramref name="ticks"/> ticks after death, 0..1.</summary>
    public static float Share(float ticks)
    {
        var x = Math.Clamp(ticks / PushTicks, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>The flat way in metres that keeps <paramref name="fall"/> out of the walls, drawn with <paramref name="placeAt"/> (size, facing, place) in a tick.</summary>
    public static Vector3 WayOut(Level level, GhoulDeathPlay fall, Func<int, Matrix4x4> placeAt)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(fall);
        ArgumentNullException.ThrowIfNull(placeAt);
        var points = new List<Vector2>();
        var frames = new Matrix4x4[GhoulPose.Parts.Count];
        for (var tick = FreeFrom; tick < GhoulDeathTable.Samples; tick += Every)
        {
            fall.FramesAt(tick, frames);
            var place = placeAt(tick);
            for (var part = 0; part < frames.Length; part++)
            {
                var toWorld = frames[part] * place;
                var last = Vector2.Zero;
                for (var i = 0; i < fall.Points[part].Length; i++)
                {
                    var at = Vector3.Transform(fall.Points[part][i], toWorld);
                    var point = new Vector2(at.X, at.Z);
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

    /// <summary>For each of 16 directions the farthest point of a fall from <see cref="FreeFrom"/> on, on average over all keys.</summary>
    internal static Vector2[] Footprint(GhoulDeathTable.Sample[][] falls, bool strong)
    {
        var (pivots, points) = strong ? (GhoulDeathBody.StrongPivots, GhoulDeathBody.StrongPoints) : (GhoulDeathBody.OrdinaryPivots, GhoulDeathBody.OrdinaryPoints);
        var corners = new Vector2[16];
        foreach (var fall in falls)
        {
            var ground = new List<Vector2>();
            for (var tick = FreeFrom; tick < fall.Length; tick += Every)
            {
                var pose = GhoulDeathPlay.Pose(fall[tick], pivots);
                ground.AddRange(points.SelectMany((of, part) => of.Select(p => Vector3.Transform(p, pose[part]))).Select(p => new Vector2(p.X, p.Z)));
            }

            for (var i = 0; i < corners.Length; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / corners.Length);
                corners[i] += ground.MaxBy(p => Vector2.Dot(p, new(cos, sin))) / falls.Length;
            }
        }

        return corners;
    }

    /// <summary>The way that brings all <paramref name="points"/> (seen from above) out of the walls, columns and stairs, towards <paramref name="feet"/>.</summary>
    public static Vector2 WayOut(Level level, Vector2 feet, IReadOnlyList<Vector2> points)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(points);
        var way = Vector2.Zero;
        for (var round = 0; round < 8; round++)
        {
            var (deepest, step) = (0.0005f, Vector2.Zero);
            foreach (var point in points)
            {
                var out_ = OutOf(level, feet, point + way);
                if (out_.LengthSquared() > deepest * deepest)
                {
                    (deepest, step) = (out_.Length(), out_);
                }
            }

            if (step == Vector2.Zero)
            {
                break;
            }

            way += step + (Vector2.Normalize(step) * Margin);
        }

        return way;
    }

    // The shortest way out of the stone a point is in, on the side of the feet; zero when it is free.
    private static Vector2 OutOf(Level level, Vector2 feet, Vector2 point)
    {
        for (var i = 0; i < level.Columns.Count; i++)
        {
            if (Vector2.DistanceSquared(point, level.Columns[i].Centre) < Column.Radius * Column.Radius)
            {
                return OutOfRound(level.Columns[i].Centre, Column.Radius, feet, point);
            }
        }

        for (var i = 0; i < level.Stairs.Count; i++)
        {
            if (Vector2.DistanceSquared(point, level.Stairs[i].Centre) < StairsBody.Radius * StairsBody.Radius)
            {
                return OutOfRound(level.Stairs[i].Centre, StairsBody.Radius, feet, point);
            }
        }

        var (x, z) = Level.ToGrid(point.X, point.Y);
        if (!level[x, z].IsSolid)
        {
            return Vector2.Zero;
        }

        // The sides of the cell that face the feet; behind a side must be no further stone, or it leads nowhere.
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

    // Out of a column or a staircase: straight away from its middle on the side of the feet.
    private static Vector2 OutOfRound(Vector2 centre, float radius, Vector2 feet, Vector2 point)
    {
        var (off, away) = (point - centre, Vector2.Normalize(feet - centre));
        var along = Vector2.Dot(off, away);
        return away * (MathF.Sqrt((radius * radius) - off.LengthSquared() + (along * along)) - along);
    }
}
