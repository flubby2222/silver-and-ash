using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1815: small pieces do not stand in the way. Small ones are the pumpkin, the bucket, the urn, the chair and the
/// candle stand. For every room template:
/// <list type="bullet">
/// <item><b>Before a door:</b> none stands in the two cells straight in from a door slot.</item>
/// <item><b>Loose in the room:</b> a small piece is loose if, edge to edge where it really stands, it is more than
/// <see cref="Reach"/> metres from every wall (a solid cell, a pillar block too) and from every large piece that is
/// itself that close to a wall. Another small piece holds nothing: it may be missing in a run. Round pieces are measured
/// as the boxes round them.</item>
/// </list>
/// Turning and mirroring a room changes none of this, so the templates are read as they are drawn.
/// </summary>
public class SmallPropPlacementTests
{
    private const string Door = "before a door";
    private const string Loose = "loose in the room";

    // How far from a wall or from a large piece at a wall a small one may stand, in metres.
    private const float Reach = 1f;

    private static readonly PropKind[] Small =
        [PropLibrary.Pumpkin, PropLibrary.Bucket, PropLibrary.Urn, PropLibrary.Chair, PropLibrary.CandleStand];

    private static readonly IReadOnlyList<RoomTemplate> Templates =
        [.. RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Antechamber.Template];

    // Every place taken.
    private static readonly Balance Full = Balance.Default with { Props = Balance.Default.Props with { SmallChance = 1f } };

    [Fact]
    public void No_small_prop_stands_before_a_door_or_loose_in_a_room()
    {
        // Without this the test would say nothing once the symbols or the rooms were gone.
        Assert.All(Small, kind => Assert.Contains(Templates.SelectMany(template => template.PropSlots), slot => IsSmall(slot, kind)));

        Assert.Empty(Templates.SelectMany(Complaints));
    }

    // A room of 7 x 7 floor cells with its door in the middle of the north wall. The pieces replace the dots given.
    [Theory]
    [InlineData('p', 4, 4, Loose)] // the middle of the room
    [InlineData('p', 2, 4, Loose)] // one cell off the wall: 2.7 m
    [InlineData('u', 2, 3, Loose)] // the same for one that would stand in a corner
    [InlineData('k', 4, 2, Door)] // the second cell in from the door
    [InlineData('s', 4, 1, Door)] // the cell at the door
    public void A_piece_in_the_way_is_found(char symbol, int x, int z, string complaint) =>
        Assert.Contains(Complaints(Room((symbol, x, z))), found => found.Contains(complaint, StringComparison.Ordinal));

    [Theory]
    [InlineData('p', 1, 4)] // in the middle of a cell at the wall: 0.71 m
    [InlineData('u', 1, 1)] // in a corner
    [InlineData('e', 7, 5)] // at the wall across
    public void A_piece_at_a_wall_is_fine(char symbol, int x, int z) => Assert.Empty(Complaints(Room((symbol, x, z))));

    // How the pumpkins of the l-hall stood at first: a cell out from two barrels, 2.7 m from the wall and 2 m from them.
    [Fact]
    public void The_two_pumpkins_a_cell_out_from_the_barrels_are_found()
    {
        var found = Complaints(Room(('b', 1, 2), ('b', 1, 3), ('p', 2, 2), ('p', 2, 3))).ToList();

        Assert.Equal(2, found.Count);
        Assert.All(found, complaint => Assert.StartsWith("'p'", complaint));
        Assert.All(found, complaint => Assert.EndsWith(Loose, complaint));
    }

    [Fact]
    public void A_piece_within_a_metre_of_a_large_one_at_the_wall_is_fine()
    {
        // A table backed against a block of wall ends 0.96 m from a pumpkin that is just over 1 m from that block.
        Assert.Empty(Complaints(Room(('#', 4, 2), ('t', 4, 3), ('p', 3, 3))));

        // The block alone does not hold it.
        Assert.Single(Complaints(Room(('#', 4, 2), ('p', 3, 3))));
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
        var level = new RoomPreview(template, withEnemies: false).Build(seed: 1, Full).Level;
        var walls = (from x in Enumerable.Range(0, level.Width)
                     from z in Enumerable.Range(0, level.Depth)
                     where level[x, z].IsSolid
                     select new GroundBox(new Vector2(x, z) * Level.CellSize, new Vector2(x + 1, z + 1) * Level.CellSize)).ToList();

        // What stands in one cell, by that cell. A preview sets a ring of wall round the template.
        var standing = level.Props
            .GroupBy(prop => Level.ToGrid(prop.Centre.X, prop.Centre.Y), prop => prop.Ground)
            .ToDictionary(cell => cell.Key, cell => cell.Aggregate((a, b) => a.Around(b)));
        var holding = template.PropSlots
            .Where(slot => !Small.Any(kind => IsSmall(slot, kind)))
            .Select(slot => standing[(slot.X + 1, slot.Z + 1)])
            .Where(large => IsNear(large, walls))
            .ToList();
        var beforeDoors = template.DoorSlots.SelectMany(door => Before(door)).ToHashSet();

        foreach (var slot in template.PropSlots.Where(slot => Small.Any(kind => IsSmall(slot, kind))))
        {
            var what = $"'{slot.Symbol}' at ({slot.X}, {slot.Z}) of {template.Name}";
            if (beforeDoors.Contains((slot.X, slot.Z)))
            {
                yield return $"{what}: {Door}";
            }

            var piece = standing[(slot.X + 1, slot.Z + 1)];
            if (!IsNear(piece, walls) && !IsNear(piece, holding))
            {
                yield return $"{what}: {Loose}";
            }
        }
    }

    private static bool IsNear(GroundBox piece, IEnumerable<GroundBox> others) => others.Any(other =>
        Vector2.Max(Vector2.Max(other.Min - piece.Max, piece.Min - other.Max), Vector2.Zero).Length() <= Reach);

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

    private static bool IsSmall(PropSlot slot, PropKind kind) =>
        PropLibrary.SetFor(slot.Symbol)!.Parts.Any(part => part.Kind == kind);
}
