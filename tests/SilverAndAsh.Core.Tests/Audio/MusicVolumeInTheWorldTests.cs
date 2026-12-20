using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Game.Audio.Mixer;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Volume per piece in the world's plan (issue #1294): while the world plans the music, the screen's wish is the level music
/// all the time (<see cref="MusicDirector.Wished"/>), so the volume of the boss piece (<c>music.bossVolume</c>) can only
/// come from the plan. The test steps the world tick by tick the way the game does - plan, engine, director, mixer - and
/// listens to what comes out: a flat signal of the same level in every piece, so the level heard is the volume of the piece.
/// </summary>
public class MusicVolumeInTheWorldTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private const float Level = 0.25f;

    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly Balance Tough = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };

    [Fact]
    public void The_boss_piece_sounds_at_the_boss_volume_of_the_balancing_and_the_level_music_at_its_own()
    {
        var run = new Run(Music);
        run.Play(30);
        var level = run.Heard(29);
        run.Walk(world => world.Music.Score.Track == MusicTrack.BossFight);
        run.Play(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar + 5);

        Assert.Equal(Level * SoundBoard.MusicVolume(MusicTrack.Catacombs, Music), level, 3);
        Assert.Equal(Level * SoundBoard.MusicVolume(MusicTrack.BossFight, Music), run.Heard(run.World.Ticks - 1), 3);
        Assert.True(run.Heard(run.World.Ticks - 1) > level, "The boss music is not louder than the level music.");
    }

    [Fact]
    public void A_changed_boss_volume_changes_what_the_boss_piece_sounds_like()
    {
        var softer = Music with { BossVolume = Music.BossVolume / 2f };
        var run = new Run(softer);
        run.Walk(world => world.Music.Score.Track == MusicTrack.BossFight);
        run.Play(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar + 5);

        Assert.Equal(Level * softer.BossVolume, run.Heard(run.World.Ticks - 1), 3);
    }

    [Fact]
    public void The_change_of_piece_follows_the_cross_fade_from_one_volume_to_the_other_without_a_jump()
    {
        var run = new Run(Music);
        run.Play(30);
        var from = run.Heard(29);
        run.Walk(world => world.Music.Score.Track == MusicTrack.BossFight);
        var change = run.World.Music.Score.Clock.Start;
        var fade = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
        run.Play(fade + 5);
        var to = run.Heard(change + fade + 1);

        // The level a tick before the change is the old one, the level after the fade the new one, and in between it moves in
        // steps no bigger than the fade allows (twice the even pace, so a jump of the whole difference is far out).
        var pace = Math.Abs(to - from) / fade;
        Assert.Equal(from, run.Heard(change - 1), 3);
        for (var tick = change - 1; tick <= change + fade; tick++)
        {
            Assert.True(Math.Abs(run.Heard(tick + 1) - run.Heard(tick)) <= 2 * pace + 0.001f, $"tick {tick}: {run.Heard(tick)} -> {run.Heard(tick + 1)}");
        }

        Assert.InRange(run.Heard(change + (fade / 2)), Math.Min(from, to) + (0.25f * Math.Abs(to - from)), Math.Max(from, to) - (0.25f * Math.Abs(to - from)));
    }

    [Fact]
    public void The_older_boss_piece_after_the_fight_sounds_at_the_volume_of_its_own()
    {
        var run = new Run(Music);
        run.Walk(world => world.Music.Score.Track == MusicTrack.BossFight);
        run.Play(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar + 5);
        run.World.Gorm!.TakeDamage(run.World.Gorm.Health, []);
        run.Walk(world => world.Music.Score.Track == MusicTrack.Antechamber);
        run.Play(MusicPieces.For(MusicTrack.Antechamber)!.TicksPerBar + 5);

        Assert.Equal(Level * SoundBoard.MusicVolume(MusicTrack.Antechamber, Music), run.Heard(run.World.Ticks - 1), 3);
    }

    [Theory]
    [InlineData(MusicTrack.Catacombs)]
    [InlineData(MusicTrack.BossFight)]
    [InlineData(MusicTrack.Antechamber)]
    [InlineData(MusicTrack.Merchant)]
    public void Every_piece_of_the_plan_carries_its_volume_relative_to_the_one_the_mixer_is_wished(MusicTrack piece)
    {
        var music = Music with { BossVolume = Music.BossVolume / 2f };
        var source = new MusicSource(PcmClip.Constant(Fpt, Level, Level), null);
        var plan = MusicPlanAdapter.Translate(
            MusicTrack.Catacombs, 0, [new MusicEntry(1000, MusicChangeKind.Track, piece)], _ => source, Fpt, MusicPieces.Table, null, music);

        var expected = SoundBoard.MusicVolume(piece, music) / SoundBoard.MusicVolume(MusicTrack.Catacombs, music);
        Assert.Equal(expected, plan.Segments[^1].Gain, 4);
        Assert.Equal(1f, plan.Segments[0].Gain);
    }

    [Fact]
    public void Free_music_without_a_plan_keeps_every_piece_at_one_because_the_mixer_has_the_volume_already()
    {
        var source = new MusicSource(PcmClip.Constant(Fpt, Level, Level), null);

        var plan = MusicPlanAdapter.Translate(MusicTrack.BossFight, 0, [], _ => source, Fpt, MusicPieces.Table);

        Assert.All(plan.Segments, segment => Assert.Equal(1f, segment.Gain));
    }

    /// <summary>The world, the adapter, the engine, the director and the mixer, stepped together the way the game steps them.</summary>
    private sealed class Run
    {
        private readonly MusicPlanAdapter _adapter;
        private readonly MusicDirector _director = new();
        private readonly MusicMixer _mixer;
        private readonly List<float> _heard = [];
        private readonly float[] _block = new float[Fpt * 2];
        private bool _entered;

        public Run(MusicBalance music)
        {
            World = GormHallWorld(balance: Tough);
            _adapter = new MusicPlanAdapter(Rate, _ => new MusicSource(PcmClip.Constant(Fpt * 100_000, Level, Level), null), MusicPieces.Table) { Music = music };
            _mixer = new MusicMixer { Music = music };
            Engine = new MusicEngine(Rate);
            Engine.Begin(_adapter.Begin(World.Music.Score, World.Ticks, planned: true), Reading());
            _mixer.Step(Wish(), 0f);
            _mixer.Step(Wish(), 100f);
        }

        public GameWorld World { get; }

        public MusicEngine Engine { get; }

        /// <summary>What the stream sounds like in tick <paramref name="tick"/> (first frame, first channel), at the volume of the mixer.</summary>
        public float Heard(long tick) => _heard[(int)tick];

        public void Play(int count)
        {
            for (var i = 0; i < count; i++)
            {
                PlayTick(Input());
            }
        }

        public void Walk(Func<GameWorld, bool> done)
        {
            for (var i = 0; i < 60 * SimulationClock.TicksPerSecond; i++)
            {
                if (done(World))
                {
                    return;
                }

                PlayTick(Input());
            }

            Assert.Fail("The world never came there.");
        }

        private MusicWish Wish() => _director.Wished(new MusicWish(MusicTrack.Catacombs, false), plans: true);

        private PlayerInput Input()
        {
            if (!_entered)
            {
                _entered = true;
                return PlayerInput.None with { Interact = true };
            }

            return World.Rooms[1].IsSealed || World.Music.Score.Track == MusicTrack.BossFight
                ? PlayerInput.None
                : PlayerInput.None with { Move = new Vector2(0f, 1f) };
        }

        private void PlayTick(PlayerInput input)
        {
            Engine.Follow(Reading());
            if (_adapter.Step(World.Ticks, World.Music.Score) is { } changed)
            {
                Engine.Plan(changed);
            }

            var mix = _mixer.Step(Wish(), 1f / SimulationClock.TicksPerSecond);
            Engine.Fill(_block, Fpt, 0);
            _heard.Add(_block[0] * mix.Volume);
            World.Tick(input);
        }

        private CoreReading Reading() => new(World.Ticks, 0f, this);
    }
}
