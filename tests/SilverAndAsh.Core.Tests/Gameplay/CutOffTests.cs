using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Whether only the height of a floor keeps a walker from a player (issue #1871).</summary>
public class CutOffTests
{
    private const float Step = BodySizes.Player.StepHeight;

    /// <summary>A row of cells with these floors (null: a wall); the player stands in the last one.</summary>
    private static GameWorld RowOf(params float?[] floors)
    {
        var cells = new Cell[floors.Length, 1];
        for (var x = 0; x < floors.Length; x++)
        {
            cells[x, 0] = floors[x] is { } floor ? new Cell(false, floor, 8f) : Cell.Wall;
        }

        return new GameWorld(new Level(cells, floors.Length - 1, 0), 0, Balance.Default);
    }

    public static TheoryData<float?[], bool> Rows() => new()
    {
        { [1f, 0f, 0f, 1f], true }, // two podiums
        { [0f, 0f, 1f], true },
        { [0f, 0f, Step + 0.01f], true },
        { [0f, 0f, Step], false },
        { [1f, 0f, 0f], false }, // it gets down
        { [0f, 0.3f, 0.6f, 0.9f], false },
        { [0f, null, 0f], false }, // a wall, a closed door
        { [1f, null, 0f, 1f], false },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void Only_a_floor_too_high_cuts_it_off(float?[] floors, bool isCutOff)
    {
        var world = RowOf(floors);
        Assert.Equal(isCutOff, new CutOff(Step).IsSo(world.Level, world.Level.CellCenter(0, 0), world.Player.Position));
    }

    // No answer outlives what it was asked about: the cell of the player, or its own.
    [Fact]
    public void The_answer_holds_only_for_these_two_places()
    {
        var level = RowOf(1f, 0f, 0f, 1f).Level;
        var (near, below, other) = (level.CellCenter(0, 0), level.CellCenter(2, 0), level.CellCenter(3, 0));
        var cutOff = new CutOff(Step);

        Assert.True(cutOff.IsSo(level, near, other));
        Assert.True(cutOff.IsSo(level, near, other));
        Assert.False(cutOff.IsSo(level, near, below));
        Assert.True(cutOff.IsSo(level, near, other));
        Assert.False(cutOff.IsSo(level, other, other));
        Assert.True(cutOff.IsSo(level, below, other));
    }

    // In a jump a player counts as where he stood last: for that place the answer is the same until he lands.
    [Fact]
    public void While_the_player_is_in_the_air_it_goes_on_holding()
    {
        var world = RowOf(1f, 0f, 0f, 1f, 1f);
        world.Tick(PlayerInput.None);
        var (near, from, cutOff) = (world.Level.CellCenter(0, 0), world.Player.Position, new CutOff(Step));
        var aside = PlayerInput.None with { Move = new(world.Player.View.FlatRight.X < 0f ? 1f : -1f, 0f) };
        Assert.Equal(from, world.Player.LastFooting);

        world.Tick(PlayerInput.None with { Jump = true });
        var inTheAir = 0;
        while (!world.Player.IsGrounded && inTheAir < 200)
        {
            Assert.Equal(from, world.Player.LastFooting);
            Assert.True(cutOff.IsSo(world.Level, near, world.Player.LastFooting));
            world.Tick(aside);
            inTheAir++;
        }

        Assert.InRange(inTheAir, 20, 199);
        Assert.NotEqual(from, world.Player.Position);
        Assert.Equal(world.Player.Position, world.Player.LastFooting);
        Assert.Equal(world.Player.Position.Y, world.Player.LastStoodAt);
    }

    // The same two cells, but the floor between them is another one now.
    [Fact]
    public void It_does_not_hold_where_there_was_a_way_or_is_one_again()
    {
        var (closed, open) = (RowOf(0f, 0f, 1f).Level, RowOf(0f, 0f, 0.4f).Level);
        var (from, to) = (closed.CellCenter(0, 0), closed.CellCenter(2, 0));
        var cutOff = new CutOff(Step);

        Assert.False(cutOff.IsSo(open, from, to));
        Assert.True(cutOff.IsSo(closed, from, to));
        Assert.False(cutOff.IsSo(open, from, to));
        Assert.False(cutOff.IsSo(open, from, to));
    }
}
