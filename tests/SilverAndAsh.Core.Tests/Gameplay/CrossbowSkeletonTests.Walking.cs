using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>How it turns, sets off and stops, whom it goes after and by which way.</summary>
public partial class CrossbowSkeletonTests
{
    private static readonly Vector3 Middle = new(20f, 0f, 20f);

    private static float SpeedOf(CrossbowSkeleton skeleton) => (skeleton.Velocity with { Y = 0f }).Length();

    // Degrees it turned from `before`, more than 0 towards larger angles.
    private static float Turned(Vector3 before, Vector3 after) =>
        Degrees(before, after) * MathF.Sign((before.Z * after.X) - (before.X * after.Z));

    [Fact]
    public void It_sets_off_and_runs_out_evenly_and_as_long_as_its_poses_take()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 30f), new Vector3(20f, 0f, 30f - Values.ApproachRange - 2f));
        stage.Until(CrossbowSkeletonState.Ready, 3);
        for (var tick = 1; tick <= CrossbowSkeletonGait.WalkUp + 5; tick++)
        {
            stage.Tick();
            Assert.Equal(Values.WalkSpeed * MathF.Min(1f, tick / (float)CrossbowSkeletonGait.WalkUp), SpeedOf(stage.Skeleton), 0.01f);
        }

        stage.Players[0].PlaceAt(stage.Skeleton.Position - new Vector3(0f, 0f, 4f));
        stage.Until(CrossbowSkeletonState.Regrouping, 200);
        Assert.Equal(Values.EvadeSpeed, SpeedOf(stage.Skeleton), 0.01f);
        for (var tick = 1; tick <= CrossbowSkeletonGait.PullUp; tick++)
        {
            stage.Tick();
            Assert.Equal(Values.EvadeSpeed * (1f - (tick / (float)CrossbowSkeletonGait.PullUp)), SpeedOf(stage.Skeleton), 0.01f);
        }
    }

    // Standing it swings round quickly, walking it turns in a bend, and with the crossbow raised slowly: the player can get
    // out of its aim. While it still looks away it does not walk.
    [Theory]
    [InlineData(8f, 170f, 17f, 26)]
    [InlineData(14f, 170f, 6f, 45)]
    public void Somebody_behind_it_makes_it_turn_round_first(float distance, float degrees, float fastest, int most)
    {
        var stage = new Stage(Hall(), Middle, Middle + (Vector3.UnitZ * distance));
        stage.Until(CrossbowSkeletonState.Ready, 3);
        stage.Players[0].PlaceAt(Middle + (Along(degrees) * distance));
        var (quickest, ticks) = (0f, 0);
        for (; Rest() > 5f; ticks++)
        {
            Assert.True(ticks < most, $"After {ticks} ticks {Rest()} degrees are left.");
            var before = stage.Skeleton.Facing;
            stage.Tick();
            quickest = MathF.Max(quickest, Degrees(before, stage.Skeleton.Facing));
            Assert.True(Rest() < 91f || SpeedOf(stage.Skeleton) == 0f, $"It already walks, looking {Rest()} degrees past him.");
        }

        Assert.Equal(fastest, quickest, 0.2f);

        float Rest() => Degrees(stage.Skeleton.Facing, stage.Players[0].Position - stage.Skeleton.Position);
    }

    [Fact]
    public void With_the_crossbow_raised_it_turns_slowly()
    {
        var stage = new Stage(Hall(), Middle, Middle + (Vector3.UnitZ * 8f));
        stage.Until(CrossbowSkeletonState.Announcing, 10);
        while (stage.Skeleton.StateTicks < WindUpTicks - CrossbowSkeletonGait.AimFollow)
        {
            stage.Tick();
        }

        stage.Players[0].PlaceAt(Middle + (Along(60f) * 8f));
        var quickest = 0f;
        while (stage.Skeleton.State == CrossbowSkeletonState.Announcing)
        {
            var before = stage.Skeleton.Facing;
            stage.Tick();
            quickest = MathF.Max(quickest, Degrees(before, stage.Skeleton.Facing));
        }

        Assert.Equal(2f, quickest, 0.05f);
    }

    // The crossbow follows him slowly, but the bolt goes a little beside it: exactly to where he is.
    [Theory]
    [InlineData(8f)]
    [InlineData(-8f)]
    public void The_bolt_flies_to_a_player_who_steps_aside_in_the_last_tick(float degrees)
    {
        var stage = new Stage(Hall(), Middle, Middle + (Vector3.UnitZ * 8f));
        stage.Until(CrossbowSkeletonState.Announcing, 10);
        while (stage.Skeleton.StateTicks < WindUpTicks - 1)
        {
            stage.Tick();
        }

        stage.Players[0].PlaceAt(Middle + (Along(degrees) * 8f));

        var shot = Assert.Single(stage.Tick().OfType<CrossbowSkeletonShot>());
        Assert.InRange(Degrees(shot.Direction, stage.Players[0].Position - shot.Origin), 0f, 0.1f);
        Assert.InRange(Degrees(shot.Direction, stage.Skeleton.Facing), 5f, 12f);
    }

    // In the middle of a quick turn the one it turned to dies: the turn runs out, it neither jerks to a stop nor turns back.
    // It knows of nobody any more - also not of a player who comes in where it cannot see him (online co-op).
    [Fact]
    public void When_the_last_player_dies_its_turn_runs_out_and_it_lurks_again()
    {
        var level = Hall(20, 20, (_, z) => z == 15 ? '#' : '.');
        var stage = new Stage(level, Middle, Middle - (Vector3.UnitZ * 8f));
        stage.Until(CrossbowSkeletonState.Ready, 3);
        stage.Players[0].PlaceAt(Middle + (Along(5f) * 8f));
        var turn = 0f;
        for (var tick = 0; tick < 20 && MathF.Abs(turn) < 16f; tick++)
        {
            turn = Tick();
        }

        Assert.InRange(MathF.Abs(turn), 16f, 17.2f);
        stage.Players[0].TakeDamage(100_000, []);
        while (MathF.Abs(turn) > 0.01f)
        {
            var next = Tick();
            Assert.InRange(next / turn, 0f, 0.99f);
            Assert.Equal(MathF.Max(0f, MathF.Abs(turn) - 4.5f), MathF.Abs(next), 0.05f);
            turn = next;
        }

        Assert.Equal(CrossbowSkeletonState.Lurking, stage.Skeleton.State);
        var second = new Player(level, new Random(1));
        second.PlaceAt(Middle + (Vector3.UnitZ * 14f));
        stage.Players.Add(second);
        for (var tick = 0; tick < 60; tick++)
        {
            stage.Tick();
            Assert.Equal((CrossbowSkeletonState.Lurking, Middle), (stage.Skeleton.State, stage.Skeleton.Position));
        }

        float Tick()
        {
            var before = stage.Skeleton.Facing;
            stage.Tick();
            return Turned(before, stage.Skeleton.Facing);
        }
    }

    [Fact]
    public void Whom_it_has_seen_it_follows_round_the_corner()
    {
        var level = Hall(8, 12, (x, z) => z == 6 && x < 7 ? '#' : '.');
        var stage = new Stage(level, level.CellCenter(1, 9), level.CellCenter(5, 9));
        stage.Until(CrossbowSkeletonState.Ready, 3);

        stage.Players[0].PlaceAt(level.CellCenter(2, 2));

        for (var tick = 0; tick < 900 && !stage.Events.Any(e => e is CrossbowSkeletonShot); tick++)
        {
            stage.Tick();
            Assert.NotEqual(CrossbowSkeletonState.Lurking, stage.Skeleton.State);
        }

        Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
    }

    // Between the two ranges it stays where it is: only somebody farther away than the outer one makes it walk up to the inner one.
    // Running away ends such a walk.
    [Fact]
    public void Between_its_two_ranges_it_shoots_from_where_it_stands_also_after_a_flight()
    {
        var between = (Values.StandRange + Values.ApproachRange) / 2f;
        var stage = new Stage(Hall(), Middle, Middle - (Vector3.UnitZ * between));
        ShootsFromWhereItStands();

        stage.Players[0].PlaceAt(Middle - (Vector3.UnitZ * 4f));
        stage.Until(CrossbowSkeletonState.Evading, 60);
        stage.Until(CrossbowSkeletonState.Regrouping, 200);
        while (stage.Skeleton.State == CrossbowSkeletonState.Regrouping)
        {
            stage.Tick();
        }

        stage.Players[0].PlaceAt(stage.Skeleton.Position - (Vector3.UnitZ * between));
        ShootsFromWhereItStands();

        void ShootsFromWhereItStands()
        {
            var at = stage.Skeleton.Position;
            stage.Events.Clear();
            for (var tick = 0; tick < 300 && !stage.Events.Any(e => e is CrossbowSkeletonShot); tick++)
            {
                stage.Tick();
                Assert.Equal(at, stage.Skeleton.Position);
            }

            Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
        }
    }

    // It would come nearer first, but there is no way: it shoots from where it stands (issue #1871; until then it waited there
    // for good, and a player was safe from it). It does not take a step towards the pit.
    [Fact]
    public void Over_a_pit_it_shoots_from_where_it_stands_at_somebody_it_would_walk_up_to()
    {
        var level = Hall().WithCells(Enumerable.Range(0, 20).Select(x => (x, 11, new Cell(false, -2f, 3.5f))));
        var at = level.CellCenter(10, 13);
        var stage = new Stage(level, at, at - (Vector3.UnitZ * (Values.ApproachRange + 2f)));
        for (var tick = 0; tick < 300; tick++)
        {
            stage.Tick();
            Assert.Equal(at, stage.Skeleton.Position);
        }

        Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);

        // Nearer, it goes on as ever: half of its pause is over when he gets there.
        stage.Until(CrossbowSkeletonState.Ready);
        for (var tick = 0; tick < SimulationClock.SecondsToTicks(Values.PauseTime / 2f); tick++)
        {
            stage.Tick();
        }

        stage.Players[0].PlaceAt(at - (Vector3.UnitZ * (Values.StandRange - 0.5f)));
        stage.Until(CrossbowSkeletonState.Announcing, 60);
    }

    // Not the height of the floor but something else is in its way, as a row of chests: there it waits for somebody too far away.
    [Fact]
    public void Behind_what_only_the_map_of_its_ways_closes_it_waits_until_somebody_is_near_enough()
    {
        var level = Hall();
        var at = level.CellCenter(10, 13);
        var stage = new Stage(level, at, at - (Vector3.UnitZ * (Values.ApproachRange + 2f)))
        {
            Paths = level.WithCells(Enumerable.Range(0, 20).Select(x => (x, 11, Cell.Wall))),
        };
        for (var tick = 0; tick < 300; tick++)
        {
            stage.Tick();
            Assert.Equal((CrossbowSkeletonState.Ready, at), (stage.Skeleton.State, stage.Skeleton.Position));
        }

        stage.Players[0].PlaceAt(at - (Vector3.UnitZ * (Values.StandRange - 0.5f)));
        stage.Until(CrossbowSkeletonState.Announcing, 60);
    }

    // He was out of reach on a podium, came down and near, and goes away again in whatever tick: now only the distance counts.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Somebody_who_was_on_a_podium_before_is_none_to_shoot_at_from_afar_on_the_floor(bool chests)
    {
        var level = HallWithAPodium(12);
        for (var offset = 0; offset < 190; offset += 3)
        {
            var stage = new Stage(level, new Vector3(21f, 0f, 29f), new Vector3(26.5f, 1f, 15.5f)) { Paths = chests ? WithChestsAcross(level) : null };
            Ticks(stage, 300);
            Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
            stage.Players[0].PlaceAt(new Vector3(21f, 0f, 19f));
            Ticks(stage, 200 + offset);

            stage.Players[0].PlaceAt(new Vector3(21f, 0f, 15f));
            NoWindUpFromReady(stage, 40, $"chests {chests}, offset {offset}");
        }
    }

    // Online co-op: the one on the podium, whom no way leads to, dies. That says nothing about the other one behind the chests.
    [Fact]
    public void That_one_player_is_out_of_reach_does_not_count_for_the_next_one()
    {
        var level = HallWithAPodium(10);
        for (var offset = 0; offset < 190; offset++)
        {
            var stage = new Stage(level, new Vector3(21f, 0f, 29f), new Vector3(23f, 1f, 15.5f), new Vector3(21f, 0f, 14.8f)) { Paths = WithChestsAcross(level) };
            Ticks(stage, 300 + offset);
            Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);

            stage.Players[0].TakeDamage(100_000, []);
            NoWindUpFromReady(stage, 40, $"offset {offset}");
        }
    }

    // A chest on the only steps up is no matter of height: it waits as behind any chest. Without it, it goes up.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_chest_on_the_steps_to_a_podium_does_not_make_it_shoot_from_afar(bool chest)
    {
        // One step, as wide as a cell, leads up from the floor; the player stands behind it.
        var level = Hall().WithCells(
            from x in Enumerable.Range(0, 20)
            from z in Enumerable.Range(0, 8)
            select (x, z, new Cell(false, 0.7f, 3.5f))).WithCells([(10, 8, new Cell(false, 0.35f, 3.5f))]);
        var at = new Vector3(21f, 0f, 29f);
        var stage = new Stage(level, at, new Vector3(21f, 0.7f, 15f)) { Paths = chest ? level.WithCells([(10, 8, Cell.Wall)]) : null };
        Ticks(stage, 300);

        Assert.Equal(!chest, stage.Events.Any(e => e is CrossbowSkeletonShot));
        Assert.Equal(!chest, stage.Skeleton.Position != at);
    }

    private static Level HallWithAPodium(int pastColumn) => Hall().WithCells(
        from x in Enumerable.Range(pastColumn + 1, 19 - pastColumn)
        from z in Enumerable.Range(0, 8)
        select (x, z, new Cell(false, 1f, 3.5f)));

    private static Level WithChestsAcross(Level level) => level.WithCells(Enumerable.Range(0, 20).Select(x => (x, 11, Cell.Wall)));

    private static void Ticks(Stage stage, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            stage.Tick();
        }
    }

    private static void NoWindUpFromReady(Stage stage, int ticks, string when)
    {
        var (wasReady, from) = (stage.Skeleton.State == CrossbowSkeletonState.Ready, stage.Skeleton.Position);
        for (var tick = 0; tick < ticks; tick++)
        {
            var spans = stage.Tick().Any(e => e is CrossbowSkeletonWindUp);
            Assert.False(wasReady && spans && stage.Distance > Values.ApproachRange, $"{when}, tick {tick}: it spans {stage.Distance} m away, from {from}.");
        }
    }

    // Online co-op: past the corner of a block its bolt does not get to the player, and where it would step aside a dead one lies.
    [Fact]
    public void It_steps_aside_past_the_body_of_a_dead_player_and_not_against_it()
    {
        var level = Hall(12, 12, (x, z) => x is 5 or 6 && z is 5 or 6 ? '#' : '.');
        var (at, player, dead) = (new Vector3(10.25f, 0f, 8.75f), new Vector3(9f, 0f, 15f), new Vector3(9.1f, 0f, 8.5f));
        Assert.True(NearestToTheBody(new Stage(level, at, player)) < 0f, "It would not go there anyway - the test would prove nothing.");

        var stage = new Stage(level, at, player, dead);
        stage.Players[1].TakeDamage(100_000, []);
        Assert.InRange(NearestToTheBody(stage), 0.01f, 1f);

        // Until it shoots; less than 0 would be inside of it.
        float NearestToTheBody(Stage stage)
        {
            var nearest = float.MaxValue;
            for (var tick = 0; tick < 300 && !stage.Events.Any(e => e is CrossbowSkeletonShot); tick++)
            {
                stage.Tick();
                nearest = MathF.Min(nearest, FlatDistance(stage.Skeleton.Position, dead) - BodySizes.Player.Radius - BodySizes.CrossbowSkeleton.Radius);
            }

            Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
            return nearest;
        }
    }

    // The map for its ways has a wall where chests stand: it goes round, although the floor itself is free.
    [Fact]
    public void It_goes_round_what_only_the_map_of_its_ways_closes()
    {
        var level = Hall();
        var paths = level.WithCells(Enumerable.Range(8, 4).Select(x => (x, 13, Cell.Wall)));
        var stage = new Stage(level, new Vector3(20f, 0f, 30f), new Vector3(20f, 0f, 16f)) { Paths = paths };
        for (var tick = 0; tick < 1200 && !stage.Events.Any(e => e is CrossbowSkeletonShot); tick++)
        {
            stage.Tick();
            Assert.False(paths.CellAt(stage.Skeleton.Position).IsSolid, $"It goes through at {stage.Skeleton.Position}.");
        }

        Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
        Assert.True(stage.Skeleton.Position.Z < 26f, "It did not get past - the test would prove nothing.");
    }

    // Online co-op: it always goes after the nearest one it sees, also between two shots.
    [Fact]
    public void It_shoots_at_whoever_is_nearest_at_that_time()
    {
        var stage = new Stage(Hall(), Middle, Middle - (Vector3.UnitZ * 8f), Middle + (Vector3.UnitX * 11f));
        Assert.Same(stage.Players[0], NextTarget());

        stage.Players[1].PlaceAt(Middle + (Vector3.UnitX * 6f));
        Assert.Same(stage.Players[1], NextTarget());

        stage.Players[1].TakeDamage(100_000, []);
        Assert.Same(stage.Players[0], NextTarget());

        Player NextTarget()
        {
            stage.Events.Clear();
            for (var tick = 0; tick < 400 && !stage.Events.Any(e => e is CrossbowSkeletonShot); tick++)
            {
                stage.Tick();
            }

            var shot = Assert.Single(stage.Events.OfType<CrossbowSkeletonShot>());
            return stage.Players.MinBy(player => Degrees(shot.Direction, player.Position - shot.Origin))!;
        }
    }
}
