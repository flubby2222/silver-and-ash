using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The marks of hits at the wall pieces (issue #1629). For Core the wall behind a piece is flat; the picture leaves a
/// hole there and sets a model with a niche into it, and some of its stone stands out into the room. As at a door
/// (<see cref="DoorMarks"/>) the mark goes along the flight of the shot onto the drawn triangles. No measures of any piece
/// in here: only the hole Core names and the triangles of what is drawn. A piece that is not drawn changes nothing.
/// </summary>
public static class WallTileMarks
{
    /// <summary>How far above or below the mark the drawn stone of a piece may lie and still carry a part of it, in metres.</summary>
    public const float SupportReach = 0.02f;

    // The longest way searched on either side of a hit: more than across a field of wall.
    private const float LongestWay = 2f * Level.CellSize;
    private const float Tolerance = 0.005f;

    /// <summary>
    /// Whether <paramref name="impact"/> is on the wall face the picture leaves out for a piece. Then
    /// <paramref name="place"/> is where the shot meets the piece, or null if it passes through a gap of it.
    /// </summary>
    internal static bool InHole(BulletImpact impact, DrawnWorld world, out MarkPlace? place)
    {
        place = null;
        foreach (var (tile, origin, facing) in Near(impact.Point, world))
        {
            var from = impact.Point - origin;
            var onTheHole = MathF.Abs(Vector3.Dot(from, facing)) < Tolerance
                && Vector3.Dot(impact.Normal, facing) > 0.9f
                && MathF.Abs(Vector3.Dot(from, Across(facing))) <= (Level.CellSize / 2f) + Tolerance
                && from.Y >= tile.Shape.Bottom - Tolerance
                && from.Y <= tile.Shape.Top + Tolerance;
            if (!onTheHole || world.DrawnTile!(tile) is not { IsEmpty: false } drawn)
            {
                continue;
            }

            var flight = Flight(impact);
            var back = DoorMarks.NotBehindTheShooter(impact, Outside(drawn.FarthestAlong(origin, facing), flight, facing));
            var start = impact.Point - (flight * back);
            if (drawn.Cast(start, flight, back + LongestWay) is { } hit)
            {
                place = new MarkPlace(start + (flight * hit.Distance), hit.Normal, drawn, supportReach: SupportReach);
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Stone of a piece that stands out of the wall before the place Core's shot ended - rubble over the floor, a
    /// gargoyle, the frame beside a corner: the mark on it, or null if nothing stands there.
    /// </summary>
    internal static MarkPlace? BeforeHit(BulletImpact impact, DrawnWorld world)
    {
        MarkPlace? first = null;
        var earliest = 0f;
        foreach (var (tile, origin, facing) in Near(impact.Point, world))
        {
            if (world.DrawnTile!(tile) is not { IsEmpty: false } drawn)
            {
                continue;
            }

            var flight = Flight(impact);
            var deep = Vector3.Dot(impact.Point - origin, facing);
            var back = DoorMarks.NotBehindTheShooter(impact, Outside(drawn.FarthestAlong(origin, facing) - deep, flight, facing));
            var start = impact.Point - (flight * back);
            if (back > Tolerance && drawn.Cast(start, flight, back - Tolerance) is { } hit && hit.Distance - back < earliest)
            {
                earliest = hit.Distance - back;
                first = new MarkPlace(start + (flight * hit.Distance), hit.Normal, drawn, supportReach: SupportReach);
            }
        }

        return first;
    }

    // The pieces a hit at `point` could belong to: those of the walls within a field of it.
    private static IEnumerable<(WallTile Tile, Vector3 Origin, Vector3 Facing)> Near(Vector3 point, DrawnWorld world)
    {
        if (world.Level is not { } level || world.Tiles is null || world.DrawnTile is null)
        {
            yield break;
        }

        foreach (var tile in world.Tiles)
        {
            var (origin, facing) = WallTileLook.Place(level, tile);
            var from = point - origin;
            if (Vector3.Dot(from, facing) >= -Tolerance
                && Vector3.Dot(from, facing) <= Level.CellSize / 2f
                && MathF.Abs(Vector3.Dot(from, Across(facing))) <= Level.CellSize
                && from.Y >= -Tolerance)
            {
                yield return (tile, origin, facing);
            }
        }
    }

    // How far back along the shot it was `out` metres farther from the wall: before that there is nothing of the piece.
    private static float Outside(float @out, Vector3 flight, Vector3 facing) =>
        Math.Clamp(@out / MathF.Max(MathF.Abs(Vector3.Dot(flight, facing)), 0.001f), 0f, LongestWay);

    private static Vector3 Flight(BulletImpact impact) =>
        Vector3.Normalize(impact.Direction == Vector3.Zero ? -impact.Normal : impact.Direction);

    private static Vector3 Across(Vector3 facing) => new(facing.Z, 0f, -facing.X);
}
