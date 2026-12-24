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
