using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton (issue #334): it announces every shot by spanning for a fixed time, backs away from a player who
/// comes near and does nothing else meanwhile, and its slow bolt stops at stone and doors and never hurts another enemy.
/// Everything runs tick by tick.
/// </summary>
public partial class CrossbowSkeletonTests
{
    private static readonly CrossbowSkeletonBalance Values = Balance.Default.CrossbowSkeleton;
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.WindUpTime);
    private static readonly CrossbowSkeletonState[] KeepingAway =
        [CrossbowSkeletonState.BreakingOff, CrossbowSkeletonState.Evading, CrossbowSkeletonState.Cornered, CrossbowSkeletonState.Regrouping];

    /// <summary>An empty floor of <paramref name="width"/> x <paramref name="depth"/> cells (2 m each) with walls round it.</summary>
    private static Level Hall(int width = 20, int depth = 20, Func<int, int, char>? cell = null) =>
        LevelParser.Parse(string.Join('\n', Enumerable.Range(0, depth).Select(z =>
            new string(Enumerable.Range(0, width).Select(x => x == 0 && z == 0 ? 'P' : cell?.Invoke(x, z) ?? '.').ToArray()))));

    /// <summary>A stage without the world: skeletons and players (more than one, online co-op) who walk as the test says.</summary>
    private sealed class Stage
    {
        public Stage(Level level, Vector3 skeleton, params Vector3[] players)
        {
            Level = level;
            Skeleton = new CrossbowSkeleton(100, skeleton, players[0] - skeleton);
            Players = players.Select((position, index) =>
            {
                var player = new Player(level, new Random(index));
                player.PlaceAt(position);
                return player;
            }).ToList();
        }

        public Level Level { get; }

        public CrossbowSkeleton Skeleton { get; }

        public List<Player> Players { get; }

        public List<GameEvent> Events { get; } = [];

        /// <summary>What stands in the way besides the players: other enemies.</summary>
        public List<CylinderBody> Others { get; } = [];

        /// <summary>The map it finds its way in, if that differs from the level: chests are wall there.</summary>
        public Level? Paths { get; init; }

        public float Distance => Players.Where(player => !player.IsDead).Min(player => FlatDistance(player.Position, Skeleton.Position));

        /// <summary>One tick; the player <paramref name="pursuer"/> walks straight at the skeleton as fast as a player can, up to <paramref name="upTo"/> metres.</summary>
        public List<GameEvent> Tick(int? pursuer = null, float upTo = 0.9f)
        {
            if (pursuer is { } index)
            {
                var way = (Skeleton.Position - Players[index].Position) with { Y = 0f };
                var step = MathF.Min(Balance.Default.Player.MaxSpeed / SimulationClock.TicksPerSecond, MathF.Max(0f, way.Length() - upTo));
                if (step > 0f)
                {
                    Players[index].PlaceAt(Players[index].Position + (Vector3.Normalize(way) * step));
                }
            }

            var now = new List<GameEvent>();
            Skeleton.Act(Level, Players, [.. Players.Select(player => player.Body), .. Others], now, Paths);
            Skeleton.Tick(now);
            Events.AddRange(now);
            return now;
        }

        public void Until(CrossbowSkeletonState state, int most = 600)
        {
            for (var i = 0; i < most && Skeleton.State != state; i++)
            {
                Tick();
            }

            Assert.Equal(state, Skeleton.State);
        }
    }

    // The player at the start cell (1 m, 1 m) looking along +Z, the skeleton some cells ahead of him.
    private static GameWorld World(int cellsAhead, IEnumerable<(int X, int Z)>? ghouls = null, int seed = 0, bool cannotDie = false) =>
        new(
            LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 12).Select(z => z == 0 ? "...P..." : ".......")))
                .WithEnemies(ghouls ?? [], [], null, null, [(3, cellsAhead)]),
            seed, Balance.Default) { PlayersCannotDie = cannotDie };

    [Fact]
    public void Every_shot_is_announced_exactly_the_wind_up_time_before()
    {
        var world = World(4, cannotDie: true);
        var announced = new List<int>();
        var shot = new List<int>();
        for (var tick = 0; tick < 900; tick++)
        {
            world.Tick(PlayerInput.None);
            announced.AddRange(world.Events.OfType<CrossbowSkeletonWindUp>().Select(_ => tick));
            shot.AddRange(world.Events.OfType<CrossbowSkeletonShot>().Select(_ => tick));
        }

        Assert.InRange(shot.Count, 4, 6);
        Assert.All(shot.Zip(announced), pair => Assert.Equal(WindUpTicks, pair.First - pair.Second));
        var cycle = WindUpTicks + SimulationClock.SecondsToTicks(Values.RecoverTime) + SimulationClock.SecondsToTicks(Values.PauseTime);
        Assert.All(shot.Zip(shot.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, cycle, cycle + 3));
    }

    [Fact]
    public void Its_bolt_flies_slowly_and_hurts_a_player_who_stands_still()
    {
        var world = World(4);

        Assert.True(RunUntil(world, PlayerInput.None, 200, w => w.Projectiles.Count == 1));
        var bolt = world.Projectiles[0];
        Assert.Equal(ProjectileKind.CrossbowBolt, bolt.Kind);
        Assert.Equal(Values.BoltSpeed, bolt.Velocity.Length(), 3);
        Assert.True(RunUntil(world, PlayerInput.None, 60, w => w.Events.Any(e => e is ProjectileHitPlayer)));
        Assert.Equal(world.Player.MaxHealth - Values.BoltDamage, world.Player.Health);
    }

    [Fact]
    public void A_player_who_steps_aside_when_the_bolt_flies_is_not_hit()
    {
        var world = World(4);
        Assert.True(RunUntil(world, PlayerInput.None, 200, w => w.Events.Any(e => e is CrossbowSkeletonShot)));

        var events = Run(world, PlayerInput.None with { Move = new Vector2(1f, 0f) }, 60);

        Assert.Contains(events, e => e is ProjectileImpact);
        Assert.DoesNotContain(events, e => e is ProjectileHitPlayer);
    }

    [Fact]
    public void Its_bolt_passes_other_enemies_without_hurting_them()
    {
        // A ghoul stands right in the line of fire; stunned, so that it stays there.
        var world = World(5, [(3, 3)]);
        var ghoul = world.Ghouls[0];
        var health = ghoul.Health;
        var passed = false;
        var hit = false;
        for (var tick = 0; tick < 400 && !hit; tick++)
        {
            ghoul.Status.Apply(StatusKind.Stun, 5, 0);
            world.Tick(PlayerInput.None);
            passed |= world.Projectiles.Any(bolt => FlatDistance(bolt.Position, ghoul.Position) < 0.2f);
            hit = world.Events.Any(e => e is ProjectileHitPlayer);
        }

        Assert.True(passed, "The bolt never flew through the ghoul - the test would prove nothing.");
        Assert.True(hit);
        Assert.Equal(health, ghoul.Health);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Its_bolt_stops_at_a_closed_door_and_flies_through_the_open_doorway(bool closed)
    {
        var level = LevelParser.Parse(string.Join('\n', "#####", "#.P.#", "#...#", "##.##", "#...#", "#...#", "#####"));
        var world = new GameWorld(level, 0, Balance.Default, closed ? [new LevelDoor(2, 3, 0, 1, RoomSide.South)] : []);
        var origin = level.CellCenter(2, 5) + new Vector3(0f, 1.2f, 0f);
        world.Fire(origin, -Vector3.UnitZ, Values.BoltSpeed, Values.BoltDamage, Values.BoltRadius, Values.BoltLifeTime);

        var events = Run(world, PlayerInput.None, 90);

        Assert.Equal(closed, events.Any(e => e is ProjectileImpact));
        Assert.Equal(!closed, events.Any(e => e is ProjectileHitPlayer));
    }

    [Fact]
    public void With_its_crossbow_in_the_wall_the_bolt_stays_in_that_wall()
    {
        // The skeleton stands so close to a wall that its crossbow reaches into the stone; the player stands behind that wall.
        var level = Hall(8, 8, (_, z) => z == 4 ? '#' : '.');
        var origin = new Vector3(7f, 0f, 7.6f);
        var skeleton = new CrossbowSkeleton(1, origin, Vector3.UnitZ);
        var player = new Player(level, new Random(0));

        // It sees him in a hall without the wall and spans there; then the wall is up (as a door that shuts between them).
        var open = Hall(8, 8);
        player.PlaceAt(new Vector3(7f, 0f, 14f));
        var events = new List<GameEvent>();
        for (var tick = 0; tick < 200 && !events.Any(e => e is CrossbowSkeletonShot); tick++)
        {
            skeleton.Act(events.Any(e => e is CrossbowSkeletonWindUp) ? level : open, [player], [], events);
        }

        var shot = Assert.Single(events.OfType<CrossbowSkeletonShot>());
        Assert.False(LineOfSight.IsInsideGeometry(level, shot.Origin));
        Assert.True(shot.Origin.Z < 8f, $"The bolt starts beyond the wall: {shot.Origin}.");
    }

    [Fact]
    public void A_player_who_comes_near_makes_it_run_until_he_is_far_enough_away()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 14f), new Vector3(20f, 0f, 9.2f));

        stage.Until(CrossbowSkeletonState.Evading, 3);
        stage.Until(CrossbowSkeletonState.Regrouping, 200);

        Assert.True(stage.Distance >= Values.EvadeEndRange - 0.1f, $"It stopped at {stage.Distance} m.");
        Assert.Contains(stage.Events, e => e is CrossbowSkeletonStepped { Running: true });
        stage.Until(CrossbowSkeletonState.Announcing, 100);
    }

    [Fact]
    public void Farther_away_than_its_range_a_player_does_not_make_it_run()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 14f), new Vector3(20f, 0f, 14f - Values.EvadeRange - 0.1f));
        for (var tick = 0; tick < 600; tick++)
        {
            stage.Tick();
            Assert.DoesNotContain(stage.Skeleton.State, KeepingAway);
        }

        Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
    }

    [Fact]
    public void While_a_player_pursues_it_it_neither_spans_nor_shoots()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 24f), new Vector3(20f, 0f, 17.5f));
        stage.Until(CrossbowSkeletonState.Announcing);
        while (stage.Skeleton.StateTicks < WindUpTicks / 2)
        {
            stage.Tick();
        }

        var near = 0;
        for (var tick = 0; tick < 1200; tick++)
        {
            var now = stage.Tick(pursuer: 0, upTo: 2f);
            if (stage.Distance >= Values.EvadeRange)
            {
                continue;
            }

            near++;
            Assert.DoesNotContain(now, e => e is CrossbowSkeletonShot or CrossbowSkeletonWindUp);
            Assert.Contains(stage.Skeleton.State, KeepingAway);
            Assert.Equal(0f, stage.Skeleton.WindUpProgress);
        }

        Assert.True(near > 1000, $"The player was near for {near} ticks only.");
        Assert.Single(stage.Events, e => e is CrossbowSkeletonBrokeOff);
    }

    [Fact]
    public void After_running_away_the_announcement_starts_afresh()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 24f), new Vector3(20f, 0f, 16f));
        stage.Until(CrossbowSkeletonState.Announcing);
        while (stage.Skeleton.StateTicks < WindUpTicks - 5)
        {
            stage.Tick();
        }

        stage.Players[0].PlaceAt(stage.Skeleton.Position - new Vector3(0f, 0f, 4f));
        stage.Until(CrossbowSkeletonState.Evading, 20);
        Assert.DoesNotContain(stage.Events, e => e is CrossbowSkeletonShot);
        stage.Events.Clear();
        stage.Until(CrossbowSkeletonState.Announcing);
        var ticks = 0;
        while (!stage.Tick().Any(e => e is CrossbowSkeletonShot))
        {
            ticks++;
        }

        Assert.Equal(WindUpTicks, ticks + 1);
    }

    [Fact]
    public void A_pursuer_always_catches_it()
    {
        // The upper bound of its running: a player is faster, wherever it turns.
        for (var start = 0; start < 8; start++)
        {
            var angle = start * MathF.PI / 4f;
            var middle = new Vector3(20f, 0f, 20f);
            var stage = new Stage(Hall(), middle, middle + (new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * 6f));
            var ticks = 0;
            while (stage.Distance > 1.5f && ticks < 600)
            {
                stage.Tick(pursuer: 0);
                ticks++;
            }

            Assert.InRange(ticks, 1, 300);
        }
    }

    [Fact]
    public void In_a_corner_it_cowers_and_does_not_shoot_until_the_player_leaves()
    {
        var stage = new Stage(Hall(8, 8), new Vector3(14.8f, 0f, 14.8f), new Vector3(12.8f, 0f, 12.8f));
        stage.Until(CrossbowSkeletonState.Cornered, 30);
        for (var tick = 0; tick < 300; tick++)
        {
            stage.Tick();
        }

        Assert.DoesNotContain(stage.Events, e => e is CrossbowSkeletonShot or CrossbowSkeletonWindUp);
        Assert.Equal(CrossbowSkeletonState.Cornered, stage.Skeleton.State);

        stage.Players[0].PlaceAt(new Vector3(7f, 0f, 7f));
        stage.Until(CrossbowSkeletonState.Announcing, 200);
    }

    [Fact]
    public void Out_of_a_corner_it_slips_away_when_the_player_leaves_it_room()
    {
        var stage = new Stage(Hall(), new Vector3(39f, 0f, 39f), new Vector3(37.4f, 0f, 37.4f));
        stage.Until(CrossbowSkeletonState.Cornered, 30);

        stage.Players[0].PlaceAt(new Vector3(39f, 0f, 35f));

        stage.Until(CrossbowSkeletonState.Evading, 30);
        stage.Until(CrossbowSkeletonState.Regrouping, 200);
    }

    /// <summary>
    /// A world in which nobody presses a key: how often the skeleton begins to run, how many half turns it makes on the run and
    /// what it does in the last ten seconds.
    /// </summary>
    private static (int Flights, float HalfTurns, HashSet<CrossbowSkeletonState> AtTheEnd) WatchWithAPlayerWhoStandsStill(
        GameWorld world, int ticks = 3600)
    {
        var skeleton = world.CrossbowSkeletons[0];
        var (flights, turned) = (0, 0f);
        var atTheEnd = new HashSet<CrossbowSkeletonState>();
        for (var tick = 0; tick < ticks; tick++)
        {
            var (before, looked) = (skeleton.State, skeleton.Facing);
            world.Tick(PlayerInput.None);
            if (skeleton.State == CrossbowSkeletonState.Evading && before != CrossbowSkeletonState.Evading)
            {
                flights++;
            }

            // Running it looks where it runs to.
            if (skeleton.State == CrossbowSkeletonState.Evading)
            {
                turned += MathF.Acos(Math.Clamp(Vector3.Dot(looked, skeleton.Facing), -1f, 1f));
            }

            if (tick >= ticks - 600)
            {
                atTheEnd.Add(skeleton.State);
            }
        }

        return (flights, turned / MathF.PI, atTheEnd);
    }

    [Fact]
    public void In_a_dead_end_it_does_not_run_to_and_fro_but_stands_with_its_back_to_the_wall()
    {
        // Every way out it finds takes it a little farther away, and from there the way back looks better.
        var level = LevelParser.Parse("########\n#......#\n#...P..#\n#......#\n#...####\n#...####\n########")
            .WithEnemies([], [], skeletonCells: [(4, 1)]);
        var world = new GameWorld(level, 0, Balance.Default) { PlayersCannotDie = true };

        var (_, halfTurns, atTheEnd) = WatchWithAPlayerWhoStandsStill(world);

        Assert.InRange(halfTurns, 0f, 6f);
        Assert.Equal([CrossbowSkeletonState.Cornered], atTheEnd);

        // Only until the player leaves: then it attacks again.
        world.Player.PlaceAt(new Vector3(13f, 0f, 7f));
        var shots = 0;
        for (var tick = 0; tick < 600; tick++)
        {
            world.Tick(PlayerInput.None);
            shots += world.Events.Count(e => e is CrossbowSkeletonShot);
        }

        Assert.True(shots > 0, "It never shot again.");
    }

    [Fact]
    public void Round_a_pillar_it_does_not_run_out_of_sight_and_back_again_for_ever()
    {
        // Out of sight it is still close by, so it comes back - straight in front of the player it ran from.
        var level = LevelParser.Parse(
            "############\n#........P.#\n#.##....##.#\n#.#.....#..#\n#..........#\n######.#####\n#..........#\n############")
            .WithEnemies([], [], skeletonCells: [(10, 2)]);
        var world = new GameWorld(level, 0, Balance.Default) { PlayersCannotDie = true };

        var (flights, halfTurns, atTheEnd) = WatchWithAPlayerWhoStandsStill(world);

        Assert.InRange(flights, 1, EscapeMemory.MostHidings + 1);
        Assert.InRange(halfTurns, 0f, 6f);
        Assert.Equal([CrossbowSkeletonState.Cornered], atTheEnd);
    }

    // It ran behind the wall, came out and shot: that flight was of use. Pulled back by a whip it runs again, as often as he
    // pulls it - only flights without a shot in between are given up.
    [Fact]
    public void After_a_shot_its_flights_are_counted_afresh()
    {
        var level = LevelParser.Parse(
            "#########\n#...P...#\n#..##...#\n#..##...#\n#..##...#\n#.......#\n#.......#\n#.......#\n#########");
        var stage = new Stage(level, level.CellCenter(2, 1), level.CellCenter(4, 1));
        for (var pull = 0; pull <= EscapeMemory.MostHidings; pull++)
        {
            stage.Skeleton.PlaceAt(level.CellCenter(2, 1));
            stage.Events.Clear();
            stage.Until(CrossbowSkeletonState.Evading, 3);
            stage.Until(CrossbowSkeletonState.Regrouping, 200);
            Assert.True(stage.Distance < Values.EvadeEndRange, "It did not hide close by - the test would prove nothing.");
            while (!stage.Events.Any(e => e is CrossbowSkeletonShot))
            {
                stage.Tick();
                Assert.NotEqual(CrossbowSkeletonState.Cornered, stage.Skeleton.State);
                Assert.True(stage.Skeleton.StateTicks < 600, $"Pull {pull}: it does nothing any more.");
            }
        }
    }

    [Fact]
    public void Between_two_players_it_gets_away_from_both()
    {
        // One of them alone would drive it straight into the arms of the other.
        var middle = new Vector3(20f, 0f, 20f);
        var stage = new Stage(Hall(), middle, middle - new Vector3(0f, 0f, 3f), middle + new Vector3(0f, 0f, 4f));
        var nearest = 3f;
        for (var tick = 0; tick < 200 && stage.Skeleton.State != CrossbowSkeletonState.Regrouping; tick++)
        {
            stage.Tick();
            nearest = MathF.Min(nearest, stage.Distance);
        }

        Assert.Equal(CrossbowSkeletonState.Regrouping, stage.Skeleton.State);
        Assert.True(nearest > 2.5f, $"It ran as near as {nearest} m to a player.");
        Assert.All(stage.Players, player => Assert.True(FlatDistance(player.Position, stage.Skeleton.Position) >= Values.EvadeEndRange - 0.1f));
    }

    [Fact]
    public void The_second_player_makes_it_run_as_well_and_a_dead_one_does_not()
    {
        var far = new Vector3(20f, 0f, 10f);
        var skeleton = new Vector3(20f, 0f, 20f);
        var stage = new Stage(Hall(), skeleton, far, skeleton + new Vector3(3f, 0f, 0f));
        stage.Until(CrossbowSkeletonState.Evading, 3);

        var alone = new Stage(Hall(), skeleton, far, skeleton + new Vector3(3f, 0f, 0f));
        alone.Players[1].TakeDamage(100000, []);
        alone.Until(CrossbowSkeletonState.Announcing);
        Assert.DoesNotContain(alone.Events, e => e is CrossbowSkeletonBrokeOff);
    }

    [Fact]
    public void It_does_not_run_over_an_edge()
    {
        // Behind it the floor drops away; it runs along the edge instead.
        var level = Hall();
        level = level.WithCells(Enumerable.Range(0, 20).SelectMany(x => Enumerable.Range(11, 9).Select(z => (x, z, new Cell(false, -2f, 3.5f)))));
        var stage = new Stage(level, new Vector3(20f, 0f, 21f), new Vector3(20f, 0f, 17.5f));
        for (var tick = 0; tick < 600; tick++)
        {
            stage.Tick(pursuer: 0, upTo: 2f);
            Assert.True(stage.Skeleton.Position.Y > -0.1f, $"It fell in tick {tick}.");
        }

        Assert.Contains(stage.Events, e => e is CrossbowSkeletonStepped { Running: true });
    }

    // Pits all over the floor, so its ways lead along edges and past corners: chased from every side it falls into none.
    [Fact]
    public void Chased_between_pits_it_falls_into_none()
    {
        var level = Hall();
        level = level.WithCells(from x in Enumerable.Range(1, 18) from z in Enumerable.Range(1, 18) where x % 3 == 0 && z % 3 != 1 select (x, z, new Cell(false, -2f, 3.5f)));
        for (var start = 0; start < 24; start++)
        {
            var angle = start * MathF.PI / 12f;
            var skeleton = new Vector3(21f + (start % 4 * 0.4f), 0f, 17f);
            var stage = new Stage(level, skeleton, skeleton + (new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * 3f) with { Y = 0f });
            for (var tick = 0; tick < 600; tick++)
            {
                stage.Tick(pursuer: 0, upTo: 2f);
                Assert.True(stage.Skeleton.Position.Y > -0.1f, $"Start {start}: it fell in tick {tick} at {stage.Skeleton.Position}.");
            }
        }
    }

    [Fact]
    public void A_hit_does_not_disturb_its_spanning()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 20f), new Vector3(20f, 0f, 12f));
        stage.Until(CrossbowSkeletonState.Announcing);
        var ticks = 0;
        var shot = false;
        while (!shot && ticks < 200)
        {
            if (ticks % 10 == 0)
            {
                stage.Skeleton.TakeDamage(1, stage.Events);
            }

            shot = stage.Tick().Any(e => e is CrossbowSkeletonShot);
            ticks++;
        }

        Assert.Equal(WindUpTicks, ticks);
    }

    // While it takes aim it looks where the player stood; only for the last moment it follows him once more.
    [Theory]
    [InlineData(1.2f)]
    [InlineData(-1.2f)]
    public void Just_before_the_shot_its_crossbow_follows_a_player_who_stepped_aside(float aside)
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 20f), new Vector3(20f, 0f, 12f));
        stage.Until(CrossbowSkeletonState.Announcing);
        for (var tick = 0; tick < 10; tick++)
        {
            stage.Tick();
        }

        var aimed = stage.Skeleton.Facing;
        stage.Players[0].PlaceAt(new Vector3(20f + aside, 0f, 12f));
        while (stage.Skeleton.StateTicks < WindUpTicks - CrossbowSkeletonGait.AimFollow - 1)
        {
            stage.Tick();
        }

        Assert.True(Degrees(aimed, stage.Skeleton.Facing) < 0.5f, "It followed him too early.");
        while (!stage.Tick().Any(e => e is CrossbowSkeletonShot))
        {
        }

        Assert.True(Degrees(aimed, stage.Players[0].Position - stage.Skeleton.Position) > 5f, "He did not step aside far enough to tell.");
        Assert.InRange(Degrees(stage.Skeleton.Facing, stage.Players[0].Position - stage.Skeleton.Position), 0f, 1.5f);
    }

    // The angles jump from 180 to -180 degrees where it looks along -Z: across that it turns the short way too.
    [Theory]
    [InlineData(170f, -170f)]
    [InlineData(-170f, 170f)]
    public void It_turns_the_short_way_round(float from, float to)
    {
        var at = new Vector3(20f, 0f, 20f);
        var stage = new Stage(Hall(), at, at + (Along(from) * 8f));
        stage.Tick();
        stage.Players[0].PlaceAt(at + (Along(to) * 8f));
        var turned = 0f;
        for (var tick = 0; tick < 60; tick++)
        {
            var before = stage.Skeleton.Facing;
            stage.Tick();
            turned += Degrees(before, stage.Skeleton.Facing);
        }

        Assert.InRange(Degrees(Along(to), stage.Skeleton.Facing), 0f, 6f);

        // It swings a little too far and back; the long way round would be 340 degrees.
        Assert.InRange(turned, 14f, 60f);
    }

    private static float Degrees(Vector3 one, Vector3 other) =>
        MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(one with { Y = 0f }), Vector3.Normalize(other with { Y = 0f })), -1f, 1f)) * 180f / MathF.PI;

    private static Vector3 Along(float degrees) => new(MathF.Sin(degrees * MathF.PI / 180f), 0f, MathF.Cos(degrees * MathF.PI / 180f));

    // It is on its way up to a far player when one comes near. It turns round without coming to a stop; then it runs.
    [Fact]
    public void Surprised_while_it_walks_it_changes_to_running_steps()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 30f), new Vector3(20f, 0f, 30f - Values.ApproachRange - 2f));
        while (stage.Skeleton.GaitTicks < 40)
        {
            stage.Tick();
        }

        Assert.False(stage.Skeleton.IsRunning);
        stage.Players[0].PlaceAt(stage.Skeleton.Position - new Vector3(0f, 0f, 4f));
        stage.Until(CrossbowSkeletonState.Evading, 3);
        while (stage.Skeleton.StateTicks <= CrossbowSkeletonGait.TurnBeforeRun)
        {
            stage.Tick();
            Assert.True(stage.Skeleton.GaitTicks > 0, "It stopped before it ran - the test would prove nothing.");
        }

        stage.Events.Clear();
        for (var tick = 0; tick < 2 * CrossbowSkeletonGait.RunPeriod; tick++)
        {
            stage.Tick();
            Assert.True(stage.Skeleton.IsRunning, $"It still walks in tick {tick} of its flight.");
        }

        var steps = stage.Events.OfType<CrossbowSkeletonStepped>().ToList();
        Assert.NotEmpty(steps);
        Assert.All(steps, step => Assert.True(step.Running));
    }

    [Fact]
    public void A_heavy_blow_pushes_it_away_and_its_spanning_waits_meanwhile()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 20f), new Vector3(20f, 0f, 12f));
        stage.Until(CrossbowSkeletonState.Announcing);
        stage.Tick();
        var (from, spanned) = (stage.Skeleton.Position, stage.Skeleton.StateTicks);
        stage.Skeleton.Knockback.Blow(Vector3.UnitZ, 1f, 0.2f);
        var ticks = stage.Skeleton.Knockback.TicksLeft;
        for (var tick = 0; tick < ticks; tick++)
        {
            stage.Tick();
        }

        Assert.False(stage.Skeleton.Knockback.IsActive);
        Assert.Equal(Values.KnockbackFactor, stage.Skeleton.Position.Z - from.Z, 2);
        Assert.Equal((CrossbowSkeletonState.Announcing, spanned), (stage.Skeleton.State, stage.Skeleton.StateTicks));
    }

    // Issue #334: a wall between the two, so it never sees who hits it (a knife that bounced, a flame).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_hit_wakes_it_even_if_it_has_seen_nobody(bool hit)
    {
        var level = Hall(8, 12, (x, z) => z == 6 && x < 7 ? '#' : '.');
        var stage = new Stage(level, level.CellCenter(2, 9), level.CellCenter(2, 2));
        for (var tick = 0; tick < 60; tick++)
        {
            stage.Tick();
        }

        Assert.Equal(CrossbowSkeletonState.Lurking, stage.Skeleton.State);
        if (hit)
        {
            stage.Skeleton.TakeDamage(1, stage.Events);
        }

        for (var tick = 0; tick < 900 && !stage.Events.Any(e => e is CrossbowSkeletonShot); tick++)
        {
            stage.Tick();
        }

        Assert.Equal(hit, stage.Events.Any(e => e is CrossbowSkeletonShot));
        Assert.Equal(!hit, stage.Skeleton.State == CrossbowSkeletonState.Lurking);
    }

    // A ghoul stands right behind it, where it would run to: it runs past it at once instead of against it.
    [Fact]
    public void It_does_not_run_against_another_enemy()
    {
        var at = new Vector3(20f, 0f, 14f);
        var stage = new Stage(Hall(), at, at - new Vector3(0f, 0f, 4f));
        stage.Others.Add(new CylinderBody(at + new Vector3(0f, 0f, 1.2f), BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height));
        var touching = BodySizes.Ghoul.Radius + BodySizes.CrossbowSkeleton.Radius;
        stage.Until(CrossbowSkeletonState.Evading, 3);
        for (var tick = 0; tick < 200 && stage.Skeleton.State == CrossbowSkeletonState.Evading; tick++)
        {
            stage.Tick();
            var gap = FlatDistance(stage.Skeleton.Position, stage.Others[0].Position) - touching;
            Assert.True(gap > 0.02f, $"It runs against the ghoul in tick {tick} ({gap} m between them).");
        }

        Assert.Equal(CrossbowSkeletonState.Regrouping, stage.Skeleton.State);
    }

    [Fact]
    public void A_stun_breaks_its_announcement_off()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 20f), new Vector3(20f, 0f, 12f));
        stage.Until(CrossbowSkeletonState.Announcing);
        stage.Skeleton.Status.Apply(StatusKind.Stun, 30, 0);

        stage.Tick();

        Assert.Single(stage.Events, e => e is CrossbowSkeletonBrokeOff);
        Assert.Equal(CrossbowSkeletonState.BreakingOff, stage.Skeleton.State);
    }

    [Fact]
    public void Too_far_away_it_walks_up_and_stops_at_its_standing_range()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 30f), new Vector3(20f, 0f, 30f - Values.ApproachRange - 2f));
        for (var tick = 0; tick < 700; tick++)
        {
            stage.Tick();
        }

        Assert.InRange(stage.Distance, Values.StandRange - 0.5f, Values.StandRange + 0.1f);
        Assert.Contains(stage.Events, e => e is CrossbowSkeletonStepped { Running: false });
        Assert.Contains(stage.Events, e => e is CrossbowSkeletonShot);
    }

    [Fact]
    public void It_never_turns_or_speeds_up_with_a_jerk()
    {
        // The about-turn is the hardest moment (issue #1538): from standing it swings round and stops turning gently.
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 14f), new Vector3(20f, 0f, 9.5f));
        var facing = stage.Skeleton.Facing;
        var turned = 0f;
        var speed = 0f;
        for (var tick = 0; tick < 300; tick++)
        {
            stage.Tick();
            var turn = MathF.Acos(Math.Clamp(Vector3.Dot(facing, stage.Skeleton.Facing), -1f, 1f)) * 180f / MathF.PI;
            Assert.True(turn <= 17.2f, $"It turned {turn} degrees in tick {tick}.");
            Assert.True(MathF.Abs(turn - turned) <= 5f, $"Its turning changed from {turned} to {turn} degrees a tick in tick {tick}.");
            var now = (stage.Skeleton.Velocity with { Y = 0f }).Length();
            Assert.True(MathF.Abs(now - speed) <= 0.75f, $"Its speed changed from {speed} to {now} m/s in tick {tick}.");
            (facing, turned, speed) = (stage.Skeleton.Facing, turn, now);
        }

        Assert.Contains(stage.Events, e => e is CrossbowSkeletonStepped { Running: true });
    }

    [Fact]
    public void In_the_showroom_it_stands_still_in_front_of_a_player()
    {
        var level = LevelParser.Parse("P\n.\n.\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 5)]);
        var world = new GameWorld(level, 1, Balance.Default) { Showroom = new ShowroomExhibits(null, [], [], [], []) };
        var skeleton = world.CrossbowSkeletons[0];
        var start = skeleton.Position;

        Assert.DoesNotContain(Run(world, PlayerInput.None, 300), e => e is CrossbowSkeletonWindUp or CrossbowSkeletonStepped);
        Assert.Equal((CrossbowSkeletonState.Lurking, start), (skeleton.State, skeleton.Position));
    }

    [Fact]
    public void Its_bones_lie_for_the_whole_corpse_time_and_then_are_gone()
    {
        var world = World(4);
        var skeleton = world.CrossbowSkeletons[0];
        skeleton.TakeDamage(Values.MaxHealth, []);
        var ticks = SimulationClock.SecondsToTicks(Values.CorpseTime);

        Run(world, PlayerInput.None, ticks - 1);
        Assert.False(skeleton.IsGone);
        Run(world, PlayerInput.None, 1);
        Assert.True(skeleton.IsGone);
    }

    [Fact]
    public void Its_skull_is_a_weak_spot()
    {
        var skeleton = new CrossbowSkeleton(1, Vector3.Zero);

        Assert.Equal(HitZone.Head, skeleton.ZoneAt(new Vector3(0f, 1.7f, 0.1f)));
        Assert.Equal(HitZone.Body, skeleton.ZoneAt(new Vector3(0f, 1.3f, 0.1f)));
        Assert.Equal(HitZone.Body, skeleton.ZoneAt(new Vector3(0f, 1.7f, 0.35f)));
    }

    [Fact]
    public void It_leaves_only_consumables_behind_and_gives_its_experience()
    {
        var always = Balance.Default with
        {
            Drops = Balance.Default.Drops with { CrossbowSkeletonChance = 1f },
            Keys = Balance.Default.Keys with { EnemyChance = 1f },
            Silver = Balance.Default.Silver with { GhoulChance = 1f, BatChance = 1f },
        };
        for (var seed = 0; seed < 20; seed++)
        {
            var world = new GameWorld(World(4).Level, seed, always);
            world.CrossbowSkeletons[0].TakeDamage(1000, []);

            var events = Run(world, PlayerInput.None, 3);

            Assert.Single(events, e => e is PickupDropped);
            Assert.DoesNotContain(events, e => e is SilverDropped);
            Assert.Empty(world.EquipmentDrops);
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_fight()
    {
        Assert.Equal(Fight(3), Fight(3));
        Assert.Contains(nameof(CrossbowSkeletonShot), Fight(3), StringComparison.Ordinal);
        Assert.Contains(nameof(CrossbowSkeletonBrokeOff), Fight(3), StringComparison.Ordinal);

        static string Fight(int seed)
        {
            var world = World(5, [(1, 9)], seed, cannotDie: true);
            var random = new Random(seed);
            var trace = new StringBuilder();
            var input = PlayerInput.None;
            for (var tick = 0; tick < 1500; tick++)
            {
                if (tick % 20 == 0)
                {
                    input = PlayerInput.None with { Move = new Vector2(random.Next(-1, 2), random.Next(-1, 2)), Shoot = random.Next(3) == 0 };
                }

                world.Tick(input);
                var skeleton = world.CrossbowSkeletons[0];
                trace.Append(CultureInfo.InvariantCulture, $"{tick} {skeleton.Position} {skeleton.Facing} {skeleton.State} {skeleton.Health} {world.Player.Health}");
                trace.AppendJoin(' ', world.Projectiles.Select(bolt => bolt.Position.ToString("R", CultureInfo.InvariantCulture)));
                trace.AppendJoin(' ', world.Events.Select(e => e.GetType().Name)).Append('\n');
            }

            return trace.ToString();
        }
    }

    // The skeletons stand last in the list of enemies - but a shot takes what it meets first, not what is listed first.
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    public void A_piercing_shot_meets_a_ghoul_and_a_skeleton_in_the_order_they_stand(int ghoulZ, int skeletonZ)
    {
        var blind = Balance.Default with
        {
            Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000, SightRange = 0f },
            CrossbowSkeleton = Values with { MaxHealth = 100_000, SightRange = 0f, EvadeRange = 0f, EvadeEndRange = 0f },
        };
        var level = LevelParser.Parse("P\n.\n.\n.\n.\n.").WithEnemies([(0, ghoulZ)], [], skeletonCells: [(0, skeletonZ)]);
        var world = new GameWorld(level, 1, blind);
        world.Player.Equip(0, WeaponKind.StakeCrossbow);

        // Down through both: low enough at the nearer one for a ghoul.
        PhotoStudio.Face(world.Player, level.CellCenter(0, 3) + new Vector3(0f, 0.25f, 0f));
        world.Tick(PlayerInput.None with { Shoot = true });

        var hits = world.Events.Where(e => e is GhoulHit or CrossbowSkeletonHit).Select(e => e.GetType()).ToList();
        Type[] standing = [typeof(GhoulHit), typeof(CrossbowSkeletonHit)];
        Assert.Equal(ghoulZ < skeletonZ ? standing : standing.Reverse(), hits);
    }

    [Fact]
    public void Enemies_keep_their_order_and_numbers_with_the_skeletons_last()
    {
        // Issue #334: Gorm stays before the skeletons, and nobody's number moves because of them.
        var map = LevelParser.Parse(string.Join('\n', "P....", ".G.B.", "...T.", "....."));
        var without = new GameWorld(map, 1, Balance.Default);
        var with = new GameWorld(
            map.WithEnemies(
                map.GhoulPositions.Select(Cell), map.BatPositions.Select(Cell), map.BossPositions.Select(Cell), map.WardenPositions.Select(Cell),
                [(0, 3), (4, 3)]),
            1, Balance.Default);

        var before = without.Enemies.Select(enemy => (enemy.Id, enemy.GetType())).ToList();
        var after = with.Enemies.Select(enemy => (enemy.Id, enemy.GetType())).ToList();

        Assert.Equal(before, after.Take(before.Count));
        Assert.Equal(typeof(Gorm), after[before.Count - 1].Item2);
        Assert.Equal([typeof(CrossbowSkeleton), typeof(CrossbowSkeleton)], after.Skip(before.Count).Select(enemy => enemy.Item2));
        Assert.Equal(after.Count, after.Select(enemy => enemy.Id).Distinct().Count());

        static (int X, int Z) Cell(Vector3 position) => Level.ToGrid(position.X, position.Z);
    }
}
