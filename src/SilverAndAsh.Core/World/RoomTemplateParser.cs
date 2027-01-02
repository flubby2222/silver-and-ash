using System.Collections.Immutable;
using System.Globalization;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Reads room templates. The symbols are those of the level format (see <see cref="LevelParser"/>) plus:
/// <list type="bullet">
///   <item>a small letter – floor with a place for a prop (<see cref="PropLibrary.Sets"/>, not in the boss room): a large
///   one stands there in every run, a small one in some (<see cref="PropScatter"/>).</item>
///   <item><c>+</c> – door slot: a place on the outer wall where the generator may put a door.
///   Must sit on a side (not in a corner) with floor right behind it - in rooms (not corridors) also to the
///   left and right of that cell, so a door never sits flush with a side wall. Unused slots stay walls.</item>
/// </list>
/// The outer ring of a template is always wall or door slot. Rooms with a single entrance (the boss room) have
/// exactly one door slot.
/// 'T' is the boss's place (only in the boss room, at most one). 'G' and 'B' are the points for enemies on the ground and
/// for bats (issue #1012, not in treasure and secret rooms), 'C' places for a chest (only in combat,
/// treasure and secret rooms; treasure and secret rooms need at least one), 'P' the player start (only in the start room).
/// Training dummies ('D') are not allowed in rooms. The ceiling height comes from the kind of room, unless the file
/// names its own above the first row: <c>ceiling: 4.5</c> (metres, issue #1405). There, too, stand what the room is built
/// around (issue #1011): <c>layout: nodes</c>, <c>concept: breach</c> and <c>idea:</c> with the concept in one sentence.
/// <c>entrance: short</c> says that the room is too small to keep its enemy points out of a player's reach (issue #1012).
/// Full description: docs/level-format.md.
/// </summary>
public static class RoomTemplateParser
{
    private static readonly string AllowedSymbols = string.Join(
        ", ", "# .+P123_GBCT".Concat(PropLibrary.Sets.Select(set => set.Symbol)).Select(symbol => $"'{symbol}'"));

    // A line with this sign above the rows is a setting of the room, never a row: rows have no colon.
    private const char SettingSign = ':';

    /// <summary>
    /// Reads every template below <paramref name="directory"/>. Each sub-folder names the kind of room
    /// (start, combat, corridor, boss), each .txt file in it is one template.
    /// Throws <see cref="LevelFormatException"/> for an unknown folder or a broken template.
    /// </summary>
    public static IReadOnlyList<RoomTemplate> LoadAll(string directory)
    {
        var rooms = new List<RoomTemplate>();
        foreach (var folder in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            var folderName = Path.GetFileName(folder);
            // The antechamber's layout is built in (issue #565): a folder for it would be ignored, so it is refused.
            if (!Enum.TryParse<RoomKind>(folderName, ignoreCase: true, out var kind) || !Enum.IsDefined(kind) || kind == RoomKind.Antechamber)
            {
                var kinds = string.Join(", ", Enum.GetValues<RoomKind>()
                    .Where(known => known != RoomKind.Antechamber)
                    .Select(known => known.ToString().ToLowerInvariant()));
                throw new LevelFormatException(folderName, 0, $"Unknown kind of room. Folders may be: {kinds}.");
            }

            foreach (var file in Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal))
            {
                var room = Parse(File.ReadAllText(file), kind, $"{folderName}/{Path.GetFileName(file)}");
                rooms.Add(RoomFittingsParser.WithFittingsBeside(room, file));
            }

            CheckFittingsHaveRooms(folder, folderName);
        }

        return rooms;
    }

    // Fittings without their room would be left out without a word.
    private static void CheckFittingsHaveRooms(string folder, string folderName)
    {
        foreach (var fittings in Directory.GetFiles(folder, $"*{RoomFittingsParser.Extension}").Order(StringComparer.Ordinal))
        {
            if (!File.Exists(Path.ChangeExtension(fittings, ".txt")))
            {
                throw new LevelFormatException($"{folderName}/{Path.GetFileName(fittings)}", 0, "There is no room of this name beside these fittings.");
            }
        }
    }

    /// <summary>
    /// Reads one template of kind <paramref name="kind"/> from <paramref name="text"/>.
    /// <paramref name="name"/> (e.g. "combat/pillars.txt") appears in error messages.
    /// The steps run in a fixed order, and the first problem found is the one reported: the settings above the rows,
    /// then the cells from the top left, row by row, then what the whole room needs (chest, player start), the edge, the
    /// door slots, the floor.
    /// </summary>
    public static RoomTemplate Parse(string text, RoomKind kind, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(name);

        var lines = SplitLines(text);
        var settings = ReadSettings(lines, kind, name);
        var rows = lines.Skip(settings.Lines).ToList();
        if (rows.Count == 0)
        {
            throw new LevelFormatException(name, 0, "The room is empty.");
        }

        var scan = new RoomScan(name, kind, rows.Max(line => line.Length), rows.Count, settings.Lines, settings.Ceiling);
        CheckNoSettingsAmongRows(scan, rows);
        ScanCells(scan, rows);
        CheckRequiredPlaces(scan);
        CheckEdgeIsClosed(scan);

        var doorSlots = scan.DoorCells.Select(cell => ToDoorSlot(scan, cell)).ToList();
        CheckDoorCount(scan, doorSlots.Count);
        CheckFloorIsConnected(scan);

        return new RoomTemplate(
            name, kind, scan.Cells, scan.Ceiling, doorSlots, scan.GhoulSlots, scan.BatSlots, scan.ChestSlots, scan.PlayerStart,
            scan.BossSlots, scan.PropSlots) { HasShortEntrance = settings.HasShortEntrance }.WithConcept(settings.Layout, settings.Concept, settings.Idea);
    }

    // The settings above the first row, one per line; blank lines around them are not rows.
    private static RoomSettings ReadSettings(List<string> lines, RoomKind kind, string name)
    {
        var settings = new RoomSettings { Ceiling = RoomTemplate.CeilingFor(kind) };
        var named = new HashSet<string>(StringComparer.Ordinal);
        while (NextWrittenLine(lines, settings.Lines) is { } next && lines[next].Contains(SettingSign))
        {
            var line = lines[next];
            var number = next + 1;
            var sign = line.IndexOf(SettingSign, StringComparison.Ordinal);
            var key = line[..sign].Trim();
            if (!SettingReaders.TryGetValue(key, out var readSetting))
            {
                throw new LevelFormatException(
                    name, number, $"Unknown setting '{key}'. Allowed: {string.Join(", ", SettingReaders.Keys.Order(StringComparer.Ordinal).Select(known => $"'{known}'"))}.");
            }

            if (!named.Add(key))
            {
                throw new LevelFormatException(name, number, $"Second '{key}' line; name it only once.");
            }

            readSetting(settings, line[(sign + 1)..].Trim(), kind, problem => new LevelFormatException(name, number, problem));
            settings.Lines = number;
        }

        if (settings.Lines > 0)
        {
            settings.Lines = NextWrittenLine(lines, settings.Lines) ?? lines.Count;
        }

        CheckConceptIsWhole(settings, named, name);
        return settings;
    }

    // The index of the first line from start on that is not blank, or null.
    private static int? NextWrittenLine(List<string> lines, int start)
    {
        for (var index = start; index < lines.Count; index++)
        {
            if (!string.IsNullOrWhiteSpace(lines[index]))
            {
                return index;
            }
        }

        return null;
    }

    // What each setting does when it is read. A new setting is a new entry and a new method.
    private static readonly ImmutableDictionary<string, Action<RoomSettings, string, RoomKind, Func<string, LevelFormatException>>> SettingReaders =
        new Dictionary<string, Action<RoomSettings, string, RoomKind, Func<string, LevelFormatException>>>(StringComparer.Ordinal)
        {
            ["ceiling"] = ReadCeiling,
            ["layout"] = ReadLayout,
            ["concept"] = ReadConcept,
            ["idea"] = ReadIdea,
            ["entrance"] = ReadEntrance,
        }.ToImmutableDictionary(StringComparer.Ordinal);

    private const string NoConcept = "none";

    // Rooms with a fight have a layout and a concept; the others may only say that they have none (issue #1011).
    private static bool MayHaveConcept(RoomKind kind) => kind is RoomKind.Combat or RoomKind.Boss;

    private static void ReadLayout(RoomSettings settings, string value, RoomKind kind, Func<string, LevelFormatException> error)
    {
        var layouts = Enum.GetValues<RoomLayout>().ToDictionary(layout => layout.ToString().ToLowerInvariant(), StringComparer.Ordinal);
        if (!layouts.TryGetValue(value, out var layout))
        {
            throw error($"'{value}' is no layout. Allowed: {string.Join(", ", layouts.Keys.Select(known => $"'{known}'"))}.");
        }

        if (layout != RoomLayout.None && !MayHaveConcept(kind))
        {
            throw error($"A {kind.ToString().ToLowerInvariant()} room has no fight: its layout is '{NoConcept}'.");
        }

        settings.Layout = layout;
    }

    // A short name, so two rooms with the same concept are written the same way.
    private static void ReadConcept(RoomSettings settings, string value, RoomKind kind, Func<string, LevelFormatException> error)
    {
        if (value.Length == 0 || !value.All(sign => char.IsAsciiLetterLower(sign) || sign == '-'))
        {
            throw error($"'{value}' is no name of a concept; write small letters and '-', e.g. 'concept: four-blocks', or '{NoConcept}'.");
        }

        if (value != NoConcept && !MayHaveConcept(kind))
        {
            throw error($"A {kind.ToString().ToLowerInvariant()} room has no fight: its concept is '{NoConcept}'.");
        }

        settings.Concept = value == NoConcept ? null : value;
    }

    private static void ReadIdea(RoomSettings settings, string value, RoomKind kind, Func<string, LevelFormatException> error) =>
        settings.Idea = value.Length > 0 ? value : throw error("The idea is empty; say in one sentence what makes the room special.");

    private static void ReadEntrance(RoomSettings settings, string value, RoomKind kind, Func<string, LevelFormatException> error) =>
        settings.HasShortEntrance = value == "short" ? true : throw error($"'{value}' is no entrance; write 'entrance: short' or leave the line out.");

    // Layout, concept and idea only make sense together: all three or none of them.
    private static void CheckConceptIsWhole(RoomSettings settings, HashSet<string> named, string name)
    {
        if (named.Contains("layout") != named.Contains("concept"))
        {
            throw new LevelFormatException(name, 0, "'layout' and 'concept' belong together: name both or neither.");
        }

        var hasConcept = settings.Concept is not null;
        if (hasConcept != (settings.Layout != RoomLayout.None) || hasConcept != (settings.Idea is not null))
        {
            throw new LevelFormatException(
                name, 0, $"A room has a layout, a concept and an idea, or 'layout: {NoConcept}' and 'concept: {NoConcept}' without an idea.");
        }
    }

    // The ceiling height in metres, written with a point.
    private static void ReadCeiling(RoomSettings settings, string value, RoomKind kind, Func<string, LevelFormatException> error)
    {
        const NumberStyles Style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!float.TryParse(value, Style, CultureInfo.InvariantCulture, out var metres) || !float.IsFinite(metres))
        {
            throw error($"'{value}' is no ceiling height; write metres with a point, e.g. 'ceiling: 4.5'.");
        }

        var lowest = RoomTemplate.MinCeilingFor(kind);
        if (metres < lowest || metres > RoomTemplate.MaxCeilingHeight)
        {
            throw error(string.Create(
                CultureInfo.InvariantCulture,
                $"A ceiling of {metres} m is not allowed in a {kind.ToString().ToLowerInvariant()} room: between {lowest} m and {RoomTemplate.MaxCeilingHeight} m."));
        }

        settings.Ceiling = metres;
    }

    // A setting below the first row would be read as a row and fail with a puzzling "unknown symbol".
    private static void CheckNoSettingsAmongRows(RoomScan scan, List<string> rows)
    {
        for (var z = 0; z < rows.Count; z++)
        {
            if (rows[z].Contains(SettingSign))
            {
                throw new LevelFormatException(
                    scan.Name, scan.LineOf(z), "A setting like 'ceiling: 4.5' must stand above the first row of the room.");
            }
        }
    }

    // The lines of the text without the blank ones at the end.
    private static List<string> SplitLines(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n').ToList();
        while (lines.Count > 0 && lines[^1].Trim().Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    // Reads every cell, row by row from the top left; a line shorter than the widest one is padded with wall.
    private static void ScanCells(RoomScan scan, List<string> lines)
    {
        for (var z = 0; z < scan.Depth; z++)
        {
            for (var x = 0; x < scan.Width; x++)
            {
                var symbol = x < lines[z].Length ? lines[z][x] : '#';
                scan.Cells[x, z] = CellOf(scan, symbol, x, z);
                if (PlaceReaders.TryGetValue(symbol, out var readPlace))
                {
                    readPlace(scan, x, z);
                }
            }
        }
    }

    private static Cell CellOf(RoomScan scan, char symbol, int x, int z)
    {
        if (symbol is '#' or ' ' or '+')
        {
            return Cell.Wall;
        }

        var floor = symbol switch
        {
            'D' => null,
            'C' => Cell.DefaultFloorHeight,
            _ when PropLibrary.SetFor(symbol) is not null => Cell.DefaultFloorHeight,
            _ => LevelParser.FloorHeightOf(symbol),
        };

        return floor is { } height
            ? new Cell(false, height, scan.Ceiling)
            : throw Error(scan, x, z, $"Unknown symbol '{symbol}' in column {x + 1}. Allowed: {AllowedSymbols}.");
    }

    // What each symbol that marks a place does when it is read. A new kind of place is a new entry and a new method.
    private static readonly ImmutableDictionary<char, Action<RoomScan, int, int>> PlaceReaders =
        new Dictionary<char, Action<RoomScan, int, int>>
        {
            ['+'] = ReadDoorSlot,
            ['G'] = ReadGhoulPlace,
            ['B'] = ReadBatPlace,
            ['C'] = ReadChestPlace,
            ['T'] = ReadBossPlace,
            ['P'] = ReadPlayerStart,
        }
        .Concat(PropLibrary.Sets.Select(set => KeyValuePair.Create(set.Symbol, PropPlaceReader(set.Symbol))))
        .ToImmutableDictionary();

    private static Action<RoomScan, int, int> PropPlaceReader(char symbol) => (scan, x, z) =>
    {
        // Gorm needs the room of his fight: no prop in it.
        if (scan.Kind == RoomKind.Boss)
        {
            throw Error(scan, x, z, $"The boss room has no props - no '{symbol}' (column {x + 1}).");
        }

        scan.PropSlots.Add(new PropSlot(x, z, symbol));
    };

    private static void ReadDoorSlot(RoomScan scan, int x, int z) => scan.DoorCells.Add((x, z));

    private static void ReadGhoulPlace(RoomScan scan, int x, int z)
    {
        RefuseEnemyInHoard(scan, 'G', x, z);
        scan.GhoulSlots.Add((x, z));
    }

    private static void ReadBatPlace(RoomScan scan, int x, int z)
    {
        RefuseEnemyInHoard(scan, 'B', x, z);
        scan.BatSlots.Add((x, z));
    }

    private static void RefuseEnemyInHoard(RoomScan scan, char symbol, int x, int z)
    {
        if (scan.Kind.IsHoard())
        {
            throw Error(scan, x, z, $"A {scan.Kind.ToString().ToLowerInvariant()} room has no enemies - no '{symbol}' (column {x + 1}).");
        }
    }

    private static void ReadChestPlace(RoomScan scan, int x, int z)
    {
        if (scan.Kind != RoomKind.Combat && !scan.Kind.IsHoard())
        {
            throw Error(scan, x, z, $"Only combat, treasure and secret rooms may have a chest place 'C' (column {x + 1}).");
        }

        scan.ChestSlots.Add((x, z));
    }

    private static void ReadBossPlace(RoomScan scan, int x, int z)
    {
        if (scan.Kind != RoomKind.Boss)
        {
            throw Error(scan, x, z, $"Only the boss room may have a place for the boss 'T' (column {x + 1}).");
        }

        if (scan.BossSlots.Count > 0)
        {
            throw Error(scan, x, z, $"Second boss place 'T' in column {x + 1}.");
        }

        scan.BossSlots.Add((x, z));
    }

    private static void ReadPlayerStart(RoomScan scan, int x, int z)
    {
        if (scan.Kind != RoomKind.Start)
        {
            throw Error(scan, x, z, $"Only the start room may have a player start 'P' (column {x + 1}).");
        }

        if (scan.PlayerStart is not null)
        {
            throw Error(scan, x, z, $"Second player start 'P' in column {x + 1}.");
        }

        scan.PlayerStart = (x, z);
    }

    // What a kind of room must have at least once: a chest place in treasure and secret rooms, the start in the start room.
    private static void CheckRequiredPlaces(RoomScan scan)
    {
        if (scan.Kind.IsHoard() && scan.ChestSlots.Count == 0)
        {
            throw new LevelFormatException(scan.Name, 0, $"A {scan.Kind.ToString().ToLowerInvariant()} room needs at least one chest place 'C'.");
        }

        if (scan.Kind == RoomKind.Start && scan.PlayerStart is null)
        {
            throw new LevelFormatException(scan.Name, 0, "A start room needs a player start 'P'.");
        }
    }

    private static void CheckDoorCount(RoomScan scan, int doorCount)
    {
        if (doorCount == 0)
        {
            throw new LevelFormatException(scan.Name, 0, "The room has no door slot '+'.");
        }

        if (scan.Kind.HasSingleEntrance() && doorCount != 1)
        {
            throw new LevelFormatException(
                scan.Name, 0, $"A {scan.Kind.ToString().ToLowerInvariant()} room needs exactly one door slot '+', but this one has {doorCount}.");
        }
    }

    private static DoorSlot ToDoorSlot(RoomScan scan, (int X, int Z) cell)
    {
        var (cells, kind) = (scan.Cells, scan.Kind);
        var (x, z) = cell;
        var lastX = cells.GetLength(0) - 1;
        var lastZ = cells.GetLength(1) - 1;
        var onWestOrEast = x == 0 || x == lastX;
        var onNorthOrSouth = z == 0 || z == lastZ;

        if (onWestOrEast && onNorthOrSouth)
        {
            throw Error(scan, x, z, $"Door slot '+' in column {x + 1} sits in a corner; a door needs a side.");
        }

        if (!onWestOrEast && !onNorthOrSouth)
        {
            throw Error(scan, x, z, $"Door slot '+' in column {x + 1} is not on the edge of the room.");
        }

        var (side, behindX, behindZ) =
            z == 0 ? (RoomSide.North, x, z + 1)
            : z == lastZ ? (RoomSide.South, x, z - 1)
            : x == 0 ? (RoomSide.West, x + 1, z)
            : (RoomSide.East, x - 1, z);

        if (cells[behindX, behindZ].IsSolid)
        {
            throw Error(scan, x, z, $"The cell behind door slot '+' in column {x + 1} must be floor.");
        }

        // In a room you never walk in right along a side wall: the cells left and right behind the door are floor
        // too. Corridors are one cell wide, there the door sits between the corridor walls.
        var (besideX, besideZ) = side is RoomSide.North or RoomSide.South ? (1, 0) : (0, 1);
        if (kind != RoomKind.Corridor
            && (cells[behindX - besideX, behindZ - besideZ].IsSolid || cells[behindX + besideX, behindZ + besideZ].IsSolid))
        {
            throw Error(scan, x, z, $"The cells beside the floor behind door slot '+' in column {x + 1} must be floor, too - a door may not sit flush with a side wall.");
        }

        return new DoorSlot(x, z, side);
    }

    // The outer ring is wall or door slot: rooms never open onto the outside, and joined rooms meet wall on wall.
    private static void CheckEdgeIsClosed(RoomScan scan)
    {
        var cells = scan.Cells;
        var lastX = cells.GetLength(0) - 1;
        var lastZ = cells.GetLength(1) - 1;
        for (var z = 0; z <= lastZ; z++)
        {
            for (var x = 0; x <= lastX; x++)
            {
                if ((x == 0 || x == lastX || z == 0 || z == lastZ) && !cells[x, z].IsSolid)
                {
                    throw Error(scan, x, z, $"Floor on the edge of the room in column {x + 1}; the edge must be wall or a door slot '+'.");
                }
            }
        }
    }

    // Every walkable cell must be reachable from every other one, or enemies and loot could end up out of reach.
    private static void CheckFloorIsConnected(RoomScan scan)
    {
        var cells = scan.Cells;
        var width = cells.GetLength(0);
        var depth = cells.GetLength(1);
        var floorCells = new List<(int X, int Z)>();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!cells[x, z].IsSolid)
                {
                    floorCells.Add((x, z));
                }
            }
        }

        if (floorCells.Count == 0)
        {
            return;
        }

        var reached = new HashSet<(int X, int Z)> { floorCells[0] };
        var open = new Queue<(int X, int Z)>(reached);
        while (open.TryDequeue(out var cell))
        {
            foreach (var next in new[]
                     {
                         (cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1),
                     })
            {
                if (next.Item1 >= 0 && next.Item1 < width && next.Item2 >= 0 && next.Item2 < depth
                    && !cells[next.Item1, next.Item2].IsSolid && reached.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        foreach (var cut in floorCells.Where(cell => !reached.Contains(cell)).Take(1))
        {
            throw Error(
                scan, cut.X, cut.Z, $"The floor is not connected: column {cut.X + 1} can't be reached from the rest.");
        }
    }

    private static LevelFormatException Error(RoomScan scan, int x, int z, string problem) =>
        new(scan.Name, scan.LineOf(z), problem);

    // What the settings above the rows say, and how many lines of the file they take.
    private sealed class RoomSettings
    {
        public float Ceiling { get; set; }

        public RoomLayout Layout { get; set; }

        public string? Concept { get; set; }

        public string? Idea { get; set; }

        public bool HasShortEntrance { get; set; }

        public int Lines { get; set; }
    }

    // What Parse has read so far.
    private sealed class RoomScan(string name, RoomKind kind, int width, int depth, int linesAbove, float ceiling)
    {
        // The line in the file (1-based) of row z, counted below the settings.
        public int LineOf(int z) => linesAbove + z + 1;

        public string Name { get; } = name;

        public RoomKind Kind { get; } = kind;

        public int Width { get; } = width;

        public int Depth { get; } = depth;

        public float Ceiling { get; } = ceiling;

        public Cell[,] Cells { get; } = new Cell[width, depth];

        public List<(int X, int Z)> DoorCells { get; } = [];

        public List<(int X, int Z)> GhoulSlots { get; } = [];

        public List<(int X, int Z)> BatSlots { get; } = [];

        public List<(int X, int Z)> ChestSlots { get; } = [];

        public List<(int X, int Z)> BossSlots { get; } = [];

        public List<PropSlot> PropSlots { get; } = [];

        public (int X, int Z)? PlayerStart { get; set; }
    }
}
