using System.Numerics;
using System.Security.Cryptography;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Audio.Mixer;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The combat music in the game (issue #1208): the world says when a fight goes on, the conductor changes from the level
/// music to the loop of the combat piece and through its ending back, the mixer plays it. Stepped tick by tick.
/// </summary>
public class CombatPieceTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int After = Music.CombatAfterTicks;
    private static readonly int FadeIn = Music.CombatFadeInTicks;
    private static readonly int LevelFade = Music.AfterCombatFadeInTicks;
    private static readonly int Bar = MusicPieces.For(MusicTrack.Combat)!.TicksPerBar;
    private static readonly int Alone = Music.AfterCombatBars * Bar;
    private static readonly int Ending = MusicPieces.Combat.Section(CombatSections.Ending).Bars * Bar;
    private static readonly int LevelBar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;

    // A ghoul that notices a player and cannot move: it hunts and never gets to a blow, so no event shows a fight.
    private static readonly Balance Rooted =
        Balance.Default with { Ghoul = Balance.Default.Ghoul with { Speed = 0f } };

    private static GameWorld Hunting(Balance? balance = null) => new(LevelParser.Parse("P.......G"), 1, balance ?? Rooted);

    private static void KillEverything(GameWorld world)
    {
        foreach (var target in world.Targets.ToList())
        {
            target.TakeDamage(10_000, []);
        }
    }

    private static MusicEntry Into(long tick, bool resumes = false) =>
        new(tick, MusicChangeKind.Track, MusicTrack.Combat, null, resumes, FadeIn);

    private static MusicEntry TheEnding(long tick) =>
        new(tick, MusicChangeKind.Section, MusicTrack.Combat, CombatSections.Ending);

    private static MusicEntry Back(long tick) =>
        new(tick, MusicChangeKind.Track, MusicTrack.Catacombs, null, false, LevelFade, LetsEnd: true);

    // The music of a world, stepped tick by tick as the world steps it; the arguments say what goes on in the ticks to come.
    private sealed class Played
    {
        public WorldMusic World { get; } = new(Music, 0);

        public long Now { get; private set; }

        public MusicScore Score => World.Score;

        public MusicScore Until(long tick, bool hunted = false, bool antechamber = false, params GameEvent[] happens)
        {
            while (Now < tick)
            {
                Now++;
                World.Step(Now, null, [.. happens], false, antechamber, hunted);
                happens = [];
            }

            return World.Score;
        }
    }

    // A fight whose last sign is at tick 600: over at 600 + the after-time, the ending on the combat piece's next bar line.
    private static (Played Run, long Begins, long End, long EndingAt) FoughtUntilTheEnd()
    {
        var run = new Played();
        run.Until(600, hunted: true);
        var begins = 1 + V;
        var end = 600 + After;
        var ending = begins + ((end + V - begins + Bar - 1) / Bar * Bar);
        run.Until(end);
        return (run, begins, end, ending);
    }

    [Fact]
    public void The_combat_piece_begins_the_lead_after_the_fight_does_and_waits_for_no_bar_line()
    {
        var world = Hunting();

        world.Tick(PlayerInput.None);

        Assert.Single(world.Events.OfType<GhoulNoticed>());
        Assert.True(world.Music.Fighting);
        Assert.Equal([Into(1 + V)], world.Music.Score.Plan);
        Assert.InRange(V + 1, 1, SimulationClock.TicksPerSecond);
        RunTicks(world, PlayerInput.None, V - 1);
        Assert.Equal(MusicTrack.Catacombs, world.Music.Score.Track);
        world.Tick(PlayerInput.None);
        Assert.Equal(MusicTrack.Combat, world.Music.Score.Track);

        // The start and the end of a fight are the music's business, not events of the world.
        Assert.DoesNotContain(world.Events, happened => happened is CombatStarted or CombatEnded);
    }

    [Fact]
    public void A_fight_lasts_as_long_as_an_enemy_is_after_a_player_even_without_a_single_blow()
    {
        var world = Hunting();

        var events = Run(world, PlayerInput.None, 10 * After);

        Assert.Single(events, happened => happened is GhoulNoticed);
        Assert.DoesNotContain(events, happened => happened is GhoulWindUp or PlayerHit);
        Assert.True(world.Music.Fighting);
        Assert.Equal(MusicTrack.Combat, world.Music.Score.Track);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(360)]
    public void The_fight_is_over_the_after_time_of_the_balance_after_the_last_enemy_died(int afterTicks)
    {
        var world = Hunting(Rooted with { Music = Rooted.Music with { CombatAfterTicks = afterTicks } });
        const int DiesAt = 300;
        RunTicks(world, PlayerInput.None, DiesAt);
        KillEverything(world);

        RunTicks(world, PlayerInput.None, afterTicks - 1);
        Assert.True(world.Music.Fighting);
        world.Tick(PlayerInput.None);
        Assert.False(world.Music.Fighting);

        // The ending comes on the first bar line of the combat piece at least V ahead, the level music a bar later.
        var begins = 1 + V;
        var ending = begins + ((world.Ticks + V - begins + Bar - 1) / Bar * Bar);
        Assert.Equal([TheEnding(ending), Back(ending + Bar)], world.Music.Score.Plan);
    }

    [Fact]
    public void The_balance_file_keeps_the_times_of_the_fight()
    {
        var file = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Equal(6 * SimulationClock.TicksPerSecond, file.Balance.Music.CombatAfterTicks);
        Assert.Equal(SimulationClock.TicksPerSecond, file.Balance.Music.CombatFadeInTicks);
        Assert.Equal(1, file.Balance.Music.AfterCombatBars);
        Assert.Equal(4 * SimulationClock.TicksPerSecond, file.Balance.Music.AfterCombatFadeInTicks);
    }

    [Fact]
    public void The_ending_begins_on_a_bar_line_of_the_combat_piece_and_the_loop_plays_until_then()
    {
        var (run, begins, end, endingAt) = FoughtUntilTheEnd();

        Assert.Equal(0, (endingAt - begins) % Bar);
        Assert.InRange(endingAt, end + V, end + V + Bar - 1);
        Assert.Equal([TheEnding(endingAt), Back(endingAt + Alone)], run.Score.Plan);
        Assert.Equal((MusicTrack.Combat, CombatSections.Loop), Sounding(run.Until(endingAt - 1)));
        Assert.Equal((MusicTrack.Combat, CombatSections.Ending), Sounding(run.Until(endingAt)));
    }

    private static (MusicTrack Track, string? Section) Sounding(MusicScore score) => (score.Track, score.Section);

    [Fact]
    public void The_level_music_begins_anew_after_the_first_bar_of_the_ending()
    {
        var (run, _, _, endingAt) = FoughtUntilTheEnd();

        Assert.Equal(MusicTrack.Combat, run.Until(endingAt + Bar - 1).Track);
        var score = run.Until(endingAt + Bar);

        Assert.Equal(MusicTrack.Catacombs, score.Track);
        Assert.Equal(new MusicClock(endingAt + Bar, LevelBar, MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBeat), score.Clock);
        Assert.Empty(run.Until(endingAt + (20 * Bar)).Plan);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void How_many_bars_of_the_ending_are_heard_alone_is_a_value_of_the_balance(int bars)
    {
        var conductor = new MusicConductor(Music with { AfterCombatBars = bars }, MusicTrack.Combat, 0);
        for (var tick = 0; tick < 100; tick++)
        {
            conductor.Step(tick, MusicTrack.Combat, false, []);
        }

        var plan = conductor.Step(100, MusicTrack.Catacombs, false, []).Plan;

        Assert.Equal([TheEnding(Bar), Back((1 + bars) * Bar)], plan);
    }

    [Fact]
    public void A_fight_that_begins_in_the_first_bar_of_the_ending_goes_back_into_the_loop_where_it_would_stand()
    {
        var (run, begins, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt + 10);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([Into(run.Now + V, resumes: true)], score.Plan);
        Assert.Equal((MusicTrack.Combat, CombatSections.Ending), Sounding(run.Until(run.Now + V - 1, hunted: true)));
        score = run.Until(run.Now + 1, hunted: true);
        Assert.Equal((MusicTrack.Combat, CombatSections.Loop), Sounding(score));
        Assert.Equal(begins, score.Clock.Start);
        Assert.Empty(run.Until(run.Now + (2 * Ending), hunted: true).Plan);
    }

    [Fact]
    public void A_fight_that_begins_while_the_level_music_fades_in_goes_back_into_the_loop_where_it_would_stand()
    {
        var (run, begins, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt + Alone + FadeIn);
        Assert.Equal(MusicTrack.Catacombs, run.Score.Track);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([Into(run.Now + V, resumes: true)], score.Plan);
        score = run.Until(run.Now + V, hunted: true);
        Assert.Equal((MusicTrack.Combat, CombatSections.Loop, begins), (score.Track, score.Section, score.Clock.Start));
    }

    [Fact]
    public void A_second_ending_lies_on_the_bar_lines_of_the_first_fight_too()
    {
        var (run, begins, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt + 10);
        run.Until(run.Now + 50, hunted: true);

        var score = run.Until(run.Now + After);

        Assert.Equal([MusicChangeKind.Section, MusicChangeKind.Track], score.Plan.Select(entry => entry.Kind));
        Assert.Equal(0, (score.Plan[0].Tick - begins) % Bar);
        Assert.InRange(score.Plan[0].Tick, run.Now + V, run.Now + V + Bar - 1);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    public void The_combat_piece_begins_anew_once_its_ending_is_over(int afterTheEnding, bool resumes)
    {
        var (run, begins, _, endingAt) = FoughtUntilTheEnd();
        var into = endingAt + Ending + afterTheEnding;
        run.Until(into - V - 1);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([Into(into, resumes)], score.Plan);
        Assert.Equal(resumes ? begins : into, run.Until(into, hunted: true).Clock.Start);
    }

    [Fact]
    public void A_fight_that_begins_again_before_the_ending_strikes_it_out_and_the_loop_goes_on()
    {
        var (run, begins, _, endingAt) = FoughtUntilTheEnd();
        Assert.True(endingAt >= run.Now + 1 + V, "The ending is too close - the test would prove nothing.");

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Empty(score.Plan);
        score = run.Until(endingAt + (2 * Ending), hunted: true);
        Assert.Equal((MusicTrack.Combat, CombatSections.Loop, begins), (score.Track, score.Section, score.Clock.Start));
    }

    [Fact]
    public void A_fight_that_begins_too_late_to_strike_the_ending_goes_back_into_the_loop_at_once()
    {
        var (run, _, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt - V + 1);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([TheEnding(endingAt), Into(run.Now + V, resumes: true)], score.Plan);
    }

    [Fact]
    public void A_fight_that_begins_too_late_to_strike_the_level_music_returns_to_the_combat_piece_at_once()
    {
        var (run, _, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt + Alone - V + 1);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([Back(endingAt + Alone), Into(run.Now + V, resumes: true)], score.Plan);
    }

    [Fact]
    public void The_antechamber_takes_over_from_the_ending_and_who_turns_back_hears_it_out()
    {
        var (run, _, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt + 10);

        var score = run.Until(run.Now + 1, antechamber: true);
        Assert.Equal([new MusicEntry(endingAt + Bar, MusicChangeKind.Track, MusicTrack.Antechamber)], score.Plan);

        score = run.Until(run.Now + 1);
        Assert.Equal([Back(endingAt + Bar)], score.Plan);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(200)]
    public void A_boss_fight_takes_over_from_the_ending_and_the_combat_piece_stays_away(int intoTheEnding)
    {
        var (run, _, _, endingAt) = FoughtUntilTheEnd();
        run.Until(endingAt + intoTheEnding);

        var score = run.Until(run.Now + 1, hunted: true, happens: new BossFightStarted());

        // On the next bar line of what plays: the ending, or the level music that has begun over it.
        var at = intoTheEnding < Alone ? endingAt + Bar : endingAt + Alone + LevelBar;
        Assert.Equal([new MusicEntry(at, MusicChangeKind.Track, MusicTrack.BossFight)], score.Plan);
        for (var i = 0; i < 10 * Bar; i++)
        {
            score = run.Until(run.Now + 1, hunted: true);
            Assert.DoesNotContain(score.Plan, entry => entry.Track is MusicTrack.Combat or MusicTrack.Catacombs);
        }

        Assert.Equal(MusicTrack.BossFight, score.Track);
    }

    [Fact]
    public void The_antechamber_comes_before_the_fight_and_the_combat_piece_follows_a_player_out_of_it()
    {
        var run = new Played();

        var score = run.Until(2 * LevelBar, hunted: true, antechamber: true);
        Assert.True(run.World.Fighting);
        Assert.Equal(MusicTrack.Antechamber, score.Track);

        score = run.Until(run.Now + 1, hunted: true);
        Assert.Equal([Into(run.Now + V)], score.Plan);
    }

    [Fact]
    public void A_player_who_flees_into_the_antechamber_hears_it_from_the_next_combat_bar_on()
    {
        var run = new Played();
        run.Until(600, hunted: true);
        var begins = 1 + V;

        var score = run.Until(601, hunted: true, antechamber: true);

        var at = begins + ((601 + V - begins + Bar - 1) / Bar * Bar);
        Assert.Equal([new MusicEntry(at, MusicChangeKind.Track, MusicTrack.Antechamber)], score.Plan);
    }

    [Fact]
    public void After_the_antechamber_the_level_music_begins_anew_also_behind_a_fight()
    {
        var run = new Played();
        run.Until(2 * LevelBar, antechamber: true);
        run.Until(run.Now + 600, hunted: true);
        Assert.Equal(MusicTrack.Combat, run.Score.Track);

        var score = run.Until(run.Now + After);

        Assert.Equal([TheEnding(score.Plan[0].Tick), Back(score.Plan[0].Tick + Alone)], score.Plan);
    }

    [Fact]
    public void A_boss_fight_takes_over_from_the_combat_piece_on_its_bar_line()
    {
        var run = new Played();
        run.Until(600, hunted: true);
        var begins = 1 + V;

        var score = run.Until(601, hunted: true, happens: new BossFightStarted());

        var at = begins + ((601 + V - begins + Bar - 1) / Bar * Bar);
        Assert.Equal([new MusicEntry(at, MusicChangeKind.Track, MusicTrack.BossFight)], score.Plan);
        Assert.Equal(MusicTrack.BossFight, run.Until(at + (4 * Bar), hunted: true).Track);
        Assert.Empty(run.Score.Plan);
    }

    [Fact]
    public void Enemies_that_notice_a_player_again_and_again_do_not_switch_the_music_to_and_fro()
    {
        var watch = new CombatWatch(Music);
        var seen = new List<GameEvent>();
        var gap = After - 1;
        for (var tick = 0L; tick <= (5 * gap) + After; tick++)
        {
            seen.AddRange(watch.Step(tick, [], anEnemyIsAfterAPlayer: tick % gap == 0 && tick <= 5 * gap));
        }

        Assert.Equal<GameEvent>([new CombatStarted(), new CombatEnded()], seen);
    }

    [Fact]
    public void A_blow_on_an_enemy_alone_begins_no_fight()
    {
        var watch = new CombatWatch(Music);

        var events = new GameEvent[]
        {
            new GhoulHit(1, 10), new BatHit(2, 10), new CryptWardenHit(3, 10), new GormHit(4, 10),
            new CrossbowSkeletonHit(5, 10), new GhoulDied(1),
        };

        Assert.Empty(watch.Step(1, events));
        Assert.False(watch.Fighting);
    }

    [Fact]
    public void A_crossbow_skeleton_that_winds_up_is_a_fight()
    {
        var watch = new CombatWatch(Music);

        Assert.IsType<CombatStarted>(Assert.Single(watch.Step(1, [new CrossbowSkeletonWindUp(1)])));
        Assert.True(watch.Fighting);
    }

    [Fact]
    public void A_kill_right_after_the_notice_changes_to_the_combat_piece_and_back_once()
    {
        var world = Hunting();
        world.Tick(PlayerInput.None);
        KillEverything(world);

        var changes = new List<MusicTrack>();
        for (var i = 0; i < After + Ending + (2 * Bar); i++)
        {
            var before = world.Music.Score.Track;
            world.Tick(PlayerInput.None);
            if (world.Music.Score.Track != before)
            {
                changes.Add(world.Music.Score.Track);
            }
        }

        Assert.Equal([MusicTrack.Combat, MusicTrack.Catacombs], changes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_hunted_player_of_several_is_a_fight_whichever_it_is(bool huntedFirst)
    {
        var level = LevelParser.Parse("P.......");
        var other = new Player(level, new Random(0));
        var hunted = new Player(level, new Random(1));
        var ghoul = new Ghoul(1, hunted.Position + new Vector3(5f, 0f, 0f));
        IReadOnlyList<Player> players = huntedFirst ? [hunted, other] : [other, hunted];
        IEnemy[] enemies = [ghoul];
        Assert.False(GameWorld.SomeEnemyIsAfterAPlayer(players, enemies, (_, _) => true));

        // Only the living one is there to be chosen when the ghoul looks up.
        other.TakeDamage(100_000, []);
        ghoul.Act(level, players, [], []);

        Assert.True(GameWorld.SomeEnemyIsAfterAPlayer(players, enemies, (_, _) => true));
        Assert.False(GameWorld.SomeEnemyIsAfterAPlayer([other], enemies, (_, _) => true));
        Assert.False(GameWorld.SomeEnemyIsAfterAPlayer(players, enemies, (_, player) => player != hunted));
        hunted.TakeDamage(100_000, []);
        Assert.False(GameWorld.SomeEnemyIsAfterAPlayer(players, enemies, (_, _) => true));
    }

    [Fact]
    public void A_dead_enemy_is_after_nobody()
    {
        var level = LevelParser.Parse("P.......");
        var player = new Player(level, new Random(0));
        var ghoul = new Ghoul(1, player.Position + new Vector3(5f, 0f, 0f));
        ghoul.Act(level, [player], [], []);
        Assert.True(GameWorld.SomeEnemyIsAfterAPlayer([player], [ghoul], (_, _) => true));

        ghoul.TakeDamage(10_000, []);

        Assert.False(GameWorld.SomeEnemyIsAfterAPlayer([player], [ghoul], (_, _) => true));
    }

    [Fact]
    public void A_boss_that_has_not_begun_its_fight_is_no_fight()
    {
        var world = GormHallWorld(balance: Tough);

        RunTicks(world, PlayerInput.None, 3 * After);

        // Gorm knows every player from the start - he is asleep, that alone keeps it quiet.
        Assert.True(((IEnemy)world.Gorm!).HasNoticed(world.Player));
        Assert.False(world.Music.Fighting);
        Assert.Empty(world.Music.Score.Plan);
    }

    // Room 0 (start), door, room 1 (combat, one ghoul asleep), door, room 2 (corridor, one ghoul awake).
    private static GameWorld Doors()
    {
        static List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 4, 1, Rows(2, 5), [(2, 4)], []),
            new(2, RoomKind.Corridor, "corridor", 0, 7, 5, 2, 2, Rows(7, 8), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South)];
        return new GameWorld(LevelParser.Parse("#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#\n##.##\n#...#\n#.G.#"), 1, Tough, doors, rooms);
    }

    [Fact]
    public void Enemies_behind_closed_doors_are_no_fight_until_a_player_comes_to_them()
    {
        var world = Doors();

        RunTicks(world, PlayerInput.None, 3 * After);
        Assert.False(world.Music.Fighting);

        world.Tick(PlayerInput.None with { Interact = true });
        RunTicks(world, PlayerInput.None with { Move = new Vector2(0f, 1f) }, 180, () => world.Music.Fighting);
        Assert.True(world.Music.Fighting);
    }

    [Fact]
    public void An_enemy_the_grates_lock_out_cannot_come_for_the_player_inside()
    {
        static List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 7, 0, Rows(0, 6), [], []),
            new(1, RoomKind.Combat, "arena", 0, 8, 5, 4, 1, Rows(8, 11), [(2, 10)], []),
        ];
        LevelDoor[] doors = [new(2, 7, 0, 1, RoomSide.South)];
        var map = "#.G.#\n#...#\n#...#\n#...#\n#...#\n#...#\n#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#";
        var world = new GameWorld(LevelParser.Parse(map), 1, Tough, doors, rooms);
        var follower = world.Ghouls.Single(ghoul => ghoul.Position.Z < 7f);

        world.Tick(PlayerInput.None with { Interact = true });
        Assert.True(((IEnemy)follower).HasNoticed(world.Player));
        Assert.True(world.CanComeFor(follower, world.Player));

        RunTicks(world, PlayerInput.None with { Move = new Vector2(0f, 1f) }, 180, () => world.Rooms[1].IsSealed);

        Assert.True(world.Rooms[1].IsSealed, "The arena never sealed - the test would prove nothing.");
        Assert.True(follower.Position.Z < 7f, "The follower got in - the test would prove nothing.");
        Assert.True(((IEnemy)follower).HasNoticed(world.Player));
        Assert.False(world.CanComeFor(follower, world.Player));
    }

    [Fact]
    public void The_pause_holds_the_after_time()
    {
        var world = Hunting();
        const int DiesAt = 300;
        RunTicks(world, PlayerInput.None, DiesAt);
        KillEverything(world);
        RunTicks(world, PlayerInput.None, 100);

        RunTicks(world, PlayerInput.None with { Paused = true }, 10 * After);

        Assert.Equal(DiesAt + 100, world.Ticks);
        Assert.True(world.Music.Fighting);
        RunTicks(world, PlayerInput.None, After - 101);
        Assert.True(world.Music.Fighting);
        world.Tick(PlayerInput.None);
        Assert.False(world.Music.Fighting);
    }

    [Fact]
    public void The_boss_fight_keeps_its_piece_and_the_level_music_returns_after_the_win()
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.True(world.Music.Fighting);

        RunTicks(world, PlayerInput.None, 4 * LevelBar);

        Assert.Equal(MusicTrack.BossFight, world.Music.Score.Track);
        Assert.DoesNotContain(world.Music.Score.Plan, entry => entry.Track == MusicTrack.Combat);

        KillEverything(world);
        RunTicks(world, PlayerInput.None, After + LevelBar);
        Assert.True(world.Gorm!.IsDead);
        Assert.False(world.Music.Fighting);
        Assert.DoesNotContain(world.Music.Score.Plan, entry => entry.Track == MusicTrack.Combat);
    }

    // ---- the mixer -------------------------------------------------------------------------------------------

    private static int Loop(MusicTrack track) => MusicPieces.For(track)!.Bars * MusicPieces.For(track)!.TicksPerBar * Fpt;

    // A clip as long as the piece: silent but for one mark per channel at frame <paramref name="at"/>.
    private static PcmClip Marked(MusicTrack track, int at)
    {
        var samples = new short[Loop(track) * 2];
        samples[at * 2] = 16384;
        samples[(at * 2) + 1] = 16384;
        return new PcmClip(samples);
    }

    // The mixer's plan of a run, stepped along with its music.
    private sealed class Heard
    {
        private readonly MusicPlanAdapter adapter;

        public Heard(Func<MusicTrack, PcmClip> clips)
        {
            Run = new Played();
            adapter = new MusicPlanAdapter(Rate, track => new MusicSource(clips(track), null));
            Plan = adapter.Begin(Run.Score, 0);
        }

        public Played Run { get; }

        public MusicPlanAdapter Adapter => adapter;

        public MixPlan Plan { get; private set; }

        public void Until(long tick, bool hunted = false, bool antechamber = false)
        {
            while (Run.Now < tick)
            {
                var score = Run.Until(Run.Now + 1, hunted, antechamber);
                Plan = adapter.Step(Run.Now, score) ?? Plan;
            }
        }

        public float At(long frame)
        {
            var block = new float[2];
            MixRenderer.Add(Plan, Fpt, frame, 1, block, 0, 1f, 1f);
            return block[0];
        }
    }

    // The fight of FoughtUntilTheEnd, and a second one that begins <paramref name="into"/> ticks into the ending.
    private static (Heard Heard, long Begins, long EndingAt, long Again) FoughtAgain(Func<MusicTrack, PcmClip> clips, int into)
    {
        var (heard, begins, endingAt) = FoughtOnce(clips);
        heard.Until(endingAt + into);
        heard.Until(endingAt + into + 1 + V + (2 * FadeIn), hunted: true);
        return (heard, begins, endingAt, endingAt + into + 1 + V);
    }

    private static (Heard Heard, long Begins, long EndingAt) FoughtOnce(Func<MusicTrack, PcmClip> clips)
    {
        var heard = new Heard(clips);
        heard.Until(600, hunted: true);
        var (_, begins, end, endingAt) = FoughtUntilTheEnd();
        heard.Until(end);
        return (heard, begins, endingAt);
    }

    // Only <paramref name="track"/> is heard: what comes out is its volume.
    private static Func<MusicTrack, PcmClip> Only(MusicTrack track) =>
        asked => PcmClip.Constant(Loop(asked), asked == track ? 0.5f : 0f, asked == track ? 0.5f : 0f);

    [Fact]
    public void The_cross_fades_take_the_times_of_the_balance()
    {
        var into = Alone + FadeIn;
        var (heard, begins, endingAt, again) = FoughtAgain(track => PcmClip.Constant(Loop(track), 0.1f, 0.1f), into);

        Assert.Equal(
            [(0L, 0), (begins, FadeIn), (endingAt, 0), (endingAt + Alone, LevelFade), (again, FadeIn)],
            heard.Plan.Segments.Select(segment => (segment.StartTick, segment.CrossFadeTicks)).ToArray());
    }

    [Fact]
    public void The_ending_is_not_turned_down_under_the_level_music_and_is_over_after_its_bars()
    {
        var (heard, _, endingAt) = FoughtOnce(Only(MusicTrack.Combat));
        heard.Until(endingAt + (2 * Ending));

        for (var frame = (endingAt - 5) * Fpt; frame < (endingAt + Ending) * Fpt; frame++)
        {
            Assert.Equal(0.5f, heard.At(frame), 3);
        }

        Assert.Equal(0f, heard.At((endingAt + Ending) * Fpt), 5);
    }

    [Fact]
    public void The_level_music_fades_in_evenly_over_the_time_of_the_balance()
    {
        var (heard, _, endingAt) = FoughtOnce(Only(MusicTrack.Catacombs));
        heard.Until(endingAt + (2 * Ending));
        var back = (endingAt + Alone) * Fpt;

        Assert.Equal(0f, heard.At(back - 1), 5);
        Assert.Equal(0f, heard.At(back), 5);
        Assert.Equal(0.125f, heard.At(back + (LevelFade * Fpt / 4)), 3);
        Assert.Equal(0.25f, heard.At(back + (LevelFade * Fpt / 2)), 3);
        Assert.Equal(0.5f, heard.At(back + (LevelFade * Fpt)), 3);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(100)]
    [InlineData(121)]
    [InlineData(180)]
    [InlineData(340)]
    public void A_new_fight_anywhere_in_the_ending_brings_no_step_in_the_volume_of_either_piece(int into)
    {
        foreach (var track in new[] { MusicTrack.Combat, MusicTrack.Catacombs })
        {
            var (heard, _, endingAt, again) = FoughtAgain(Only(track), into);
            var last = heard.At((endingAt - 1) * Fpt);
            for (var frame = ((endingAt - 1) * Fpt) + 1; frame < (again + FadeIn + 2) * Fpt; frame++)
            {
                var level = heard.At(frame);
                // The file of the ending falls to silence on its own; this clip does not, so its last frame is left out.
                if (frame != (endingAt + Ending) * Fpt)
                {
                    Assert.InRange(level - last, -0.001f, 0.001f);
                }

                last = level;
            }

            Assert.Equal(track == MusicTrack.Combat ? 0.5f : 0f, last, 2);
        }
    }

    [Fact]
    public void A_fight_right_after_the_level_music_began_still_takes_the_whole_cross_fade()
    {
        var (heard, _, endingAt, again) = FoughtAgain(Only(MusicTrack.Catacombs), Alone + 1);
        var back = endingAt + Alone;
        Assert.True(again - back < FadeIn, "The level music was heard for longer than the fade - the test would prove nothing.");

        // Half-way through the fade the level music still rises on its own and is turned down by half.
        var tick = again + (FadeIn / 2);
        Assert.Equal(0.5f * (tick - back) / LevelFade * 0.5f, heard.At(tick * Fpt), 3);
        Assert.Equal(0f, heard.At((again + FadeIn) * Fpt), 5);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(180)]
    public void The_loop_taken_up_in_the_ending_does_not_begin_anew(int into)
    {
        const int Mark = 1000;
        var (heard, begins, _, again) = FoughtAgain(
            track => track == MusicTrack.Combat ? Marked(track, Mark) : PcmClip.Constant(Loop(track), 0f, 0f), into);

        var loop = 32 * Bar * Fpt;
        var next = (begins * Fpt) + Mark;
        while (next < (again + FadeIn) * Fpt)
        {
            next += loop;
        }

        Assert.Equal(0.5f, heard.At(next), 2);
        Assert.Equal(0.5f, heard.At(next + loop), 2);
        Assert.Equal(0f, heard.At((again * Fpt) + Mark), 3);
    }

    [Fact]
    public void The_first_frame_of_the_ending_sounds_on_the_bar_line_and_the_loop_never_reaches_it()
    {
        var first = 32 * Bar * Fpt;
        var (heard, begins, endingAt) = FoughtOnce(
            track => track == MusicTrack.Combat ? Marked(track, first) : PcmClip.Constant(Loop(track), 0f, 0f));

        Assert.Equal(0.5f, heard.At(endingAt * Fpt), 2);
        Assert.Equal(0f, heard.At((endingAt * Fpt) - 1), 5);

        // While the fight goes on, bar 33 of the piece is bar 1 of the loop again.
        var fighting = new Heard(track => track == MusicTrack.Combat ? Marked(track, first) : PcmClip.Constant(Loop(track), 0f, 0f));
        fighting.Until(600, hunted: true);
        Assert.Equal(0f, fighting.At((begins * Fpt) + first), 5);
    }

    [Fact]
    public void The_level_music_after_a_fight_sounds_from_its_first_frame_on()
    {
        var mark = (LevelFade * Fpt) + 1000;
        var (heard, _, endingAt) = FoughtOnce(
            track => track == MusicTrack.Catacombs ? Marked(track, mark) : PcmClip.Constant(Loop(track), 0f, 0f));
        heard.Until(endingAt + (2 * Ending));

        Assert.Equal(0.5f, heard.At(((endingAt + Alone) * Fpt) + mark), 2);
    }

    [Fact]
    public void A_new_world_after_a_fight_keeps_the_level_music_where_it_is()
    {
        var (heard, _, endingAt) = FoughtOnce(track => PcmClip.Constant(Loop(track), 0.1f, 0.1f));
        heard.Until(endingAt + (2 * Ending));
        var engine = new MusicEngine(Rate);
        engine.Begin(heard.Plan, new CoreReading(heard.Run.Now, 0f, heard.Run));
        var heardFor = engine.ContentFrame - ((endingAt + Alone) * Fpt);

        var next = new WorldMusic(Music, 0);
        heard.Adapter.Rebase(engine, next.Score, MusicTrack.Catacombs, new CoreReading(0, 0f, next), 0);

        Assert.Equal(heardFor, engine.ContentFrame - (heard.Adapter.StartTick * Fpt));
    }

    // ---- the files and the table ------------------------------------------------------------------------------

    private static byte[] Audio(string file) => File.ReadAllBytes(RepositoryFiles.Find($"assets/audio/{file}"));

    private static string Sha256(string file) => Convert.ToHexStringLower(SHA256.HashData(Audio(file)));

    // The length in frames of an OGG Vorbis file: the granule position of its last page.
    private static long Frames(string file)
    {
        var bytes = Audio(file);
        var page = bytes.AsSpan().LastIndexOf("OggS"u8);
        return BitConverter.ToInt64(bytes, page + 6);
    }

    [Fact]
    public void The_combat_piece_is_the_accepted_files_and_both_fit_their_bars_to_the_frame()
    {
        var piece = MusicPieces.InRun[MusicTrack.Combat];

        Assert.Equal((SoundBoard.CombatMusic, SoundBoard.CombatEndingMusic), (piece.File, piece.EndFile));
        Assert.Contains(piece.File, SoundBoard.AllFiles);
        Assert.Contains(piece.EndFile!, SoundBoard.AllFiles);
        Assert.Equal("cde2f352b92da4630ec23cad64d97d697a00384ff81297536eb5be32f1aa36b2", Sha256(piece.File));
        Assert.Equal("e001053ac11574a6a6d88954f43b3011b08e3fc206aef53b441abbf941218a60", Sha256(piece.EndFile!));

        // Both files have the 44 100 frames a second the game mixes at: the loop ends on the frame the ending begins on.
        var (loop, ending) = (piece.Section(CombatSections.Loop), piece.Section(CombatSections.Ending));
        Assert.Equal((1, piece.EndBar), (loop.FirstBar, ending.FirstBar));
        Assert.Equal((long)(piece.EndBar - 1) * piece.TicksPerBar * Fpt, Frames(piece.File));
        Assert.Equal((long)loop.Bars * piece.TicksPerBar * Fpt, Frames(piece.File));
        Assert.Equal((long)ending.Bars * piece.TicksPerBar * Fpt, Frames(piece.EndFile!));
        Assert.Equal(PieceCheck.Fits, piece.Check());
    }

    [Theory]
    [InlineData(4)]
    [InlineData(3)]
    [InlineData(6)]
    public void The_ending_joins_the_loop_on_its_bar_line_sample_by_sample(int frames)
    {
        var loop = new PcmClip([.. Enumerable.Range(1, frames * 2).Select(value => (short)value)]);

        var joined = PcmClip.Join(loop, new PcmClip([-1, -2, -3, -4]), 4);

        short[] kept = [.. Enumerable.Range(1, 8).Select(value => (short)(value <= frames * 2 ? value : 0))];
        Assert.Equal<short>([.. kept, -1, -2, -3, -4], joined.Samples);
    }

    [Fact]
    public void The_boss_piece_is_the_accepted_one_bar_for_bar()
    {
        var boss = MusicPieces.BossR43;

        Assert.Equal("4f443060c106100b42d6f62ebf85b64ac6ff5882603534364310e6bd626d1278", Sha256(boss.File));
        Assert.Equal((120, 42, false), (boss.Bpm, boss.Bars, boss.HasCombatLayer));
        Assert.Equal(
            [
                ("phase1", 1, 8, false, "percussion"),
                ("phase1-loop", 3, 6, false, "percussion"),
                ("percussion", 35, 8, false, "phase1-loop"),
                ("riser", 9, 8, false, "drop"),
                ("drop", 17, 8, false, "phase2"),
                ("phase2", 25, 8, true, "phase2"),
                ("outro", 33, 2, false, (string?)null),
            ],
            boss.Sections.Select(section => (section.Name, section.FirstBar, section.Bars, section.Loops, section.Next)).ToArray());
    }
}
