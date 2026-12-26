using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>
/// Issue #1420: <see cref="CharacterCollision.StepUp"/>, and the climbing <see cref="CharacterCollision.Move"/> that uses
/// it between the parts of one move.
/// </summary>
public class StepUpTests
{
    private const float Radius = BodySizes.Player.Radius;
    private const float Height = BodySizes.Player.Height;
    private const float StepHeight = BodySizes.Player.StepHeight;

    // The body stands at the border of the first and the second cell and touches both.
    private static readonly Vector3 AtTheBorder = new(1.9f, 0f, 1f);

    [Theory]
    [InlineData(0.25f, 0.25f)]
    [InlineData(StepHeight, StepHeight)]   // exactly one step is still a step
    [InlineData(0.41f, 0f)]
    [InlineData(-0.25f, 0f)]               // nobody is put down
    public void The_feet_go_up_a_floor_that_is_at_most_a_step_higher(float floor, float feet)
    {
        var level = Row(Cell.Floor, new Cell(false, floor, 3.5f));

        Assert.Equal(AtTheBorder with { Y = feet }, Up(level, AtTheBorder));
    }

    [Fact]
    public void In_the_air_the_feet_stay_where_no_floor_is_above_them()
    {
        var level = Row(Cell.Floor, new Cell(false, 0.25f, 3.5f));

        Assert.Equal(AtTheBorder with { Y = 0.3f }, Up(level, AtTheBorder with { Y = 0.3f }));
    }

    [Theory]
    [InlineData(0f, 0.25f)]      // the head just touches it
    [InlineData(-0.01f, 0f)]
    public void Under_a_ceiling_too_low_for_the_step_the_feet_stay(float room, float feet)
    {
        // The low ceiling hangs over the cell before the step: there the body fits only as long as it stays down.
        var level = Row(new Cell(false, 0f, 0.25f + Height + room), new Cell(false, 0.25f, 3.5f));

        Assert.Equal(feet, Up(level, AtTheBorder).Y);
    }

    [Fact]
    public void Wholly_inside_a_ledge_nobody_is_lifted_onto_it()
    {
        // Pressed in there by something else: the ledge is no step, however the body got into it.
        var level = Row(Cell.Floor, new Cell(false, 1f, 3.5f));
        var inside = new Vector3(3f, 0f, 1f);

        Assert.Equal(inside, Up(level, inside));
    }

    [Fact]
    public void Boxes_and_solids_of_the_level_are_steps_too()
    {
        var level = Row(Cell.Floor, Cell.Floor);
        var box = new BoxBody(new Vector3(1.9f, 0f, 0.5f), new Vector3(2.5f, 0.3f, 1.5f));
        var prop = new Prop(new PropKind("step", "none", PropBody.Box(0.6f, 1f, 0.2f), PropAlignment.Free, PropMaterial.Stone), 2.2f, 1f);

        Assert.Equal(0.3f, CharacterCollision.StepUp(level, AtTheBorder, Radius, Height, StepHeight, [box]).Y);
        Assert.Equal(0.2f, Up(level.WithProps([prop]), AtTheBorder).Y);
        Assert.Equal(0.3f, CharacterCollision.StepUp(level.WithProps([prop]), AtTheBorder, Radius, Height, StepHeight, [box]).Y);
    }

    [Theory]
    [InlineData(StepHeight, StepHeight)]   // exactly one step is still a step
    [InlineData(0.41f, 0f)]
    public void The_feet_go_up_a_box_that_is_at_most_a_step_high(float top, float feet)
    {
        var level = Row(Cell.Floor, Cell.Floor);
        var box = new BoxBody(new Vector3(1.9f, 0f, 0.5f), new Vector3(2.5f, top, 1.5f));

        Assert.Equal(feet, CharacterCollision.StepUp(level, AtTheBorder, Radius, Height, StepHeight, [box]).Y);
    }

    [Theory]
    [InlineData(false, 0f)]
    [InlineData(true, 0.25f)]
    public void A_move_in_several_parts_lifts_the_feet_only_when_it_climbs(bool climbs, float feet)
    {
        var level = Row(Cell.Floor, new Cell(false, 0.25f, 3.5f));

        // 0.6 m in one tick: four parts, and the step is reached in the first.
        var (position, velocity) = Move(level, AtTheBorder with { X = 1.6f }, 0.6f, climbs);

        Assert.Equal(2.2f, position.X, 0.001f);
        Assert.Equal(feet, position.Y);
        Assert.Equal(0f, velocity.Y);
    }

    [Fact]
    public void A_move_in_one_part_leaves_the_height_alone_even_over_a_step()
    {
        // Up to 0.175 m per tick (half the radius, 10.5 m/s) a move has one part: walking and jumping stay as they were.
        // Only a body made faster than that by speed bonuses climbs between the parts, like a dash.
        var level = Row(Cell.Floor, new Cell(false, 0.25f, 3.5f));

        Assert.Equal(0f, Move(level, AtTheBorder, 0.14f, climbs: true).Position.Y);
    }

    [Fact]
    public void The_step_reached_in_the_last_part_is_left_to_the_vertical_move()
    {
        var level = Row(Cell.Floor, new Cell(false, 0.25f, 3.5f));

        // Two parts of 0.15 m; the body touches the step (from X = 1.65 m on) only after the second.
        var (position, _) = Move(level, AtTheBorder with { X = 1.4f }, 0.3f, climbs: true);

        Assert.True(position.X > 1.65f);
        Assert.Equal(0f, position.Y);
    }

    [Fact]
    public void Without_a_level_there_is_no_answer() =>
        Assert.Throws<ArgumentNullException>(() => Up(null!, AtTheBorder));

    private static Vector3 Up(Level level, Vector3 position) =>
        CharacterCollision.StepUp(level, position, Radius, Height, StepHeight);

    private static (Vector3 Position, Vector3 Velocity) Move(Level level, Vector3 position, float way, bool climbs) =>
        CharacterCollision.Move(
            level, position, new Vector3(way / SimulationClock.SecondsPerTick, 0f, 0f), Radius, SimulationClock.SecondsPerTick, climbs: climbs);

    /// <summary>Two cells in a row along X, one deep.</summary>
    private static Level Row(Cell first, Cell second)
    {
        var cells = new Cell[2, 1];
        (cells[0, 0], cells[1, 0]) = (first, second);
        return new Level(cells, 0, 0);
    }
}
