using System.Collections.Frozen;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What shows as a turning model in the HUD and the inventory beside the weapons (issue #1632).</summary>
public enum PicturePiece
{
    HuntersBoots,
    IronFlask,
    SilverRosary,
    QuickdrawHolster,
    ParryShield,
    HuntersEye,
    Leech,
    AshenHeart,
    Coin,
    Key,
    RedThread,
}

/// <summary>
/// How a piece stands in its small picture: its model (a slim one leaning, so it fills its tile), how much brighter than lit it is shown and
/// whether it is flat - a flat piece swings to and fro instead of turning all round, so it is never seen edge on.
/// </summary>
public sealed record PiecePicture(WeaponPictureModel Model, float Bright, bool Swings);

/// <summary>A piece the HUD shows as its model on <paramref name="Area"/> (four to three, pixels of its canvas).</summary>
public readonly record struct HudPlacedPiece(PicturePiece Piece, HudRect Area);

/// <summary>
/// The pictures of the items, the coin and the key (issue #1632, design A of #1577): their own models, turning like the
/// weapons' pictures (<see cref="WeaponPicture"/>, which fits and frames them). Every number of the look stands here.
/// </summary>
public static class PiecePictures
{
    /// <summary>The finest picture a piece is drawn as, in pixels: the window of the inventory.</summary>
    public const int LargestWidth = 80;

    /// <summary>Height of the finest picture, four to three.</summary>
    public const int LargestHeight = 60;

    /// <summary>A flat piece swings this far to each side, in degrees.</summary>
    public const float SwingDegrees = 40f;

    /// <summary>A whole swing to and fro takes this long, in seconds.</summary>
    public const double SwingSeconds = 3.0;

    private static readonly FrozenDictionary<PicturePiece, PiecePicture> Table = new Dictionary<PicturePiece, PiecePicture>
    {
        [PicturePiece.HuntersBoots] = Item(ItemKind.HuntersBoots, 1.35f),
        [PicturePiece.IronFlask] = Item(ItemKind.IronFlask, 1.1f),
        [PicturePiece.SilverRosary] = Item(ItemKind.SilverRosary, 1.35f, swings: true, tiltDegrees: 40f),
        [PicturePiece.QuickdrawHolster] = Item(ItemKind.QuickdrawHolster, 1.4f),
        [PicturePiece.ParryShield] = Item(ItemKind.BladeParry, 1.2f, swings: true),
        [PicturePiece.HuntersEye] = Item(ItemKind.HuntersEye, 1.1f, swings: true),
        [PicturePiece.Leech] = Item(ItemKind.Leech, 2.1f, swings: true),
        [PicturePiece.AshenHeart] = Item(ItemKind.AshenHeart, 1.6f),
        [PicturePiece.RedThread] = Item(ItemKind.RedThread, 1.4f, swings: true),
        [PicturePiece.Coin] = Pickup(PickupPiece.Silver, 1f, swings: true),
        [PicturePiece.Key] = Pickup(PickupPiece.Key, 1f, swings: true, tiltDegrees: 30f),
    }.ToFrozenDictionary();

    /// <summary>Every piece with a picture.</summary>
    public static IEnumerable<PicturePiece> All => Table.Keys;

    public static PiecePicture Of(PicturePiece piece) => Table[piece];

    /// <summary>The piece of the item <paramref name="kind"/>.</summary>
    public static PicturePiece PieceOf(ItemKind kind) => kind switch
    {
        ItemKind.HuntersBoots => PicturePiece.HuntersBoots,
        ItemKind.IronFlask => PicturePiece.IronFlask,
        ItemKind.SilverRosary => PicturePiece.SilverRosary,
        ItemKind.QuickdrawHolster => PicturePiece.QuickdrawHolster,
        ItemKind.BladeParry => PicturePiece.ParryShield,
        ItemKind.HuntersEye => PicturePiece.HuntersEye,
        ItemKind.Leech => PicturePiece.Leech,
        ItemKind.AshenHeart => PicturePiece.AshenHeart,
        ItemKind.RedThread => PicturePiece.RedThread,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>How far <paramref name="piece"/> has turned round the upright at <paramref name="seconds"/>, in radians.</summary>
    public static float TurnOf(PicturePiece piece, double seconds)
    {
        // Each piece at its own place of the wave, past the places of the weapons.
        var place = WeaponPicture.HudPlaces + (int)piece;
        return Of(piece).Swings
            ? SwingDegrees * MathF.PI / 180f * (float)Math.Sin((seconds * Math.Tau / SwingSeconds) + place)
            : WeaponPicture.TurnOf(seconds, place);
    }

    private static PiecePicture Item(ItemKind kind, float bright, bool swings = false, float tiltDegrees = 0f)
    {
        var lie = ItemLoot.LieOf(kind)!.Value;
        return Standing(lie.File, [new RigPart(lie.Part, null)], bright, swings, tiltDegrees);
    }

    private static PiecePicture Pickup(PickupPiece piece, float bright, bool swings, float tiltDegrees = 0f) =>
        Standing(PickupLook.Of(piece).File, PickupLook.PartsOf(piece), bright, swings, tiltDegrees);

    private static PiecePicture Standing(string file, IReadOnlyList<RigPart> parts, float bright, bool swings, float tiltDegrees) =>
        new(new WeaponPictureModel(file, parts, [Matrix4x4.Identity], tiltDegrees),
            bright, swings);
}
