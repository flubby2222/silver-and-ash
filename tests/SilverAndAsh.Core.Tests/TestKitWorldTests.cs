using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using Xunit.Sdk;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// What the tests on <see cref="TestKit.GormHallWorld"/> and <see cref="TestKit.EnterGormHall"/> rely on (issue #747):
/// without these, a change of the builder would leave them green while they test something else.
/// </summary>
public class TestKitWorldTests
{
    [Fact]
    public void The_boss_room_is_the_whole_floor_behind_the_boss_door()
    {
        var world = GormHallWorld();

        var floor = Enumerable.Range(2, world.Level.Depth - 2)
            .SelectMany(z => Enumerable.Range(0, world.Level.Width).Select(x => (X: x, Z: z)))
            .Where(cell => !world.Level[cell.X, cell.Z].IsSolid)
            .ToList();
        Assert.Equal(5 * 10, floor.Count); // 5 wide, rows 2-11
        Assert.Equal(floor.Order(), world.Rooms[1].Cells.Order());
    }

    [Fact]
    public void The_only_door_is_the_boss_door_between_the_start_and_the_boss_room()
    {
        var world = GormHallWorld();

        var door = Assert.Single(world.Doors);
        Assert.Equal(DoorKind.Boss, door.Kind);
        Assert.Equal((3, 1), Assert.Single(door.Cells));
        Assert.Equal(RoomKind.Start, world.Rooms[door.RoomA].Kind);
        Assert.Equal(RoomKind.Boss, world.Rooms[door.RoomB].Kind);
    }

    [Fact]
    public void Gorm_waits_in_the_boss_room()
    {
        var world = GormHallWorld();

        var gorm = Assert.IsType<Gorm>(world.Gorm);
        Assert.Contains(Level.ToGrid(gorm.Position.X, gorm.Position.Z), world.Rooms[1].Cells);
    }

    [Fact]
    public void InHall_picks_the_cells_of_the_boss_room()
    {
        var world = GormHallWorld(inHall: cell => cell.Z < 5);

        Assert.Equal(5 * 3, world.Rooms[1].Cells.Count);
        Assert.All(world.Rooms[1].Cells, cell => Assert.InRange(cell.Z, 2, 4));
    }

    [Fact]
    public void Entering_stops_in_the_tick_the_boss_room_seals()
    {
        var world = GormHallWorld();

        EnterGormHall(world);

        Assert.True(world.Rooms[1].IsSealed);
        Assert.Contains(world.Events, e => e is RoomSealed { RoomIndex: 1 });
    }

    /// <summary>Where Gorm and the player stand later depends on how fast the walk in was.</summary>
    [Fact]
    public void Entering_walks_in_at_full_speed()
    {
        var world = GormHallWorld();

        EnterGormHall(world);

        // Gorm still sleeps on the way in, so no awake enemy is left: the empty level's pace applies (issue #1372).
        var pace = Balance.Default.Player.MaxSpeed * Balance.Default.Player.EmptyLevelSpeedFactor;
        Assert.Equal(pace, world.Player.HorizontalSpeed, 0.001f);
    }

    [Fact]
    public void Entering_fails_when_the_boss_room_never_seals()
    {
        var world = GormHallWorld(inHall: _ => false); // a boss room without cells cannot be entered

        var failure = Assert.ThrowsAny<XunitException>(() => EnterGormHall(world));

        Assert.Contains("never sealed", failure.Message);
    }
}
