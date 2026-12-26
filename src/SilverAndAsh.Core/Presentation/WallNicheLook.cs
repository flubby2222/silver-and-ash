using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The wall niche (issue #538, docs/design/formenlehre-gotik.md): a pointed niche set flat on a wall - a stepped frame of
/// stone in front of a dark back plate, with a sill. Pure decoration - no body, no collision, nothing it does to a step or
/// a shot. One model per size and wall variant, assets/models/wall_niche_{corridor,room}_{a,b,c}.glb, built by
/// tools/models/wall_niche.py on the real wall texture of its variant.
/// <para>
/// File space: origin in the middle of the niche on the floor, the wall's face at z = 0, the niche standing out toward
/// +z. The frame is <see cref="Width"/> wide, so it reaches a quarter metre into the cells on both sides along the wall.
/// The back plate shows the wall's texture darkened in the grid of the wall (one tile per metre), so it only lines up
/// where the niche's middle sits on a whole metre along the wall - <see cref="Place"/> puts it in the middle of a cell's
/// wall, which always is.
/// </para>
/// </summary>
public static class WallNicheLook
{
    /// <summary>The stepped frame of stone around the opening.</summary>
    public const string Frame = "frame";

    /// <summary>The dark plate in the opening, just in front of the wall.</summary>
    public const string BackPlate = "back_plate";

    /// <summary>The sill under the opening.</summary>
    public const string Sill = "sill";

    /// <summary>The width of the frame and the sill, in metres.</summary>
    public const float Width = WallNicheShape.Width;

    /// <summary>The height of the frame's apex above the floor, in metres.</summary>
    public const float Height = WallNicheShape.Height;

    // Size -> how far its model stands out. A new size is one more line here.
    private static readonly (WallNicheSize Size, float Depth)[] Depths =
    [
        (WallNicheSize.Corridor, 0.125f),
        (WallNicheSize.Room, 0.25f),
    ];

    private static readonly RigPart[] AllParts = [new(Frame, null), new(BackPlate, null), new(Sill, null)];

    /// <summary>The parts in the order of the rig: frame, back plate and sill, fixed.</summary>
    public static IReadOnlyList<RigPart> Parts => AllParts;

    /// <summary>The piece of wall with the pocket of a deep niche (issue #553), in place of the cell's wall face.</summary>
    public const string WallPiece = "wall";

    /// <summary>The stone shelf across the pocket of a deep niche with a shelf.</summary>
    public const string Shelf = "shelf";

    /// <summary>How far the pocket of a deep niche reaches into the wall, in metres (the human's verdict on issue #553).</summary>
    public const float PocketDepth = WallNicheShape.PocketDepth;

    /// <summary>The height of a deep niche's piece of wall - and of the hole it leaves in the wall face - in metres.</summary>
    public const float DeepHeight = WallNicheShape.DeepHeight;

    private static readonly RigPart[] DeepParts = [new(Frame, null), new(WallPiece, null), new(Sill, null)];
    private static readonly RigPart[] ShelfParts = [.. DeepParts, new(Shelf, null)];

    // Form -> file name (null: one per size, see FileName) and parts. A new form is one more line here and in WallNicheShape.
    private static readonly (WallNicheForm Form, string? File, RigPart[] Parts)[] Forms =
    [
        (WallNicheForm.Flat, null, AllParts),
        (WallNicheForm.Deep, "deep", DeepParts),
        (WallNicheForm.DeepWithShelf, "shelf", ShelfParts),
    ];

    /// <summary>The parts of a niche of <paramref name="form"/> in the order of its rig.</summary>
    public static IReadOnlyList<RigPart> PartsOf(WallNicheForm form) => FormOf(form).Parts;

    /// <summary>How far a niche of <paramref name="form"/> reaches into the wall, in metres: 0 for a flat niche.</summary>
    public static float SetIn(WallNicheForm form) => WallNicheShape.SetIn(form);

    /// <summary>
    /// The width along the wall and the height above the floor a niche of <paramref name="form"/> takes, in metres - what
    /// the picture has to keep in view.
    /// </summary>
    public static (float Width, float Height) Extent(WallNicheForm form) => WallNicheShape.Extent(form);

    /// <summary>
    /// The file of the niche of <paramref name="form"/> for <paramref name="variant"/>: a flat one per size
    /// (<see cref="FileName(WallNicheSize, TextureVariant)"/>), a deep one the same for both, e.g. wall_niche_shelf_b.glb.
    /// </summary>
    public static string FileName(WallNicheForm form, WallNicheSize size, TextureVariant variant)
    {
        var file = FormOf(form).File;
        if (file is null)
        {
            return FileName(size, variant);
        }

        CheckSizeAndVariant(size, variant);
        return $"wall_niche_{file}_{variant.ToString().ToLowerInvariant()}.glb";
    }

    /// <summary>The hole a niche leaves in the wall face (<see cref="WallNicheShape.Cutout"/>).</summary>
    public static WallCutout? Cutout(WallNicheForm form, int x, int z, RoomSide wall) => WallNicheShape.Cutout(form, x, z, wall);

    /// <summary>
    /// The hole <paramref name="niche"/> leaves in the wall face (<see cref="Cutout"/>) - in the cell in front of it, on
    /// the side of the wall behind it - or null for a flat niche.
    /// </summary>
    public static WallCutout? HoleOf(ExhibitWallNiche niche)
    {
        ArgumentNullException.ThrowIfNull(niche);
        var inFront = niche.Position + (niche.Facing * (Level.CellSize / 2f));
        var (x, z) = Level.ToGrid(inFront.X, inFront.Z);
        return Cutout(niche.Form, x, z, WallNicheShape.SideOf(niche.Facing));
    }

    /// <summary>
    /// <paramref name="level"/> as the picture draws it (issue #553): without the holes of the deep niches of
    /// <paramref name="niches"/> that are not <paramref name="drawn"/> - a deep niche without its model leaves the wall face
    /// closed instead of an open hole into the wall. The same level if every deep niche is drawn.
    /// </summary>
    public static Level WithoutHolesOfUndrawn(Level level, IEnumerable<ExhibitWallNiche> niches, Func<ExhibitWallNiche, bool> drawn)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(niches);
        ArgumentNullException.ThrowIfNull(drawn);
        var closed = niches
            .Where(niche => !drawn(niche))
            .Select(HoleOf)
            .OfType<WallCutout>()
            .ToHashSet();
        return closed.Count == 0 ? level : level.WithWallCutouts(level.WallCutouts.Where(hole => !closed.Contains(hole)));
    }

    private static (WallNicheForm Form, string? File, RigPart[] Parts) FormOf(WallNicheForm form)
    {
        foreach (var entry in Forms)
        {
            if (entry.Form == form)
            {
                return entry;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(form), form, null);
    }

    /// <summary>The size of niche for a clear height, or null if none is built for it (<see cref="WallNicheShape.SizeFor"/>).</summary>
    public static WallNicheSize? SizeFor(float clearHeight) => WallNicheShape.SizeFor(clearHeight);

    /// <summary>
    /// How far the model of a niche of <paramref name="size"/> stands out from the wall, in metres. Only the model has
    /// it: <see cref="Place"/> puts every niche on the wall's face whatever its depth, so a model set into the wall can
    /// replace it without changing the rule.
    /// </summary>
    public static float Depth(WallNicheSize size)
    {
        foreach (var (each, depth) in Depths)
        {
            if (each == size)
            {
                return depth;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(size), size, null);
    }

    /// <summary>The file of the niche of <paramref name="size"/> for <paramref name="variant"/>, e.g. wall_niche_room_b.glb.</summary>
    public static string FileName(WallNicheSize size, TextureVariant variant)
    {
        CheckSizeAndVariant(size, variant);
        return $"wall_niche_{size.ToString().ToLowerInvariant()}_{variant.ToString().ToLowerInvariant()}.glb";
    }

    // Throws for a size without a niche or a variant other than A, B and C.
    private static void CheckSizeAndVariant(WallNicheSize size, TextureVariant variant)
    {
        if (variant is not (TextureVariant.A or TextureVariant.B or TextureVariant.C or TextureVariant.D))
        {
            throw new ArgumentOutOfRangeException(nameof(variant), variant, null);
        }

        _ = Depth(size);
    }

    /// <summary>Where a niche stands and which size it takes (<see cref="WallNicheShape.Place"/>).</summary>
    /// <exception cref="ArgumentException">If no niche may stand there.</exception>
    public static (Vector3 Position, Vector3 Facing, WallNicheSize Size) Place(Level level, int x, int z, RoomSide wall) =>
        WallNicheShape.Place(level, x, z, wall);
}
