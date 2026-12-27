namespace SilverAndAsh.Core.World;

/// <summary>
/// One of the textures a kind of surface has (issue #244). A is the first one; B and C were added later, D to F with
/// issue #891. Not every kind has all six: see <see cref="TextureVariants.Of"/>.
/// </summary>
public enum TextureVariant
{
    /// <summary>The first texture (e.g. catacomb_wall.png). Also what every surface falls back to.</summary>
    A,

    /// <summary>The second texture (e.g. catacomb_wall_b.png).</summary>
    B,

    /// <summary>The third texture (e.g. catacomb_wall_c.png). On the floor these are cobbles, which not every room may have.</summary>
    C,

    /// <summary>The fourth texture (catacomb_wall_d.png: ashlar; catacomb_floor_d.png: square slabs; catacomb_ceiling_d.png: groin vault ribs).</summary>
    D,

    /// <summary>The fifth texture (catacomb_floor_e.png: polygonal slabs; catacomb_ceiling_e.png: long vault courses).</summary>
    E,

    /// <summary>The sixth texture (catacomb_ceiling_f.png: coffers). Ceilings only.</summary>
    F,

    /// <summary>
    /// Bare earth instead of stone (earth_wall.png, issue #1416): the walls of a hole dug behind the masonry. Never rolled -
    /// only the fittings of a secret room ask for it - and no piece of masonry has a model in it.
    /// </summary>
    Earth,
}

/// <summary>The textures chosen for one room: one variant each for its walls, floor and ceiling.</summary>
public readonly record struct RoomLook(TextureVariant Wall, TextureVariant Floor, TextureVariant Ceiling)
{
    /// <summary>Variant A everywhere - the look of hand-made levels and of cells that belong to no room.</summary>
    public static RoomLook Plain => default;

    /// <summary>The variant of surfaces of kind <paramref name="kind"/>.</summary>
    public TextureVariant For(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Floor => Floor,
        SurfaceKind.Ceiling => Ceiling,
        SurfaceKind.Wall => Wall,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of surface."),
    };
}

/// <summary>Which variants there are for each kind of surface.</summary>
public static class TextureVariants
{
    private static readonly TextureVariant[] Walls = [TextureVariant.A, TextureVariant.B, TextureVariant.C, TextureVariant.D];
    private static readonly TextureVariant[] Floors = [.. Walls, TextureVariant.E];
    private static readonly TextureVariant[] Ceilings = [.. Floors, TextureVariant.F];

    /// <summary>The variants of stone for surfaces of kind <paramref name="kind"/>: walls A to D, floors A to E, ceilings A to F.</summary>
    public static IReadOnlyList<TextureVariant> Of(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Wall => Walls,
        SurfaceKind.Floor => Floors,
        SurfaceKind.Ceiling => Ceilings,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of surface."),
    };

    /// <summary>All variants with a texture for surfaces of kind <paramref name="kind"/>: those of stone and the earth.</summary>
    public static IReadOnlyList<TextureVariant> WithEarth(SurfaceKind kind) => [.. Of(kind), TextureVariant.Earth];
}
