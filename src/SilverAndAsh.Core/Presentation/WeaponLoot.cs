using System.Collections.Immutable;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How a weapon's model lies as loot (issue #841).
/// </summary>
/// <param name="Length">
/// The longest side of the lying model in metres. Null: the copies in <paramref name="Standing"/> already stand in the
/// piece at their own size (the throwing knives) and are only raised.
/// </param>
/// <param name="Lowest">The lowest point of the piece floats this high above the floor, in metres (without the bobbing).</param>
/// <param name="Standing">Without a <paramref name="Length"/>: where each copy of the model stands, its tip down by <see cref="WeaponLoot.TipDownDegrees"/>.</param>
public readonly record struct LootLie(float? Length, float Lowest, IReadOnlyList<Matrix4x4>? Standing = null);

/// <summary>
/// The weapons that lie on the floor as their own model instead of a bar (issues #825, #841, #999): one entry per weapon
/// says how its model lies. Which file, which parts and how the file is laid and lifted comes from the weapon's small
/// picture (<see cref="WeaponPicture.ModelOf"/>) - loot is the same piece, only in the world and at a length in metres.
/// Where the file of the hand is no good on the floor (the club, the axe, the whip, the thin pistol and the flat bow of
/// the stake crossbow), the weapon has a loot file of its own, laid like every other (<see cref="ModelOf"/>).
/// Every weapon floats the same way (issue #999): muzzle, blade, head or tip down by the one angle <see cref="TipDownDegrees"/>.
/// It turns, bobs and lights up like every piece of loot (<see cref="LootShimmer"/>). Every weapon has an entry; one
/// without would show as a bar. Every number of the look stands here; the game only draws what this class works out.
/// <para>
/// The piece's space: the origin is the point on the floor below the piece, y is up; the piece turns round the upright
/// through the origin.
/// </para>
/// </summary>
public static class WeaponLoot
{
    /// <summary>A melee weapon lying as loot is this long, in metres - as a model and as the bar it is without one.</summary>
    public const float MeleeLength = 0.8f;

    /// <summary>The rifle lying as loot is this long, in metres (the bar of a ranged weapon was 0.55 m).</summary>
    public const float RifleLength = 0.75f;

    /// <summary>The blunderbuss lying as loot is this long, in metres: shorter than the rifle, so the two are told apart by their length too.</summary>
    public const float BlunderbussLength = 0.55f;

    /// <summary>The pistol lying as loot is this long, in metres: the shortest of the firearms, so it reads as the small one.</summary>
    public const float PistolLength = 0.5f;

    /// <summary>
    /// The longest side of the stake crossbow lying as loot, in metres. Its bow is wider than the piece is long, so it
    /// is measured across the tilted bow as much as along the stock.
    /// </summary>
    public const float CrossbowLength = 0.65f;

    /// <summary>
    /// The lowest point of a lying model floats this high above the floor, in metres (without the bobbing): three
    /// times <see cref="LootShimmer.Bob"/>, so it never dips into the floor or its glow.
    /// </summary>
    public const float Lowest = 0.12f;

    /// <summary>
    /// The one angle every weapon lies at (issue #999, rule of the art bible): its front - muzzle, blade, head or tip,
    /// the +z of its file - points this far below the horizontal, in degrees.
    /// </summary>
    public const float TipDownDegrees = 35f;

    // The knives have no one axis: each of the three leans out from the upright so far that its own tip points down
    // by the angle of every weapon.
    private static readonly ImmutableArray<Matrix4x4> Knives =
        [.. Enumerable.Range(0, ThrowingKnivesPose.Count).Select(index => LootShimmer.KnifeLeaning(index, 90f - TipDownDegrees))];

    private static readonly ImmutableDictionary<WeaponKind, LootLie> Lies =
        new Dictionary<WeaponKind, LootLie>
        {
            [WeaponKind.SilverBlade] = new(MeleeLength, Lowest),
            [WeaponKind.Rifle] = new(RifleLength, Lowest),
            [WeaponKind.Blunderbuss] = new(BlunderbussLength, Lowest),
            [WeaponKind.ThrowingKnives] = new(Length: null, LootShimmer.KnivesHeight, Knives),
            [WeaponKind.Club] = new(MeleeLength, Lowest),
            [WeaponKind.HuntersAxe] = new(MeleeLength, Lowest),
            [WeaponKind.Whip] = new(MeleeLength, Lowest),
            [WeaponKind.Pistol] = new(PistolLength, Lowest),
            [WeaponKind.StakeCrossbow] = new(CrossbowLength, Lowest),
        }.ToImmutableDictionary();

    // The loot files of issue #999 (tools/models/drop_waffen.py): one part each, named as in the trial piece. They have
    // the axes of every weapon file (length +z, broad side to the sides), so they are turned tip to the right without a roll.
    private static readonly ImmutableDictionary<WeaponKind, WeaponPictureModel> OwnFiles =
        new Dictionary<WeaponKind, WeaponPictureModel>
        {
            [WeaponKind.Club] = Own("club_drop.glb", "club_drop"),
            [WeaponKind.HuntersAxe] = Own("axe_drop.glb", "axe_drop"),
            [WeaponKind.Whip] = Own("whip_drop.glb", "whip_drop_b"),
            [WeaponKind.Pistol] = Own("pistol_drop.glb", "pistol_drop"),
            [WeaponKind.StakeCrossbow] = Own("crossbow_drop.glb", "crossbow_drop"),
        }.ToImmutableDictionary();

    /// <summary>The weapons that lie as their model.</summary>
    public static IEnumerable<WeaponKind> WithModel => Lies.Keys;

    /// <summary>How the model of <paramref name="kind"/> lies, or null if it lies as a bar.</summary>
    public static LootLie? LieOf(WeaponKind kind) => Lies.TryGetValue(kind, out var lie) ? lie : null;

    /// <summary>
    /// The model of <paramref name="kind"/> lying as loot (file, parts, copies), or null if it lies as a
    /// bar: its own loot file where it has one, otherwise the model of its picture.
    /// </summary>
    public static WeaponPictureModel? ModelOf(WeaponKind kind) =>
        Lies.ContainsKey(kind) ? OwnFiles.GetValueOrDefault(kind) ?? WeaponPicture.ModelOf(kind) : null;

    /// <summary>
    /// Where each copy of the model of <paramref name="kind"/> stands in the piece: one matrix per copy, the file's own
    /// space to the piece's space (row vectors). With a length: laid like in the picture, centred on the upright, its
    /// front tipped down by <see cref="TipDownDegrees"/> and scaled so that the longest side of the laid model is
    /// <see cref="LootLie.Length"/>. Without: the copies of <see cref="LootLie.Standing"/>. Either way the piece is
    /// raised until its lowest corner is at <see cref="LootLie.Lowest"/>.
    /// </summary>
    /// <param name="kind">A weapon of <see cref="WithModel"/>.</param>
    /// <param name="corners">The corners of the shown parts in the file's own space (pivot included).</param>
    public static IReadOnlyList<Matrix4x4> Frames(WeaponKind kind, IReadOnlyCollection<Vector3> corners)
    {
        ArgumentNullException.ThrowIfNull(corners);
        if (LieOf(kind) is not { } lie || ModelOf(kind) is not { } model)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "This weapon has no model lying as loot.");
        }

        if (corners.Count == 0)
        {
            throw new ArgumentException("A lying model needs at least one corner.", nameof(corners));
        }

        var copies = lie.Standing ?? model.Copies;
        var laid = copies.SelectMany(copy => corners.Select(corner => Vector3.Transform(corner, copy))).ToList();
        var upright = lie.Length is { } length ? Tipped(laid, length) : Matrix4x4.Identity;
        var bottom = laid.Min(corner => Vector3.Transform(corner, upright).Y);
        var raise = Matrix4x4.CreateTranslation(0f, lie.Lowest - bottom, 0f);
        return [.. copies.Select(copy => copy * upright * raise)];
    }

    // The laid model (tip to the right) centred on the upright, its tip down by the one angle, `length` long before that.
    private static Matrix4x4 Tipped(IReadOnlyList<Vector3> laid, float length)
    {
        var min = laid.Aggregate(Vector3.Min);
        var max = laid.Aggregate(Vector3.Max);
        var size = max - min;
        var longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        if (longest <= 0f)
        {
            throw new ArgumentException("A lying model needs corners that are apart.", "corners");
        }

        return Matrix4x4.CreateTranslation(-(min + max) / 2f)
            * Matrix4x4.CreateRotationZ(-TipDownDegrees * MathF.PI / 180f)
            * Matrix4x4.CreateScale(length / longest);
    }

    private static WeaponPictureModel Own(string file, string part) =>
        new(file, [new RigPart(part, null)], [Matrix4x4.CreateRotationY(MathF.PI / 2f)], -TipDownDegrees);
}
