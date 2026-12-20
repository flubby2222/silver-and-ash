using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The four pieces lying in the level that have a model of their own (issue #1323).</summary>
public enum PickupPiece
{
    /// <summary>The blood vial (<see cref="ConsumableKind.BloodVial"/>).</summary>
    BloodVial,

    /// <summary>Loose consecrated cartridges (<see cref="ConsumableKind.ConsecratedAmmo"/>).</summary>
    ConsecratedAmmo,

    /// <summary>The key (<see cref="LootKind.Key"/>).</summary>
    Key,

    /// <summary>The stack of silver coins (<see cref="LootKind.Silver"/>).</summary>
    Silver,
}

/// <summary>
/// How a piece lies in the level: its file (one part, origin in the middle of its foot), how high it floats, how far it
/// bobs, how fast it turns (radians per second), and how much larger than the model it is drawn so it can be read from
/// afar. Where the surface shines in the colour of <see cref="ShineColour"/> is <see cref="PickupLook.Flash"/>.
/// </summary>
public sealed record PickupModelInfo(
    string File, string Part, float Hover, float Bob, float Turn, float Scale, (byte R, byte G, byte B) ShineColour);

/// <summary>
/// The models of the pieces lying in the level (issue #1323, models of issue #1000 as tools/models/beute_modelle.py
/// builds them): blood vial a, cartridges d, key A, silver A. One table; the game only loads and draws. What is drawn
/// without the file is the business of the view (the boxes it drew before). Only the look: the rules stay where they were.
/// </summary>
public static class PickupLook
{
    /// <summary>The most coins of a stack that make it larger; more silver does not grow the stack further.</summary>
    public const int MostCoinsShown = 5;

    private static readonly Dictionary<PickupPiece, PickupModelInfo> Table = new()
    {
        [PickupPiece.BloodVial] = new("phiole_a.glb", "vial", 0.12f, 0.04f, 1.8f, 1.15f, (230, 40, 50)),
        [PickupPiece.ConsecratedAmmo] = new("munition_d.glb", "ammo", 0.12f, 0.04f, 1.8f, 1.6f, (245, 250, 255)),
        [PickupPiece.Key] = new("schluessel_a.glb", "key", 0.18f, 0.04f, 1.8f, 1.3f, (255, 214, 120)),
        [PickupPiece.Silver] = new("silber_a.glb", "silver", 0f, 0f, 0.8f, 1.2f, (240, 244, 255)),
    };

    /// <summary>Every piece with a model.</summary>
    public static IReadOnlyCollection<PickupPiece> All => Table.Keys;

    /// <summary>The model data of <paramref name="piece"/>.</summary>
    public static PickupModelInfo Of(PickupPiece piece) => Table[piece];

    /// <summary>The one part of the model of <paramref name="piece"/>, for <c>TexturedModel.TryLoad</c>.</summary>
    public static IReadOnlyList<RigPart> PartsOf(PickupPiece piece) => [new RigPart(Of(piece).Part, null)];

    /// <summary>The piece a consumable lies as.</summary>
    public static PickupPiece PieceOf(ConsumableKind kind) => kind switch
    {
        ConsumableKind.BloodVial => PickupPiece.BloodVial,
        ConsumableKind.ConsecratedAmmo => PickupPiece.ConsecratedAmmo,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>The piece a loot lies as.</summary>
    public static PickupPiece PieceOf(LootKind kind) => kind switch
    {
        LootKind.Key => PickupPiece.Key,
        LootKind.Silver => PickupPiece.Silver,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>
    /// How large the stack of silver is drawn for a find of <paramref name="amount"/>: one coin's worth is a little
    /// stack, five or more the whole model (the old stack grew by one coin per silver up to five). Times the table's scale.
    /// </summary>
    public static float SilverScale(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return (0.5f + 0.1f * Math.Min(amount, MostCoinsShown)) * Of(PickupPiece.Silver).Scale;
    }

    /// <summary>
    /// How far the surface of <paramref name="piece"/> is blended toward its shine colour (0..1) for <paramref name="pulse"/>
    /// (0..1: the vial's and the tips' pulse, the key's glow, the glint of the coins). Never fully dark: a piece never
    /// goes out.
    /// </summary>
    public static float Flash(PickupPiece piece, float pulse)
    {
        var p = Math.Clamp(pulse, 0f, 1f);
        return piece switch
        {
            PickupPiece.BloodVial => 0.10f + 0.25f * p,
            PickupPiece.ConsecratedAmmo => 0.05f + 0.30f * p,
            PickupPiece.Key => 0.05f + 0.30f * p,
            PickupPiece.Silver => 0.50f * p,
            _ => throw new ArgumentOutOfRangeException(nameof(piece), piece, null),
        };
    }

    /// <summary>The least brightness the lantern leaves a piece (0..1), so the vial and the key stay easy to spot in the dark.</summary>
    public static float Glow(PickupPiece piece, float pulse)
    {
        var p = Math.Clamp(pulse, 0f, 1f);
        return piece switch
        {
            PickupPiece.BloodVial => 0.20f + 0.20f * p,
            PickupPiece.ConsecratedAmmo => 0.20f + 0.15f * p,
            PickupPiece.Key => 0.20f + 0.15f * p,
            PickupPiece.Silver => 0.10f + 0.20f * p,
            _ => throw new ArgumentOutOfRangeException(nameof(piece), piece, null),
        };
    }
}
