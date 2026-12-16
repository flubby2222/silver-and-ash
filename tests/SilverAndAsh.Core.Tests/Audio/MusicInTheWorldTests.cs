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
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Gorm.Phase2Health), []);
        run.Walk(world => world.Music.PhaseChangeTick is not null);
        var p = run.World.Music.PhaseChangeTick!.Value;
        Assert.False(gorm.IsInPhase2);
        run.Walk(_ => gorm.IsInPhase2);

        // Gorm begins his phase 2 on P, and the stream changes to the drop on the first frame of P - not a tick before.
        Assert.Equal(p, run.World.Ticks);
        run.Play(2);
        Assert.Equal(Phase1, run.HeardFrame((p * Fpt) - 1), 2);
        Assert.Equal(Drop, run.HeardFrame(p * Fpt), 2);
        Assert.Equal(0, run.Engine.Jumps);
    }

    private static bool RunPartIsBoss(GameWorld world) => world.Music.Score.Track == MusicTrack.BossFight;

    /// <summary>The world, the adapter and the engine, stepped together the way the game steps them.</summary>
    private sealed class Run
    {
        private readonly MusicPlanAdapter _adapter;
        private readonly List<float[]> _ticks = [];
        private readonly float[] _block = new float[Fpt * 2];
        private bool _entered;

        public Run()
        {
            World = GormHallWorld(balance: Tough);
            _adapter = new MusicPlanAdapter(Rate, Source);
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

        private static MusicSource? Source(MusicTrack track) => track switch
        {
            MusicTrack.Catacombs => new MusicSource(PcmClip.Constant(Fpt * MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar * 8, Level, Level), null),
            MusicTrack.BossFight => new MusicSource(BossClip(), null),
            _ => null,
        };

        // Bars 1-16 of the file (phase 1, entry...) one level, from bar 17 on (the drop, phase 2, outro) another.
        private static PcmClip BossClip()
        {
            var piece = MusicPieces.BossR43;
            var frames = piece.Bars * piece.TicksPerBar * Fpt;
            var drop = 16 * piece.TicksPerBar * Fpt;
            var clip = PcmClip.Constant(frames, Phase1, Phase1);
            var high = PcmClip.Constant(1, Drop, Drop).Samples[0];
            for (var i = drop * 2; i < clip.Samples.Length; i++)
            {
                clip.Samples[i] = high;
            }

            return clip;
        }
    }
}
