using System.Collections.Frozen;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How an item lies as loot (issue #1349): the file and the one part of its model, and how many degrees it is tipped
/// round the x axis of the file before it lies (0: as the file stands it).
/// </summary>
public readonly record struct ItemLie(string File, string Part, float TiltDegrees);

/// <summary>
/// The items that lie on the floor as their own model instead of a box (issue #1349), one table entry per
/// <see cref="ItemKind"/>. The models are the eight of issue #1345 and the spool of the Red Thread (issue #1830;
/// <c>assets/models/item_*.glb</c>); they lie at the
/// size they were built in - as the effect designer's trial sheet of issue #1345 shows them and the human accepted -
/// centred on the upright through the piece's origin, their lowest point <see cref="Lowest"/> above the floor. Turning,
/// bobbing, tier colour, glow on the floor and sparks are the same as for every piece of loot (<see cref="LootShimmer"/>,
/// <see cref="TierLooks"/>); the game only loads and draws. An item missing here, or whose file does not load, lies as
/// the box it was before.
/// </summary>
public static class ItemLoot
{
    /// <summary>
    /// The lowest point of a lying item floats this high above the floor, in metres (without the bobbing): the height of
    /// the trial sheet, and above three times <see cref="LootShimmer.Bob"/>, so it never dips into the floor or its glow.
    /// </summary>
    public const float Lowest = 0.16f;

    private static readonly FrozenDictionary<ItemKind, ItemLie> Lies = new Dictionary<ItemKind, ItemLie>
    {
        [ItemKind.HuntersBoots] = new("item_hunters_boots.glb", "boots", 0f),
        [ItemKind.IronFlask] = new("item_iron_flask.glb", "flask", 0f),
        [ItemKind.SilverRosary] = new("item_silver_rosary.glb", "rosary", 0f),
        [ItemKind.QuickdrawHolster] = new("item_quickdraw_holster.glb", "holster", 0f),
        [ItemKind.BladeParry] = new("item_parry_shield.glb", "shieldB", 0f),
        [ItemKind.HuntersEye] = new("item_hunters_eye.glb", "eye", 0f),
        [ItemKind.Leech] = new("item_leech.glb", "leech", 0f),
        [ItemKind.AshenHeart] = new("item_ashen_heart.glb", "heart", 0f),
        [ItemKind.RedThread] = new("item_red_thread.glb", "spool", 0f),
    }.ToFrozenDictionary();

    /// <summary>The items that lie as their model.</summary>
    public static IEnumerable<ItemKind> WithModel => Lies.Keys;

    /// <summary>How <paramref name="kind"/> lies, or null if it lies as a box.</summary>
    public static ItemLie? LieOf(ItemKind kind) => Lies.TryGetValue(kind, out var lie) ? lie : null;

    /// <summary>
    /// Where the model of <paramref name="kind"/> stands in the piece: the file's own space to the piece's space (row
    /// vectors; origin on the floor below the piece, y up). Tipped as the table says, centred on the upright, its lowest
    /// corner at <see cref="Lowest"/>.
    /// </summary>
    /// <param name="kind">An item of <see cref="WithModel"/>.</param>
    /// <param name="corners">The corners of the model in the file's own space (pivot included).</param>
    public static Matrix4x4 Frame(ItemKind kind, IReadOnlyCollection<Vector3> corners)
    {
        ArgumentNullException.ThrowIfNull(corners);
        if (LieOf(kind) is not { } lie)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "This item has no model lying as loot.");
        }

        if (corners.Count == 0)
        {
            throw new ArgumentException("A lying model needs at least one corner.", nameof(corners));
        }

        var tilt = Matrix4x4.CreateRotationX(lie.TiltDegrees * MathF.PI / 180f);
        var tipped = corners.Select(corner => Vector3.Transform(corner, tilt)).ToList();
        var min = tipped.Aggregate(Vector3.Min);
        var max = tipped.Aggregate(Vector3.Max);
        return tilt * Matrix4x4.CreateTranslation(-(min.X + max.X) / 2f, Lowest - min.Y, -(min.Z + max.Z) / 2f);
    }
}
