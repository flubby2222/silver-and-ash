using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1815: small pieces do not stand in the way. Small ones are the pumpkin, the bucket, the urn, the chair and the
/// candle stand. For every room template:
/// <list type="bullet">
/// <item><b>Before a door:</b> none stands in the two cells straight in from a door slot.</item>
/// <item><b>Loose in the room:</b> a small piece is loose unless its cell has a wall (a solid cell, a pillar block too)
/// north, south, west or east of it, or a cell beside it (the same four sides) holds a piece that stands at a wall itself
/// and is there in every run. So a group reaches one cell from the wall and no farther, and a piece that only leans on
/// one that may be missing counts as loose.</item>
/// </list>
/// Turning and mirroring a room changes none of this, so the templates are read as they are drawn.
/// </summary>
public class SmallPropPlacementTests
{
    private const string Door = "before a door";
    private const string Loose = "loose in the room";

    private static readonly PropKind[] Small =
        [PropLibrary.Pumpkin, PropLibrary.Bucket, PropLibrary.Urn, PropLibrary.Chair, PropLibrary.CandleStand];

    private static readonly (int X, int Z)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static readonly IReadOnlyList<RoomTemplate> Templates =
        [.. RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Antechamber.Template];

    [Fact]
    public void No_small_prop_stands_before_a_door_or_loose_in_a_room()
    {
        // Without this the test would say nothing once the symbols or the rooms were gone.
        Assert.All(Small, kind => Assert.Contains(Templates.SelectMany(template => template.PropSlots), slot => IsOf(slot, kind)));

        Assert.Empty(Templates.SelectMany(Complaints));
    }

    // A room of 7 x 7 floor cells with its door in the middle of the north wall. The pieces replace the dots given.
    [Theory]
    [InlineData('p', 4, 4, Loose)] // the middle of the room
    [InlineData('u', 2, 3, Loose)] // one cell off the wall with nothing at the wall beside it
    [InlineData('k', 4, 2, Door)] // the second cell in from the door
    [InlineData('s', 4, 1, Door)] // the cell at the door
    public void A_piece_in_the_way_is_found(char symbol, int x, int z, string complaint) =>
        Assert.Contains(Complaints(Room((symbol, x, z))), found => found.Contains(complaint, StringComparison.Ordinal));

    [Theory]
    [InlineData('p', 1, 4)] // at the wall
    [InlineData('u', 1, 1)] // in a corner
    [InlineData('e', 7, 5)] // at the wall across
    public void A_piece_at_a_wall_is_fine(char symbol, int x, int z) => Assert.Empty(Complaints(Room((symbol, x, z))));

    [Fact]
    public void A_piece_leans_on_a_group_only_beside_one_that_stands_at_the_wall_in_every_run()
    {
        // Beside a barrel at the wall: part of its group.
        Assert.Empty(Complaints(Room(('b', 1, 4), ('p', 2, 4))));

        // Beside a pumpkin at the wall, which is not there in every run.
        Assert.Single(Complaints(Room(('p', 1, 4), ('p', 2, 4))));

        // Cornerwise is not beside.
        Assert.Single(Complaints(Room(('b', 1, 3), ('p', 2, 4))));

        // A second cell out: a group does not grow into the room.
        Assert.Single(Complaints(Room(('b', 1, 4), ('k', 2, 4), ('p', 3, 4))));
    }

    private static RoomTemplate Room(params (char Symbol, int X, int Z)[] pieces)
    {
        char[][] rows =
        [
            "####+####".ToCharArray(),
            .. Enumerable.Range(0, 7).Select(_ => "#.......#".ToCharArray()),
            "#########".ToCharArray(),
        ];
        foreach (var (symbol, x, z) in pieces)
        {
            rows[z][x] = symbol;
        }

        return RoomTemplateParser.Parse(string.Join('\n', rows.Select(row => new string(row))), RoomKind.Combat, "made up");
    }

    private static IEnumerable<string> Complaints(RoomTemplate template)
    {
        var beforeDoors = template.DoorSlots.SelectMany(door => Before(door)).ToHashSet();
        foreach (var slot in template.PropSlots.Where(slot => Small.Any(kind => IsOf(slot, kind))))
        {
            var what = $"'{slot.Symbol}' at ({slot.X}, {slot.Z}) of {template.Name}";
            if (beforeDoors.Contains((slot.X, slot.Z)))
            {
                yield return $"{what}: {Door}";
            }

            if (!StandsAtAWall(template, slot) && !LeansOnAGroup(template, slot))
            {
                yield return $"{what}: {Loose}";
            }
        }
    }

    // The two cells straight in from a door slot.
    private static IEnumerable<(int X, int Z)> Before(DoorSlot door)
    {
        var (x, z) = door.Side switch
        {
            RoomSide.North => (0, 1),
            RoomSide.East => (-1, 0),
            RoomSide.South => (0, -1),
            _ => (1, 0),
        };
        return [(door.X + x, door.Z + z), (door.X + (2 * x), door.Z + (2 * z))];
    }

    private static bool StandsAtAWall(RoomTemplate template, PropSlot slot) =>
        Beside.Any(step => template.CellAt(slot.X + step.X, slot.Z + step.Z).IsSolid);

    private static bool LeansOnAGroup(RoomTemplate template, PropSlot slot) => template.PropSlots.Any(other =>
        Beside.Contains((other.X - slot.X, other.Z - slot.Z))
        && !PropLibrary.SetFor(other.Symbol)!.ChangesPerRun
        && StandsAtAWall(template, other));

    private static bool IsOf(PropSlot slot, PropKind kind) =>
        PropLibrary.SetFor(slot.Symbol)!.Parts.Any(part => part.Kind == kind);
}
