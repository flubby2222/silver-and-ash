using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// How much room a leap needs (issue #1581), to the centimetre: the body of the stronger ghoul with a margin to every side, over a floor that
/// lies one metre up, so that nothing holds only at height zero. <see cref="GhoulLeapTests"/> plays the same in the running game.
/// </summary>
public class LeapRoomTests
{
    private const float FloorAt = 1f;
    private const float Rise = 0.4f;
    private const float Margin = 0.1f;
    private const float Little = 0.02f;
    private const int Middle = 8;

    private static readonly CylinderBody Body = GhoulLeapTests.Arena().Ghoul.Body;
    private static readonly float Wide = Body.Radius + Margin;

    // The middle of the hall; its cell reaches one metre to every side.
    private static readonly Vector3 Centre = new((Middle + 0.5f) * Level.CellSize, FloorAt, (Middle + 0.5f) * Level.CellSize);

    /// <summary>A hall of 17 x 17 cells with its floor at <see cref="FloorAt"/> and some <paramref name="others"/> in it.</summary>
    private static Level Hall(float ceiling = 6f, params (int X, int Z, Cell Cell)[] others)
    {
        var level = GhoulLeapTests.Arena().World.Level;
        var floor = from x in Enumerable.Range(0, level.Width) from z in Enumerable.Range(0, level.Depth) select (x, z, new Cell(false, FloorAt, ceiling));
        return level.WithCells(floor).WithCells(others);
    }

    private static bool IsFree(Level level, Vector3 from, Vector3 to, params CylinderBody[] others) =>
        LeapRoom.IsFree(level, Body with { Position = from }, Vector3.Lerp(from, to, 0.3f), to, Rise, others);

    private static bool Stands(Level level, Vector3 at) => IsFree(level, at, at);

    [Fact]
    public void Past_a_wall_it_needs_its_radius_and_the_margin()
    {
        var level = Hall(others: (Middle - 1, Middle, Cell.Wall));
        bool Past(float gap)
        {
            var x = (Middle * Level.CellSize) + gap;
            return IsFree(level, new Vector3(x, FloorAt, Centre.Z + 5f), new Vector3(x, FloorAt, Centre.Z - 5f));
        }

        Assert.True(Past(Wide + Little));
        Assert.False(Past(Wide - Little));
    }

    [Fact]
    public void Past_a_ceiling_too_low_for_its_body_it_needs_as_much()
    {
        static bool Past(float gap, float above)
        {
            var level = Hall(others: (Middle - 1, Middle, new Cell(false, FloorAt, FloorAt + Body.Height + above)));
            var x = (Middle * Level.CellSize) + gap;
            return IsFree(level, new Vector3(x, FloorAt, Centre.Z + 5f), new Vector3(x, FloorAt, Centre.Z - 5f));
        }

        Assert.True(Past(Wide + Little, -0.1f));
        Assert.False(Past(Wide - Little, -0.1f));
        Assert.True(Past(Wide - Little, Rise + 0.1f));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, 1)]
    [InlineData(-1, -1)]
    public void An_edge_on_any_side_is_too_near_within_its_radius_and_the_margin(int x, int z)
    {
        // Only the neighbour on that side lies lower - or, just as bad, higher.
        foreach (var height in new[] { FloorAt - 0.06f, FloorAt + 0.06f })
        {
            var level = Hall(others: (Middle + x, Middle + z, new Cell(false, height, 6f)));
            var reach = Wide * (x != 0 && z != 0 ? 0.707f : 1f);
            Vector3 At(float gap) => Centre + (new Vector3(x, 0f, z) * ((Level.CellSize / 2f) - gap));
            Assert.True(Stands(level, At(reach + Little)));
            Assert.False(Stands(level, At(reach - Little)));
        }
    }

    [Fact]
    public void The_ceiling_must_leave_room_for_the_flight()
    {
        var top = FloorAt + Body.Height + Rise;
        Assert.True(Stands(Hall(ceiling: top + Little), Centre));
        Assert.False(Stands(Hall(ceiling: top - Little), Centre));
    }

    [Fact]
    public void In_front_of_a_teleporter_it_keeps_out_of_the_circle_round_the_mirrors()
    {
        // On the open side: there no mirror is in the way, only the space between them. The column far off is no teleporter.
        var level = Hall().WithSolids([new Column(5f, 5f), new TeleporterBody(Centre.X, Centre.Z, FloorAt, Vector2.UnitY)]);
        static Vector3 At(float distance) => Centre + new Vector3(0f, 0f, distance);
        Assert.True(Stands(level, At(TeleporterBody.OuterRadius + Wide + Little)));
        Assert.False(Stands(level, At(TeleporterBody.OuterRadius + Wide - Little)));
        Assert.True(Stands(level, At(-5f)));
    }

    [Fact]
    public void Where_the_way_ends_there_must_be_room_too()
    {
        var end = Centre - new Vector3(0f, 0f, 5f);
        CylinderBody Beyond(float gap) => new(end - new Vector3(0f, 0f, Wide + 0.4f + gap), 0.4f, 1.8f);
        Assert.True(IsFree(Hall(), Centre, end, Beyond(Little)));
        Assert.False(IsFree(Hall(), Centre, end, Beyond(-Little)));
    }

    [Fact]
    public void Who_stands_on_another_height_is_not_in_the_way()
    {
        static CylinderBody At(float y) => new(Centre with { Y = y }, 0.4f, 1.8f);
        var top = FloorAt + Body.Height + Rise;
        Assert.False(IsFree(Hall(), Centre, Centre, At(FloorAt)));
        Assert.False(IsFree(Hall(), Centre, Centre, At(top - Little)));
        Assert.True(IsFree(Hall(), Centre, Centre, At(top + Little)));
        Assert.True(IsFree(Hall(), Centre, Centre, At(FloorAt - 1.8f - Little)));
    }
}
