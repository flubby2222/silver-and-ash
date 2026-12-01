using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The textures of issue #891 as the game draws them: one bare hall per new texture (wall D, floors D and E, ceilings D,
/// E and F), the player looking at that surface, the others at variant A.
/// </summary>
internal static class TextureScenes
{
    public static PhotoScene[] All() =>
    [
        Scene("texture-wall-d", SurfaceKind.Wall, TextureVariant.D, "Wall D (ashlar blocks) on the far wall of a bare hall."),
        Scene("texture-floor-d", SurfaceKind.Floor, TextureVariant.D, "Floor D (square slabs) in front of the player."),
        Scene("texture-floor-e", SurfaceKind.Floor, TextureVariant.E, "Floor E (polygonal slabs) in front of the player."),
        Scene("texture-ceiling-d", SurfaceKind.Ceiling, TextureVariant.D, "Ceiling D (groin vault ribs) over the hall."),
        Scene("texture-ceiling-e", SurfaceKind.Ceiling, TextureVariant.E, "Ceiling E (long courses) over the hall."),
        Scene("texture-ceiling-f", SurfaceKind.Ceiling, TextureVariant.F, "Ceiling F (coffers) over the hall."),
    ];

    private static PhotoScene Scene(string name, SurfaceKind kind, TextureVariant variant, string what) =>
        new(name, what + " (issue #891)", studio => new PhotoSetup(studio.TextureHall(Look(kind, variant), kind)) { ShowsOnlyTheWorld = true });

    private static RoomLook Look(SurfaceKind kind, TextureVariant variant) => kind switch
    {
        SurfaceKind.Wall => new RoomLook(variant, TextureVariant.A, TextureVariant.A),
        SurfaceKind.Floor => new RoomLook(TextureVariant.A, variant, TextureVariant.A),
        _ => new RoomLook(TextureVariant.A, TextureVariant.A, variant),
    };
}
