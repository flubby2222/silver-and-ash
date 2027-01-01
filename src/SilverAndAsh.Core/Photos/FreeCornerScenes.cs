using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The HUD leaving a corner free for a camera (issue #1278): for every corner - and for today's HUD - once in a fight
/// with the minimap and a pickup message, once against Gorm, and for the recommended arrangements once with the card of
/// a piece of equipment. The free area is framed in the picture. Step 1 of the issue is a probe: where two arrangements
/// are sensible, both are here ("-b").
/// </summary>
internal static class FreeCornerScenes
{
    private static readonly (string Name, FreeCorner Free, string Words)[] Arrangements =
    [
        ("off", default, "no corner free, the HUD of today"),
        ("top-left", new(HudCorner.TopLeft), "top left free, the life and level group moved down under it"),
        ("top-left-b", new(HudCorner.TopLeft, Second: true), "top left free, the life and level group moved down above the minimap"),
        ("top-right", new(HudCorner.TopRight), "top right free, silver and keys moved down under it"),
        ("bottom-left", new(HudCorner.BottomLeft), "bottom left free, the minimap moved to the top right"),
        ("bottom-left-b", new(HudCorner.BottomLeft, Second: true), "bottom left free, the minimap moved up above it"),
        ("bottom-right", new(HudCorner.BottomRight), "bottom right free, the weapons moved to the middle above the stamina"),
        ("bottom-right-b", new(HudCorner.BottomRight, Second: true), "bottom right free, the weapons moved up above it"),
    ];

    // The arrangements recommended for step 2, each also with the card and the stats of a piece of equipment.
    private static readonly string[] WithCard = ["off", "top-left", "top-right", "bottom-left", "bottom-right-b"];

    public static PhotoScene[] All() =>
    [
        .. Arrangements.SelectMany(a => new[] { Fight(a.Name, a.Free, a.Words), Gorm(a.Name, a.Free, a.Words) }),
        .. Arrangements.Where(a => WithCard.Contains(a.Name)).Select(a => Card(a.Name, a.Free, a.Words)),
    ];

    private static PhotoScene Fight(string name, FreeCorner free, string words) => new(
        $"free-{name}-fight", $"The HUD in a fight with the minimap and a pickup message, {words} (issue #1278).",
        studio => new PhotoSetup(Busy(studio.InRoom(RoomKind.Combat)))
        {
            Ticks = 170,
            FreeCorner = free,
            MarksFreeCorner = true,
        });

    private static PhotoScene Gorm(string name, FreeCorner free, string words) => new(
        $"free-{name}-gorm", $"The HUD against Gorm with his bar and a pickup message, {words} (issue #1278).",
        studio => new PhotoSetup(Busy(PhotoScenes.QuarterOfGorm(studio.BeforeGorm(10f))))
        {
            Ticks = 120,
            StopWhen = world => world.IsBossFightOn,
            FreeCorner = free,
            MarksFreeCorner = true,
        });

    private static PhotoScene Card(string name, FreeCorner free, string words) => new(
        $"free-{name}-card", $"The HUD while looking at the rifle in the showroom, its card and the stats, {words} (issue #1278).",
        studio => new PhotoSetup(PhotoScenes.Equipped(PhotoScenes.BeforeEquipment(
            studio, piece => piece is WeaponPiece { Weapon: WeaponKind.Rifle })))
        {
            FreeCorner = free,
            MarksFreeCorner = true,
        });

    // Every display the HUD has at once: three weapons, consecrated rounds, a waiting level up, silver, keys, a quarter
    // of the life gone - and a key at the player's feet, taken on the first tick, for the message.
    private static GameWorld Busy(GameWorld world)
    {
        var player = PhotoScenes.Equipped(PhotoScenes.AllWeapons(world)).Player;
        player.Consecrate(60f);
        PhotoScenes.LevelUp(world);
        world.Drop(LootKind.Key, 1, player.Position);
        return world;
    }
}
