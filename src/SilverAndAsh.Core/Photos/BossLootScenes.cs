using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Gorm's loot next to his body (issue #833): he is dead before the first tick, drops his loot on it and has fallen onto
/// his back when the picture is taken. The player stands in the boss room where the body and every piece are in view.
/// </summary>
internal static class BossLootScenes
{
    /// <summary>
    /// Ticks before a picture: Gorm's body has fallen onto its back (<see cref="GormCorpse.FallSeconds"/>) and has
    /// lain there for a moment.
    /// </summary>
    public static readonly int Fallen = SimulationClock.SecondsToTicks(GormCorpse.FallSeconds) + 18;

    /// <summary>How far the player of <c>gorm-loot-4m</c> stands from where Gorm died, in metres.</summary>
    public const float Near = 4f;

    public static PhotoScene[] All() =>
    [
        new("gorm-loot-4m", "Gorm dead on his back in his boss room, seen from 4 m, from his front and side: his piece of equipment, his blood vial and his silver lie next to the body, none of them under it (issue #833).",
            studio => new PhotoSetup(BesideGorm(studio, Near)) { Ticks = Fallen, ShowsOnlyTheWorld = true }),
        new("gorm-loot-8m", "The same from 8 m, from his other side: the loot is still seen next to the body (issue #833).",
            studio => new PhotoSetup(BesideGorm(studio, 8f, otherSide: true)) { Ticks = Fallen, ShowsOnlyTheWorld = true }),
    ];

    /// <summary>
    /// The boss room after the fight (<see cref="PhotoStudio.AfterGorm"/>), the player <paramref name="metres"/> from
    /// where Gorm died: 45° off his front, to his right (or his left for <paramref name="otherSide"/>), looking at the
    /// floor where his hips come to lie. If that place is no floor of the room, the other side is taken.
    /// </summary>
    public static GameWorld BesideGorm(PhotoStudio studio, float metres, bool otherSide = false)
    {
        var world = studio.AfterGorm(6f);
        var gorm = world.Gorm!;
        var right = new Vector3(-gorm.Facing.Z, 0f, gorm.Facing.X);
        var room = world.Rooms.First(state => state.Kind == RoomKind.Boss);
        var sides = otherSide ? new[] { -1f, 1f } : [1f, -1f];
        var places = sides.Select(side => gorm.Position + (Vector3.Normalize(gorm.Facing + (right * side)) * metres)).ToList();
        var place = places.FirstOrDefault(
            at => room.Cells.Contains(Level.ToGrid(at.X, at.Z)) && !world.Level.CellAt(at).IsSolid, places[0]);

        world.Player.PlaceAt(place with { Y = world.Level.CellAt(place).FloorHeight });
        PhotoStudio.Face(world.Player, gorm.Position - (gorm.Facing * (BodySizes.Gorm.Height / 4f)));
        return world;
    }
}
