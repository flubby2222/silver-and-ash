using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Whom it runs from, where it looks in a corner and when a flight begins and ends.</summary>
public partial class CrossbowSkeletonTests
{
    private static bool IsAfter(Stage stage, int player) => ((IEnemy)stage.Skeleton).HasNoticed(stage.Players[player]);

    [Fact]
    public void Before_it_runs_it_takes_the_crossbow_down()
    {
        var stage = new Stage(Hall(), Middle, Middle - (Vector3.UnitZ * 8f));
        stage.Until(CrossbowSkeletonState.Announcing, 10);
        stage.Players[0].PlaceAt(Middle - (Vector3.UnitZ * 4f));
        stage.Tick();
        for (var tick = 0; tick < CrossbowSkeletonGait.BreakOff; tick++)
        {
            Assert.Equal(CrossbowSkeletonState.BreakingOff, stage.Skeleton.State);
            stage.Tick();
        }

        Assert.Equal(CrossbowSkeletonState.Evading, stage.Skeleton.State);
    }

    // Online co-op: whom it is after decides who may not travel by the map. That is the nearest one it sees, whatever it is doing.
    [Fact]
    public void On_its_flight_it_is_after_the_one_it_runs_from_and_afterwards_after_whoever_is_left()
    {
        var stage = new Stage(Hall(), Middle, Middle - (Vector3.UnitZ * 9f), Middle - (Vector3.UnitZ * 11f));
        stage.Until(CrossbowSkeletonState.Announcing, 10);
        Assert.Equal((true, false), (IsAfter(stage, 0), IsAfter(stage, 1)));

        stage.Players[1].PlaceAt(Middle - (Vector3.UnitZ * 4f));
        stage.Until(CrossbowSkeletonState.Evading, 20);
        Assert.Equal((false, true), (IsAfter(stage, 0), IsAfter(stage, 1)));

        stage.Until(CrossbowSkeletonState.Regrouping, 200);
        Assert.Equal((false, true), (IsAfter(stage, 0), IsAfter(stage, 1)));
        stage.Players[1].TakeDamage(100_000, []);
        stage.Tick();
        Assert.Equal(CrossbowSkeletonState.Regrouping, stage.Skeleton.State);
        Assert.Equal((true, false), (IsAfter(stage, 0), IsAfter(stage, 1)));
    }

    // The nearer of two stands last in the list: it keeps its eyes on him. When he is dead, on the other one.
    [Fact]
    public void In_a_corner_it_faces_the_nearest_of_two_players()
    {
        var corner = new Vector3(15.3f, 0f, 15.3f);
        var stage = new Stage(Hall(8, 8), corner, corner - new Vector3(4.2f, 0f, 1.5f), corner - new Vector3(1.4f, 0f, 2.2f));
        stage.Until(CrossbowSkeletonState.Cornered, 3);
        Faces(1);
        stage.Players[1].TakeDamage(100_000, []);
        Faces(0);

        void Faces(int player)
        {
            for (var tick = 0; tick < CrossbowSkeletonGait.ShortestCorner - 4; tick++)
            {
                stage.Tick();
                Assert.Equal((CrossbowSkeletonState.Cornered, true), (stage.Skeleton.State, IsAfter(stage, player)));
                Assert.Equal(stage.Players[player].Position, stage.Skeleton.Watches);
            }

            Assert.InRange(Degrees(stage.Skeleton.Facing, stage.Players[player].Position - corner), 0f, 3f);
        }
    }

    [Fact]
    public void In_a_corner_it_never_turns_its_back_on_the_player_and_looks_after_him()
    {
        var corner = new Vector3(15.3f, 0f, 15.3f);
        var stage = new Stage(Hall(8, 8), corner, corner - new Vector3(2f, 0f, 2f));
        for (var tick = 0; tick < 40; tick++)
        {
            stage.Tick();
            Assert.Equal(CrossbowSkeletonState.Cornered, stage.Skeleton.State);
            Assert.InRange(Degrees(stage.Skeleton.Facing, stage.Players[0].Position - corner), 0f, 0.1f);
        }

        stage.Players[0].PlaceAt(corner - new Vector3(1.6f, 0f, 2.3f));
        for (var tick = 0; tick < 20; tick++)
        {
            stage.Tick();
        }

        Assert.InRange(Degrees(stage.Skeleton.Facing, stage.Players[0].Position - corner), 0f, 1f);
    }

    [Fact]
    public void When_the_player_is_gone_at_once_it_stays_in_its_corner_for_a_moment_and_then_collects_itself()
    {
        var corner = new Vector3(15.3f, 0f, 15.3f);
        var stage = new Stage(Hall(8, 8), corner, corner - new Vector3(2f, 0f, 2f));
        stage.Until(CrossbowSkeletonState.Cornered, 3);
        var facing = stage.Skeleton.Facing;
        stage.Players[0].PlaceAt(new Vector3(3f, 0f, 9f));
        for (var tick = 1; tick < CrossbowSkeletonGait.ShortestCorner; tick++)
        {
            stage.Tick();
            Assert.Equal((CrossbowSkeletonState.Cornered, facing), (stage.Skeleton.State, stage.Skeleton.Facing));
        }

        stage.Tick();
        Assert.Equal(CrossbowSkeletonState.Regrouping, stage.Skeleton.State);
    }

    // The way out of the corner opens because he walks off - and in the next tick he is too far away to run from.
    [Fact]
    public void It_does_not_start_to_run_when_nobody_is_near_any_more()
    {
        var corner = new Vector3(39f, 0f, 39f);
        var stage = new Stage(Hall(), corner, new Vector3(37.4f, 0f, 37.4f));
        stage.Until(CrossbowSkeletonState.Cornered, 3);
        stage.Players[0].PlaceAt(new Vector3(39f, 0f, 35f));
        stage.Until(CrossbowSkeletonState.Evading, 30);
        var at = stage.Skeleton.Position;

        stage.Players[0].PlaceAt(new Vector3(39f, 0f, 39f - Values.EvadeEndRange - 0.5f));

        for (var tick = 0; tick < CrossbowSkeletonGait.ShortestEvade; tick++)
        {
            stage.Tick();
            Assert.Equal(at, stage.Skeleton.Position);
        }

        Assert.Equal(CrossbowSkeletonState.Regrouping, stage.Skeleton.State);
    }

    [Fact]
    public void From_a_dead_player_it_does_not_run()
    {
        var stage = new Stage(Hall(), Middle, Middle - (Vector3.UnitZ * 8f), Middle + (Vector3.UnitX * 2f));
        stage.Players[1].TakeDamage(100_000, []);
        for (var tick = 0; tick < 300; tick++)
        {
            stage.Tick();
            Assert.Equal(Middle, stage.Skeleton.Position);
            Assert.DoesNotContain(stage.Skeleton.State, KeepingAway);
        }
    }

    // Online co-op: the body of a dead player lies in its way. It is no threat, but it is in the way as any other body.
    [Fact]
    public void It_runs_past_the_body_of_a_dead_player_and_not_against_it()
    {
        var stage = new Stage(Hall(), Middle, Middle - (Vector3.UnitZ * 4f), Middle + (Vector3.UnitZ * 1.2f));
        stage.Players[1].TakeDamage(100_000, []);
        var touching = BodySizes.Player.Radius + BodySizes.CrossbowSkeleton.Radius;
        stage.Until(CrossbowSkeletonState.Evading, 3);
        for (var tick = 0; tick < 200 && stage.Skeleton.State == CrossbowSkeletonState.Evading; tick++)
        {
            stage.Tick();
            var gap = FlatDistance(stage.Skeleton.Position, stage.Players[1].Position) - touching;
            Assert.True(gap > 0.01f, $"It runs against him in tick {tick} ({gap} m between them).");
        }

        Assert.Equal(CrossbowSkeletonState.Regrouping, stage.Skeleton.State);
    }
}
