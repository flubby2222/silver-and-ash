using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1001: the staircase's body as part of a <see cref="Level"/> - where it may stand, that every copy of the level
/// keeps it, that rays stop at its side - and when a world puts it into the level everybody plays in.
/// </summary>
public class StairsBodyLevelTests
{
    private static readonly Level Hall = LevelParser.Parse(GormHallMap);
    private static readonly StairsBody Middle = new(7f, 13f);

    [Theory]
    [InlineData(1f, 13f)]          // in the west wall
    [InlineData(-3f, 13f)]         // outside the level
    [InlineData(float.NaN, 13f)]
    [InlineData(7f, float.PositiveInfinity)]
    public void A_staircase_that_does_not_stand_on_an_open_cell_is_refused(float x, float z) =>
        Assert.Throws<ArgumentException>(() => Hall.WithStairs([new StairsBody(x, z)]));

    [Fact]
    public void Every_copy_of_the_level_keeps_its_staircase()
    {
        var level = Hall.WithStairs([Middle]);

        Assert.Equal([Middle], level.WithCells([(1, 2, Cell.Wall)]).Stairs);
        Assert.Equal([Middle], level.WithColumns([Column.AtCell(1, 8)]).Stairs);
        Assert.Equal([Middle], level.WithPortals([]).Stairs);
        Assert.Equal([Middle], level.WithWallCutouts([]).Stairs);
        Assert.Equal([Middle], level.WithEnemies([], []).Stairs);
        Assert.Empty(Hall.Stairs);
    }

    [Fact]
    public void Only_points_inside_its_circle_belong_to_it_at_every_height()
    {
        var level = Hall.WithStairs([Middle]);

        Assert.Equal(Middle, level.StairsAt(new Vector3(7f + StairsBody.Radius - 0.01f, 0.1f, 13f)));
        Assert.Equal(Middle, level.StairsAt(new Vector3(7f, 3.9f, 13f - StairsBody.Radius + 0.01f)));
        Assert.Null(level.StairsAt(new Vector3(7f + StairsBody.Radius + 0.01f, 1f, 13f)));
        Assert.Null(Hall.StairsAt(new Vector3(7f, 1f, 13f)));
    }

    [Fact]
    public void A_ray_stops_at_its_side_and_the_side_faces_back_along_the_ray()
    {
        var level = Hall.WithStairs([Middle]);
        var from = new Vector3(7f, 1.6f, 6f);

        var hit = Raycast.AgainstLevel(level, from, Vector3.UnitZ, 20f);

        Assert.NotNull(hit);
        Assert.Equal(13f - StairsBody.Radius, hit.Value.Point.Z, 0.01f);
        Assert.Equal(-Vector3.UnitZ, hit.Value.Normal);
        Assert.True(CharacterCollision.Overlaps(level, new Vector3(7f, 0f, 13f - StairsBody.Radius - 0.2f), BodySizes.Player.Radius));
        Assert.False(CharacterCollision.Overlaps(level, new Vector3(7f, 0f, 13f - StairsBody.Radius - 0.4f), BodySizes.Player.Radius));
    }

    [Fact]
    public void The_body_stands_from_the_first_tick_of_the_rise_in_the_played_level_but_not_in_the_built_one()
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.Empty(world.Level.Stairs);

        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        RunTicks(world, PlayerInput.None, 1);

        var stairs = Assert.IsType<Stairs>(world.Stairs);
        Assert.True(stairs.RiseFraction < 1f, "The stairs already stand - the test would prove nothing about the rise.");
        Assert.Equal([stairs.Body], world.Level.Stairs);
        Assert.Equal([stairs.Body], world.EnemyLevel.Stairs);
        Assert.Empty(world.LevelAsBuilt.Stairs);
    }

    [Fact]
    public void A_restarted_run_has_no_staircase_in_its_level()
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        RunTicks(world, PlayerInput.None, 1);
        Assert.NotEmpty(world.Level.Stairs);

        var again = world.Restarted();

        Assert.Null(again.Stairs);
        Assert.Empty(again.Level.Stairs);
    }
}
