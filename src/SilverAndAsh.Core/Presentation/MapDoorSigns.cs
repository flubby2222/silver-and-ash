using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What the map draws on a door: its form tells the kinds apart, not only its colour (issue #1488).</summary>
public enum MapDoorMark
{
    /// <summary>Nothing: the plain square of a wooden door.</summary>
    None,

    /// <summary>A riveted plate (four dark studs in the corners): the iron door without a padlock.</summary>
    IronPlate,

    /// <summary>A padlock: the locked iron door.</summary>
    Padlock,

    /// <summary>A skull: the boss door.</summary>
    Skull,
}

/// <summary>
/// The iron door's plate on the map, in whole window pixels (issue #1570). It is the door's own square, so it stays in its
/// cell. Only where that square is small beside the other door marks it grows with them - and then it weighs no more
/// than the padlock: a solid plate takes a smaller width than the padlock is high.
/// </summary>
/// <param name="Side">Width and height of the plate inside its rim.</param>
/// <param name="Rim">The dark rim round the plate.</param>
/// <param name="Rivet">Width and height of each of the four rivets.</param>
/// <param name="Inset">How far the rivets sit from the plate's edge.</param>
public readonly record struct MapIronPlate(int Side, int Rim, int Rivet, int Inset)
{
    private const int RimWidth = 1;

    // Of the height of the padlock and the skull: below the width of the padlock's body (0.7).
    private const float ShareOfMark = 0.65f;

    /// <summary>Width and height of the plate with its rim.</summary>
    public int Outer => Side + (2 * Rim);

    /// <summary>
    /// The plate of an iron door in a map cell <paramref name="cell"/> pixels wide, on a map whose padlock and skull are
    /// at least <paramref name="smallestMark"/> pixels high.
    /// </summary>
    public static MapIronPlate For(float cell, float smallestMark)
    {
        var square = cell * (1f - (2f * MapDoorSigns.SquareInset));
        var outer = (int)MathF.Round(MathF.Max(square, smallestMark * ShareOfMark), MidpointRounding.AwayFromZero);
        var side = Math.Max(1, outer - (2 * RimWidth));

        // Under 10 pixels two-pixel rivets would run together.
        var rivet = side >= 10 ? Math.Max(2, side / 5) : 1;
        return new MapIronPlate(side, RimWidth, rivet, Math.Max(1, side / 10));
    }
}

/// <summary>How a kind of door shows on the map.</summary>
/// <param name="Colour">The colour of its square while it is closed and not barred.</param>
/// <param name="Mark">What is drawn on the square.</param>
/// <param name="MarkStaysOpen">True if the mark stays once the door is open.</param>
public readonly record struct MapDoorSign(HudColor Colour, MapDoorMark Mark, bool MarkStaysOpen = false)
{
    /// <summary>The mark of a door that is <paramref name="open"/> or not.</summary>
    public MapDoorMark MarkFor(bool open) => open && !MarkStaysOpen ? MapDoorMark.None : Mark;
}

/// <summary>The signs of the map's doors, one entry per <see cref="DoorKind"/>.</summary>
public static class MapDoorSigns
{
    /// <summary>The gap between a door's square and the edge of its map cell, as a share of the cell, on every side.</summary>
    public const float SquareInset = 0.15f;

    private static readonly HudColor Wood = new(150, 104, 62);

    private static readonly IReadOnlyDictionary<DoorKind, MapDoorSign> Signs = new Dictionary<DoorKind, MapDoorSign>
    {
        [DoorKind.Normal] = new(Wood, MapDoorMark.None),
        [DoorKind.Iron] = new(new(112, 138, 176), MapDoorMark.IronPlate),
        [DoorKind.Locked] = new(new(220, 180, 70), MapDoorMark.Padlock),
        [DoorKind.Boss] = new(new(210, 40, 44), MapDoorMark.Skull, MarkStaysOpen: true),

        // A cracked wall shows only once it is broken, and then it is an open passage.
        [DoorKind.Cracked] = new(Wood, MapDoorMark.None),
    };

    /// <summary>The sign of a door of <paramref name="kind"/>.</summary>
    public static MapDoorSign Of(DoorKind kind) => Signs[kind];
}
