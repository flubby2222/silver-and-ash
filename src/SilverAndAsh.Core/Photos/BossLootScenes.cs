using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Gorm's loot next to his body (issues #833 and #1530): he is dead before the first tick, drops his loot on it and has
/// fallen onto his face when the picture is taken. The player stands in the boss room where the body and every piece are in view.
/// </summary>
internal static class BossLootScenes
{
    /// <summary>
    /// Ticks before a picture: Gorm's body has fallen onto its face (<see cref="GormCorpse.FallSeconds"/>) and has
    /// lain there for a moment.
    /// </summary>
    public static readonly int Fallen = SimulationClock.SecondsToTicks(GormCorpse.FallSeconds) + 18;

    /// <summary>How far the player of <c>gorm-loot-4m</c> stands from where Gorm died, in metres.</summary>
    public const float Near = 4f;

    public static PhotoScene[] All() =>
    [
        new("gorm-loot-4m", "Gorm dead on his face in his boss room, seen from 4 m, from behind him: his piece of equipment, his blood vial and his silver lie next to the body, none of them under it (issues #833, #1530).",
            studio => new PhotoSetup(BesideGorm(studio, Near)) { Ticks = Fallen, ShowsOnlyTheWorld = true }),
        new("gorm-loot-8m", "The same from 8 m, from behind him and his left: the loot is still seen next to the body (issue #833).",
            studio => new PhotoSetup(BesideGorm(studio, 8f, toHisRight: -1f)) { Ticks = Fallen, ShowsOnlyTheWorld = true }),
        new("gorm-loot-before", "The same from before him, at eye height 3 m beyond his body: equipment, silver and blood vial are seen past it, none of them hidden by it (issue #1530).",
            studio => new PhotoSetup(BeforeHisBody(studio, 3f)) { Ticks = Fallen, ShowsOnlyTheWorld = true }),
    ];

    // In a cleared room silver flies to the player after a moment (issue #1041): for these pictures it stays where it fell.
    private static Balance KeepsItsSilver(PhotoStudio studio) =>
        studio.Balance with { Silver = studio.Balance.Silver with { CollectDelay = 60f } };

    /// <summary>
    /// The boss room after the fight (<see cref="PhotoStudio.AfterGorm"/>), the player <paramref name="metres"/> beyond
    /// the body where it comes to lie, straight before it, looking down at the place where Gorm stood. Silver stays where
    /// it fell.
    /// </summary>
    public static GameWorld BeforeHisBody(PhotoStudio studio, float metres)
    {
        var world = studio.AfterGorm(6f, KeepsItsSilver(studio));
        var gorm = world.Gorm!;
        var lies = gorm.Position + GormCorpse.Slide(world.Level, null, gorm.Position, gorm.Facing);
        var place = lies + (gorm.Facing * (GormCorpse.Length + metres));

        world.Player.PlaceAt(place with { Y = world.Level.CellAt(place).FloorHeight });
        PhotoStudio.Face(world.Player, lies);
        return world;
    }

    /// <summary>
    /// The boss room after the fight (<see cref="PhotoStudio.AfterGorm"/>), the player <paramref name="metres"/> from
    /// where Gorm died, behind him - he lies forward, away from the player - and <paramref name="toHisRight"/> metres to
    /// his right for each metre behind (negative: left), looking at the floor where he stood, between the pieces. If that
    /// place is no floor of the room, the mirrored one is taken. Silver stays where it fell, as in
    /// <see cref="BeforeHisBody"/>.
    /// </summary>
    public static GameWorld BesideGorm(PhotoStudio studio, float metres, float toHisRight = 0f)
    {
        var world = studio.AfterGorm(6f, KeepsItsSilver(studio));
        var gorm = world.Gorm!;
        var right = new Vector3(-gorm.Facing.Z, 0f, gorm.Facing.X);
        var room = world.Rooms.First(state => state.Kind == RoomKind.Boss);
        float[] sides = [toHisRight, -toHisRight];
        var places = sides.Select(side => gorm.Position + (Vector3.Normalize((right * side) - gorm.Facing) * metres)).ToList();
        var place = places.FirstOrDefault(
            at => room.Cells.Contains(Level.ToGrid(at.X, at.Z)) && !world.Level.CellAt(at).IsSolid, places[0]);

        world.Player.PlaceAt(place with { Y = world.Level.CellAt(place).FloorHeight });
        PhotoStudio.Face(world.Player, gorm.Position);
        return world;
    }
}
