using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Whether only the height of a floor keeps a walker from a player (issue #1871).</summary>
public class CutOffTests
{
    private const float Step = BodySizes.Player.StepHeight;
    private const int HoldTicks = 5;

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

    private static CutOff Asked(GameWorld world)
    {
        var cutOff = new CutOff(Step, HoldTicks);
        cutOff.Ask(world.Level, world.Level.CellCenter(0, 0), world.Player, world.Player.Position);
        return cutOff;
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
        Assert.Equal(isCutOff, Asked(RowOf(floors)).IsSo);
    }

    [Fact]
    public void The_answer_holds_for_a_while_for_the_same_player()
    {
        var world = RowOf(1f, 0f, 1f);
        var cutOff = Asked(world);

        Assert.False(cutOff.StillHolds(RowOf(1f, 0f, 1f).Player));
        Assert.Equal([true, true, true, true, false], Enumerable.Range(0, HoldTicks).Select(_ => cutOff.StillHolds(world.Player)));
        Assert.True(cutOff.IsSo);
    }

    [Fact]
    public void While_the_player_is_in_the_air_it_goes_on_holding()
    {
        var world = RowOf(1f, 0f, 1f);
        var cutOff = Asked(world);
        world.Tick(PlayerInput.None with { Jump = true });
        var inTheAir = 0;
        while (!world.Player.IsGrounded && inTheAir < 200)
        {
            Assert.True(cutOff.StillHolds(world.Player));
            world.Tick(PlayerInput.None);
            inTheAir++;
        }

        Assert.InRange(inTheAir, 2 * HoldTicks, 199);
        Assert.False(cutOff.StillHolds(world.Player));
    }

    [Fact]
    public void It_does_not_hold_where_there_was_a_way_or_is_one_again()
    {
        var reachable = RowOf(1f, 0f, 0f);
        Assert.False(Asked(reachable).StillHolds(reachable.Player));

        var world = RowOf(1f, 0f, 1f);
        var cutOff = Asked(world);
        cutOff.Forget();
        Assert.False(cutOff.IsSo);
        Assert.False(cutOff.StillHolds(world.Player));
    }
}
