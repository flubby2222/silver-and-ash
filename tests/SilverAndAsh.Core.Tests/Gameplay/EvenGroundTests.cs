using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The ground a walker gets about on without coming over a high edge (issue #1871). In the maps a digit is the height of a floor
/// in quarters of a metre and # a wall; in what comes out a point is open and an x closed.
/// </summary>
public class EvenGroundTests
{
    private const float Step = BodySizes.Player.StepHeight;

    private static Level LevelOf(string[] rows, (int X, int Z) start, IEnumerable<(int X, int Z)>? dummies = null, IEnumerable<(int X, int Z)>? ghouls = null)
    {
        var cells = new Cell[rows[0].Length, rows.Length];
        for (var z = 0; z < rows.Length; z++)
        {
            for (var x = 0; x < rows[z].Length; x++)
            {
                cells[x, z] = rows[z][x] == '#' ? Cell.Wall : new Cell(false, (rows[z][x] - '0') * 0.25f, 8f);
            }
        }

        return new Level(cells, start.X, start.Z, dummies, ghouls);
    }

    private static string[] Drawn(Level level) =>
        [.. Enumerable.Range(0, level.Depth).Select(z => string.Concat(Enumerable.Range(0, level.Width).Select(x => level[x, z].IsSolid ? 'x' : '.')))];

    [Theory]
    [InlineData("000", "000", 0, 0)]
    [InlineData("0123", "#123", 0, 0)]
    [InlineData("321#", "3210", 3, 1)]
    [InlineData("0#4", "0#4", 0, 0)] // the high floor is behind a wall
    public void Without_a_high_edge_it_is_the_map_itself(string first, string second, int x, int z)
    {
        var level = LevelOf([first, second], (x, z));

        Assert.Same(level, EvenGround.Around(level, level.CellCenter(x, z), Step));
    }

    [Theory]
    [InlineData(Step, true)]
    [InlineData(Step + 0.01f, false)]
    [InlineData(-Step, true)]
    [InlineData(-Step - 0.01f, false)]
    public void An_edge_is_what_is_higher_or_lower_than_a_step(float height, bool isEven)
    {
        var level = new Level(new Cell[,] { { Cell.Floor }, { new Cell(false, height, 5f) } }, 0, 0);

        var ground = EvenGround.Around(level, level.CellCenter(0, 0), Step);

        Assert.Equal(isEven, !ground[1, 0].IsSolid);
        Assert.False(ground[0, 0].IsSolid);
    }

    [Theory]
    [InlineData("44000|44000|00000", 0, 0, "..xxx|..xxx|xxxxx")] // on a podium
    [InlineData("44000|44000|00000", 4, 2, "xx...|xx...|.....")] // in front of it
    [InlineData("444|404|444", 0, 0, "...|.x.|...")] // round a pit
    [InlineData("44#44|00#44", 0, 0, "..xxx|xxxxx")] // what is behind a wall is no ground of its own
    [InlineData("4432100|4400000|4400000|0000000", 0, 0, ".......|..xxx..|..x....|xxx....")] // down the steps, but not beside them
    [InlineData("4432100|4400000|4400000|0000000", 6, 3, "xxxx...|xx.....|xx.....|.......")] // from below only the lowest step
    public void Only_what_it_gets_to_over_no_high_edge_stays_open(string map, int x, int z, string expected)
    {
        var level = LevelOf(map.Split('|'), (x, z));

        var ground = EvenGround.Around(level, level.CellCenter(x, z), Step);

        Assert.Equal(expected.Split('|'), Drawn(ground));
    }

    // A level needs the player's start and the cells of the dummies open; no way leads there all the same.
    [Fact]
    public void A_level_whose_start_dummies_and_enemies_are_below_keeps_them_out_of_reach()
    {
        var level = LevelOf(["4400", "4400"], (2, 0), dummies: [(3, 1)], ghouls: [(3, 0)]);

        var ground = EvenGround.Around(level, level.CellCenter(0, 0), Step);

        Assert.Null(Pathfinder.FindPath(ground, (0, 0), (2, 0), Step));
        Assert.Null(Pathfinder.FindPath(ground, (0, 0), (3, 1), Step));
        Assert.False(Pathfinder.CanWalkStraight(ground, new Vector3(1f, 1f, 1f), new Vector3(5f, 0f, 1f), 0.3f, Step));
        Assert.True(ground[3, 0].IsSolid);
        Assert.NotNull(Pathfinder.FindPath(ground, (0, 0), (1, 1), Step));
    }
}
