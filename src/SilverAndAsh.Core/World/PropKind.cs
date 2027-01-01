using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>What a prop is made of. Whether it breaks is said by <see cref="PropKind.Breaks"/>, not by this.</summary>
public enum PropMaterial
{
    /// <summary>Old wood: barrels, crates, furniture.</summary>
    Wood,

    /// <summary>Fired clay: urns.</summary>
    Clay,

    /// <summary>A plant or fruit: the pumpkin.</summary>
    Plant,

    /// <summary>Wrought iron: the candle stand.</summary>
    Iron,

    /// <summary>Stone.</summary>
    Stone,

    /// <summary>Coffins or barrels piled up (issue #1535): wood that breaks deeper and longer than a single piece.</summary>
    WoodPile,

    /// <summary>Straw on a wooden frame: the straw bed (issue #1535).</summary>
    Straw,

    /// <summary>Iron chains (issue #1535): iron that sounds like stone when struck - the human's call.</summary>
    Chain,

    /// <summary>Woven cloth (issue #1531): the old rug.</summary>
    Cloth,
}

/// <summary>Where in its zone a prop belongs (docs/design/levelbaukasten.md).</summary>
public enum PropAlignment
{
    /// <summary>In the middle.</summary>
    Free,

    /// <summary>With its back to a wall.</summary>
    Wall,

    /// <summary>With its back to a wall and, if a second one meets it, right beside that too.</summary>
    Corner,

    /// <summary>In the middle of a passage, across it: with the walls at its sides (a grille, issue #1475).</summary>
    Passage,
}

/// <summary>
/// The body of a prop (issue #1007): one upright cylinder or one box around the origin of its model (bottom middle), from
/// the floor up to <paramref name="Height"/>. Coarse on purpose - like every solid of the level it is reckoned at every
/// step of every ray.
/// </summary>
/// <param name="HalfSize">Half its width (X) and depth (Z) in metres; a round one has its radius in both.</param>
/// <param name="Height">How high it reaches, in metres.</param>
/// <param name="IsRound">True for a cylinder, false for a box.</param>
public readonly record struct PropBody(Vector2 HalfSize, float Height, bool IsRound)
{
    /// <summary>An upright cylinder.</summary>
    public static PropBody Round(float radius, float height) => new(new Vector2(radius), height, IsRound: true);

    /// <summary>A box of <paramref name="width"/> (X) times <paramref name="depth"/> (Z).</summary>
    public static PropBody Box(float width, float depth, float height) => new(new Vector2(width, depth) / 2f, height, IsRound: false);
}

/// <summary>
/// What shines on a prop (issue #1446). The light belongs to the piece: it stands where the piece stands and goes when the
/// piece goes (<see cref="Level.WithProps"/>), so there is never a light without something to see that gives it.
/// </summary>
/// <param name="Kind">What shines; colour, strength, reach and flicker come from it.</param>
/// <param name="Flame">Where the light comes from in the space of the piece's model: the middle of its flames.</param>
/// <param name="FlameModel">The model of the flames that are drawn on it: the name of the .glb file without the ending.</param>
public sealed record PropLight(RoomLightKind Kind, Vector3 Flame, string FlameModel);

/// <summary>
/// One kind of prop: a line in the table <see cref="PropLibrary.Kinds"/> (issue #1007). Everything the game asks about a
/// prop is said here, so a new one is a new line and no new branch.
/// </summary>
/// <param name="Name">Its name in the game, unique in the table.</param>
/// <param name="Model">Its model: the name of the .glb file without the ending.</param>
/// <param name="Body">What stands in the way.</param>
/// <param name="Alignment">Where in its zone it belongs.</param>
/// <param name="Material">What it is made of.</param>
public sealed record PropKind(string Name, string Model, PropBody Body, PropAlignment Alignment, PropMaterial Material)
{
    /// <summary>The node of <see cref="Model"/> that is this prop, or null for the whole file (a crate of the stack is one).</summary>
    public string? Node { get; init; }

    /// <summary>The light on it, or null for a piece that does not shine.</summary>
    public PropLight? Light { get; init; }

    /// <summary>The zone it needs, in metres: width along the wall times depth into the room.</summary>
    public Vector2 Zone { get; init; } = new(Level.CellSize);

    /// <summary>True if nobody walks through it. Then one can stand on it too.</summary>
    public bool BlocksWay { get; init; } = true;

    /// <summary>True if shots, blows and everything thrown end at it.</summary>
    public bool BlocksShots { get; init; } = true;

    /// <summary>True if nobody sees through it.</summary>
    public bool BlocksSight { get; init; } = true;

    /// <summary>True if it hangs from the ceiling instead of standing on the floor (issue #1475). Then it never falls.</summary>
    public bool Hangs { get; init; }

    /// <summary>
    /// True if it lies flat on the floor (the rug, issue #1531): only the cell of its middle has to be open, its edge may
    /// run under a wall beside it.
    /// </summary>
    public bool LiesFlat { get; init; }

    /// <summary>True if it can be broken (issue #1443): wood, clay, plants and straw; stone, iron and chains never.</summary>
    public bool Breaks { get; init; } = true;
}
