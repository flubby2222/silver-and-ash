using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// What the world asks of every enemy through <see cref="IEnemy"/> instead of asking for its kind (issue #482):
/// hiding and coming out, being pushed, being pulled, the experience for beating it - and the one list of bodies in
/// the way of the enemies that walk.
/// </summary>
public class EnemyInterfaceTests
{
    // Player, ghoul, dummy and Gorm in row 1, a bat in row 3; a standing chest at (3, 2), one still under the floor at
    // (1, 2), the well at (5, 3).
    private static GameWorld World() =>
        new(
            LevelParser.Parse("#######\n#P.G.D#\n#.....#\n#B.T..#\n#######"), 1, Balance.Default,
            chests:
            [
                new ChestPlan(3, 2, 0, ChestTier.Beggar, IsLocked: false, Silver: 5, HasBloodVial: false, RisesWhenCleared: false),
                new ChestPlan(1, 2, 0, ChestTier.Beggar, IsLocked: false, Silver: 5, HasBloodVial: false, RisesWhenCleared: true),
            ],
            well: new WellPlan(5, 3, 0));

    [Fact]
    public void In_a_ghouls_way_are_the_players_the_other_targets_the_standing_chests_and_the_well()
    {
        var world = World();
        var ghoul = world.Ghouls[0];

        var obstacles = world.ObstaclesFor(ghoul);

        CylinderBody[] expected =
        [
            world.Player.Body, world.Dummies[0].Body, world.Bats[0].Body, world.Gorm!.Body, world.Chests[0].RoundBody, world.Well!.Body,
        ];
        Assert.Equal(expected.OrderBy(Key), obstacles.OrderBy(Key));
        Assert.DoesNotContain(ghoul.Body, obstacles);
        Assert.DoesNotContain(world.Chests[1].RoundBody, obstacles);
    }

    [Fact]
    public void In_gorms_way_is_the_same_list_with_the_ghoul_instead_of_himself()
    {
        var world = World();
        var gorm = world.Gorm!;

        var obstacles = world.ObstaclesFor(gorm);

        CylinderBody[] expected =
        [
            world.Player.Body, world.Dummies[0].Body, world.Bats[0].Body, world.Ghouls[0].Body, world.Chests[0].RoundBody, world.Well!.Body,
        ];
        Assert.Equal(expected.OrderBy(Key), obstacles.OrderBy(Key));
        Assert.DoesNotContain(gorm.Body, obstacles);
    }

    [Fact]
    public void A_ghoul_hides_inside_the_floor_of_the_cell_and_comes_out_again()
    {
        var world = World();
        IEnemy ghoul = world.Ghouls[0];
        var floor = world.Level.CellCenter(2, 2);

        ghoul.HideAt(world.Level, floor);

        Assert.True(ghoul.IsHidden);
        Assert.Equal(floor, ghoul.Body.Position);
        Assert.Equal(floor - new Vector3(0f, BodySizes.Ghoul.Height, 0f), ghoul.ShownPosition);

        ghoul.Emerge(10);

        Assert.False(ghoul.IsHidden);
        Assert.False(ghoul.IsOut);
        Assert.True(world.Ghouls[0].Emergence.IsEmerging);
    }

    [Fact]
    public void A_bat_hides_inside_the_ceiling_over_the_cell_at_its_hovering_height()
    {
        var world = World();
        IEnemy bat = world.Bats[0];
        var floor = world.Level.CellCenter(2, 2);

        bat.HideAt(world.Level, floor);

        Assert.True(bat.IsHidden);
        Assert.Equal(Bat.HoverPosition(world.Level, floor), bat.Body.Position);
        Assert.Equal(world.Level.CellAt(floor).CeilingHeight, bat.ShownPosition.Y, 0.0001f);

        bat.Emerge(10);

        Assert.False(bat.IsHidden);
        Assert.True(world.Bats[0].Emergence.IsEmerging);
    }

    [Fact]
    public void Gorm_never_hides_and_stands_firm()
    {
        var world = World();
        IEnemy gorm = world.Gorm!;
        var before = gorm.Body.Position;

        gorm.HideAt(world.Level, world.Level.CellCenter(2, 2));
        gorm.Emerge(10);

        Assert.False(gorm.IsHidden);
        Assert.True(gorm.IsOut);
        Assert.Equal(before, gorm.Body.Position);
        Assert.Null(gorm.Knockback);
    }

    [Fact]
    public void Ghoul_and_bat_can_be_pushed_each_with_its_own_knockback()
    {
        var world = World();

        Assert.Same(world.Ghouls[0].Knockback, ((IEnemy)world.Ghouls[0]).Knockback);
        Assert.Same(world.Bats[0].Knockback, ((IEnemy)world.Bats[0]).Knockback);
        Assert.NotNull(((IEnemy)world.Ghouls[0]).Knockback);
        Assert.NotNull(((IEnemy)world.Bats[0]).Knockback);
    }

    [Fact]
    public void Pulled_a_walker_takes_a_players_step_and_stays_on_the_floor_a_flier_does_not()
    {
        var world = World();
        IEnemy ghoul = world.Ghouls[0];
        IEnemy bat = world.Bats[0];
        IEnemy gorm = world.Gorm!;

        Assert.Equal(BodySizes.Player.StepHeight, ghoul.StepHeight);
        Assert.True(ghoul.WalksOnTheFloor);
        Assert.Equal(BodySizes.Bat.StepHeight, bat.StepHeight);
        Assert.False(bat.WalksOnTheFloor);
        Assert.Equal(BodySizes.Player.StepHeight, gorm.StepHeight);
        Assert.True(gorm.WalksOnTheFloor);
    }

    [Fact]
    public void The_experience_of_each_kind_comes_from_the_balance()
    {
        var balance = Balance.Default with { Experience = Balance.Default.Experience with { Ghoul = 7, Bat = 3 } };
        var world = new GameWorld(LevelParser.Parse("#######\n#P.G.B#\n#..T..#\n#######"), 1, balance);

        Assert.Equal(7, ((IEnemy)world.Ghouls[0]).Experience);
        Assert.Equal(3, ((IEnemy)world.Bats[0]).Experience);
        Assert.Equal(0, ((IEnemy)world.Gorm!).Experience);
    }

    private static (float, float, float, float, float) Key(CylinderBody body) =>
        (body.Position.X, body.Position.Z, body.Position.Y, body.Radius, body.Height);
}
