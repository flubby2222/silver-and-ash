using System.Globalization;
using System.Text;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1162 (part 2): <see cref="RoomTemplateParser.Parse"/> is split into named steps. This pins down what it did
/// before - the result for every template under assets/rooms/ and for a handful of odd ones, the exact message of every
/// error branch, and which error comes first when a template has two. The expected texts are what the old code produced;
/// they use fixed values (heights, sizes), no balancing values.
/// </summary>
public class RoomTemplateParseCharacterizationTests
{
    private const string Name = "r";

    private static string Room(params string[] rows) => string.Join("\n", rows);

    private static string Describe(RoomTemplate room)
    {
        static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        static string Places(IEnumerable<(int X, int Z)> cells) => cells.Any() ? string.Join(" ", cells.Select(cell => $"{cell.X},{cell.Z}")) : "-";

        var text = new StringBuilder();
        text.AppendLine($"{room.Name} {room.Kind} {room.Width}x{room.Depth} ceiling {Number(room.CeilingHeight)}");
        var floorCeilings = new SortedSet<string>();
        for (var z = 0; z < room.Depth; z++)
        {
            var row = new StringBuilder();
            for (var x = 0; x < room.Width; x++)
            {
                var cell = room.CellAt(x, z);
                if (cell.IsSolid)
                {
                    row.Append('#');
                    continue;
                }

                floorCeilings.Add(Number(cell.CeilingHeight));
                row.Append(cell.FloorHeight switch
                {
                    0f => '.',
                    0.25f => '1',
                    0.5f => '2',
                    0.75f => '3',
                    -1f => '_',
                    _ => '?',
                });
            }

            text.AppendLine(row.ToString());
        }

        text.AppendLine($"floor ceilings {string.Join(" ", floorCeilings)}");
        text.AppendLine($"doors {string.Join(" ", room.DoorSlots.Select(slot => $"{slot.X},{slot.Z}:{slot.Side}"))}");
        text.AppendLine($"ghouls {Places(room.GhoulSlots)}");
        text.AppendLine($"bats {Places(room.BatSlots)}");
        text.AppendLine($"chests {Places(room.ChestSlots)}");
        text.AppendLine($"boss {Places(room.BossSlots)}");
        text.AppendLine($"player {(room.PlayerStart is { } start ? $"{start.X},{start.Z}" : "-")}");
        return text.ToString();
    }

    private static string Join(IEnumerable<string> blocks) => string.Join("\n", blocks).ReplaceLineEndings("\n").TrimEnd('\n');

    // ---- results -----------------------------------------------------------------------------------------------

    [Fact]
    public void Every_template_in_assets_is_read_as_it_always_was()
    {
        var rooms = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

        Assert.Equal(AssetRooms.ReplaceLineEndings("\n"), Join(rooms.Select(Describe)));
    }

    [Fact]
    public void Odd_but_valid_templates_are_read_as_they_always_were()
    {
        var blocks = Valid().Select(row => Describe(RoomTemplateParser.Parse(row.Text, row.Kind, Name)));

        Assert.Equal(ValidRooms.ReplaceLineEndings("\n"), Join(blocks));
    }

    private static IEnumerable<(string Label, RoomKind Kind, string Text)> Valid()
    {
        // door slots on all four sides, ghouls, a bat, a chest
        yield return ("combat four sides", RoomKind.Combat, Room("##+##", "#G..#", "+.B.+", "#.CG#", "##+##"));
        // platforms and a pit
        yield return ("combat heights", RoomKind.Combat, Room("##+##", "#123#", "#_.C#", "#...#", "##+##"));
        // a short line is padded with wall; a trailing blank line is dropped
        yield return ("combat ragged", RoomKind.Combat, Room("##+##", "#...#", "#.", "#...#", "##+##", "", "  "));
        // Windows line endings
        yield return ("combat crlf", RoomKind.Combat, Room("##+##", "#...#", "#...#", "#...#", "##+##").Replace("\n", "\r\n"));
        // a corridor door sits between walls
        yield return ("corridor", RoomKind.Corridor, Room("#+#", "#.#", "#+#"));
        yield return ("start", RoomKind.Start, Room("##+##", "#P..#", "#...#", "#...#", "##+##"));
        yield return ("boss", RoomKind.Boss, Room("##+##", "#...#", "#.T.#", "#...#", "#####"));
        yield return ("treasure", RoomKind.Treasure, Room("##+##", "#C..#", "#..C#", "#...#", "#####"));
        yield return ("secret", RoomKind.Secret, Room("##+##", "#...#", "#.C.#", "#...#", "#####"));
        // lines of spaces are walls, too
        yield return ("combat spaces", RoomKind.Combat, Room("  +  ", " ... ", " ... ", " ... ", "  +  "));
    }

    // ---- errors ------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Failing))]
    public void A_broken_template_says_what_it_always_said(string label, RoomKind kind, string text, string message)
    {
        _ = label;

        var error = Assert.Throws<LevelFormatException>(() => RoomTemplateParser.Parse(text, kind, Name));

        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void A_line_of_the_message_is_the_line_of_the_template()
    {
        var error = Assert.Throws<LevelFormatException>(
            () => RoomTemplateParser.Parse(Room("##+##", "#...#", "#.X.#", "#...#", "##+##"), RoomKind.Combat, Name));

        Assert.Equal(3, error.LineNumber);
    }

    [Fact]
    public void A_template_without_text_or_name_is_refused()
    {
        var noText = Assert.Throws<ArgumentNullException>(() => RoomTemplateParser.Parse(null!, RoomKind.Combat, Name));
        var noName = Assert.Throws<ArgumentNullException>(() => RoomTemplateParser.Parse("#", RoomKind.Combat, null!));

        Assert.Equal("text", noText.ParamName);
        Assert.Equal("name", noName.ParamName);
    }

    private const string Allowed = "'#', ' ', '.', '+', 'P', '1', '2', '3', '_', 'G', 'B', 'C', 'T'";

    public static TheoryData<string, RoomKind, string, string> Failing()
    {
        var data = new TheoryData<string, RoomKind, string, string>();

        void Add(string label, RoomKind kind, string text, string message) => data.Add(label, kind, text, message);

        // 5x5 room with a ghoul-free floor; the symbol under test goes to column 3 of row 2 (or as noted)
        static string With(char symbol) => Room("##+##", $"#.{symbol}.#", "#...#", "#...#", "##+##");

        Add("empty", RoomKind.Combat, "", "r: The room is empty.");
        Add("only blanks", RoomKind.Combat, "  \n\n \n", "r: The room is empty.");
        Add("unknown symbol", RoomKind.Combat, With('X'), $"r, line 2: Unknown symbol 'X' in column 3. Allowed: {Allowed}.");
        Add("training dummy", RoomKind.Combat, With('D'), $"r, line 2: Unknown symbol 'D' in column 3. Allowed: {Allowed}.");
        Add("ghoul in treasure", RoomKind.Treasure, With('G'), "r, line 2: A treasure room has no enemies - no 'G' (column 3).");
        Add("bat in secret", RoomKind.Secret, With('B'), "r, line 2: A secret room has no enemies - no 'B' (column 3).");
        Add("chest in start", RoomKind.Start, With('C'), "r, line 2: Only combat, treasure and secret rooms may have a chest place 'C' (column 3).");
        Add("chest in corridor", RoomKind.Corridor, With('C'), "r, line 2: Only combat, treasure and secret rooms may have a chest place 'C' (column 3).");
        Add("chest in boss", RoomKind.Boss, With('C'), "r, line 2: Only combat, treasure and secret rooms may have a chest place 'C' (column 3).");
        Add("boss place in combat", RoomKind.Combat, With('T'), "r, line 2: Only the boss room may have a place for the boss 'T' (column 3).");
        Add("second boss place", RoomKind.Boss, Room("##+##", "#.T.#", "#.T.#", "#...#", "#####"), "r, line 3: Second boss place 'T' in column 3.");
        Add("player start in combat", RoomKind.Combat, With('P'), "r, line 2: Only the start room may have a player start 'P' (column 3).");
        Add("second player start", RoomKind.Start, Room("##+##", "#.P.#", "#P..#", "#...#", "#####"), "r, line 3: Second player start 'P' in column 2.");
        Add("treasure without chest", RoomKind.Treasure, Room("##+##", "#...#", "#...#", "#...#", "#####"), "r: A treasure room needs at least one chest place 'C'.");
        Add("secret without chest", RoomKind.Secret, Room("##+##", "#...#", "#...#", "#...#", "#####"), "r: A secret room needs at least one chest place 'C'.");
        Add("start without player", RoomKind.Start, Room("##+##", "#...#", "#...#", "#...#", "#####"), "r: A start room needs a player start 'P'.");
        Add("floor on the edge", RoomKind.Combat, Room("#.+##", "#...#", "#...#", "#...#", "##+##"), "r, line 1: Floor on the edge of the room in column 2; the edge must be wall or a door slot '+'.");
        Add("floor on the east edge", RoomKind.Combat, Room("##+##", "#...#", "#....", "#...#", "##+##"), "r, line 3: Floor on the edge of the room in column 5; the edge must be wall or a door slot '+'.");
        Add("door in a corner", RoomKind.Combat, Room("+#+##", "#...#", "#...#", "#...#", "#####"), "r, line 1: Door slot '+' in column 1 sits in a corner; a door needs a side.");
        Add("door off the edge", RoomKind.Combat, Room("##+##", "#...#", "#.+.#", "#...#", "#####"), "r, line 3: Door slot '+' in column 3 is not on the edge of the room.");
        Add("wall behind the door", RoomKind.Combat, Room("##+##", "#.#.#", "#...#", "#...#", "#####"), "r, line 1: The cell behind door slot '+' in column 3 must be floor.");
        Add("wall behind the south door", RoomKind.Combat, Room("#####", "#...#", "#...#", "#.#.#", "##+##"), "r, line 5: The cell behind door slot '+' in column 3 must be floor.");
        Add("wall behind the west door", RoomKind.Combat, Room("#####", "#...#", "+#..#", "#...#", "#####"), "r, line 3: The cell behind door slot '+' in column 1 must be floor.");
        Add("wall behind the east door", RoomKind.Combat, Room("#####", "#...#", "#..#+", "#...#", "#####"), "r, line 3: The cell behind door slot '+' in column 5 must be floor.");
        const string Flush = "The cells beside the floor behind door slot '+' in column {0} must be floor, too - a door may not sit flush with a side wall.";
        Add("flush north door (left)", RoomKind.Combat, Room("##+##", "##..#", "#...#", "#...#", "#####"), "r, line 1: " + string.Format(Flush, 3));
        Add("flush north door (right)", RoomKind.Combat, Room("##+##", "#..##", "#...#", "#...#", "#####"), "r, line 1: " + string.Format(Flush, 3));
        Add("flush south door", RoomKind.Combat, Room("#####", "#...#", "#...#", "##..#", "##+##"), "r, line 5: " + string.Format(Flush, 3));
        Add("flush west door", RoomKind.Combat, Room("#####", "##..#", "+...#", "#...#", "#####"), "r, line 3: " + string.Format(Flush, 1));
        Add("flush east door", RoomKind.Combat, Room("#####", "#..##", "#...+", "#...#", "#####"), "r, line 3: " + string.Format(Flush, 5));
        Add("no door", RoomKind.Combat, Room("#####", "#...#", "#...#", "#...#", "#####"), "r: The room has no door slot '+'.");
        Add("boss with two doors", RoomKind.Boss, Room("##+##", "#...#", "#...#", "#...#", "##+##"), "r: A boss room needs exactly one door slot '+', but this one has 2.");
        Add("treasure with two doors", RoomKind.Treasure, Room("##+##", "#C..#", "#...#", "#...#", "##+##"), "r: A treasure room needs exactly one door slot '+', but this one has 2.");
        Add("secret with four doors", RoomKind.Secret, Room("##+##", "#C..#", "+...+", "#...#", "##+##"), "r: A secret room needs exactly one door slot '+', but this one has 4.");
        Add("floor in two parts (side by side)", RoomKind.Combat, Room("#####", "#.#.#", "+.#.#", "#.#.#", "#####"), "r, line 2: The floor is not connected: column 4 can't be reached from the rest.");
        Add("floor in two parts (one above the other)", RoomKind.Combat, Room("##+##", "#...#", "#####", "#...#", "##+##"), "r, line 4: The floor is not connected: column 2 can't be reached from the rest.");

        // Which error comes first when a template has two: the cells are read from the top left, row by row ...
        Add("two symbols: the first in reading order", RoomKind.Combat, Room("##+##", "#.T.#", "#X..#", "#...#", "##+##"), "r, line 2: Only the boss room may have a place for the boss 'T' (column 3).");
        Add("two symbols: the other way round", RoomKind.Combat, Room("##+##", "#.X.#", "#T..#", "#...#", "##+##"), $"r, line 2: Unknown symbol 'X' in column 3. Allowed: {Allowed}.");
        Add("same row: the left one", RoomKind.Combat, Room("##+##", "#PX.#", "#...#", "#...#", "##+##"), "r, line 2: Only the start room may have a player start 'P' (column 2).");
        Add("hoard enemy before unknown symbol", RoomKind.Treasure, Room("##+##", "#G.X#", "#C..#", "#...#", "#####"), "r, line 2: A treasure room has no enemies - no 'G' (column 2).");
        // ... and the checks over the whole template come in this order.
        Add("symbol before missing chest", RoomKind.Treasure, Room("##+##", "#G..#", "#...#", "#...#", "#####"), "r, line 2: A treasure room has no enemies - no 'G' (column 2).");
        Add("missing chest before open edge", RoomKind.Treasure, Room("#.+##", "#...#", "#...#", "#...#", "#####"), "r: A treasure room needs at least one chest place 'C'.");
        Add("missing player start before open edge", RoomKind.Start, Room("#.+##", "#...#", "#...#", "#...#", "#####"), "r: A start room needs a player start 'P'.");
        Add("open edge before door in a corner", RoomKind.Combat, Room("+#+##", "#...#", "#...#", "#...#", "#...#"), "r, line 5: Floor on the edge of the room in column 2; the edge must be wall or a door slot '+'.");
        Add("open edge before missing door", RoomKind.Combat, Room("#.###", "#...#", "#...#", "#...#", "#####"), "r, line 1: Floor on the edge of the room in column 2; the edge must be wall or a door slot '+'.");
        Add("door in a corner before door off the edge", RoomKind.Combat, Room("+#+##", "#...#", "#.+.#", "#...#", "#####"), "r, line 1: Door slot '+' in column 1 sits in a corner; a door needs a side.");
        Add("door off the edge before door in a corner", RoomKind.Combat, Room("##+##", "#...#", "#.+.#", "#...#", "+####"), "r, line 3: Door slot '+' in column 3 is not on the edge of the room.");
        Add("wall behind before wall beside", RoomKind.Combat, Room("##+##", "#####", "#...#", "#...#", "#####"), "r, line 1: The cell behind door slot '+' in column 3 must be floor.");
        Add("wall beside before the other door", RoomKind.Combat, Room("##+##", "##..#", "#..#+", "#...#", "#####"), "r, line 1: " + string.Format(Flush, 3));
        Add("door error before door count", RoomKind.Boss, Room("##+##", "#...#", "#.+.#", "#...#", "#####"), "r, line 3: Door slot '+' in column 3 is not on the edge of the room.");
        Add("door count before floor in two parts", RoomKind.Boss, Room("##+##", "#...#", "#####", "#...#", "##+##"), "r: A boss room needs exactly one door slot '+', but this one has 2.");
        Add("no door before floor in two parts", RoomKind.Combat, Room("#####", "#...#", "#####", "#...#", "#####"), "r: The room has no door slot '+'.");

        return data;
    }

    // ---- results as they were ----------------------------------------------------------------------------------

    private const string AssetRooms = """
        boss/great-hall.txt Boss 16x16 ceiling 6
        ################
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        #..............#
        ################
        floor ceilings 6
        doors 7,0:North
        ghouls -
        bats -
        chests -
        boss 7,12
        player -

        combat/l-hall.txt Combat 14x14 ceiling 6
        ##############
        #.....########
        #.....########
        #.....########
        #.....########
        #.....########
        #.....########
        #............#
        #............#
        #............#
        #....#####...#
        #....#####...#
        #....#####...#
        ##############
        floor ceilings 6
        doors 3,0:North 13,8:East 11,13:South
        ghouls -
        bats -
        chests 3,4
        boss -
        player -

        combat/niches.txt Combat 12x14 ceiling 6
        ############
        #..........#
        #.##....##.#
        #.#.....#..#
        #..........#
        ######.#####
        #..........#
        #..........#
        #..........#
        #.##....##.#
        #.#.....#..#
        #..........#
        #..........#
        ############
        floor ceilings 6
        doors 4,0:North 0,7:West 11,7:East 7,13:South
        ghouls -
        bats -
        chests 6,4
        boss -
        player -

        combat/pillars.txt Combat 14x12 ceiling 6
        ##############
        #............#
        #..##....##..#
        #..##....##..#
        #............#
        #............#
        #............#
        #..##....##..#
        #..##....##..#
        #............#
        #............#
        ##############
        floor ceilings 6
        doors 5,0:North 0,5:West 13,5:East 6,11:South
        ghouls -
        bats -
        chests 6,3
        boss -
        player -

        combat/t-crossing.txt Combat 16x12 ceiling 6
        ################
        #..............#
        #..............#
        #..............#
        #####......#####
        #####......#####
        #####......#####
        #####..##..#####
        #####..##..#####
        #####......#####
        #####......#####
        ################
        floor ceilings 6
        doors 0,2:West 15,2:East 7,11:South
        ghouls -
        bats -
        chests 8,6
        boss -
        player -

        corridor/bend.txt Corridor 6x6 ceiling 3.5
        ######
        #.####
        #.####
        #.####
        #....#
        ######
        floor ceilings 3.5
        doors 1,0:North 5,4:East
        ghouls -
        bats -
        chests -
        boss -
        player -

        corridor/straight.txt Corridor 3x6 ceiling 3.5
        ###
        #.#
        #.#
        #.#
        #.#
        ###
        floor ceilings 3.5
        doors 1,0:North 1,5:South
        ghouls -
        bats -
        chests -
        boss -
        player -

        corridor/zigzag.txt Corridor 7x6 ceiling 3.5
        #######
        #.#####
        #...###
        ###.###
        ###...#
        #######
        floor ceilings 3.5
        doors 1,0:North 6,4:East
        ghouls -
        bats -
        chests -
        boss -
        player -

        secret/nook.txt Secret 7x5 ceiling 6
        #######
        #.....#
        #.....#
        #.....#
        #######
        floor ceilings 6
        doors 3,0:North
        ghouls -
        bats -
        chests 3,2
        boss -
        player -

        secret/shrine.txt Secret 7x7 ceiling 6
        #######
        #.....#
        #.#.#.#
        #.....#
        #.#.#.#
        #.....#
        #######
        floor ceilings 6
        doors 0,3:West
        ghouls -
        bats -
        chests 3,3
        boss -
        player -

        start/crypt-gate.txt Start 8x8 ceiling 6
        ########
        #......#
        #......#
        #......#
        #......#
        #......#
        #......#
        ########
        floor ceilings 6
        doors 3,0:North 0,3:West 7,3:East 3,7:South
        ghouls -
        bats -
        chests -
        boss -
        player 3,3

        treasure/alcoves.txt Treasure 11x7 ceiling 6
        ###########
        #.........#
        #.##...##.#
        #.#.....#.#
        #.##...##.#
        #.........#
        ###########
        floor ceilings 6
        doors 5,0:North
        ghouls -
        bats -
        chests 3,3 7,3
        boss -
        player -

        treasure/crypt.txt Treasure 9x7 ceiling 6
        #########
        #.......#
        #.......#
        #.......#
        #.......#
        #.......#
        #########
        floor ceilings 6
        doors 0,2:West
        ghouls -
        bats -
        chests 4,2 4,4
        boss -
        player -

        treasure/vault.txt Treasure 7x5 ceiling 6
        #######
        #.....#
        #.....#
        #.....#
        #######
        floor ceilings 6
        doors 3,0:North
        ghouls -
        bats -
        chests 2,2 4,2
        boss -
        player -
        """;

    private const string ValidRooms = """
        r Combat 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North 0,2:West 4,2:East 2,4:South
        ghouls 1,1 3,3
        bats 2,2
        chests 2,3
        boss -
        player -

        r Combat 5x5 ceiling 6
        #####
        #123#
        #_..#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North 2,4:South
        ghouls -
        bats -
        chests 3,2
        boss -
        player -

        r Combat 5x5 ceiling 6
        #####
        #...#
        #.###
        #...#
        #####
        floor ceilings 6
        doors 2,0:North 2,4:South
        ghouls -
        bats -
        chests -
        boss -
        player -

        r Combat 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North 2,4:South
        ghouls -
        bats -
        chests -
        boss -
        player -

        r Corridor 3x3 ceiling 3.5
        ###
        #.#
        ###
        floor ceilings 3.5
        doors 1,0:North 1,2:South
        ghouls -
        bats -
        chests -
        boss -
        player -

        r Start 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North 2,4:South
        ghouls -
        bats -
        chests -
        boss -
        player 1,1

        r Boss 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North
        ghouls -
        bats -
        chests -
        boss 2,2
        player -

        r Treasure 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North
        ghouls -
        bats -
        chests 1,1 3,2
        boss -
        player -

        r Secret 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North
        ghouls -
        bats -
        chests 2,2
        boss -
        player -

        r Combat 5x5 ceiling 6
        #####
        #...#
        #...#
        #...#
        #####
        floor ceilings 6
        doors 2,0:North 2,4:South
        ghouls -
        bats -
        chests -
        boss -
        player -
        """;
}
