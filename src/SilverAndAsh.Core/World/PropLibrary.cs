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
/// design/proben/grafik/props-paket1-1399/modell; the dungeon cell, issue #1475, Paket 4, issue #1531, and Paket 5, issues
/// #1867 and #1544: assets/models).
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

    /// <summary>The clay jug with its handle and spout, of Gorm's hall (issue #1867).</summary>
    public static PropKind Jug { get; } = new("jug", "tonkrug", PropBody.Round(0.21f, 0.49f), PropAlignment.Corner, PropMaterial.Clay);

    /// <summary>The candle stand, with its candles; they burn (issue #1446).</summary>
    public static PropKind CandleStand { get; } =
        new("candle stand", "kerzenstaender", PropBody.Round(0.24f, 1.06f), PropAlignment.Corner, PropMaterial.Iron)
        {
            Breaks = false,
            Light = new PropLight(RoomLightKind.Candelabrum, new Vector3(0f, 1.05f, 0f), "flammen_staender"),
        };

    /// <summary>
    /// A piece of wall with shackles on chains (issue #1475): solid stone in front of the wall of the room. The end of the
    /// chain on the floor is in nobody's way.
    /// </summary>
    public static PropKind ChainedWall { get; } =
        new("chained wall", "wand_ketten", PropBody.Box(2f, 0.2f, 2.87f), PropAlignment.Wall, PropMaterial.Stone) { Breaks = false };

    /// <summary>
    /// The iron ball of a shackle, without the chain that lies beside it. It cannot be broken, so nobody has to go round it
    /// or climb it: players, enemies and blows pass through (call of the human, issue #1475); a shot ends at it.
    /// </summary>
    public static PropKind BallAndChain { get; } =
        new("ball and chain", "kerkerkette", PropBody.Round(0.155f, 0.31f), PropAlignment.Free, PropMaterial.Chain)
        {
            BlocksWay = false, Breaks = false,
        };

    /// <summary>
    /// The frame of the straw bed up to its posts; the hem of the blanket hangs over it, else a ghoul would find no way past
    /// it in a corridor. The one piece of straw that does not break yet: its broken model is still to come (issue #1533).
    /// </summary>
    public static PropKind StrawBed { get; } =
        new("straw bed", "strohbett", PropBody.Box(1.96f, 1.02f, 0.54f), PropAlignment.Wall, PropMaterial.Straw) { Breaks = false };

    /// <summary>The iron cage: one body, bars and gaps alike. One sees through it, but no shot and no blow goes through.</summary>
    public static PropKind IronCage { get; } =
        new("iron cage", "eisenkaefig", PropBody.Round(0.54f, 2.48f), PropAlignment.Free, PropMaterial.Iron) { BlocksSight = false, Breaks = false };

    /// <summary>
    /// A chain with a hook from the ceiling. One walks and strikes past it; a shot that meets it ends there.
    /// </summary>
    public static PropKind HangingChain { get; } =
        new("hanging chain", "haengekette", PropBody.Round(0.085f, 2.15f), PropAlignment.Free, PropMaterial.Chain)
        {
            Hangs = true, BlocksWay = false, BlocksSight = false, Breaks = false,
        };

    /// <summary>
    /// The door of iron bars, shut for good: it stops everyone and every shot and blow, but nobody's sight. Its body reaches
    /// from wall to wall, 8 cm past the leaf on either side: nothing goes through beside it either.
    /// </summary>
    public static PropKind GrilleDoor { get; } =
        new("grille door", "gittertuer", PropBody.Box(Level.CellSize, 0.3f, 3.2f), PropAlignment.Passage, PropMaterial.Iron) { BlocksSight = false, Breaks = false };

    // Issue #1531: the pieces of Props Paket 4 within the guide value; measured in assets/models.

    /// <summary>
    /// The church pew with its kneeling board and hymn book, as high as the knobs at its ends. Furniture: it shows its damage after
    /// the first hit and breaks with the second.
    /// </summary>
    public static PropKind Pew { get; } = new("pew", "betbank", PropBody.Box(1.88f, 0.82f, 1.3f), PropAlignment.Free, PropMaterial.Wood);

    /// <summary>The cross on a grave, with its socket; the low mound in front of it is in nobody's way.</summary>
    public static PropKind GraveCross { get; } =
        new("grave cross", "grabkreuz", PropBody.Box(1.18f, 0.38f, 1.73f), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };

    /// <summary>The old rug: it lies flat and stops nothing. Wider than a cell, so it wants floor on both sides.</summary>
    public static PropKind Rug { get; } =
        new("rug", "teppich", PropBody.Box(2.77f, 1.64f, 0.03f), PropAlignment.Free, PropMaterial.Cloth)
        {
            Zone = new Vector2(2f * Level.CellSize, Level.CellSize), LiesFlat = true,
            BlocksWay = false, BlocksShots = false, BlocksSight = false, Breaks = false,
        };

    // Issue #1544: what is left of Props Paket 5 within the guide value; measured in assets/models.

    /// <summary>
    /// The candles standing together on the floor; they burn, as in Gorm's hall (issue #1855), and their light hangs where
    /// it does there. Small and not to be broken, they are like the iron ball of a shackle (issue #1544): players, enemies and
    /// blows pass through; a shot ends at them. In the hall they are only a picture.
    /// </summary>
    public static PropKind CandleGroup { get; } =
        new("candle group", "kerzengruppe", PropBody.Round(0.32f, 0.41f), PropAlignment.Corner, PropMaterial.Iron)
        {
            BlocksWay = false, Breaks = false,
            Light = new PropLight(RoomLightKind.Candelabrum, new Vector3(0f, 0.55f, 0.18f), "flammen_gruppe"),
        };

    /// <summary>
    /// The heap of fallen stones, waist high. The stones that have rolled out in front of it are in nobody's way, else a ghoul
    /// would find no way past it in a corridor, as at the blanket of the straw bed.
    /// </summary>
    public static PropKind RubbleHeap { get; } =
        new("rubble heap", "schutthaufen", PropBody.Box(1.69f, 0.96f, 0.95f), PropAlignment.Corner, PropMaterial.Stone) { Breaks = false };

    /// <summary>The table of all kinds of props.</summary>
    public static IReadOnlyList<PropKind> Kinds { get; } =
    [
        Barrel, Pumpkin, LargeCrate, MediumCrate, SmallCrate, Table, Chair, Bucket, Urn, CandleStand,
        ChainedWall, BallAndChain, StrawBed, IronCage, HangingChain, GrilleDoor,
        Pew, GraveCross, Rug, Jug, CandleGroup, RubbleHeap,
    ];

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
        new('w', ChainedWall),

        // The ball is not in the middle: together with its chain it fills the cell evenly.
        new('f', PropAlignment.Free, [new(BallAndChain, X: -0.46f, Z: -0.1f)]),
        new('r', StrawBed),
        new('i', IronCage),
        new('h', HangingChain),
        new('g', GrilleDoor),
        new('v', Pew),
        new('y', GraveCross),
        new('m', Rug),
        new('j', Jug) { ChangesPerRun = true },
        new('l', CandleGroup),
        new('q', RubbleHeap),
    ];

    /// <summary>What <paramref name="symbol"/> places, or null if it stands for no prop.</summary>
    public static PropSet? SetFor(char symbol) => Sets.FirstOrDefault(set => set.Symbol == symbol);
}
