using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The shared placement rules (issue #484): the middle cell of a room, the random order of its cells, how far a room
/// lies from the start, and which doors belong to a room. Each lives only once, so each has its own tests here.
/// </summary>
public class PlacementMathTests
{
    // A bent corridor of seven cells: four along X, then three along Z. Its mean (15/7, 6/7) lies exactly as far from
    // (2, 0) as from (3, 1) - a real tie, which the smaller Z decides. In floating point the two distances differ by
    // rounding only, and that rounding decided it before (in bent corridors of generated levels, both ways).
    private static readonly (int X, int Z)[] Bend = [(0, 0), (1, 0), (2, 0), (3, 0), (3, 1), (3, 2), (3, 3)];

    [Fact]
    public void The_middle_cell_is_the_floor_cell_nearest_to_the_mean()
    {
        // An L of five cells: the mean (0.6, 0.6) is no floor cell; (1, 1) is missing, (0, 1) and (1, 0) are nearer than (0, 0).
        (int X, int Z)[] cells = [(0, 0), (1, 0), (2, 0), (0, 1), (0, 2)];

        Assert.Equal((1, 0), PlacementMath.MiddleCell(cells));
    }

    [Fact]
    public void A_plain_room_has_its_centre_cell_as_middle()
    {
        var cells = from x in Enumerable.Range(4, 5) from z in Enumerable.Range(10, 3) select (x, z);

        Assert.Equal((6, 11), PlacementMath.MiddleCell(cells));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 42)]
    [InlineData(12, 42)]
    [InlineData(45, 66)]
    [InlineData(60, 19)]
    [InlineData(61, 20)]
    public void A_real_tie_goes_to_the_smaller_z_wherever_the_room_lies(int offsetX, int offsetZ)
    {
        var cells = Bend.Select(cell => (cell.X + offsetX, cell.Z + offsetZ)).ToList();

        Assert.Equal((2 + offsetX, 0 + offsetZ), PlacementMath.MiddleCell(cells));
    }

    [Fact]
    public void A_tie_in_the_same_row_goes_to_the_smaller_x()
    {
        Assert.Equal((7, 3), PlacementMath.MiddleCell([(8, 3), (7, 3)]));
    }

    [Fact]
    public void The_middle_cell_does_not_depend_on_the_order_of_the_cells()
    {
        Assert.Equal(PlacementMath.MiddleCell(Bend), PlacementMath.MiddleCell(Bend.Reverse()));
        Assert.Equal(PlacementMath.MiddleCell([(0, 1), (1, 0)]), PlacementMath.MiddleCell([(1, 0), (0, 1)]));
    }

    [Fact]
    public void A_room_without_floor_has_no_middle()
    {
        Assert.Throws<InvalidOperationException>(() => PlacementMath.MiddleCell([]));
    }

    [Fact]
    public void Shuffling_swaps_from_the_back_with_one_random_number_per_item()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            // Fisher-Yates from the back on (a, b, c): the last place swaps with one of three, then the middle with one of two.
            var draws = new Random(seed);
            var order = new List<char> { 'a', 'b', 'c' };
            var last = draws.Next(3);
            (order[2], order[last]) = (order[last], order[2]);
            var middle = draws.Next(2);
            (order[1], order[middle]) = (order[middle], order[1]);

            var random = new Random(seed);
            var shuffled = PlacementMath.Shuffled(['a', 'b', 'c'], random);

            Assert.Equal(order, shuffled);
            Assert.Equal(draws.Next(), random.Next());
        }
    }

    [Fact]
    public void Shuffling_keeps_every_item_and_leaves_the_input_alone()
    {
        int[] items = [5, 1, 4, 2, 3, 9, 7];

        var shuffled = PlacementMath.Shuffled(items, new Random(11));

        Assert.Equal(items.Order(), shuffled.Order());
        Assert.Equal([5, 1, 4, 2, 3, 9, 7], items);
    }

    [Fact]
    public void Shuffling_reaches_every_order()
    {
        var orders = Enumerable.Range(0, 200)
            .Select(seed => string.Concat(PlacementMath.Shuffled("abc", new Random(seed))))
            .ToHashSet();

        Assert.Equal(6, orders.Count);
    }

    [Fact]
    public void The_far_share_goes_evenly_from_the_nearest_to_the_farthest_combat_room()
    {
        var near = Room(0, RoomKind.Combat, 2);
        var halfway = Room(1, RoomKind.Combat, 4);
        var far = Room(2, RoomKind.Combat, 6);
        var treasure = Room(3, RoomKind.Treasure, 5);
        PlacedRoom[] rooms = [Room(4, RoomKind.Start, 0), near, halfway, far, treasure];

        Assert.Equal(0f, PlacementMath.FarShare(near, rooms));
        Assert.Equal(0.5f, PlacementMath.FarShare(halfway, rooms));
        Assert.Equal(1f, PlacementMath.FarShare(far, rooms));
        Assert.Equal(0.75f, PlacementMath.FarShare(treasure, rooms));
    }

    [Fact]
    public void The_boss_room_is_always_as_far_as_it_gets()
    {
        var boss = Room(1, RoomKind.Boss, 1);
        PlacedRoom[] rooms = [Room(0, RoomKind.Combat, 3), boss, Room(2, RoomKind.Combat, 8)];

        Assert.Equal(1f, PlacementMath.FarShare(boss, rooms));
    }

    [Fact]
    public void Equally_far_combat_rooms_or_none_give_a_far_share_of_zero()
    {
        var one = Room(0, RoomKind.Combat, 3);
        var start = Room(2, RoomKind.Start, 0);

        Assert.Equal(0f, PlacementMath.FarShare(one, [one, Room(1, RoomKind.Combat, 3)]));
        Assert.Equal(0f, PlacementMath.FarShare(start, [start]));
    }

    [Fact]
    public void A_door_joins_the_rooms_on_both_its_sides_and_leads_from_one_to_the_other()
    {
        var door = new LevelDoor(4, 7, RoomA: 2, RoomB: 5, RoomSide.East);

        Assert.True(door.Joins(2));
        Assert.True(door.Joins(5));
        Assert.False(door.Joins(3));
        Assert.Equal(5, door.Beyond(2));
        Assert.Equal(2, door.Beyond(5));
        Assert.Equal(-1, door.Beyond(3));
    }

    private static PlacedRoom Room(int index, RoomKind kind, int distanceFromStart) =>
        new(index, kind, "test.txt", 0, 0, 1, 1, distanceFromStart, [(0, 0)], [], []);
}
