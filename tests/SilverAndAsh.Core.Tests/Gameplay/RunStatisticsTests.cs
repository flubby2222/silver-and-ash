using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

public sealed class RunStatisticsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"runs-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // ---- Counting events -----------------------------------------------------------------------------------------

    [Fact]
    public void Kills_are_counted_per_kind_of_enemy()
    {
        var statistics = new RunStatistics();

        statistics.Count([new GhoulDied(1), new GhoulDied(2), new BatDied(3), new PlayerDied(0)]);

        Assert.Equal(2, statistics.GhoulsKilled);
        Assert.Equal(1, statistics.BatsKilled);
    }

    [Fact]
    public void Damage_dealt_counts_hits_on_enemies_but_not_on_training_dummies()
    {
        var statistics = new RunStatistics();

        statistics.Count([new GhoulHit(1, 30), new BatHit(2, 20), new DummyHit(3, 50), new GormHit(4, 15)]);

        Assert.Equal(65, statistics.DamageDealt);
    }

    // Every event with a damage value is a hit. A new one counts as damage dealt unless this test names it otherwise, so
    // a new enemy whose hit RunStatistics forgets turns it red (issue #1560: CryptWardenHit was missing).
    [Fact]
    public void Every_event_with_damage_is_counted_where_it_belongs()
    {
        var hits = typeof(GameEvent).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(GameEvent)) && !type.IsAbstract
                && type.GetProperty("Damage")?.PropertyType == typeof(int))
            .ToList();
        Assert.Contains(typeof(CryptWardenHit), hits);
        Assert.Contains(typeof(PlayerHit), hits);

        Assert.All(hits, type =>
        {
            var statistics = new RunStatistics();

            statistics.Count([WithDamage(type, 7)]);

            var dealt = type == typeof(PlayerHit) || type == typeof(DummyHit) ? 0 : 7;
            var taken = type == typeof(PlayerHit) ? 7 : 0;
            Assert.True(
                (dealt, taken) == (statistics.DamageDealt, statistics.DamageTaken),
                $"{type.Name}: expected dealt {dealt} and taken {taken}, counted dealt {statistics.DamageDealt} and taken {statistics.DamageTaken}.");
        });
    }

    private static GameEvent WithDamage(Type type, int damage)
    {
        var constructor = type.GetConstructors().OrderByDescending(candidate => candidate.GetParameters().Length).First();
        var values = constructor.GetParameters()
            .Select(parameter => parameter.Name == "Damage" ? damage
                : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType)
                : null)
            .ToArray();
        return (GameEvent)constructor.Invoke(values);
    }

    [Fact]
    public void The_world_counts_a_blade_swing_at_a_crypt_warden()
    {
        // The warden one cell ahead of the player, who looks along +Z at its front.
        var level = LevelParser.Parse("...\n.P.\n...\n...").WithEnemies([], [], null, [(1, 2)]);
        var world = new GameWorld(level);
        var events = new List<GameEvent>();

        for (var i = 0; i < 2; i++)
        {
            world.Tick(PlayerInput.None with { Melee = i == 0 });
            events.AddRange(world.Events);
        }

        var dealt = events.OfType<CryptWardenHit>().Sum(hit => hit.Damage);
        Assert.True(dealt > 0);
        Assert.Equal(dealt, world.Statistics.DamageDealt);
    }

    [Fact]
    public void Damage_taken_counts_every_hit_on_a_player()
    {
        var statistics = new RunStatistics();

        statistics.Count([new PlayerHit(0, 15), new PlayerHit(0, 12)]);
        statistics.Count([new PlayerHit(0, 3)]);

        Assert.Equal(30, statistics.DamageTaken);
    }

    [Fact]
    public void Cleared_rooms_are_counted()
    {
        var statistics = new RunStatistics();

        statistics.Count([new RoomCleared(1), new RoomSealed(2), new RoomCleared(4)]);

        Assert.Equal(2, statistics.RoomsCleared);
    }

    [Fact]
    public void Collected_silver_is_counted_but_dropped_silver_is_not()
    {
        var statistics = new RunStatistics();

        statistics.Count([new SilverDropped(1, 3, Vector3.Zero), new SilverTaken(1, 0, 3)]);
        statistics.Count([new SilverTaken(2, 0, 2)]);

        Assert.Equal(5, statistics.SilverCollected);
    }

    [Fact]
    public void Time_is_counted_in_ticks()
    {
        var statistics = new RunStatistics();

        for (var i = 0; i < 90; i++)
        {
            statistics.AddTick();
        }

        Assert.Equal(1.5f, statistics.Seconds, 0.0001f);
    }

    // ---- In the world ---------------------------------------------------------------------------------------------

    private const string Hall = "#P#\n#.#\n#.#\n#G#";

    private static void Aim(GameWorld world, Ghoul ghoul)
    {
        var body = ghoul.Body;
        var direction = Vector3.Normalize(body.Position + new Vector3(0f, body.Height / 2f, 0f) - world.Player.EyePosition);
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    [Fact]
    public void The_world_counts_its_own_hits_and_kills()
    {
        // A weak ghoul: one pistol shot kills it (the pistol fires once per press).
        var balance = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10 } };
        var world = new GameWorld(LevelParser.Parse(Hall), 0, balance);
        var events = new List<GameEvent>();

        Aim(world, world.Ghouls[0]);
        for (var i = 0; i < 30; i++)
        {
            world.Tick(PlayerInput.None with { Shoot = i == 0 });
            events.AddRange(world.Events);
        }

        Assert.True(world.Ghouls[0].IsDead);
        Assert.Equal(1, world.Statistics.GhoulsKilled);
        Assert.Equal(events.OfType<GhoulHit>().Sum(hit => hit.Damage), world.Statistics.DamageDealt);
        Assert.Equal(events.OfType<PlayerHit>().Sum(hit => hit.Damage), world.Statistics.DamageTaken);
    }

    [Fact]
    public void Time_runs_only_while_the_run_is_on()
    {
        var world = new GameWorld(LevelParser.Parse("#P#\n#.#"));

        for (var i = 0; i < 120; i++)
        {
            world.Tick(PlayerInput.None);
        }

        for (var i = 0; i < 300; i++)
        {
            world.Tick(PlayerInput.None with { Paused = true });
        }

        Assert.Equal(2f, world.Statistics.Seconds, 0.0001f);

        world.Player.TakeDamage(world.Player.MaxHealth, []);
        for (var i = 0; i < 120; i++)
        {
            world.Tick(PlayerInput.None);
        }

        // The tick in which the loss is noticed still counts; after that the clock stands.
        Assert.InRange(world.Statistics.Seconds, 2f, 2f + 1.5f / SimulationClock.TicksPerSecond);
    }

    [Fact]
    public void The_summary_holds_seed_outcome_level_and_rooms()
    {
        var world = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"))).NewRun(77, Balance.Default);

        var running = world.Summary();
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        world.Tick(PlayerInput.None);
        var lost = world.Summary();

        Assert.Equal(77, running.Seed);
        Assert.Equal(RunOutcome.Running, running.Outcome);
        Assert.Equal(RunOutcome.Lost, lost.Outcome);
        Assert.Equal(0, lost.Level);
        Assert.Equal(world.Rooms.Count(room => room.IsArena), lost.ArenaRooms);
        Assert.Equal(0, lost.RoomsCleared);
    }

    [Fact]
    public void A_new_run_starts_at_zero()
    {
        var world = new GameWorld(LevelParser.Parse(Hall));
        for (var i = 0; i < 60; i++)
        {
            world.Tick(PlayerInput.None);
        }

        var restarted = world.Restarted();

        Assert.Equal(0f, restarted.Statistics.Seconds);
        Assert.Equal(0, restarted.Statistics.DamageTaken + restarted.Statistics.DamageDealt);
    }

    // ---- The end of a run is handed out once (end screen and run log) -------------------------------------------

    [Fact]
    public void A_running_world_has_no_end_summary_yet()
    {
        var world = new GameWorld(LevelParser.Parse(Hall));
        world.Tick(PlayerInput.None);

        Assert.Null(world.TakeEndSummary());
    }

    [Fact]
    public void A_lost_run_hands_out_its_summary_exactly_once()
    {
        var world = new GameWorld(LevelParser.Parse(Hall));
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        world.Tick(PlayerInput.None);

        var first = world.TakeEndSummary();
        world.Tick(PlayerInput.None);
        var second = world.TakeEndSummary();

        Assert.NotNull(first);
        Assert.Equal(RunOutcome.Lost, first.Outcome);
        Assert.Null(second);
    }

    // Start room "start" in row 0, a door in row 1, an empty boss room "boss" behind it: entering it clears it.
    private static GameWorld StartAndBossRoom()
    {
        // Start room in row 0, a door in row 1, an empty boss room behind it: entering it wins the run.
        static List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Boss, "boss", 0, 2, 5, 4, 1, Rows(2, 5), [], []),
        ];
        var world = new GameWorld(
            LevelParser.Parse("#.P.#\n##.##\n#...#\n#...#\n#...#\n#...#"), 1, Balance.Default,
            [new LevelDoor(2, 1, 0, 1, RoomSide.South, DoorKind.Boss)], rooms);
        return world;
    }

    private static void WalkIntoTheBossRoom(GameWorld world)
    {
        world.Tick(PlayerInput.None with { Interact = true });
        for (var i = 0; i < 3 * SimulationClock.TicksPerSecond && !world.Rooms[1].IsCleared; i++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }
    }

    [Fact]
    public void A_won_run_hands_out_its_summary_exactly_once()
    {
        var world = StartAndBossRoom();
        WalkIntoTheBossRoom(world);

        // The cleared boss room raises the stairs; climbing them wins.
        for (var i = 0; i < SimulationClock.SecondsToTicks(Balance.Default.Gorm.StairsRiseTime) + 1; i++)
        {
            world.Tick(PlayerInput.None);
        }

        world.Tick(PlayerInput.None with { Interact = true });

        Assert.True(world.IsWon, "The run was not won - the test would prove nothing.");
        Assert.Equal(RunOutcome.Won, world.TakeEndSummary()?.Outcome);
        Assert.Null(world.TakeEndSummary());
    }

    // ---- How long and where (issue #963) -------------------------------------------------------------------------

    private static void Run(GameWorld world, int ticks, PlayerInput? input = null)
    {
        for (var i = 0; i < ticks; i++)
        {
            world.Tick(input ?? PlayerInput.None);
        }
    }

    [Fact]
    public void A_death_names_the_room_it_happened_in_and_the_ticks_played()
    {
        var world = StartAndBossRoom();
        Run(world, 1);
        Assert.Equal("start", world.Summary().Room);

        WalkIntoTheBossRoom(world);
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        Run(world, 1);
        var ticksAtDeath = world.Ticks;

        // The end screen comes a moment later; those ticks are no play time.
        Run(world, 3 * SimulationClock.TicksPerSecond);
        var summary = world.TakeEndSummary()!;

        Assert.Equal(RunOutcome.Lost, summary.Outcome);
        Assert.Equal("boss", summary.Room);
        Assert.Equal(ticksAtDeath, summary.Ticks);
        Assert.EndsWith($"| ticks {ticksAtDeath} | room boss", summary.ToLogLine(DateTimeOffset.Now));
    }

    [Fact]
    public void A_run_that_is_left_is_logged_as_aborted_once_without_the_pause()
    {
        var world = StartAndBossRoom();
        Run(world, 90);
        Run(world, 600, PlayerInput.None with { Paused = true });

        var left = world.TakeLeaveSummary()!;

        Assert.Equal(RunOutcome.Aborted, left.Outcome);
        Assert.Equal(90, left.Ticks);
        Assert.Equal("start", left.Room);
        Assert.Contains("| aborted |", left.ToLogLine(DateTimeOffset.Now));
        Assert.Null(world.TakeLeaveSummary());
        Assert.Null(world.TakeEndSummary());
    }

    [Fact]
    public void A_world_that_never_ran_is_no_aborted_run()
    {
        // The stand-in behind the title screen.
        var world = StartAndBossRoom();

        Assert.Null(world.TakeLeaveSummary());
    }

    [Fact]
    public void Leaving_before_the_end_screen_keeps_the_real_outcome()
    {
        var world = StartAndBossRoom();
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        Run(world, 1);

        Assert.Equal(RunOutcome.Lost, world.TakeLeaveSummary()?.Outcome);
    }

    [Fact]
    public void A_finished_run_is_not_logged_again_when_it_is_left()
    {
        var world = StartAndBossRoom();
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        Run(world, 1);
        world.TakeEndSummary();

        Assert.Null(world.TakeLeaveSummary());
    }

    [Fact]
    public void A_level_without_rooms_has_none_in_its_log_line()
    {
        var world = new GameWorld(LevelParser.Parse(Hall));
        Run(world, 1);

        Assert.EndsWith("| ticks 1 | room -", world.TakeLeaveSummary()!.ToLogLine(DateTimeOffset.Now));
    }

    [Fact]
    public void A_new_try_has_its_own_end_summary_again()
    {
        var world = new GameWorld(LevelParser.Parse(Hall));
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        world.Tick(PlayerInput.None);
        world.TakeEndSummary();

        var next = world.Restarted();
        next.Player.TakeDamage(next.Player.MaxHealth, []);
        next.Tick(PlayerInput.None);

        Assert.NotNull(next.TakeEndSummary());
    }

    // ---- The local run log ----------------------------------------------------------------------------------------

    private static readonly RunSummary Example = new(
        Seed: 123, Outcome: RunOutcome.Won, Seconds: 754.4f, GhoulsKilled: 31, BatsKilled: 9, DamageDealt: 4210,
        DamageTaken: 380, Level: 6, RoomsCleared: 9, ArenaRooms: 9, Silver: 142, GormSlain: true, GormFightSeconds: 83.6f,
        Ticks: 45264, Room: "boss/great-hall.txt");

    [Fact]
    public void A_summary_becomes_one_readable_line()
    {
        var line = Example.ToLogLine(new DateTimeOffset(2026, 11, 15, 18, 40, 12, TimeSpan.FromHours(1)));

        Assert.Equal(
            "2026-11-15 18:40:12 | won | seed 123 | 12:34 | ghouls 31 | bats 9 | dealt 4210 | taken 380 | level 6 | rooms 9/9 | silver 142 | gorm slain 1:23 | ticks 45264 | room boss/great-hall.txt",
            line);
        Assert.DoesNotContain('\n', line);
    }

    [Fact]
    public void Runs_are_appended_to_the_log_file()
    {
        var path = Path.Combine(_folder, "runs.log");

        Assert.True(RunLog.Append(path, "first"));
        Assert.True(RunLog.Append(path, "second"));

        Assert.Equal(["first", "second"], File.ReadAllLines(path));
    }

    [Fact]
    public void A_log_that_cannot_be_written_does_not_crash()
    {
        Directory.CreateDirectory(_folder);
        var blocker = Path.Combine(_folder, "blocker");
        File.WriteAllText(blocker, "x");

        Assert.False(RunLog.Append(Path.Combine(blocker, "runs.log"), "line"));
    }

    // ---- Only real runs go into the log (review of PR #720) ------------------------------------------------------

    [Fact]
    public void The_end_of_a_real_run_goes_into_the_run_log()
    {
        var world = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"))).NewRun(77, Balance.Default);
        world.Player.TakeDamage(world.Player.MaxHealth, []);
        world.Tick(PlayerInput.None);
        var line = world.TakeEndSummary()!.ToLogLine(DateTimeOffset.Now);
        var path = Path.Combine(_folder, "runs.log");

        Assert.False(world.IsTestWorld);
        Assert.True(RunLog.AppendRun(path, world, line));

        Assert.Equal([line], File.ReadAllLines(path));
    }

    [Fact]
    public void The_showroom_is_a_test_world_and_never_reaches_the_run_log()
    {
        var world = ShowroomLayout.Build().NewWorld(Balance.Default);
        var path = Path.Combine(_folder, "runs.log");

        Assert.True(world.IsTestWorld);
        Assert.True(RunLog.AppendRun(path, world, world.Summary().ToLogLine(DateTimeOffset.Now)));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void A_run_log_that_cannot_be_written_is_reported_for_a_real_run()
    {
        var world = new GameWorld(LevelParser.Parse(Hall));
        Directory.CreateDirectory(_folder);
        var blocker = Path.Combine(_folder, "blocker");
        File.WriteAllText(blocker, "x");

        Assert.False(RunLog.AppendRun(Path.Combine(blocker, "runs.log"), world, "line"));
    }

    [Fact]
    public void A_run_that_got_pieces_with_give_never_reaches_the_run_log()
    {
        // Issue #722: as Program.cs composes it - the pieces of the options given to the new world - and the run then left.
        var options = LaunchOptions.Parse(["--give", "club"]);
        var world = GiveOptions.GiveTo(new GameWorld(LevelParser.Parse(Hall), 77, Balance.Default), options.Give!, options.GiveEffects);
        world.Tick(PlayerInput.None);
        var line = world.TakeLeaveSummary()!.ToLogLine(DateTimeOffset.Now);
        var path = Path.Combine(_folder, "runs.log");

        Assert.False(world.IsTestWorld);
        Assert.True(RunLog.AppendRun(path, world, line));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void A_run_that_was_given_nothing_stays_a_normal_run()
    {
        var world = GiveOptions.GiveTo(new GameWorld(LevelParser.Parse(Hall), 77, Balance.Default), []);
        world.Tick(PlayerInput.None);
        var line = world.TakeLeaveSummary()!.ToLogLine(DateTimeOffset.Now);
        var path = Path.Combine(_folder, "runs.log");

        Assert.True(RunLog.AppendRun(path, world, line));

        Assert.Equal([line], File.ReadAllLines(path));
    }

    [Fact]
    public void Outside_the_core_a_run_reaches_the_log_only_through_AppendRun()
    {
        // Issue #722: the game must not write a line around the test-world rule of AppendRun.
        var open = typeof(RunLog).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(method => method.DeclaringType == typeof(RunLog))
            .Select(method => method.Name);

        Assert.Equal(["AppendRun"], open);
    }
}
