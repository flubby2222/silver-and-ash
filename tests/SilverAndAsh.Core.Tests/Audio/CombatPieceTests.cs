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
/// The combat music in the game (issue #1208, „Jagd im Ascheregen“): the world says when a fight goes on, the conductor
/// changes from the level music to the combat piece and back, the mixer plays it. Stepped tick by tick.
/// </summary>
public class CombatPieceTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int After = Music.CombatAfterTicks;
    private static readonly int FadeIn = Music.CombatFadeInTicks;
    private static readonly int FadeOut = Music.CombatFadeOutTicks;
    private static readonly int Bar = MusicPieces.For(MusicTrack.Combat)!.TicksPerBar;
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

    private static MusicEntry Back(long tick, bool resumes = true) =>
        new(tick, MusicChangeKind.Track, MusicTrack.Catacombs, null, resumes, FadeOut);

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

    // A fight whose last sign is at tick 600: over at 600 + the after-time, back on the combat piece's next bar line.
    private static (Played Run, long Begins, long End, long BackAt) FoughtUntilTheEnd()
    {
        var run = new Played();
        run.Until(600, hunted: true);
        var begins = 1 + V;
        var end = 600 + After;
        var back = begins + ((end + V - begins + Bar - 1) / Bar * Bar);
        run.Until(end);
        return (run, begins, end, back);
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

        // The level music comes back on the first bar line of the combat piece at least V ahead of the end of the fight.
        var begins = 1 + V;
        var back = Assert.Single(world.Music.Score.Plan);
        Assert.Equal(Back(begins + ((world.Ticks + V - begins + Bar - 1) / Bar * Bar)), back);
    }

    [Fact]
    public void The_balance_file_keeps_the_times_of_the_fight()
    {
        var file = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Equal(6 * SimulationClock.TicksPerSecond, file.Balance.Music.CombatAfterTicks);
        Assert.Equal(SimulationClock.TicksPerSecond, file.Balance.Music.CombatFadeInTicks);
        Assert.Equal(4 * SimulationClock.TicksPerSecond, file.Balance.Music.CombatFadeOutTicks);
    }

    [Fact]
    public void The_level_music_returns_on_a_combat_bar_line_and_goes_on_where_it_would_stand()
    {
        var (run, _, _, backAt) = FoughtUntilTheEnd();

        Assert.Equal([Back(backAt)], run.Score.Plan);
        var score = run.Until(backAt);

        Assert.Equal(MusicTrack.Catacombs, score.Track);
        Assert.Equal(new MusicClock(0, LevelBar, MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBeat), score.Clock);
    }

    [Fact]
    public void A_fight_that_begins_while_the_combat_piece_fades_out_takes_it_up_where_it_is()
    {
        var (run, begins, _, backAt) = FoughtUntilTheEnd();
        run.Until(backAt + FadeIn);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([Into(run.Now + V, resumes: true)], score.Plan);
        score = run.Until(run.Now + V, hunted: true);
        Assert.Equal((MusicTrack.Combat, (long)begins), (score.Track, score.Clock.Start));
    }

    [Fact]
    public void A_fight_that_begins_after_the_combat_piece_has_faded_out_begins_it_anew()
    {
        var (run, _, _, backAt) = FoughtUntilTheEnd();
        run.Until(backAt + FadeOut);

        var score = run.Until(run.Now + 1, hunted: true);

        var into = run.Now + V;
        Assert.Equal([Into(into)], score.Plan);
        Assert.Equal(into, run.Until(into, hunted: true).Clock.Start);
    }

    [Fact]
    public void A_fight_that_begins_again_before_the_change_back_strikes_it_out()
    {
        var (run, _, _, backAt) = FoughtUntilTheEnd();
        Assert.True(backAt >= run.Now + 1 + V, "The change back is too close - the test would prove nothing.");

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Empty(score.Plan);
        Assert.Equal(MusicTrack.Combat, run.Until(backAt + FadeOut, hunted: true).Track);
    }

    [Fact]
    public void A_fight_that_begins_too_late_to_strike_the_change_back_returns_to_the_combat_piece_at_once()
    {
        var (run, _, _, backAt) = FoughtUntilTheEnd();
        run.Until(backAt - V + 1);

        var score = run.Until(run.Now + 1, hunted: true);

        Assert.Equal([Back(backAt), Into(run.Now + V, resumes: true)], score.Plan);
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

        var back = Assert.Single(score.Plan);
        Assert.Equal((MusicTrack.Catacombs, false), (back.Track, back.Resumes));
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
    public void Enemies_that_notice_a_player_again_and_again_do_not_switch_the_layer_to_and_fro()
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
            new GhoulDied(1),
        };

        Assert.Empty(watch.Step(1, events));
        Assert.False(watch.Fighting);
    }

    [Fact]
    public void A_kill_right_after_the_notice_changes_to_the_combat_piece_and_back_once()
    {
        var world = Hunting();
        world.Tick(PlayerInput.None);
        KillEverything(world);

        var changes = new List<MusicTrack>();
        for (var i = 0; i < After + FadeOut + (2 * Bar); i++)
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

    // The fight of FoughtUntilTheEnd, and a second one that begins <paramref name="into"/> ticks into the change back.
    private static (Heard Heard, long Begins, long BackAt, long Again) FoughtAgain(Func<MusicTrack, PcmClip> clips, int into)
    {
        var heard = new Heard(clips);
        heard.Until(600, hunted: true);
        var (_, begins, end, backAt) = FoughtUntilTheEnd();
        heard.Until(end);
        heard.Until(backAt + into);
        heard.Until(backAt + into + 1 + V + (2 * FadeIn), hunted: true);
        return (heard, begins, backAt, backAt + into + 1 + V);
    }

    [Fact]
    public void The_cross_fades_take_the_times_of_the_balance()
    {
        var (heard, begins, backAt, again) = FoughtAgain(track => PcmClip.Constant(Loop(track), 0.1f, 0.1f), FadeIn);

        Assert.Equal(
            [(0L, 0), (begins, FadeIn), (backAt, FadeOut), (again, FadeIn)],
            heard.Plan.Segments.Select(segment => (segment.StartTick, segment.CrossFadeTicks)).ToArray());
    }

    [Fact]
    public void The_combat_piece_taken_up_in_its_fade_out_rises_from_where_it_was_without_a_step()
    {
        // Only the combat piece is heard: what comes out is its volume.
        var (heard, _, backAt, again) = FoughtAgain(
            track => PcmClip.Constant(Loop(track), track == MusicTrack.Combat ? 0.5f : 0f, track == MusicTrack.Combat ? 0.5f : 0f),
            FadeIn);

        var last = heard.At(backAt * Fpt);
        Assert.Equal(0.5f, last, 2);
        var lowest = last;
        for (var frame = (backAt * Fpt) + 1; frame < (again + FadeIn + 2) * Fpt; frame++)
        {
            var level = heard.At(frame);
            Assert.InRange(level - last, -0.001f, 0.001f);
            lowest = Math.Min(lowest, level);
            last = level;
        }

        // It went down for as long as no fight was heard of (the fade-in and the lead), no further.
        Assert.Equal(0.5f * (1f - ((float)(again - backAt) / FadeOut)), lowest, 2);
        Assert.Equal(0.5f, last, 2);
    }

    [Fact]
    public void The_combat_piece_taken_up_in_its_fade_out_does_not_begin_anew()
    {
        const int Mark = 1000;
        var silent = (MusicTrack track) => PcmClip.Constant(Loop(track), 0f, 0f);
        var (heard, begins, _, again) = FoughtAgain(
            track => track == MusicTrack.Combat ? Marked(track, Mark) : silent(track), FadeIn);

        var loop = Loop(MusicTrack.Combat);
        var next = (begins * Fpt) + Mark;
        while (next < (again + FadeIn) * Fpt)
        {
            next += loop;
        }

        Assert.Equal(0.5f, heard.At(next), 2);
        Assert.Equal(0f, heard.At((again * Fpt) + Mark), 3);
    }

    [Fact]
    public void The_level_music_after_a_fight_sounds_where_it_would_without_the_fight()
    {
        const int Mark = 1000;
        var (_, _, end, backAt) = FoughtUntilTheEnd();
        var heard = new Heard(track => track == MusicTrack.Catacombs ? Marked(track, Mark) : PcmClip.Constant(Loop(track), 0f, 0f));
        heard.Until(600, hunted: true);
        heard.Until(end);
        heard.Until(backAt + FadeOut);

        var loop = Loop(MusicTrack.Catacombs);
        var next = (long)Mark;
        while (next < (backAt + FadeOut) * Fpt)
        {
            next += loop;
        }

        Assert.Equal(0.5f, heard.At(next), 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_new_world_right_after_a_change_of_piece_keeps_the_music_where_it_is(bool afterAFight)
    {
        var heard = new Heard(track => PcmClip.Constant(Loop(track), 0.1f, 0.1f));
        long origin;
        if (afterAFight)
        {
            var (_, _, end, backAt) = FoughtUntilTheEnd();
            heard.Until(600, hunted: true);
            heard.Until(end);
            heard.Until(backAt + FadeOut);
            origin = 0;
        }
        else
        {
            // Into the antechamber and out again: the level music begins anew, later than the plan did.
            heard.Until(2 * LevelBar, antechamber: true);
            heard.Until(heard.Run.Now + (2 * LevelBar));
            origin = heard.Plan.Segments[^1].StartTick;
            Assert.True(origin > 0);
        }

        var engine = new MusicEngine(Rate);
        engine.Begin(heard.Plan, new CoreReading(heard.Run.Now, 0f, heard.Run));
        var heardFor = engine.ContentFrame - (origin * Fpt);
        Assert.Equal(origin, heard.Adapter.OriginAt(engine.ContentTick));

        var next = new WorldMusic(Music, 0);
        engine.Rebase(
            start => heard.Adapter.Begin(next.Score, start), new CoreReading(0, 0f, next), heard.Adapter.OriginAt(engine.ContentTick), 0);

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
    public void The_combat_piece_is_the_accepted_file_and_fits_its_bars()
    {
        var piece = MusicPieces.InRun[MusicTrack.Combat];

        Assert.Equal(SoundBoard.CombatMusic, piece.File);
        Assert.Contains(SoundBoard.CombatMusic, SoundBoard.AllFiles);
        Assert.Equal("bdd15400a17e4b0c8908c2dd0724d2a2508b6a65611a978488d83b7f841760fd", Sha256(piece.File));
        Assert.Equal((120, 40, false), (piece.Bpm, piece.Bars, piece.HasCombatLayer));

        // 80 s: the file has 48 000 frames a second, the game reads it at 44 100.
        Assert.Equal(80L * 48000, Frames(piece.File));
        Assert.Equal(80L * SimulationClock.TicksPerSecond, (long)piece.Bars * piece.TicksPerBar);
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
