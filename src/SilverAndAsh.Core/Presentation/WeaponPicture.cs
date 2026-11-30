using System.Collections.Immutable;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How a weapon's model stands in its small picture (issue #838): which file and parts, how each copy of the file is
/// laid before it turns (<paramref name="Copies"/>: file space to the picture's upright space, tip to the right for a
/// single weapon; the throwing knives are three copies standing on their tips) and how far the tip is lifted.
/// </summary>
/// <param name="File">The model file in assets/models.</param>
/// <param name="Parts">The parts of the file, in the order of its rig.</param>
/// <param name="Copies">One matrix per copy of the file drawn.</param>
/// <param name="TiltDegrees">How far the right end is lifted before the piece turns round the upright.</param>
public sealed record WeaponPictureModel(
    string File, IReadOnlyList<RigPart> Parts, IReadOnlyList<Matrix4x4> Copies, float TiltDegrees)
{
    /// <summary>Parts of the file the picture leaves out (the pistol's muzzle flash).</summary>
    public IReadOnlyList<string> Hidden { get; init; } = [];
}

/// <summary>Where a weapon's model sits in its picture: the middle of its laid copies and the scale that makes it fill the tile.</summary>
public readonly record struct WeaponPictureFit(Vector3 Centre, float Scale);

/// <summary>
/// The small picture of a weapon in the HUD's fields and the inventory's boxes (issue #838, rule 32 of the art bible;
/// the accepted trial piece is form A "Kreisel" of issue #836, design/proben/grafik/hud-drehmodell-836): the weapon's
/// own model, its tip lifted, turning round the upright like loot (<see cref="LootShimmer.TurnOf"/>) and lighting up
/// in the colour of its tier (<see cref="LootShimmer.PictureFlashAmount"/>) - no floor glow, no sparks. Every number
/// of the look stands here; the game only draws what this class works out. A weapon without an entry in the table has
/// no model yet and keeps its flat sign (<see cref="HudLayout.IconOf"/>).
/// <para>
/// The picture's space: x to the right, y up, z toward the eye; the tile is 1 wide and
/// <see cref="Height"/> / <see cref="Width"/> high round the origin, seen straight on (no perspective).
/// </para>
/// </summary>
public static class WeaponPicture
{
    /// <summary>Width of the picture in pixels of the HUD's canvas (the ground of a weapon field).</summary>
    public const int Width = 32;

    /// <summary>Height of the picture in pixels of the HUD's canvas.</summary>
    public const int Height = 24;

    /// <summary>The tip of a weapon is lifted this far, in degrees.</summary>
    public const float TiltDegrees = 35f;

    /// <summary>The eye looks down on the turning piece by this much, in degrees.</summary>
    public const float ViewPitchDegrees = 12f;

    /// <summary>The widest reach of the turning piece fills this share of the tile (the rest stays free at the rim).</summary>
    public const float Fill = 0.94f;

    /// <summary>The picture is drawn this many times finer per side and then made smaller without blur, so thin parts do not flicker.</summary>
    public const int FineSteps = 4;

    /// <summary>A pixel of the picture is set if at least this many of its <see cref="FineSteps"/> x <see cref="FineSteps"/> fine pixels are covered.</summary>
    public const int CoveredToSet = 4;

    /// <summary>The fields of the HUD that show a weapon (melee and three ranged).</summary>
    public const int HudPlaces = 1 + Player.RangedSlotCount;

    /// <summary>The boxes of the inventory that show a weapon (the hands and the bag).</summary>
    public const int InventoryPlaces = HudPlaces + Player.InventorySlotCount;

    /// <summary>Half the width of the tile in the picture's space.</summary>
    public const float HalfWidth = 0.5f;

    /// <summary>Half the height of the tile in the picture's space.</summary>
    public const float HalfHeight = HalfWidth * Height / Width;

    // Brings a file whose front is +z to "tip to the right"; the second turn rolls a flat weapon so its broad side shows.
    private static readonly Matrix4x4 TipRight = Matrix4x4.CreateRotationY(MathF.PI / 2f);

    private static readonly ImmutableDictionary<WeaponKind, WeaponPictureModel> Models =
        new Dictionary<WeaponKind, WeaponPictureModel>
        {
            [WeaponKind.SilverBlade] = Single("blade_whole.glb", WeaponPose.BladeWholeParts, rollDegrees: 90f),
            [WeaponKind.Pistol] = Single("pistol.glb", WeaponPose.PistolParts, rollDegrees: 0f) with { Hidden = [WeaponPose.Flash] },
            [WeaponKind.Club] = Single("club.glb", WeaponPose.ClubParts, rollDegrees: 0f),
            [WeaponKind.HuntersAxe] = Single("hunters_axe.glb", WeaponPose.AxeParts, rollDegrees: -90f),
            [WeaponKind.Whip] = Single("whip_rest.glb", WhipPose.Parts, rollDegrees: 0f),
            [WeaponKind.StakeCrossbow] = Single(StakeCrossbowPose.LoadedFile, StakeCrossbowPose.Parts, rollDegrees: 0f),
            [WeaponKind.Rifle] = Long(WeaponKind.Rifle),
            [WeaponKind.Blunderbuss] = Long(WeaponKind.Blunderbuss),
            [WeaponKind.ThrowingKnives] = new(
                ThrowingKnivesPose.KnifeFile,
                ThrowingKnivesPose.Parts,
                [.. Enumerable.Range(0, ThrowingKnivesPose.Count).Select(LootShimmer.KnifeInPiece)],
                TiltDegrees: 0f),
        }.ToImmutableDictionary();

    /// <summary>The model of <paramref name="kind"/> for its picture, or null if it has none yet (it keeps its flat sign).</summary>
    public static WeaponPictureModel? ModelOf(WeaponKind kind) => Models.GetValueOrDefault(kind);

    /// <summary>The weapons that have a model for their picture.</summary>
    public static IEnumerable<WeaponKind> WithModel => Models.Keys;

    /// <summary>
    /// The place in the pulse of the picture at <paramref name="place"/> (a field of the HUD or a box of the inventory,
    /// counted from the melee hand), as an id for <see cref="LootShimmer.Phase"/>: neighbours follow one another like a
    /// slow wave instead of turning in step.
    /// </summary>
    public static int PhaseId(int place) => (place * 7) + 3;

    /// <summary>How far the picture at <paramref name="place"/> has turned round the upright at <paramref name="seconds"/>, in radians.</summary>
    public static float TurnOf(double seconds, int place) => LootShimmer.TurnOf(seconds, PhaseId(place));

    /// <summary>How far the picture at <paramref name="place"/> is blended toward the colour of its tier at <paramref name="seconds"/> (0..1).</summary>
    public static float FlashOf(double seconds, int place) =>
        LootShimmer.PictureFlashAmount(LootShimmer.FlashLevel(seconds, PhaseId(place)));

    /// <summary>
    /// Works out where <paramref name="model"/> sits in its tile: the middle of the box round all
    /// <paramref name="corners"/> of all copies, and the scale at which the piece - lifted, turning a whole turn, seen
    /// from above by <see cref="ViewPitchDegrees"/> - reaches <see cref="Fill"/> of the tile's width or height,
    /// whichever comes first.
    /// </summary>
    /// <param name="model">The model's entry.</param>
    /// <param name="corners">The corners of the shown parts in the file's own space (pivot included).</param>
    public static WeaponPictureFit Fit(WeaponPictureModel model, IReadOnlyCollection<Vector3> corners)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(corners);
        if (corners.Count == 0)
        {
            throw new ArgumentException("A picture needs at least one corner.", nameof(corners));
        }

        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var copy in model.Copies)
        {
            foreach (var corner in corners)
            {
                var laid = Vector3.Transform(corner, copy);
                min = Vector3.Min(min, laid);
                max = Vector3.Max(max, laid);
            }
        }

        var centre = (min + max) / 2f;
        var tilt = Tilt(model);
        var (sin, cos) = MathF.SinCos(ViewPitchDegrees * MathF.PI / 180f);
        var widest = 0f;
        var highest = 0f;
        foreach (var copy in model.Copies)
        {
            foreach (var corner in corners)
            {
                // On a whole turn round the upright a point runs a circle: its reach to the side is the radius, and
                // seen from above the circle adds to its height.
                var point = Vector3.Transform(Vector3.Transform(corner, copy) - centre, tilt);
                var radius = MathF.Sqrt((point.X * point.X) + (point.Z * point.Z));
                widest = MathF.Max(widest, radius);
                highest = MathF.Max(highest, (MathF.Abs(point.Y) * cos) + (radius * sin));
            }
        }

        var scale = MathF.Min(
            widest > 0f ? Fill * HalfWidth / widest : float.PositiveInfinity,
            highest > 0f ? Fill * HalfHeight / highest : float.PositiveInfinity);
        return new WeaponPictureFit(centre, float.IsFinite(scale) ? scale : 1f);
    }

    /// <summary>
    /// Copy <paramref name="copy"/> of the model in the picture, turned by <paramref name="turn"/> radians: the file's
    /// own space to the picture's space (row vectors: laid, centred, tip lifted, fitted, turned, seen from above).
    /// </summary>
    public static Matrix4x4 Frame(WeaponPictureModel model, WeaponPictureFit fit, int copy, float turn)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Copies[copy]
            * Matrix4x4.CreateTranslation(-fit.Centre)
            * Tilt(model)
            * Matrix4x4.CreateScale(fit.Scale)
            * Matrix4x4.CreateRotationY(turn)
            * Matrix4x4.CreateRotationX(ViewPitchDegrees * MathF.PI / 180f);
    }

    private static Matrix4x4 Tilt(WeaponPictureModel model) => Matrix4x4.CreateRotationZ(model.TiltDegrees * MathF.PI / 180f);

    // The rifle and the blunderbuss: the model of the hand (issue #859, the pieces of the trial #839), muzzle to the right.
    private static WeaponPictureModel Long(WeaponKind kind) =>
        Single(LongWeaponPose.Hold(kind)!.File, LongWeaponPose.Parts, rollDegrees: 0f);

    private static WeaponPictureModel Single(string file, IReadOnlyList<RigPart> parts, float rollDegrees) =>
        new(file, parts, [TipRight * Matrix4x4.CreateRotationX(rollDegrees * MathF.PI / 180f)], TiltDegrees);
}
