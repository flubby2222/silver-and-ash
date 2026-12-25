using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Game.Audio.Mixer;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The mixer plays what the world's music plans (issue #1205 with #1207): the adapter reads <c>GameWorld.Music</c>
/// every tick the way the game does, the engine renders one tick of frames per world tick, and the test listens to
/// the stream that comes out. A hall with Gorm, the player walking in, <see cref="Balance.Default"/> with a player
/// Gorm cannot kill. Each piece is a flat signal of its own, so the test hears where one piece or section ends.
/// </summary>
public class MusicInTheWorldTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private const float Level = 0.25f;
    private const float Phase1 = 0.5f;
    private const float Riser = 0.7f;
    private const float Drop = 0.9f;

    private static readonly Balance Tough = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
    };

    [Fact]
    public void The_level_music_is_faded_into_the_boss_piece_over_a_bar_without_stopping_the_stream()
    {
        var run = new Run();
        run.Walk(RunPartIsBoss);
        var change = run.World.Music.Score.Clock.Start;
        var fade = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
        run.Play(fade + 5);

        // The plan was there V ticks ahead; the new piece starts on its tick and takes a bar of the old one to arrive.
        Assert.Equal(0, run.Engine.Jumps);
        Assert.Equal(Level, run.Heard(change, 0), 2);
        var halfway = run.Heard(change + (fade / 2), 0);
        Assert.InRange(halfway, Level + 0.1f, Phase1 - 0.1f);
        Assert.Equal(Phase1, run.Heard(change + fade + 1, 0), 2);
        Assert.Contains(run.Plans, plan => plan.Segments.Any(segment => segment.CrossFadeTicks == fade));
    }

    [Fact]
    public void Gorms_phase_change_reaches_the_stream_on_the_frame_of_the_drop()
    {
        var run = new Run();
        run.Walk(RunPartIsBoss);
        run.Play(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar + 5);
        var gorm = run.World.Gorm!;
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Music.TensionHealth), []);
        run.Walk(world => world.Music.PhaseChangeTick is not null);
        var p = run.World.Music.PhaseChangeTick!.Value;
        Assert.False(gorm.IsInPhase2);
        run.Walk(_ => gorm.IsInPhase2);

        // Gorm begins his phase 2 on P, and the stream changes to the drop on the first frame of P - not a tick before.
        Assert.Equal(p, run.World.Ticks);
        run.Play(2);
        Assert.Equal(Riser, run.HeardFrame((p * Fpt) - 1), 2);
        Assert.Equal(Drop, run.HeardFrame(p * Fpt), 2);
        Assert.Equal(0, run.Engine.Jumps);
    }

    [Fact]
    public void The_riser_runs_once_all_its_bars_right_into_the_drop()
    {
        // Issue #1226: the riser begins on a bar of phase 1 and the drop follows it after its 8 bars (16 s).
        var run = new Run();
        run.Walk(RunPartIsBoss);
        run.Play(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar + 5);
        var gorm = run.World.Gorm!;
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Music.TensionHealth), []);
        run.Walk(world => world.Music.PhaseChangeTick is not null);
        var p = run.World.Music.PhaseChangeTick!.Value;
        run.Walk(_ => gorm.IsInPhase2);
        run.Play(2);

        var boss = MusicPieces.InRun[MusicTrack.BossFight];
        var riser = p - (boss.Section(BossSections.Riser).Bars * boss.TicksPerBar);
        Assert.Equal(16 * SimulationClock.TicksPerSecond, p - riser);
        Assert.Equal(0, (riser - run.World.Music.Score.Clock.Start) % boss.TicksPerBar);
        Assert.Equal(Phase1, run.HeardFrame((riser * Fpt) - 1), 2);
        Assert.Equal(Riser, run.HeardFrame(riser * Fpt), 2);
        Assert.All(Enumerable.Range(0, (int)(p - riser)), tick => Assert.Equal(Riser, run.Heard(riser + tick, 0), 2));
    }

    // ---- issue #1226: which bar of the file the stream plays, bar by bar -----------------------------------------

    [Fact]
    public void The_boss_piece_reaches_the_mixer_as_phase_1_once_and_its_loop_from_bar_3()
    {
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        var start = run.World.Music.Score.Clock.Start;
        run.Play((16 * BossBar) + 5);

        var bar = BossBar * Fpt;
        var boss = run.Plans[^1].Segments.Where(segment => segment.StartTick >= start).ToArray();
        Assert.Equal(
            [(start, 0, 8 * bar, false), (start + (8 * BossBar), 2 * bar, 6 * bar, true)],
            boss.Select(segment => (segment.StartTick, segment.FirstFrame, segment.Frames, segment.Loops)).ToArray());
        Assert.Equal(0, run.Engine.Jumps);
    }

    [Fact]
    public void Over_minutes_phase_1_plays_only_bars_1_to_8_and_the_riser_plays_once_right_before_the_drop()
    {
        // Issue #1591: the riser with its choir (bars 9-16) is only the way into phase 2.
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        var start = run.World.Music.Score.Clock.Start;
        run.Play(90 * BossBar);
        var gorm = run.World.Gorm!;
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Music.TensionHealth), []);
        run.Walk(world => world.Music.PhaseChangeTick is not null);
        var drop = run.World.Music.PhaseChangeTick!.Value;
        var riser = drop - RiserTicks;
        run.Walk(_ => gorm.IsInPhase2);
        run.Play((17 * BossBar) + 5);

        Assert.True(riser - start >= 90 * BossBar, "the riser came before the minutes were over");
        var heard = new List<(long Tick, int Bar)>();
        for (var tick = start + (FadedBossBars * BossBar); tick < drop + (17 * BossBar); tick++)
        {
            heard.Add((tick, run.HeardBar(tick)));
        }

        Assert.All(heard.Where(h => h.Tick < riser), h => Assert.InRange(h.Bar, 1, 8));
        Assert.All(heard.Where(h => h.Tick >= drop), h => Assert.InRange(h.Bar, 17, 34));
        Assert.Equal(
            Enumerable.Range(0, RiserTicks).Select(i => 9 + (i / BossBar)).ToArray(),
            heard.Where(h => h.Tick >= riser && h.Tick < drop).Select(h => h.Bar).ToArray());
        Assert.Equal(17, run.HeardBar(drop));
    }

    [Fact]
    public void Phase_1_plays_its_eight_bars_once_and_then_loops_from_bar_3()
    {
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        var start = run.World.Music.Score.Clock.Start;
        run.Play((16 * BossBar) + 5);

        // While the cross-fade from the level music runs (one bar of it, FadedBossBars bars of the boss piece) both
        // pieces sound mixed and no bar number can be heard; from there on: bars in order up to 8, then 3-8, 3-8 again,
        // never bar 9 without the threshold. The segments of the fade bars are checked in the test above.
        Assert.Equal(2, FadedBossBars);
        for (var k = FadedBossBars; k < 16; k++)
        {
            var expected = k < 8 ? k + 1 : 3 + ((k - 8) % 6);
            for (var tick = 0; tick < BossBar; tick++)
            {
                Assert.Equal(expected, run.HeardBar(start + (k * BossBar) + tick));
            }
        }
    }

    [Fact]
    public void Through_riser_drop_and_phase_2_the_stream_plays_every_bar_of_the_file_in_order()
    {
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        run.Play(BossBar + 5);
        var gorm = run.World.Gorm!;
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Music.TensionHealth), []);
        run.Walk(world => world.Music.PhaseChangeTick is not null);
        var p = run.World.Music.PhaseChangeTick!.Value;
        var riser = p - RiserTicks;
        run.Walk(_ => gorm.IsInPhase2);
        Assert.Equal(p, run.World.Ticks);
        run.Play((17 * BossBar) + 5);

        Assert.InRange(run.HeardBar(riser - 1), 1, 8);
        for (var k = 0; k < 24; k++)
        {
            // Bars 9-16 (riser), 17-24 (drop), 25-32 (phase 2), and phase 2 again from bar 25.
            var expected = 9 + k;
            Assert.All(Enumerable.Range(0, BossBar), tick => Assert.Equal(expected, run.HeardBar(riser + (k * BossBar) + tick)));
        }

        Assert.Equal(25, run.HeardBar(riser + (24 * BossBar)));
        Assert.Equal(25, run.HeardBar(p + (16 * BossBar)));
    }

    [Fact]
    public void Gorm_falling_in_the_riser_plays_no_drop_the_outro_follows_and_after_it_the_older_boss_piece_in_the_boss_room()
    {
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        run.Play(BossBar + 5);
        var gorm = run.World.Gorm!;
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Music.TensionHealth), []);
        run.Walk(world => world.Music.Score.Section == BossSections.Riser);
        var riser = run.World.Ticks;
        run.Play((2 * BossBar) + 7);

        gorm.TakeDamage(gorm.Health, []);
        var fall = run.World.Ticks;
        run.Walk(world => world.Music.Score.Section == BossSections.Outro);
        var outro = run.World.Ticks;
        Assert.InRange(outro - fall, V, V + BossBar);
        run.Play((4 * BossBar) + 5);

        Assert.All(Enumerable.Range(0, (int)(outro - riser)), tick => Assert.Equal(9 + (tick / BossBar), run.HeardBar(riser + tick)));
        Assert.Equal(33, run.HeardBar(outro));
        Assert.Equal(34, run.HeardBar(outro + BossBar));
        // Issue #1254: the older boss piece (level 0.75, "bar 48") follows the outro, faded in over one bar of the outro's piece.
        Assert.Equal(48, run.HeardBar(outro + (4 * BossBar)));
        Assert.False(gorm.IsInPhase2);
        Assert.Equal(MusicTrack.Antechamber, run.World.Music.Score.Track);
    }

    [Fact]
    public void Gorm_falling_in_the_drop_brings_the_outro_V_after_his_fall()
    {
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        run.Play(BossBar + 5);
        var gorm = run.World.Gorm!;
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Music.TensionHealth), []);
        run.Walk(_ => gorm.IsInPhase2);
        var p = run.World.Ticks;
        run.Play(BossBar + 30);

        gorm.TakeDamage(gorm.Health, []);
        var fall = run.World.Ticks;
        run.Walk(world => world.Music.Score.Section == BossSections.Outro);
        var outro = run.World.Ticks;
        Assert.InRange(outro - fall, V, V + BossBar);
        run.Play((2 * BossBar) + 5);

        Assert.All(Enumerable.Range(0, (int)(outro - p)), tick => Assert.Equal(17 + (tick / BossBar), run.HeardBar(p + tick)));
        Assert.Equal(33, run.HeardBar(outro));
        Assert.Equal(34, run.HeardBar(outro + BossBar));
    }

    [Fact]
    public void One_blow_from_above_the_threshold_to_his_death_plays_no_riser_only_the_outro()
    {
        var run = new Run(barByBar: true);
        run.Walk(RunPartIsBoss);
        var start = run.World.Music.Score.Clock.Start;
        run.Play(BossBar + 5);
        var gorm = run.World.Gorm!;

        gorm.TakeDamage(gorm.Health, []);
        run.Walk(world => world.Music.Score.Section == BossSections.Outro);
        var outro = run.World.Ticks;
        run.Play((2 * BossBar) + 5);

        // From the end of the cross-fade (FadedBossBars = 2 bars, both pieces mixed) up to the outro only phase 1 and
        // its loop (bars 3-8) sound - no riser bar 9 or later.
        var faded = FadedBossBars * BossBar;
        Assert.All(Enumerable.Range(0, (int)(outro - start - faded)), tick => Assert.InRange(run.HeardBar(start + faded + tick), 3, 8));
        Assert.Equal(33, run.HeardBar(outro));
        Assert.Equal(34, run.HeardBar(outro + BossBar));
        Assert.Null(run.World.Music.PhaseChangeTick);
    }

    private static readonly int BossBar = MusicPieces.BossR43.TicksPerBar;

    private static readonly int V = Balance.Default.Music.LeadTicks;

    // The bars of the boss piece the cross-fade from the level music (one bar of it) still covers.
    private static readonly int FadedBossBars = (MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar + BossBar - 1) / BossBar;

    private static readonly int RiserTicks = MusicPieces.BossR43.Section(BossSections.Riser).Bars * BossBar;

    private static bool RunPartIsBoss(GameWorld world) => world.Music.Score.Track == MusicTrack.BossFight;

    /// <summary>The world, the adapter and the engine, stepped together the way the game steps them.</summary>
    private sealed class Run
    {
        private readonly MusicPlanAdapter _adapter;
        private readonly List<float[]> _ticks = [];
        private readonly float[] _block = new float[Fpt * 2];
        private readonly bool _barByBar;
        private bool _entered;

        /// <summary>
        /// A run; with <paramref name="barByBar"/> every bar of the boss file sounds at a level of its own (bar n at
        /// n / 64), so <see cref="HeardBar"/> tells which bar of the file plays.
        /// </summary>
        public Run(bool barByBar = false)
        {
            _barByBar = barByBar;
            World = GormHallWorld(balance: Tough);
            _adapter = new MusicPlanAdapter(Rate, Source, MusicPieces.Table);
            Engine = new MusicEngine(Rate);
            Assert.Equal(0, World.Ticks);
            Engine.Begin(_adapter.Begin(World.Music.Score, World.Ticks), Reading());
        }

        public GameWorld World { get; }

        public MusicEngine Engine { get; }

        public List<MixPlan> Plans { get; } = [];

        /// <summary>What the stream sounds like on the first channel in tick <paramref name="tick"/> (it must be a tick that was played).</summary>
        public float Heard(long tick, int offset) => _ticks[(int)tick][offset * 2];

        /// <summary>Plays <paramref name="count"/> more ticks.</summary>
        public void Play(int count)
        {
            for (var i = 0; i < count; i++)
            {
                PlayTick(Input());
            }
        }

        public float HeardFrame(long frame) => _ticks[(int)(frame / Fpt)][(int)(frame % Fpt) * 2];

        /// <summary>The bar of the boss file the stream plays at the start of tick <paramref name="tick"/>; 0 for silence.</summary>
        public int HeardBar(long tick) => (int)MathF.Round(Heard(tick, 0) * 64f);

        /// <summary>Plays tick after tick until <paramref name="done"/> holds after a tick (at most 30 seconds); the hall is entered first.</summary>
        public void Walk(Func<GameWorld, bool> done)
        {
            for (var i = 0; i < 30 * SimulationClock.TicksPerSecond; i++)
            {
                if (done(World))
                {
                    return;
                }

                PlayTick(Input());
            }

            Assert.Fail("The world never came there.");
        }

        private PlayerInput Input()
        {
            if (!_entered)
            {
                _entered = true;
                return PlayerInput.None with { Interact = true };
            }

            return World.Rooms[1].IsSealed ? PlayerInput.None : PlayerInput.None with { Move = new Vector2(0f, 1f) };
        }

        private void PlayTick(PlayerInput input)
        {
            // The frame of the game: Core's clock, the plan of the world's music, a tick of music out of the engine; then the world ticks.
            Engine.Follow(Reading());
            if (_adapter.Step(World.Ticks, World.Music.Score) is { } changed)
            {
                Engine.Plan(changed);
                Plans.Add(changed);
            }

            Engine.Fill(_block, Fpt, 0);
            _ticks.Add([.. _block]);
            World.Tick(input);
        }

        private CoreReading Reading() => new(World.Ticks, 0f, this);

        private MusicSource? Source(MusicTrack track) => track switch
        {
            MusicTrack.Catacombs => new MusicSource(PcmClip.Constant(Fpt * MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar * 8, Level, Level), null),
            MusicTrack.BossFight => new MusicSource(_barByBar ? BarByBarClip() : BossClip(), null),
            MusicTrack.Antechamber => new MusicSource(PcmClip.Constant(Fpt * MusicPieces.For(MusicTrack.Antechamber)!.TicksPerBar * 16, 0.75f, 0.75f), null),
            _ => null,
        };

        // Every bar n of the file at the level n / 64.
        private static PcmClip BarByBarClip()
        {
            var piece = MusicPieces.BossR43;
            var bar = piece.TicksPerBar * Fpt;
            var clip = PcmClip.Constant(piece.Bars * bar, 0f, 0f);
            var levels = Enumerable.Range(0, piece.Bars + 1).Select(n => PcmClip.Constant(1, n / 64f, n / 64f).Samples[0]).ToArray();
            for (var i = 0; i < clip.Samples.Length; i++)
            {
                clip.Samples[i] = levels[(i / 2 / bar) + 1];
            }

            return clip;
        }

        // Bars 1-8 of the file (phase 1) one level, bars 9-16 (the riser) another, from bar 17 on (the drop, phase 2,
        // outro) a third.
        private static PcmClip BossClip()
        {
            var piece = MusicPieces.BossR43;
            var bar = piece.TicksPerBar * Fpt;
            var clip = PcmClip.Constant(piece.Bars * bar, Phase1, Phase1);
            var riser = PcmClip.Constant(1, Riser, Riser).Samples[0];
            var high = PcmClip.Constant(1, Drop, Drop).Samples[0];
            for (var i = 8 * bar * 2; i < clip.Samples.Length; i++)
            {
                clip.Samples[i] = i < 16 * bar * 2 ? riser : high;
            }

            return clip;
        }
    }
}
