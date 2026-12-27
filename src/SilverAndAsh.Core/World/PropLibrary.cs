using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// One piece of a <see cref="PropSet"/>: a prop <paramref name="X"/> / <paramref name="Z"/> metres beside the middle of the
/// set (which faces +Z) with its foot <paramref name="Up"/> metres above the floor.
/// </summary>
public readonly record struct PropPart(PropKind Kind, float X = 0f, float Z = 0f, float Up = 0f);

/// <summary>
/// What one <paramref name="Symbol"/> of the level format puts into its cell (docs/level-format.md): mostly one prop, or
/// several that belong together, as the three crates of the stack - each with a body of its own.
/// </summary>
public sealed record PropSet(char Symbol, PropAlignment Alignment, IReadOnlyList<PropPart> Parts)
{
    /// <summary>True for a small one that need not be there in every run (issue #1443, <see cref="PropScatter"/>).</summary>
    public bool ChangesPerRun { get; init; }

    /// <summary>A set of one prop, aligned as its kind says.</summary>
    public PropSet(char symbol, PropKind kind)
        : this(symbol, kind.Alignment, [new PropPart(kind)])
    {
    }
}

/// <summary>
/// All props there are (issue #1007): the table <see cref="Kinds"/> and the symbols that place them in a level written by
/// hand (<see cref="Sets"/>). A new prop is a new line in both; walking, shots, sight and way-finding know it through
/// <see cref="Prop"/> without a change. The measures are those of the accepted models (issue #1399,
/// design/proben/grafik/props-paket1-1399/modell).
/// </summary>
public static class PropLibrary
{
    /// <summary>The barrel.</summary>
    public static PropKind Barrel { get; } = new("barrel", "fass", PropBody.Round(0.36f, 0.96f), PropAlignment.Corner, PropMaterial.Wood);

    /// <summary>The pumpkin, with its stem.</summary>
    public static PropKind Pumpkin { get; } = new("pumpkin", "kuerbis", PropBody.Round(0.29f, 0.51f), PropAlignment.Free, PropMaterial.Plant);

    /// <summary>The large crate: the lower one of the stack that carries <see cref="SmallCrate"/>.</summary>
    public static PropKind LargeCrate { get; } =
        new("large crate", "kistenstapel", PropBody.Box(0.7f, 0.7f, 0.7f), PropAlignment.Corner, PropMaterial.Wood) { Node = "crate_1" };

    /// <summary>The middle crate, beside the large one.</summary>
    public static PropKind MediumCrate { get; } =
        new("medium crate", "kistenstapel", PropBody.Box(0.62f, 0.63f, 0.61f), PropAlignment.Corner, PropMaterial.Wood) { Node = "crate_2" };

    /// <summary>The small crate, on top of the large one.</summary>
    public static PropKind SmallCrate { get; } =
        new("small crate", "kistenstapel", PropBody.Box(0.58f, 0.58f, 0.46f), PropAlignment.Corner, PropMaterial.Wood) { Node = "crate_3" };

    /// <summary>The table up to its top; one sees and shoots through the clutter on it. Solid below the top as well.</summary>
    public static PropKind Table { get; } = new("table", "tisch", PropBody.Box(1.5f, 0.77f, 0.78f), PropAlignment.Wall, PropMaterial.Wood);

    /// <summary>The chair, one box up to the top of its back.</summary>
    public static PropKind Chair { get; } = new("chair", "stuhl", PropBody.Box(0.48f, 0.53f, 1.18f), PropAlignment.Wall, PropMaterial.Wood);

    /// <summary>The bucket without its handle, which hangs down at the side.</summary>
    public static PropKind Bucket { get; } = new("bucket", "eimer", PropBody.Round(0.18f, 0.445f), PropAlignment.Free, PropMaterial.Wood);

    /// <summary>The urn, with its lid.</summary>
    public static PropKind Urn { get; } = new("urn", "urne", PropBody.Round(0.2f, 0.65f), PropAlignment.Corner, PropMaterial.Clay);

    /// <summary>The candle stand, with its candles; they burn (issue #1446).</summary>
    public static PropKind CandleStand { get; } =
        new("candle stand", "kerzenstaender", PropBody.Round(0.24f, 1.06f), PropAlignment.Corner, PropMaterial.Iron)
        {
            Breaks = false,
            Light = new PropLight(RoomLightKind.Candelabrum, new Vector3(0f, 1.05f, 0f), "flammen_staender"),
        };

    /// <summary>The table of all kinds of props.</summary>
    public static IReadOnlyList<PropKind> Kinds { get; } =
        [Barrel, Pumpkin, LargeCrate, MediumCrate, SmallCrate, Table, Chair, Bucket, Urn, CandleStand];

    /// <summary>What the symbols of the level format stand for. The stack's crates stand where they do in its model.</summary>
    public static IReadOnlyList<PropSet> Sets { get; } =
    [
        new('b', Barrel),
        new('p', Pumpkin) { ChangesPerRun = true },
        new('c', PropAlignment.Corner,
            [new(LargeCrate, X: -0.36f), new(MediumCrate, X: 0.34f, Z: 0.03f), new(SmallCrate, X: -0.38f, Z: -0.03f, Up: 0.7f)]),
        new('t', Table),
        new('s', Chair),
        new('e', Bucket) { ChangesPerRun = true },
        new('u', Urn) { ChangesPerRun = true },
        new('k', CandleStand),
    ];

    /// <summary>What <paramref name="symbol"/> places, or null if it stands for no prop.</summary>
    public static PropSet? SetFor(char symbol) => Sets.FirstOrDefault(set => set.Symbol == symbol);
}
