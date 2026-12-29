using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1495: way-finding knows the round solids (<see cref="ILevelSolid.StraightWayCircle"/>). No straight way leads
/// through a column or the staircase, and the grid search plans round them, so that an enemy no longer walks up to one first.
/// </summary>
public class SolidWaysTests
{
    private const float Ghoul = BodySizes.Ghoul.Radius;
    private const float Gorm = BodySizes.Gorm.Radius;

    // 9 x 9 open cells (0 .. 18 m).
    private static readonly Level Open = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(z => z == 0 ? "P........" : ".........")));

    // In the middle of a cell, as in the test course, and on the corner of four cells, as in the boss room.
    private static readonly Column InCell = Column.AtCell(4, 4);
    private static readonly Column OnCorner = new(8f, 8f);

    private static Vector3 At(float x, float z) => new(x, 0f, z);

    [Theory]
    [InlineData(0f)]
    [InlineData(Ghoul)]
    [InlineData(Gorm)]
    public void No_straight_way_leads_through_a_column_and_beside_it_the_whole_body_has_to_fit(float radius)
    {
        var level = Open.WithColumns([InCell]);
        var beside = InCell.Z + Column.Radius + radius;

        Assert.False(Pathfinder.CanWalkStraight(level, At(1f, InCell.Z), At(17f, InCell.Z), radius));
        Assert.False(Pathfinder.CanWalkStraight(level, At(1f, beside - 0.02f), At(17f, beside - 0.02f), radius));
        Assert.True(Pathfinder.CanWalkStraight(level, At(1f, beside + 0.02f), At(17f, beside + 0.02f), radius));
        Assert.False(Pathfinder.CanWalkStraightRound(level, At(1f, beside - 0.02f), At(17f, beside - 0.02f), radius));
        Assert.True(Pathfinder.CanWalkStraightRound(level, At(1f, beside + 0.02f), At(17f, beside + 0.02f), radius));

        // Only between the two ends, not beyond them.
        Assert.True(Pathfinder.CanWalkStraight(level, At(1f, InCell.Z), At(InCell.X - 1.5f, InCell.Z), radius));
    }

    [Fact]
    public void The_steps_of_the_staircase_bar_the_way_beyond_the_wall_in_its_cell()
    {
        // The cell reaches to z = 10, the steps to 10.2: a ghoul's side at 10.1 passes the cell and not the steps.
        var walled = Open.WithCells([(4, 4, Cell.Wall)]);
        Vector3 from = At(1f, 10.5f), to = At(17f, 10.5f);
        Assert.True(Pathfinder.CanWalkStraight(walled, from, to, Ghoul));

        var level = Open.WithStairs([new StairsBody(9f, 9f)]).WithCells([(4, 4, Cell.Wall)]);

        Assert.False(Pathfinder.CanWalkStraight(level, from, to, Ghoul));
        Assert.True(Pathfinder.CanWalkStraight(level, At(1f, 10.62f), At(17f, 10.62f), Ghoul));
    }

    [Fact]
    public void Gorm_goes_straight_from_the_middle_of_a_cell_with_a_column_on_its_corner()
    {
        // 1.41 m from the column's middle he stands free of it, though the corner of a square round him would not.
        var level = Open.WithColumns([OnCorner]);
        var beside = At(7f, 7f);
        Assert.False(CharacterCollision.Overlaps(level, beside, Gorm));

        Assert.True(Pathfinder.CanWalkStraight(level, beside, At(3f, 11f), Gorm));
        Assert.True(Pathfinder.CanWalkStraight(level, beside, At(3f, 3f), Gorm));
        Assert.False(Pathfinder.CanWalkStraight(level, beside, At(11f, 11f), Gorm));
    }

    [Fact]
    public void A_player_leaning_against_a_column_is_reached_from_their_side_only()
    {
        var level = Open.WithColumns([InCell]);
        var player = At(InCell.X + Column.Radius + BodySizes.Player.Radius, InCell.Z);

        Assert.True(Pathfinder.CanWalkStraight(level, At(15f, 9f), player, Gorm));
        Assert.True(Pathfinder.CanWalkStraight(level, At(15f, 5f), player, Gorm));
        Assert.False(Pathfinder.CanWalkStraight(level, At(3f, 9f), player, Gorm));

        // And the other way round: pressed against it, one gets away along it, but not through it.
        Assert.True(Pathfinder.CanWalkStraight(level, player, At(player.X, 15f), Ghoul));
        Assert.False(Pathfinder.CanWalkStraight(level, player, At(3f, 9f), Ghoul));
    }

    [Theory]
    [InlineData(Ghoul)]
    [InlineData(Gorm)]
    public void Pressed_against_a_column_a_body_gets_away_along_it_wherever_it_stands(float radius)
    {
        // Where the collision puts it, rounding makes the way along the column touch it a hair deeper than the body already does.
        var level = Open.WithColumns([InCell]);
        for (var halfDegrees = 0; halfDegrees < 720; halfDegrees++)
        {
            var (sin, cos) = MathF.SinCos(halfDegrees * MathF.PI / 360f);
            var outward = At(cos, sin);
            var before = At(InCell.X, InCell.Z) + (outward * (Column.Radius + radius + 0.05f));
            var (pressed, _) = CharacterCollision.Move(level, before, outward * -6f, radius, SimulationClock.SecondsPerTick);
            var along = At(-sin, cos) * 4f;

            Assert.True(Pathfinder.CanWalkStraight(level, pressed, pressed + along, radius), $"barred at {halfDegrees / 2f} degrees");
            Assert.True(Pathfinder.CanWalkStraight(level, pressed, pressed - along, radius), $"barred at {halfDegrees / 2f} degrees, the other way");
        }
    }

    [Fact]
    public void The_grid_search_does_not_step_diagonally_through_a_column_on_the_corner()
    {
        Assert.Equal([(3, 3), (4, 4)], Pathfinder.FindPath(Open, (3, 3), (4, 4)));

        var path = Pathfinder.FindPath(Open.WithColumns([OnCorner]), (3, 3), (4, 4))!;

        Assert.Equal(3, path.Count);
        Assert.Equal([(4, 3), (5, 4)], Pathfinder.FindPath(Open.WithColumns([OnCorner]), (4, 3), (5, 4)));
    }

    [Fact]
    public void The_grid_search_leads_round_the_cell_of_a_column_but_still_into_it_and_out_of_it()
    {
        var level = Open.WithColumns([InCell]);

        Assert.DoesNotContain((4, 4), Pathfinder.FindPath(level, (1, 4), (7, 4))!);
        Assert.Equal((4, 4), Pathfinder.FindPath(level, (1, 4), (4, 4))![^1]);
        Assert.Equal((4, 4), Pathfinder.FindPath(level, (4, 4), (7, 4))![0]);
    }

    [Fact]
    public void Where_there_is_no_way_round_the_grid_search_still_leads_past_the_column()
    {
        var corridor = LevelParser.Parse("P......").WithColumns([Column.AtCell(3, 0)]);

        Assert.Equal(7, Pathfinder.FindPath(corridor, (0, 0), (6, 0))!.Count);
    }

    [Fact]
    public void Every_piece_of_the_smoothed_way_is_free_of_the_column()
    {
        var level = Open.WithColumns([InCell]);
        var at = level.CellCenter(1, 4);

        var way = Pathfinder.Smooth(level, Pathfinder.FindPath(level, (1, 4), (7, 4))!, Ghoul);

        Assert.True(way.Count > 1, "the way leads straight to the goal, through the column");
        foreach (var point in way)
        {
            Assert.False(InCell.Overlaps(Vector3.Lerp(at, point, Nearest(at, point)), Ghoul, 1f, 0f), $"{at} to {point} touches the column");
            at = point;
        }

        // Where on the piece (0 .. 1) the column's middle is nearest.
        static float Nearest(Vector3 from, Vector3 to)
        {
            var way = new Vector2(to.X - from.X, to.Z - from.Z);
            return Math.Clamp(Vector2.Dot(InCell.Centre - new Vector2(from.X, from.Z), way) / way.LengthSquared(), 0f, 1f);
        }
    }

    [Fact]
    public void Only_the_cells_the_staircase_reaches_into_ask_it()
    {
        var stairs = new StairsBody(15f, 15f);
        var level = Open.WithStairs([stairs]);

        Assert.Equal([stairs], level.SolidsAt(13.9f, 15f));
        Assert.Empty(level.SolidsAt(5f, 9f));
    }

    [Fact]
    public void A_ghoul_plans_its_way_round_a_staircase_right_between_it_and_the_player()
    {
        // The ways of the enemies know the staircase only as a solid here: no wall stands in its cell.
        var level = LevelParser.Parse("...........\n...........\n...........\nP.........G\n...........\n...........\n...........");

        var free = TicksToTheBlow(level);
        var round = TicksToTheBlow(level.WithStairs([new StairsBody(11f, 7f)]));

        // The way past the steps is a third of a metre longer; it does not push against them on the way.
        Assert.NotNull(free);
        Assert.True(round <= free + (SimulationClock.TicksPerSecond / 2), $"{round} ticks round the staircase, {free} without it.");

        static long? TicksToTheBlow(Level level)
        {
            var world = new GameWorld(level);
            world.Ghouls[0].TakeDamage(10, []);
            return RunUntil(world, PlayerInput.None, 10 * SimulationClock.TicksPerSecond, w => w.Events.Any(e => e is GhoulWindUp))
                ? world.Ticks
                : null;
        }
    }

    [Fact]
    public void A_bat_keeps_circling_where_a_column_comes_between_it_and_the_player()
    {
        // Turning to the way round the column and back to the circle, it trembled on the spot.
        var level = Open.WithColumns([OnCorner]);
        var back = 0;
        foreach (var start in new[] { (5, 5), (6, 5), (5, 6), (6, 6), (7, 7), (4, 6), (6, 4), (8, 5) })
        {
            var world = new GameWorld(level.WithEnemies([], [start]), balance: Tough);
            world.Player.PlaceAt(At(5.5f, 5.5f));
            var bat = world.Bats[0];
            bat.TakeDamage(1, []);
            var (last, heading) = (bat.Position, Vector3.Zero);
            for (var tick = 0; tick < 4 * SimulationClock.TicksPerSecond; tick++)
            {
                world.Tick(PlayerInput.None);
                var step = (bat.Position - last) with { Y = 0f };
                back += Vector3.Dot(step, heading) < 0f ? 1 : 0;
                (last, heading) = (bat.Position, step);
            }
        }

        // It turns round now and then on purpose, at most every few seconds.
        Assert.True(back <= 16, $"The bats turned back {back} times.");
    }
}
