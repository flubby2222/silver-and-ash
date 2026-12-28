using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>Issue #1510: where the search for a way that fits the body ends, and what counts as in its way.</summary>
public class FittedWayLimitsTests
{
    private const float Radius = BodySizes.Gorm.Radius;

    // A walker counts as at a waypoint this far from it.
    private const float Gap = 0.25f;

    // 10 x 6 m between its walls: x from 2 to 12, z from 2 to 8.
    private const string Hall = "#######\n#P....#\n#.....#\n#.....#\n#######";

    // With a block in the cell (3, 2) of the grid, that of its middle (7, 5): x from 6.5 to 7.5, z from 3.5 to 6.5.
    private static readonly Level WithBlock = LevelParser.Parse(Hall).WithProps(
        [new Prop(PropLibrary.Table with { Body = PropBody.Box(1f, 3f, 2.4f) }, 7f, 5f)]);

    private static FittedWay.Ground GroundOf(Level level, Level? ways = null, float radius = Radius) =>
        new(ways ?? level, level, radius, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight);

    private static float LengthOf(Vector3 from, IEnumerable<Vector3> way)
    {
        var length = 0f;
        foreach (var to in way)
        {
            length += Vector3.Distance(from, to);
            from = to;
        }

        return length;
    }

    [Fact]
    public void A_straight_piece_is_not_free_if_only_its_end_touches_the_wall()
    {
        // The wall begins at x = 12. The place looked at before the end is 5 cm away from it: still free.
        var level = LevelParser.Parse(Hall);
        var start = new Vector3(10f, 0f, 5f);
        var touching = start with { X = 12f - Radius + 0.02f };

        Assert.True(FittedWay.IsFree(GroundOf(level), start, touching with { X = touching.X - 0.04f }));
        Assert.False(FittedWay.IsFree(GroundOf(level), start, touching));
    }

    [Fact]
    public void The_body_is_round_at_the_corner_of_a_wall()
    {
        // The corner of the pillar is at (6, 6): the square around the body reaches into it, the body does not.
        var ground = GroundOf(LevelParser.Parse("#######\n#P....#\n#.....#\n#..#..#\n#.....#\n#######"));
        var beside = new Vector3(6f - (0.8f * Radius), 0f, 6f - (0.8f * Radius));

        Assert.True(ground.HasRoomAt(beside));
        Assert.False(ground.HasRoomAt(new Vector3(6f - (0.6f * Radius), 0f, 6f - (0.6f * Radius))));
    }
    [Fact]
    public void Of_two_ways_it_takes_the_shorter()
    {
        // Straight at the block, and past it round two of its corners. At a right angle there it would be this long, and the round
        // body gets by a little closer.
        const float Body = BodySizes.Ghoul.Radius;
        var (from, to) = (new Vector3(3.5f, 0f, 5f), new Vector3(10.5f, 0f, 5f));
        var atRightAngles = LengthOf(from, [new Vector3(6.5f - Body, 0f, 3.5f - Body), new Vector3(7.5f + Body, 0f, 3.5f - Body), to]);

        var way = FittedWay.Find(GroundOf(WithBlock, radius: Body), from, to, near: 0.1f);

        Assert.NotNull(way);
        Assert.InRange(LengthOf(from, way), 7f, atRightAngles);
    }

    [Fact]
    public void It_looks_for_no_target_beyond_its_reach_even_if_it_would_get_near_enough()
    {
        var ground = GroundOf(LevelParser.Parse("#########\n#P......#\n#########"), radius: BodySizes.Ghoul.Radius);
        var left = new Vector3(3f, 0f, 3f);

        Assert.NotNull(FittedWay.Find(ground, left, left with { X = left.X + FittedWay.Reach - 0.3f }, near: 0.5f));
        Assert.Null(FittedWay.Find(ground, left, left with { X = left.X + FittedWay.Reach + 0.3f }, near: 0.5f));
    }

    [Fact]
    public void It_does_not_get_from_one_edge_of_what_it_looks_at_to_the_other()
    {
        // Two rooms with a wall between them. From the start both reach as far as a way is looked for: 10 m to either side.
        var level = LevelParser.Parse("#############\n#P.....#....#\n#############");
        var ground = GroundOf(level, radius: BodySizes.Ghoul.Radius);
        var middle = new Vector3(13f, 0f, 3f);
        var leftEdge = middle with { X = middle.X - FittedWay.Reach };
        Assert.NotNull(FittedWay.Find(ground, middle, leftEdge, near: 0.05f));

        var rightEdge = middle with { X = middle.X + FittedWay.Reach - 0.1f };
        Assert.True(ground.HasRoomAt(rightEdge));
        Assert.Null(FittedWay.Find(ground, middle, rightEdge, near: 0.1f));
    }

    [Fact]
    public void It_gives_up_a_way_that_takes_too_long_to_find()
    {
        // The start lies in a great pocket that opens away from the target: all of it is looked at before the way out.
        var level = LevelParser.Parse(
            "###########\n#P........#\n#.#######.#\n#.......#.#\n#.......#.#\n#.......#.#\n#.......#.#\n#.......#.#\n#.#######.#\n#.........#\n###########");
        var ground = GroundOf(level, radius: BodySizes.Ghoul.Radius);
        var (from, to) = (new Vector3(11f, 0f, 11f), new Vector3(19f, 0f, 11f));

        // Every piece of the way is found, and each is within reach: only all of it at once is too much.
        Vector3[] pieces = [from, new(3f, 0f, 11f), new(3f, 0f, 3f), new(11f, 0f, 3f), new(19f, 0f, 3f), to];
        foreach (var (start, end) in pieces.Zip(pieces.Skip(1)))
        {
            Assert.NotNull(FittedWay.Find(ground, start, end, near: 0.1f));
        }

        Assert.Null(FittedWay.Find(ground, from, to, near: 0.1f));
    }

    [Theory]
    [InlineData(-0.05f, true)]
    [InlineData(0.05f, false)]
    public void A_prop_keeps_the_body_from_a_point_only_if_it_gets_no_nearer_than_the_gap(float farther, bool isKept)
    {
        var point = new Vector3(6.5f - (Radius - Gap) - farther, 0f, 5f);

        Assert.Equal(isKept, GroundOf(WithBlock).IsKeptFrom(point, Gap));
    }

    [Theory]
    [InlineData(-0.05f, true)]
    [InlineData(0.05f, false)]
    public void A_line_that_grazes_a_prop_within_the_gap_does_not_lead_through_it(float farther, bool isLedThrough)
    {
        var left = new Vector3(4f, 0f, 6.5f + (Radius - Gap) + farther);

        Assert.Equal(isLedThrough, GroundOf(WithBlock).IsLedThroughProp(left, left with { X = 10f }, Gap));
    }

    [Fact]
    public void A_line_does_not_lead_through_the_prop_it_ends_in()
    {
        var left = new Vector3(4f, 0f, 5f);

        Assert.False(GroundOf(WithBlock).IsLedThroughProp(left, left with { X = 7f }, Gap));
        Assert.True(GroundOf(WithBlock).IsLedThroughProp(left, left with { X = 10f }, Gap));
    }

    [Fact]
    public void A_line_leads_only_through_a_prop_whose_cell_the_grid_search_left_open()
    {
        // Round a closed cell the grid search finds its way itself.
        var left = new Vector3(4f, 0f, 5f);
        var ways = WithBlock.WithCells([(3, 2, Cell.Wall)]);

        Assert.False(GroundOf(WithBlock, ways).IsLedThroughProp(left, left with { X = 10f }, Gap));
        Assert.True(GroundOf(WithBlock).IsLedThroughProp(left, left with { X = 10f }, Gap));
    }
}
