using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>What a walker heads for when the floor is too high for it (issue #535), asked tick by tick without moving it.</summary>
public class ApproachTests
{
    private const float Radius = 0.5f;
    private const float High = 2f;

    /// <summary>A row of cells with these floors, the player in the middle of the last one, and the approach of a walker.</summary>
    private static (Level Level, Player Player, Approach Approach, EnemySteering Steering) RowOf(params float[] floors)
    {
        var cells = new Cell[floors.Length, 1];
        for (var x = 0; x < floors.Length; x++)
        {
            cells[x, 0] = new Cell(false, floors[x], 12f);
        }

        var world = new GameWorld(new Level(cells, floors.Length - 1, 0), 0, Balance.Default);
        var steering = new EnemySteering(Radius, 2.2f, Balance.Default.Player.Gravity, repathTicks: 30);
        return (world.Level, world.Player, new Approach(steering, Radius, 2.2f), steering);
    }

    private static void HeadsFor(float x, Vector3? point) => HeadsFor(x, 0f, point);

    private static void HeadsFor(float x, float y, Vector3? point) =>
        Assert.Equal(0f, Vector3.Distance(new Vector3(x, y, 1f), Assert.NotNull(point)), 0.001f);

    [Fact]
    public void Where_a_way_leads_it_heads_for_the_player_and_never_waits()
    {
        var (level, player, approach, _) = RowOf(0f, 0f, 0.25f, 0.5f);

        Assert.Equal(player.Position, approach.Next(level, level, level.CellCenter(0, 0), player));
        Assert.Equal(player.Position, approach.Next(level, level, level.CellCenter(2, 0), player));
        Assert.False(approach.Waits);
    }

    // The edge is at X = 6: its body has room up to half a metre before it, less a centimetre.
    [Theory]
    [InlineData(5.38f, false)]
    [InlineData(5.42f, true)]
    public void Cut_off_it_heads_for_the_place_nearest_to_the_player_and_stops_there(float x, bool waits)
    {
        var (level, player, approach, _) = RowOf(0f, 0f, 0f, High);

        HeadsFor(5.49f, approach.Next(level, level, level.CellCenter(0, 0), player));
        Assert.False(approach.Waits);

        Assert.Equal(waits, approach.Next(level, level, new Vector3(x, 0f, 1f), player) is null);
        Assert.Equal(waits, approach.Waits);
    }

    [Theory]
    [InlineData(5.02f, true)]
    [InlineData(4.98f, false)]
    public void Once_it_waits_it_sets_out_again_only_half_a_metre_from_its_place(float x, bool waits)
    {
        var (level, player, approach, _) = RowOf(0f, 0f, 0f, High);
        Assert.Null(approach.Next(level, level, new Vector3(5.5f, 0f, 1f), player));

        Assert.Equal(waits, approach.Next(level, level, new Vector3(x, 0f, 1f), player) is null);
        Assert.Equal(waits, approach.Waits);
    }

    // It waits on the middle ledge below the player and is pushed down from there: now that place is out of its reach, too.
    [Fact]
    public void Pushed_down_from_its_place_it_waits_where_it_gets_to_now()
    {
        var (level, player, approach, _) = RowOf(0f, 0f, High, 2f * High);
        Assert.Null(approach.Next(level, level, new Vector3(5.5f, High, 1f), player));

        var below = level.CellCenter(0, 0);
        Assert.Null(approach.Next(level, level, below, player));
        Assert.False(approach.Waits);
        HeadsFor(3.49f, approach.Next(level, level, below, player));
    }

    [Fact]
    public void When_the_player_comes_down_it_heads_for_him_again()
    {
        var (level, player, approach, _) = RowOf(0f, 0f, 0f, 0f, High);
        var stands = new Vector3(7.5f, 0f, 1f);
        Assert.Null(approach.Next(level, level, stands, player));
        Assert.True(approach.Waits);
        Assert.Equal((3, 0), approach.WaitingCell);

        player.PlaceAt(level.CellCenter(1, 0));
        Assert.Equal(player.Position, approach.Next(level, level, stands, player));
        Assert.False(approach.Waits);
        Assert.Null(approach.WaitingCell);   // free for the others again
    }

    // At the side of some steps its middle hangs over the floor below. From there the way would begin down there again.
    [Fact]
    public void With_its_middle_past_the_edge_it_begins_its_way_on_the_floor_it_stands_on()
    {
        var (level, player, approach, steering) = RowOf(0f, 0f, High, High, High);
        var atTheEdge = new Vector3(3.8f, High, 1f);

        Assert.Null(steering.NextPoint(level, level, atTheEdge, player.Position));
        Assert.Equal(player.Position, approach.Next(level, level, atTheEdge, player));
    }

    [Fact]
    public void Behind_a_closed_door_it_neither_goes_nor_waits_by_the_edge()
    {
        var (open, player, approach, _) = RowOf(0f, 0f, 0f, 0f, 0f);
        var closed = open.WithCells([(2, 0, Cell.Wall)]);

        Assert.Null(approach.Next(closed, closed, closed.CellCenter(0, 0), player));
        Assert.False(approach.Waits);
    }

    // A pit without a way out lies between them: down there it would be nearer to him, and caught.
    [Fact]
    public void Before_a_pit_it_could_not_leave_it_stops_at_the_edge()
    {
        var (level, player, approach, _) = RowOf(High, High, 0f, High, High);

        HeadsFor(3.49f, High, approach.Next(level, level, level.CellCenter(0, 0), player));
        Assert.Null(approach.Next(level, level, new Vector3(3.49f, High, 1f), player));
        Assert.True(approach.Waits);
    }
}
