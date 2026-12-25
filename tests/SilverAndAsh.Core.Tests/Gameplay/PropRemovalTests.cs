using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1007: a prop taken out of the world stays gone - whatever breaks, opens or closes afterwards - until a restart.
/// </summary>
public class PropRemovalTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    [Fact]
    public void Two_props_removed_one_after_the_other_stay_gone_when_a_column_breaks_afterwards()
    {
        // The boss room with a column between Gorm and the player, and three props out of their way.
        var column = Column.AtCell(3, 6);
        var (barrel, urn, table) = (new Prop(PropLibrary.Barrel, 2.4f, 5f), new Prop(PropLibrary.Urn, 11.7f, 5f), new Prop(PropLibrary.Table, 3f, 22.4f));
        var world = GormHallWorld(LevelParser.Parse(GormHallMap).WithSolids([column, barrel, urn, table]), balance: Tough);

        Assert.True(world.RemoveProp(barrel));
        AssertProps(world, urn, table);
        EnterGormHall(world);                       // the door opens and shuts: the level is made anew twice
        AssertProps(world, urn, table);
        Assert.True(world.RemoveProp(urn));
        AssertProps(world, table);

        Assert.True(RunUntil(world, PlayerInput.None, 180 * Second, w => w.Events.Any(e => e is ColumnBroke)), "The column never broke.");

        AssertProps(world, table);
        Assert.Empty(world.Level.Columns);
        Assert.True(world.RemoveProp(table));       // and the column stays gone when a prop goes after it
        AssertProps(world);
        Assert.Empty(world.Level.Columns);
        Assert.Empty(world.LevelAsBuilt.Columns);

        var again = world.Restarted();
        AssertProps(again, barrel, urn, table);
        Assert.Equal([column], again.Level.Columns);
    }

    [Fact]
    public void One_that_does_not_stand_there_cannot_be_removed()
    {
        var barrel = new Prop(PropLibrary.Barrel, 3f, 3f);
        var world = new GameWorld(LevelParser.Parse("P..\n...").WithProps([barrel]));
        var level = world.Level;

        Assert.False(world.RemoveProp(new Prop(PropLibrary.Barrel, 3.5f, 3f)));
        Assert.Same(level, world.Level);
        Assert.True(world.RemoveProp(new Prop(PropLibrary.Barrel, 3f, 3f)));   // the same line at the same place is the same prop
        Assert.False(world.RemoveProp(barrel));
        AssertProps(world);
    }

    [Fact]
    public void A_player_walks_where_it_stood_in_the_very_next_tick()
    {
        var table = new Prop(PropLibrary.Table, 3f, 3f);
        var world = new GameWorld(LevelParser.Parse(".P.\n...\n...").WithProps([table]));
        var forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
        RunTicks(world, forward, Second);
        var stopped = world.Player.Position.Z;
        RunTicks(world, forward, 10);
        Assert.Equal(stopped, world.Player.Position.Z);

        world.RemoveProp(table);
        world.Tick(forward);

        Assert.True(world.Player.Position.Z > stopped);
    }

    private static void AssertProps(GameWorld world, params Prop[] props)
    {
        Assert.Equal(props, world.Level.Props);
        Assert.Equal(props, world.EnemyLevel.Props);
        Assert.Equal(props, world.LevelAsBuilt.Props);
    }
}
