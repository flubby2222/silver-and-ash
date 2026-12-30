namespace SilverAndAsh.Core.World;

/// <summary>The pieces with real depth that can stand in a wall (issue #1543, art of #1517 round 2).</summary>
public enum WallTileKind
{
    /// <summary>Burial niches one above the other under a pointed crown, floor to 5.25 m.</summary>
    FanTower,

    /// <summary>The same niches as a low stack for a corridor, floor to 3 m.</summary>
    FanStack,

    /// <summary>A knight's tomb under a gabled arch, floor to 5.25 m.</summary>
    TombHigh,

    /// <summary>A broken wall with its rubble, floor to 5.25 m.</summary>
    CollapseHigh,

    /// <summary>A gargoyle high up in a pointed niche.</summary>
    Gargoyle,

    /// <summary>A walled-up window high up. No level sets it: a window makes no sense under the ground (issue #1832).</summary>
    BlindWindow,

    /// <summary>A row of five skulls in small niches, above head height.</summary>
    SkullFrieze,

    /// <summary>The low knight's tomb of a corridor, floor to 2.25 m.</summary>
    TombLow,

    /// <summary>The low broken wall of a corridor, floor to 2.25 m.</summary>
    CollapseLow,
}

/// <summary>
/// What one kind of wall piece is made of and where it fits: one line in <see cref="All"/> per kind.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Modules">The model files stacked in one wall field (assets/models/wall_tile_{name}.glb), bottom first.</param>
/// <param name="Bottom">Lower edge of the hole in the wall, above the floor.</param>
/// <param name="Top">Upper edge of the hole; the piece needs at least this much room between floor and ceiling.</param>
/// <param name="ClearBelow">The piece stands only where the room is lower than this (the low pieces of a corridor).</param>
/// <param name="MiddleOfWall">True: only where the wall goes on to both sides within the same room.</param>
/// <param name="Rolled">False: no level rolls the piece; it stands only where a scene or a room's plan puts it.</param>
public sealed record WallTileShape(
    WallTileKind Kind, IReadOnlyList<string> Modules, float Bottom, float Top,
    float ClearBelow = float.PositiveInfinity, bool MiddleOfWall = false, bool Rolled = true)
{
    /// <summary>From this clear height on a wall takes the high pieces; below it, the low ones of a corridor.</summary>
    public const float HighFrom = 5.25f;

    /// <summary>Every kind, in the order of <see cref="WallTileKind"/>.</summary>
    public static IReadOnlyList<WallTileShape> All { get; } =
    [
        new(WallTileKind.FanTower, ["fan_foot", "fan_middle", "fan_crown"], 0f, 5.25f),
        new(WallTileKind.FanStack, ["fan_foot", "fan_crown_low"], 0f, 3f, ClearBelow: HighFrom),
        new(WallTileKind.TombHigh, ["tomb_foot", "tomb_top"], 0f, 5.25f, MiddleOfWall: true),
        new(WallTileKind.CollapseHigh, ["collapse_foot", "collapse_top"], 0f, 5.25f),
        new(WallTileKind.Gargoyle, ["gargoyle"], 3f, 5.5f),
        new(WallTileKind.BlindWindow, ["blind_window"], 2.75f, 5.5f, Rolled: false),
        new(WallTileKind.SkullFrieze, ["skull_frieze"], 3.25f, 4.375f),
        new(WallTileKind.TombLow, ["tomb_low"], 0f, 2.25f, ClearBelow: HighFrom, MiddleOfWall: true),
        new(WallTileKind.CollapseLow, ["collapse_low"], 0f, 2.25f, ClearBelow: HighFrom),
    ];

    /// <summary>The shape of <paramref name="kind"/>.</summary>
    public static WallTileShape Of(WallTileKind kind) => All[(int)kind];

    /// <summary>Whether the piece belongs on a wall with <paramref name="clearHeight"/> metres from floor to ceiling.</summary>
    public bool FitsHeight(float clearHeight) => clearHeight >= Top - 0.001f && clearHeight < ClearBelow;
}

/// <summary>
/// A wall piece of a level: which side of which walkable cell, and which kind. Picture only - the wall stays as solid as it
/// was; the level with its hole (<see cref="Cutout"/>) is only ever drawn.
/// </summary>
/// <param name="X">Column of the walkable cell.</param>
/// <param name="Z">Row of the walkable cell.</param>
/// <param name="Side">The wall of that cell the piece stands in.</param>
/// <param name="Kind">Which piece.</param>
public sealed record WallTile(int X, int Z, RoomSide Side, WallTileKind Kind)
{
    /// <summary>What the piece is made of.</summary>
    public WallTileShape Shape => WallTileShape.Of(Kind);

    /// <summary>The one hole in the wall behind the whole stack: the full width of the cell, from its bottom to its top.</summary>
    public WallCutout Cutout => new(X, Z, Side, 0f, Level.CellSize, Shape.Bottom, Shape.Top);
}
