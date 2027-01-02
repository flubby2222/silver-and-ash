namespace SilverAndAsh.Core.World;

/// <summary>A place for a prop in a room (issue #1443): the cell and the symbol of what stands there (<see cref="PropLibrary.Sets"/>).</summary>
public readonly record struct PropSlot(int X, int Z, char Symbol);

/// <summary>
/// A hand-built room read from a file in assets/rooms/. The level generator picks templates with the
/// world's seed, turns or mirrors them and joins them at their door slots. Immutable: turning or
/// mirroring returns a new template. Read templates with <see cref="RoomTemplateParser"/>.
/// </summary>
public sealed class RoomTemplate
{
    /// <summary>Ceiling height of rooms (high enough for the air dash), in metres. Corridors use the standard height.</summary>
    public const float RoomCeilingHeight = 6f;

    /// <summary>The lowest ceiling a template may name (issue #1405), in metres: as high as a doorway.</summary>
    public const float MinCeilingHeight = Cell.DefaultCeilingHeight;

    /// <summary>The highest ceiling a template may name (issue #1405), in metres: a room with two floors.</summary>
    public const float MaxCeilingHeight = 8f;

    private readonly Cell[,] _cells;

    internal RoomTemplate(
        string name,
        RoomKind kind,
        Cell[,] cells,
        float ceilingHeight,
        IReadOnlyList<DoorSlot> doorSlots,
        IReadOnlyList<(int X, int Z)> ghoulSlots,
        IReadOnlyList<(int X, int Z)> batSlots,
        IReadOnlyList<(int X, int Z)> chestSlots,
        (int X, int Z)? playerStart,
        IReadOnlyList<(int X, int Z)>? bossSlots = null,
        IReadOnlyList<PropSlot>? propSlots = null)
    {
        Name = name;
        Kind = kind;
        _cells = cells;
        CeilingHeight = ceilingHeight;
        DoorSlots = doorSlots;
        GhoulSlots = ghoulSlots;
        BatSlots = batSlots;
        ChestSlots = chestSlots;
        BossSlots = bossSlots ?? [];
        PropSlots = propSlots ?? [];
        PlayerStart = playerStart;
    }

    /// <summary>Where the template came from, e.g. "combat/pillars.txt". Used in messages and logs.</summary>
    public string Name { get; }

    public RoomKind Kind { get; }

    /// <summary>Number of cells from west to east.</summary>
    public int Width => _cells.GetLength(0);

    /// <summary>Number of cells from north to south.</summary>
    public int Depth => _cells.GetLength(1);

    /// <summary>
    /// The ceiling height of every walkable cell in metres: the one the file names (<c>ceiling: 4.5</c>, issue #1405),
    /// without a name the one of the kind of room (<see cref="CeilingFor"/>).
    /// </summary>
    public float CeilingHeight { get; }

    /// <summary>How the room is laid out (<c>layout: nodes</c>, issue #1011); <see cref="RoomLayout.None"/> if the file names none.</summary>
    public RoomLayout Layout { get; private init; }

    /// <summary>
    /// The short name of what makes the fight in this room special (<c>concept: breach</c>, issue #1011), or null for a
    /// room without one. Two combat rooms of the same concept never follow each other (<see cref="LevelGenerator"/>).
    /// </summary>
    public string? Concept { get; private init; }

    /// <summary>The <see cref="Concept"/> in one sentence (<c>idea: ...</c>), or null for a room without one.</summary>
    public string? Idea { get; private init; }

    /// <summary>
    /// True for a room too small for its enemies to come out beyond the reach of a player in an entrance zone
    /// (<c>entrance: short</c>, issue #1012): there some of them still move when the grates fall (issue #987).
    /// </summary>
    public bool HasShortEntrance { get; internal init; }

    /// <summary>Places on the outer wall where a door may go.</summary>
    public IReadOnlyList<DoorSlot> DoorSlots { get; }

    /// <summary>The points for enemies on the ground ('G', issue #1012); <see cref="RoomPoint"/> gives them their names.</summary>
    public IReadOnlyList<(int X, int Z)> GhoulSlots { get; }

    /// <summary>The points above which a bat hovers ('B', issue #1012).</summary>
    public IReadOnlyList<(int X, int Z)> BatSlots { get; }

    /// <summary>Cells where a chest may stand ('C'); Chests are placed only in treasure and secret rooms
    /// (issue #1568); the places of combat rooms stay free for the other fixtures.</summary>
    public IReadOnlyList<(int X, int Z)> ChestSlots { get; }

    /// <summary>The boss's place ('T'); only the boss room has one.</summary>
    public IReadOnlyList<(int X, int Z)> BossSlots { get; }

    /// <summary>The places for props, set by hand (issue #1443); none in the boss room.</summary>
    public IReadOnlyList<PropSlot> PropSlots { get; }

    /// <summary>The player start ('P'); only the start room has one.</summary>
    public (int X, int Z)? PlayerStart { get; }

    /// <summary>The fixed fittings of the room (issue #1585), turned and mirrored with it, or null if it has none.</summary>
    public RoomFittings? Fittings => _fittings?.Value;

    // Worked out when asked for: a level tries every template in eight positions and builds with one.
    private Lazy<RoomFittings>? _fittings;

    /// <summary>This template with <paramref name="fittings"/>.</summary>
    internal RoomTemplate WithFittings(RoomFittings fittings)
    {
        var fitted = Transformed(Width, Depth, (x, z) => (x, z), side => side);
        fitted._fittings = new Lazy<RoomFittings>(fittings);
        return fitted;
    }

    /// <summary>This template with another layout and concept; <paramref name="idea"/> is the concept in one sentence (both null: none).</summary>
    public RoomTemplate WithConcept(RoomLayout layout, string? concept, string? idea) => new(
        Name, Kind, _cells, CeilingHeight, DoorSlots, GhoulSlots, BatSlots, ChestSlots, PlayerStart, BossSlots, PropSlots)
    {
        Layout = layout,
        Concept = concept,
        Idea = idea,
        HasShortEntrance = HasShortEntrance,
        _fittings = _fittings,
    };

    /// <summary>The ceiling height of rooms of <paramref name="kind"/> whose file names none.</summary>
    public static float CeilingFor(RoomKind kind) =>
        kind == RoomKind.Corridor ? Cell.DefaultCeilingHeight : RoomCeilingHeight;

    /// <summary>
    /// The lowest ceiling a template of <paramref name="kind"/> may name. The boss room needs the full room height: Gorm's
    /// raised club nearly reaches it.
    /// </summary>
    public static float MinCeilingFor(RoomKind kind) =>
        kind == RoomKind.Boss ? RoomCeilingHeight : MinCeilingHeight;

    /// <summary>The cell at column <paramref name="x"/>, row <paramref name="z"/> (both 0-based).</summary>
    public Cell CellAt(int x, int z) => _cells[x, z];

    /// <summary>
    /// The template turned clockwise (seen from above) by <paramref name="quarterTurns"/> quarter turns.
    /// Negative values turn anticlockwise. Door slots turn with the room: a north door becomes an east door.
    /// </summary>
    public RoomTemplate Rotated(int quarterTurns)
    {
        var turns = ((quarterTurns % 4) + 4) % 4;
        var room = this;
        for (var i = 0; i < turns; i++)
        {
            room = room.TurnedOnce();
        }

        return room;
    }

    /// <summary>The template mirrored from west to east. East and west doors swap sides.</summary>
    public RoomTemplate Mirrored()
    {
        var width = Width;
        return WithFittingsOf(FittingMove.Mirror(width), Transformed(
            width,
            Depth,
            (x, z) => (width - 1 - x, z),
            side => side switch
            {
                RoomSide.East => RoomSide.West,
                RoomSide.West => RoomSide.East,
                _ => side,
            }));
    }

    // The moved room with the fittings of this one moved the same way.
    private RoomTemplate WithFittingsOf(FittingMove move, RoomTemplate moved)
    {
        moved._fittings = _fittings is { } fittings ? new Lazy<RoomFittings>(() => fittings.Value.Moved(move)) : null;
        return moved;
    }

    // One clockwise quarter turn: the top row becomes the right column.
    private RoomTemplate TurnedOnce()
    {
        var depth = Depth;
        return WithFittingsOf(
            FittingMove.Turn(depth), Transformed(depth, Width, (x, z) => (depth - 1 - z, x), side => (RoomSide)(((int)side + 1) % 4)));
    }

    private RoomTemplate Transformed(
        int newWidth, int newDepth, Func<int, int, (int X, int Z)> move, Func<RoomSide, RoomSide> turnSide)
    {
        var cells = new Cell[newWidth, newDepth];
        for (var x = 0; x < Width; x++)
        {
            for (var z = 0; z < Depth; z++)
            {
                var (newX, newZ) = move(x, z);
                cells[newX, newZ] = _cells[x, z];
            }
        }

        (int X, int Z) Move((int X, int Z) cell) => move(cell.X, cell.Z);

        return new RoomTemplate(
            Name,
            Kind,
            cells,
            CeilingHeight,
            DoorSlots.Select(slot =>
            {
                var (newX, newZ) = move(slot.X, slot.Z);
                return new DoorSlot(newX, newZ, turnSide(slot.Side));
            }).ToList(),
            GhoulSlots.Select(Move).ToList(),
            BatSlots.Select(Move).ToList(),
            ChestSlots.Select(Move).ToList(),
            PlayerStart is { } start ? Move(start) : null,
            BossSlots.Select(Move).ToList(),
            PropSlots.Select(slot =>
            {
                var (newX, newZ) = move(slot.X, slot.Z);
                return slot with { X = newX, Z = newZ };
            }).ToList())
        {
            Layout = Layout,
            Concept = Concept,
            Idea = Idea,
            HasShortEntrance = HasShortEntrance,
        };
    }
}
