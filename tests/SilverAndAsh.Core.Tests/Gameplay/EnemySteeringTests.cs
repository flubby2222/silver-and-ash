using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The pieces every enemy shares (issue #482): distance, choice of target, sight, way, walking.</summary>
public class EnemySteeringTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    private static EnemySteering GhoulSteering(int repathTicks = 30) =>
        new(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, Balance.Default.Player.Gravity, repathTicks);

    private static Player PlayerAt(Level level, float x, float z)
    {
        var player = new Player(level, new Random(0));
        player.PlaceAt(new Vector3(x, 0f, z));
        return player;
    }

    private static Player Dead(Player player)
    {
        player.TakeDamage(player.MaxHealth * 10, []);
        Assert.True(player.IsDead);
        return player;
    }

    // ---- distance ----

    [Fact]
    public void The_flat_distance_leaves_the_height_out()
    {
        Assert.Equal(5f, EnemySteering.FlatDistance(new Vector3(1f, 0f, 1f), new Vector3(4f, 7f, 5f)), 4);
        Assert.Equal(0f, EnemySteering.FlatDistance(new Vector3(2f, 0f, 3f), new Vector3(2f, 9f, 3f)), 4);
    }

    // ---- choice of target ----

    [Fact]
    public void It_goes_after_the_nearest_player_it_sees_not_the_first_in_the_list()
    {
        var level = LevelParser.Parse("P.....");
        var far = PlayerAt(level, 9f, 1f);
        var near = PlayerAt(level, 3f, 1f);

        var target = EnemySteering.ChooseTarget([far, near], new Vector3(1f, 0f, 1f), sees: _ => true);

        Assert.Same(near, target);
    }

    [Fact]
    public void A_dead_player_is_never_the_target()
    {
        var level = LevelParser.Parse("P.....");
        var near = Dead(PlayerAt(level, 3f, 1f));
        var far = PlayerAt(level, 9f, 1f);
        var from = new Vector3(1f, 0f, 1f);

        Assert.Same(far, EnemySteering.ChooseTarget([near, far], from, sees: _ => true));
        Assert.Same(far, EnemySteering.ChooseTarget([near, far], from, sees: _ => false, alerted: true));
        Assert.Same(far, EnemySteering.NearestLiving([near, far], from));
        Assert.Null(EnemySteering.ChooseTarget([near], from, sees: _ => true, alerted: true));
    }

    [Fact]
    public void A_player_it_does_not_see_is_no_target_until_it_is_alerted()
    {
        var level = LevelParser.Parse("P.....");
        var near = PlayerAt(level, 3f, 1f);
        var far = PlayerAt(level, 9f, 1f);
        var from = new Vector3(1f, 0f, 1f);

        Assert.Null(EnemySteering.ChooseTarget([near, far], from, sees: _ => false));
        Assert.Same(near, EnemySteering.ChooseTarget([far, near], from, sees: _ => false, alerted: true));
    }

    [Fact]
    public void A_player_it_sees_comes_before_a_nearer_one_it_does_not_see_even_when_alerted()
    {
        var level = LevelParser.Parse("P.....");
        var nearHidden = PlayerAt(level, 3f, 1f);
        var farSeen = PlayerAt(level, 9f, 1f);

        var target = EnemySteering.ChooseTarget(
            [nearHidden, farSeen], new Vector3(1f, 0f, 1f), sees: player => ReferenceEquals(player, farSeen), alerted: true);

        Assert.Same(farSeen, target);
    }

    [Fact]
    public void Of_two_equally_near_players_the_earlier_in_the_list_is_the_target()
    {
        var level = LevelParser.Parse("P.....");
        var left = PlayerAt(level, 3f, 1f);
        var right = PlayerAt(level, 7f, 1f);
        var from = new Vector3(5f, 0f, 1f);

        Assert.Same(left, EnemySteering.ChooseTarget([left, right], from, sees: _ => true));
        Assert.Same(right, EnemySteering.ChooseTarget([right, left], from, sees: _ => true));
    }

    [Fact]
    public void Without_players_there_is_no_target()
    {
        Assert.Null(EnemySteering.ChooseTarget([], Vector3.Zero, sees: _ => true, alerted: true));
        Assert.Null(EnemySteering.NearestLiving([], Vector3.Zero));
    }

    // ---- sight ----

    [Fact]
    public void The_two_sight_measures_differ_by_the_height_between_enemy_and_player()
    {
        // The enemy's eye hangs 2.4 m above its feet (a bat under the ceiling), the player stands 2 m beside it:
        // along the floor that is 2 m, through the air it is farther. A range in between tells the two apart.
        var level = LevelParser.Parse("P..");
        var player = PlayerAt(level, 1f, 1f);
        var feet = new Vector3(3f, 0f, 1f);
        var eye = feet + new Vector3(0f, 2.4f, 0f);
        var alongTheFloor = EnemySteering.FlatDistance(feet, player.Position);
        var throughTheAir = Vector3.Distance(eye, player.EyePosition);
        Assert.True(throughTheAir > alongTheFloor + 0.1f, $"floor {alongTheFloor}, air {throughTheAir}");
        var between = (alongTheFloor + throughTheAir) / 2f;

        Assert.True(EnemySteering.CanSee(level, feet, eye, player, between, SightMeasure.AlongTheFloor));
        Assert.False(EnemySteering.CanSee(level, feet, eye, player, between, SightMeasure.ThroughTheAir));
        Assert.True(EnemySteering.CanSee(level, feet, eye, player, throughTheAir + 0.01f, SightMeasure.ThroughTheAir));
        Assert.False(EnemySteering.CanSee(level, feet, eye, player, alongTheFloor - 0.01f, SightMeasure.AlongTheFloor));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_wall_in_between_hides_the_player_with_either_measure(bool throughTheAir)
    {
        var measure = throughTheAir ? SightMeasure.ThroughTheAir : SightMeasure.AlongTheFloor;
        var open = LevelParser.Parse("P..");
        var walled = LevelParser.Parse("P#.");
        var feet = new Vector3(5f, 0f, 1f);
        var eye = feet + new Vector3(0f, 0.5f, 0f);

        Assert.True(EnemySteering.CanSee(open, feet, eye, PlayerAt(open, 1f, 1f), 10f, measure));
        Assert.False(EnemySteering.CanSee(walled, feet, eye, PlayerAt(walled, 1f, 1f), 10f, measure));
    }

    // ---- turning ----

    [Fact]
    public void It_faces_a_point_flat_and_with_length_one()
    {
        var facing = EnemySteering.FacingTowards(new Vector3(1f, 0f, 1f), new Vector3(4f, 2f, 5f), Vector3.UnitX);

        Assert.Equal(0.6f, facing.X, 4);
        Assert.Equal(0f, facing.Y, 4);
        Assert.Equal(0.8f, facing.Z, 4);
    }

    [Fact]
    public void A_point_right_above_it_does_not_turn_it()
    {
        var facing = EnemySteering.FacingTowards(new Vector3(1f, 0f, 1f), new Vector3(1f, 3f, 1f), Vector3.UnitZ);

        Assert.Equal(Vector3.UnitZ, facing);
    }

    // ---- way ----

    [Fact]
    public void With_nothing_in_the_way_it_heads_straight_for_the_target()
    {
        var level = LevelParser.Parse("P....");
        var steering = GhoulSteering();
        var target = level.CellCenter(0, 0);

        var next = steering.NextPoint(level, level, level.CellCenter(4, 0), target);

        Assert.Equal(target, next);
        Assert.Empty(steering.Waypoints);
    }

    [Fact]
    public void Around_a_wall_it_follows_waypoints_and_arrives()
    {
        // Top right to bottom left; the wall row in between leaves only the left column open.
        var level = LevelParser.Parse(".....\n.####\nP....");
        var steering = GhoulSteering();
        var target = level.CellCenter(0, 2);
        var position = level.CellCenter(4, 0);
        var velocity = Vector3.Zero;
        var facing = -Vector3.UnitX;
        Assert.False(steering.CanGoStraight(level, position, target));

        var first = steering.NextPoint(level, level, position, target);
        Assert.NotNull(first);
        Assert.NotEqual(target, first.Value);
        Assert.NotEmpty(steering.Waypoints);

        // Walks it the way a ghoul does, tick by tick, with the values the steering itself gives.
        var arrived = false;
        for (var tick = 0; tick < 10 * Second && !arrived; tick++)
        {
            var next = steering.NextPoint(level, level, position, target);
            Assert.NotNull(next);
            facing = EnemySteering.FacingTowards(position, next.Value, facing);
            (position, velocity) = steering.Walk(level, position, velocity, facing * Balance.Default.Ghoul.Speed, []);
            arrived = EnemySteering.FlatDistance(position, target) < 0.3f;
        }

        Assert.True(arrived, $"Did not arrive, stuck at {position}.");
        Assert.Empty(steering.Waypoints);   // the last stretch was straight
    }

    [Fact]
    public void Without_a_way_there_is_no_point_to_head_for()
    {
        var level = LevelParser.Parse("P#.");
        var steering = GhoulSteering();

        var next = steering.NextPoint(level, level, level.CellCenter(2, 0), level.CellCenter(0, 0));

        Assert.Null(next);
        Assert.Empty(steering.Waypoints);
    }

    [Fact]
    public void It_keeps_its_way_until_the_count_to_the_next_search_has_run_down()
    {
        // The way is searched in the first level (around the wall). Asked again with a level whose way would be another
        // (the wall row open at the right instead of the left), it keeps the old way for 3 ticks, then searches anew.
        var leftOpen = LevelParser.Parse(".....\n.####\nP....");
        var rightOpen = LevelParser.Parse(".....\n####.\nP....");
        var steering = GhoulSteering(repathTicks: 3);
        var position = leftOpen.CellCenter(2, 0);
        var target = leftOpen.CellCenter(2, 2);

        var first = steering.NextWaypoint(leftOpen, leftOpen, position, target);
        Assert.NotNull(first);
        Assert.True(first.Value.X < position.X, $"The way should lead left first, it leads to {first}.");

        Assert.Equal(first, steering.NextWaypoint(rightOpen, rightOpen, position, target));   // count 2
        Assert.Equal(first, steering.NextWaypoint(rightOpen, rightOpen, position, target));   // count 1
        var searchedAnew = steering.NextWaypoint(rightOpen, rightOpen, position, target);     // count 0: search
        Assert.NotNull(searchedAnew);
        Assert.True(searchedAnew.Value.X > position.X, $"The new way should lead right, it leads to {searchedAnew}.");
    }

    [Fact]
    public void It_searches_anew_at_once_when_the_target_changes_its_cell()
    {
        var level = LevelParser.Parse(".....\n.###.\nP....");
        var steering = GhoulSteering(repathTicks: 1000);
        var position = level.CellCenter(2, 0);

        var toTheLeft = steering.NextWaypoint(level, level, position, level.CellCenter(1, 2));
        var toTheRight = steering.NextWaypoint(level, level, position, level.CellCenter(3, 2));

        Assert.NotNull(toTheLeft);
        Assert.NotNull(toTheRight);
        Assert.True(toTheLeft.Value.X < position.X, $"left: {toTheLeft}");
        Assert.True(toTheRight.Value.X > position.X, $"right: {toTheRight}");
    }

    [Fact]
    public void A_waypoint_it_has_reached_is_passed_over()
    {
        var level = LevelParser.Parse(".....\n.####\nP....");
        var steering = GhoulSteering(repathTicks: 1000);
        var target = level.CellCenter(0, 2);
        var first = steering.NextWaypoint(level, level, level.CellCenter(4, 0), target);
        Assert.NotNull(first);
        var count = steering.Waypoints.Count;
        Assert.True(count >= 2, $"Expected a way of several points, got {count}.");

        // Standing just short of the first waypoint (nearer than WaypointReached), it goes on to the second.
        var nearFirst = first.Value + new Vector3(EnemySteering.WaypointReached - 0.05f, 0f, 0f);
        var second = steering.NextWaypoint(level, level, nearFirst, target);

        Assert.NotEqual(first, second);
        Assert.Equal(count - 1, steering.Waypoints.Count);
    }

    [Fact]
    public void A_flier_takes_the_way_over_a_step_that_a_walker_must_go_around()
    {
        // The '3' is a platform three steps high in the middle of the only short way.
        var level = LevelParser.Parse("P3.");
        var from = level.CellCenter(2, 0);
        var target = level.CellCenter(0, 0);
        var walker = GhoulSteering();
        var flier = new EnemySteering(
            BodySizes.Bat.Radius, BodySizes.Bat.Height, Balance.Default.Player.Gravity, 30, BodySizes.Bat.StepHeight);

        Assert.False(walker.CanGoStraight(level, from, target));
        Assert.Null(walker.NextPoint(level, level, from, target));
        Assert.True(flier.CanGoStraight(level, from, target));
        Assert.Equal(target, flier.NextPoint(level, level, from, target));
    }

    // ---- walking ----

    [Fact]
    public void Walking_stops_at_a_wall_one_body_radius_before_it()
    {
        var level = LevelParser.Parse("P..#");
        var steering = GhoulSteering();
        var position = level.CellCenter(0, 0);
        var velocity = Vector3.Zero;

        for (var tick = 0; tick < 3 * Second; tick++)
        {
            (position, velocity) = steering.Walk(level, position, velocity, Vector3.UnitX * Balance.Default.Ghoul.Speed, []);
        }

        Assert.Equal(3 * Level.CellSize - BodySizes.Ghoul.Radius, position.X, 2);
        Assert.Equal(level.CellCenter(0, 0).Z, position.Z, 3);
    }

    [Fact]
    public void Walking_covers_its_speed_in_a_second_and_keeps_only_the_fall_of_the_old_velocity()
    {
        var level = LevelParser.Parse("P.....");
        var steering = GhoulSteering();
        var start = level.CellCenter(0, 0);
        var position = start;
        var velocity = new Vector3(0f, 0f, 50f);   // a sideways rest of something else: must not carry on

        for (var tick = 0; tick < Second; tick++)
        {
            (position, velocity) = steering.Walk(level, position, velocity, Vector3.UnitX * Balance.Default.Ghoul.Speed, []);
        }

        Assert.Equal(start.X + Balance.Default.Ghoul.Speed, position.X, 2);
        Assert.Equal(start.Z, position.Z, 3);
    }

    [Fact]
    public void A_body_in_the_way_stops_the_walk()
    {
        var level = LevelParser.Parse("P.....");
        var steering = GhoulSteering();
        var position = level.CellCenter(0, 0);
        var velocity = Vector3.Zero;
        var obstacle = new CylinderBody(level.CellCenter(2, 0), 0.5f, 2f);

        for (var tick = 0; tick < 3 * Second; tick++)
        {
            (position, velocity) = steering.Walk(level, position, velocity, Vector3.UnitX * Balance.Default.Ghoul.Speed, [obstacle]);
        }

        Assert.True(position.X <= obstacle.Position.X - 0.5f - BodySizes.Ghoul.Radius + 0.01f, $"Walked into the body: {position}.");
        Assert.True(position.X > level.CellCenter(1, 0).X - 0.5f, $"Stopped too early: {position}.");
    }

    [Fact]
    public void Standing_in_the_air_it_falls_to_the_floor()
    {
        var level = LevelParser.Parse("P..");
        var steering = GhoulSteering();
        var position = level.CellCenter(1, 0) + new Vector3(0f, 1.5f, 0f);
        var velocity = Vector3.Zero;

        (position, velocity) = steering.Walk(level, position, velocity, Vector3.Zero, []);
        Assert.True(velocity.Y < 0f, "After one tick in the air it falls.");
        Assert.True(position.Y < 1.5f);

        for (var tick = 0; tick < 2 * Second; tick++)
        {
            (position, velocity) = steering.Walk(level, position, velocity, Vector3.Zero, []);
        }

        Assert.Equal(0f, position.Y, 3);
        Assert.Equal(0f, velocity.Y, 3);
    }
}
