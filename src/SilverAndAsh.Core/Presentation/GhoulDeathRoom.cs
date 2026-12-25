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

        var way = WayOut(level, placeAt(0).Translation, points);
        return new(way.X, 0f, way.Y);
    }

    /// <summary>
    /// The flat way that brings all <paramref name="points"/> out of the walls and of every solid of the level
    /// (<see cref="Level.Solids"/>), towards <paramref name="feet"/> - where the body stands, on its floor. A point over a
    /// solid or in its opening is free. It is pushed out of walls, columns and stairs; if a point then lies in another solid,
    /// or the feet would be pushed through one, <see cref="GhoulDeathPlace"/> looks for a place.
    /// </summary>
    public static Vector2 WayOut(Level level, Vector3 feet, IReadOnlyList<Vector3> points)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(points);
        return GhoulDeathPlace.Clear(level, feet, points, StoneWayOut.Pushed(level, new(feet.X, feet.Z), points));
    }

    // The same for points in runs (issue #1633): the crypt warden has too many to work all of them out.
    internal static Vector2 WayOut(Level level, Vector3 feet, PointRuns runs) =>
        GhoulDeathPlace.Clear(level, feet, runs, StoneWayOut.Pushed(level, new(feet.X, feet.Z), runs));
}
