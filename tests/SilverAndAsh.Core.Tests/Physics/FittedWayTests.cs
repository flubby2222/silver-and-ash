using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>Issue #1510: a way that fits the body leads only over places where that body can stand.</summary>
public class FittedWayTests
{
    private const float Radius = BodySizes.Gorm.Radius;
    private const float Height = BodySizes.Gorm.Height;

    // 10 x 6 m between its walls: x from 2 to 12, z from 2 to 8.
    private const string Hall = "#######\n#P....#\n#.....#\n#.....#\n#######";

    private static readonly Vector3 Left = new(3.5f, 0f, 5f);
    private static readonly Vector3 Right = new(10f, 0f, 5f);

    private static Prop Block(float x, float z, float width, float depth) =>
        new(PropLibrary.Table with { Body = PropBody.Box(width, depth, 2.4f) }, x, z);

    // Two blocks across the hall at x = 7, with a gap between them that begins at z = 4 - away from every cell's middle.
    private static Level WithGap(float gap)
    {
        var rest = 8f - (4f + gap);
        return LevelParser.Parse(Hall).WithProps([Block(7f, 3f, 1f, 2f), Block(7f, 8f - (rest / 2f), 1f, rest)]);
    }

    private static FittedWay.Ground GroundOf(Level level, Level? ways = null, float stepHeight = BodySizes.Player.StepHeight) =>
        new(ways ?? level, level, Radius, Height, stepHeight);

    private static Level Closed(Level level, params (int X, int Z)[] cells) =>
        level.WithCells(cells.Select(cell => (cell.X, cell.Z, Cell.Wall)));

    // Walks the way in steps of a centimetre: nowhere does the body reach into anything.
    private static void AssertFits(Level level, Vector3 from, IReadOnlyList<Vector3> way)
    {
        foreach (var to in way)
        {
            for (var i = 0; i <= 1000; i++)
            {
                var at = Vector3.Lerp(from, to, i / 1000f);
                Assert.False(CharacterCollision.Overlaps(level, at, Radius - 0.005f, Height), $"no room at {at}");
            }

            from = to;
        }
    }

    [Theory]
    [InlineData((2f * Radius) + 0.12f)]
    [InlineData((2f * Radius) + 0.5f)]
    public void It_leads_through_a_gap_the_body_fits_through(float gap)
    {
        var level = WithGap(gap);

        var way = FittedWay.Find(GroundOf(level), Left, Right, near: 0.1f);

        Assert.NotNull(way);
        Assert.Equal(Right, way[^1]);
        AssertFits(level, Left, way);
    }

    [Fact]
    public void It_leads_through_no_gap_narrower_than_the_body()
    {
        Assert.Null(FittedWay.Find(GroundOf(WithGap((2f * Radius) - 0.05f)), Left, Right, near: 0.1f));
    }

    [Fact]
    public void It_goes_straight_where_nothing_stands()
    {
        var way = FittedWay.Find(GroundOf(LevelParser.Parse(Hall)), Left, Right, near: 0.1f);

        Assert.NotNull(way);
        AssertFits(LevelParser.Parse(Hall), Left, way);
        Assert.All(way, point => Assert.Equal(Left.Z, point.Z, 3));
    }

    [Fact]
    public void It_goes_through_the_cell_of_a_prop_that_the_map_of_the_ways_closes()
    {
        // The whole column of cells the gap lies in is closed, because the blocks stand in it.
        var level = WithGap((2f * Radius) + 0.12f);

        Assert.NotNull(FittedWay.Find(GroundOf(level, Closed(level, (3, 1), (3, 2), (3, 3))), Left, Right, near: 0.1f));
    }

    [Fact]
    public void It_keeps_out_of_a_cell_closed_for_anything_else()
    {
        // The same with nothing in those cells of the level itself: a chest stands there, which is no solid of it.
        var level = LevelParser.Parse(Hall);

        Assert.Null(FittedWay.Find(GroundOf(level, Closed(level, (3, 1), (3, 2), (3, 3))), Left, Right, near: 0.1f));
        var round = FittedWay.Find(GroundOf(level, Closed(level, (3, 1), (3, 2))), Left, Right, near: 0.1f);
        Assert.NotNull(round);
        Assert.Contains(round, point => point.Z > 5.99f);
    }

    [Fact]
    public void It_ends_on_the_side_of_the_target_where_no_prop_is_between()
    {
        // A player right behind a long table: across it the body would be near enough, but no blow gets there.
        var level = LevelParser.Parse(Hall).WithProps([Block(6f, 4f, 0.3f, 4f)]);
        var player = new Vector3(6.6f, 0f, 3.2f);
        const float Near = 1.75f;
        var start = new Vector3(4.8f, 0f, 3.2f);
        var against = start with { X = 4.9f };
        Assert.True(Vector3.Distance(against, player) < Near && GroundOf(level).HasRoomAt(against));

        var way = FittedWay.Find(GroundOf(level), start, player, Near);

        Assert.NotNull(way);
        var last = way[^2];
        Assert.True(last.X > 6.15f, $"it stops at {last}, on the wrong side of the table");
        Assert.True(Vector3.Distance(last, player) <= Near + 0.01f);
    }

    [Fact]
    public void It_goes_down_a_high_edge_but_not_up()
    {
        // The left half lies 0.75 m higher: more than a step. Gorm would hit the ceiling there, a ghoul does not.
        var level = LevelParser.Parse("#######\n#333P.#\n#333..#\n#333..#\n#######");
        var (up, down) = (new Vector3(4f, 0.75f, 5f), new Vector3(10.5f, 0f, 5f));

        var ghoul = new FittedWay.Ground(level, level, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight);

        Assert.NotNull(FittedWay.Find(ghoul, up, down, near: 0.1f));
        Assert.Null(FittedWay.Find(ghoul, down, up, near: 0.1f));
    }

    [Fact]
    public void It_looks_no_farther_than_its_reach()
    {
        var level = LevelParser.Parse("#########\n#P......#\n#.......#\n#########");
        var start = new Vector3(3f, 0f, 4f);

        Assert.NotNull(FittedWay.Find(GroundOf(level), start, start with { X = start.X + FittedWay.Reach - 0.1f }, near: 0.1f));
        Assert.Null(FittedWay.Find(GroundOf(level), start, start with { X = start.X + FittedWay.Reach + 0.1f }, near: 0.1f));
    }
}
