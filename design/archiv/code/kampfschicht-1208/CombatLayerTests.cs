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
/// The combat layer in the game (issue #1208, „Nachtwache“): the world says when a fight goes on, the conductor plans the
/// fades on the bar lines, the mixer plays the layer on the catacombs. Stepped tick by tick.
/// </summary>
public class CombatLayerTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int After = Music.CombatAfterTicks;
    private static readonly int Bar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;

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

    [Fact]
    public void The_fight_begins_in_the_tick_an_enemy_notices_a_player_and_the_layer_on_the_next_bar()
    {
        var world = Hunting();

        world.Tick(PlayerInput.None);

        Assert.Single(world.Events.OfType<GhoulNoticed>());
        Assert.True(world.Music.Fighting);
        Assert.Contains(new MusicEntry(Bar, MusicChangeKind.CombatLayerIn), world.Music.Score.Plan);
        RunTicks(world, PlayerInput.None, Bar - 2);
        Assert.Equal(0f, world.Music.Score.CombatLayer);
        world.Tick(PlayerInput.None);
        Assert.Equal(1f, world.Music.Score.CombatLayer);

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
        Assert.Equal(1f, world.Music.Score.CombatLayer);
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

        // The layer goes out on the first bar line at least V ahead of the end of the fight.
        var end = world.Ticks;
        var out_ = Assert.Single(world.Music.Score.Plan, entry => entry.Kind == MusicChangeKind.CombatLayerOut);
        Assert.Equal((end + V + Bar - 1) / Bar * Bar, out_.Tick);
    }

    [Fact]
    public void The_balance_file_keeps_the_after_time_at_six_seconds()
    {
        var file = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Equal(6 * SimulationClock.TicksPerSecond, file.Balance.Music.CombatAfterTicks);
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
    public void A_kill_right_after_the_notice_fades_the_layer_in_and_out_once()
    {
        var world = Hunting();
        world.Tick(PlayerInput.None);
        KillEverything(world);

        var changes = new List<float>();
        for (var i = 0; i < 6 * Bar; i++)
        {
            var before = world.Music.Score.CombatLayer;
            world.Tick(PlayerInput.None);
            if (world.Music.Score.CombatLayer != before)
            {
                changes.Add(world.Music.Score.CombatLayer);
            }
        }

        Assert.Equal([1f, 0f], changes);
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
    public void The_boss_fight_plays_without_the_layer_and_the_level_music_returns_without_it_after_the_win()
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.True(world.Music.Fighting);

        for (var tick = 0; tick < 4 * Bar; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(MusicTrack.BossFight, world.Music.Score.Track);
        Assert.Equal(0f, world.Music.Score.CombatLayer);
        Assert.DoesNotContain(world.Music.Score.Plan, entry => entry.Kind == MusicChangeKind.CombatLayerIn);

        KillEverything(world);
        RunTicks(world, PlayerInput.None, After + Bar);
        Assert.True(world.Gorm!.IsDead);
        Assert.False(world.Music.Fighting);
        Assert.Equal(0f, world.Music.Score.CombatLayer);
    }

    // ---- the mixer -------------------------------------------------------------------------------------------

    private static MusicSource Catacombs()
    {
        var loop = 16 * Bar * Fpt;
        return new MusicSource(PcmClip.Constant(loop, 0.1f, 0.1f), PcmClip.Constant(loop, 0.2f, 0.2f));
    }

    private static void Play(MusicEngine engine, int ticks)
    {
        var block = new float[Fpt * 2];
        for (var i = 0; i < ticks; i++)
        {
            engine.Fill(block, Fpt, 0);
        }
    }

    // A stream that has played the catacombs with the layer for a while, somewhere in the middle of a bar.
    private static (MusicEngine Engine, MusicPlanAdapter Adapter) InAFight()
    {
        var source = Catacombs();
        var adapter = new MusicPlanAdapter(Rate, _ => source);
        var engine = new MusicEngine(Rate);
        var world = new WorldMusic(Music, 0);
        engine.Begin(adapter.Begin(world.Score, 0), null);
        world.Step(1, null, [], anEnemyIsAfterAPlayer: true);
        engine.Plan(adapter.Step(1, world.Score)!);
        Play(engine, (2 * Bar) + 100);
        Assert.Equal(1f, engine.LayerLevel);
        return (engine, adapter);
    }

    [Fact]
    public void A_restart_in_a_fight_fades_the_layer_out_instead_of_breaking_it_off()
    {
        var (engine, adapter) = InAFight();
        var next = new WorldMusic(Music, 0);
        var carry = new LayerCarry(0, engine.LayerLevel);

        engine.Rebase(start => adapter.Begin(next.Score, start, false, carry), new CoreReading(0, 0f, next), adapter.StartTick, 0);

        var fade = SimulationClock.SecondsToTicks(SoundBoard.MusicFadeOutSeconds);
        Assert.InRange(engine.LayerLevel, 0.98f, 1f);
        engine.Follow(null);
        Play(engine, fade / 2);
        Assert.InRange(engine.LayerLevel, 0.45f, 0.55f);
        Play(engine, (fade / 2) + 2);
        Assert.Equal(0f, engine.LayerLevel);
    }

    [Fact]
    public void After_a_restart_the_layer_still_comes_in_on_a_bar_line_of_the_music()
    {
        var (engine, adapter) = InAFight();
        var next = new WorldMusic(Music, 0);
        engine.Rebase(start => adapter.Begin(next.Score, start), new CoreReading(0, 0f, next), adapter.StartTick, 0);
        Assert.NotEqual(0, adapter.StartTick % Bar);

        next.Step(5, null, [], anEnemyIsAfterAPlayer: true);
        var plan = adapter.Step(5, next.Score)!;

        var ramp = Assert.Single(plan.Segments[0].Ramps!);
        Assert.Equal(0, (ramp.Tick - adapter.StartTick) % Bar);
        Assert.InRange(ramp.Tick, Bar, (2 * Bar) - 1);
    }

    [Fact]
    public void The_layer_comes_in_on_a_bar_line_and_stays_in_step_after_many_loops()
    {
        var loopTicks = 16 * Bar;
        var basis = new short[loopTicks * Fpt * 2];
        var layer = new short[loopTicks * Fpt * 2];
        const int Mark = 1000;
        layer[Mark * 2] = 16384;
        var source = new MusicSource(new PcmClip(basis), new PcmClip(layer));
        var adapter = new MusicPlanAdapter(Rate, _ => source);
        var world = new WorldMusic(Music, 0);
        adapter.Begin(world.Score, 0);
        var noticed = (3 * loopTicks) + 100;
        for (var tick = 1; tick < noticed; tick++)
        {
            world.Step(tick, null, []);
        }

        world.Step(noticed, null, [], anEnemyIsAfterAPlayer: true);
        var plan = adapter.Step(noticed, world.Score)!;

        var segment = plan.Segments[0];
        var ramp = Assert.Single(segment.Ramps!);
        Assert.Equal(new LayerRamp((3 * loopTicks) + Bar, 1f, Bar), ramp);

        // Five loops later the layer's mark sounds on the same frame of the loop as in the file.
        var block = new float[2 * 2];
        MixRenderer.Add(plan, Fpt, (8L * loopTicks * Fpt) + Mark, 2, block, 0, 1f, 1f);
        Assert.Equal(0.5f, block[0], 3);
        Assert.Equal(0f, block[2], 3);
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
    public void The_combat_layer_is_the_accepted_file_and_as_long_as_the_catacombs()
    {
        Assert.Equal(SoundBoard.CombatMusic, SoundBoard.CombatLayerFile(MusicTrack.Catacombs));
        Assert.Contains(SoundBoard.CombatMusic, SoundBoard.AllFiles);
        Assert.Equal("8c6a53417d3c4eb808547f229eba8b83064cac4ba5a024cdb7bc50b4723864d8", Sha256(SoundBoard.CombatMusic));
        Assert.Equal(64L * Rate, Frames(SoundBoard.CombatMusic));
        Assert.Equal(Frames(SoundBoard.CombatMusic), Frames(SoundBoard.CatacombsMusic));
    }

    [Theory]
    [InlineData(MusicTrack.Title)]
    [InlineData(MusicTrack.Catacombs)]
    [InlineData(MusicTrack.BossFight)]
    [InlineData(MusicTrack.Antechamber)]
    [InlineData(MusicTrack.Merchant)]
    public void Exactly_the_pieces_the_table_gives_a_combat_layer_have_a_layer_file(MusicTrack track) =>
        Assert.Equal(MusicPieces.InRun[track].HasCombatLayer, SoundBoard.CombatLayerFile(track) is not null);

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
