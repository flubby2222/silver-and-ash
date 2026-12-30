using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the picture draws otherwise than the flat stone Core's shots end on: the doors, and the wall pieces with their
/// holes in the walls of <see cref="Level"/>. The two <c>Drawn…</c> functions give the triangles of one of them; they are
/// asked only for a hit near it.
/// </summary>
public sealed record DrawnWorld(
    IReadOnlyList<Door> Doors,
    Func<Door, DrawnSurface> DrawnDoor,
    Level? Level = null,
    IReadOnlyList<WallTile>? Tiles = null,
    Func<WallTile, DrawnSurface>? DrawnTile = null);

/// <summary>
/// Where the mark of a shot goes (issues #1569, #1629): along the flight of the shot onto what is drawn there - at a door
/// (<see cref="DoorMarks"/>) or at a wall piece (<see cref="WallTileMarks"/>). Every other hit stays as Core says. Only
/// the picture: nothing here changes what a shot hits.
/// </summary>
public static class ShotMarks
{
    /// <summary>Where the mark of <paramref name="impact"/> goes, or null for none.</summary>
    public static MarkPlace? Place(BulletImpact impact, DrawnWorld world)
    {
        ArgumentNullException.ThrowIfNull(impact);
        ArgumentNullException.ThrowIfNull(world);
        if (IsInOpenCeiling(impact, world.Level))
        {
            return null;
        }

        if (WallTileMarks.InHole(impact, world, out var inHole))
        {
            return inHole;
        }

        var place = DoorMarks.Place(impact, world.Doors, world.DrawnDoor);
        return place is not null && place.Point == impact.Point ? WallTileMarks.BeforeHit(impact, world) ?? place : place;
    }

    // Over the place of the staircase Core's ceiling is as flat as everywhere, but the picture has a hole there (issue #1813):
    // a mark or a knife would hang in the air.
    private static bool IsInOpenCeiling(BulletImpact impact, Level? level) =>
        impact.Normal.Y < -0.9f && level?.StairsPlace is { } stairs
        && Stairs.CellsAt(stairs).Contains(Level.ToGrid(impact.Point.X, impact.Point.Z));
}
