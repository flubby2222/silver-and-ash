using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// What happens to the one music stream when the game changes between a run (the world's plan) and the free music
/// (title screen, end screen, menu) - issue #1205. The real <see cref="MusicMixer"/> fades at 60 frames a second, the
/// director decides, and the test records what the sound player would do. The rule: the piece that is playing fades out
/// where it is; the stream starts anew only when the mixer begins the next track - once.
/// </summary>
public class MusicDirectorTests
{
    private const float Frame = 1f / 60f;
    private static readonly int FadeOutFrames = (int)MathF.Ceiling(SoundBoard.MusicFadeOutSeconds * 60f);
    private static readonly int FadeInFrames = (int)MathF.Ceiling(SoundBoard.MusicFadeInSeconds * 60f);

    [Fact]
    public void From_the_title_screen_into_a_run_the_title_fades_out_where_it_is_and_the_run_starts_once_after_it()
    {
        var rig = new Rig();
        rig.Play(MusicTrack.Title, FadeInFrames + 20);
        var switched = rig.Frames;

        rig.Run(MusicTrack.Catacombs, FadeOutFrames + FadeInFrames);

        Assert.Equal(
            [(MusicTrack.Title, false), (MusicTrack.Catacombs, true)],
            rig.Starts.Select(start => (start.Track, start.Planned)));
        Assert.True(rig.Starts[1].Frame >= switched + FadeOutFrames - 1, "the title must fade out before the run starts");
    }

    [Theory]
    [InlineData(MusicTrack.Catacombs)]
    [InlineData(MusicTrack.BossFight)]
    public void From_a_run_to_the_end_screen_the_piece_fades_out_where_it_is_and_the_stream_stops_without_a_restart(MusicTrack piece)
    {
        var rig = new Rig();
        rig.Run(piece, FadeInFrames + 20);
        var died = rig.Frames;

        rig.Play(MusicTrack.None, FadeOutFrames + 60);

        Assert.Equal(
            [(piece, true), (MusicTrack.None, false)],
            rig.Starts.Select(start => (start.Track, start.Planned)));
        Assert.True(rig.Starts[1].Frame >= died + FadeOutFrames - 1, "the piece must have faded out before the stream stops");
    }

    [Fact]
    public void From_a_run_to_the_title_screen_through_the_menu_the_held_piece_fades_out_where_it_is_and_the_title_starts_once()
    {
        var rig = new Rig();
        rig.Run(MusicTrack.Catacombs, FadeInFrames + 20);
        rig.Run(MusicTrack.Catacombs, 30, paused: true);
        var left = rig.Frames;

        rig.Play(MusicTrack.Title, FadeOutFrames + FadeInFrames);

        Assert.Equal(
            [(MusicTrack.Catacombs, true), (MusicTrack.Title, false)],
            rig.Starts.Select(start => (start.Track, start.Planned)));
        Assert.True(rig.Starts[1].Frame >= left + FadeOutFrames - 1, "the piece must fade out before the title starts");
    }

    [Fact]
    public void A_new_world_that_is_in_another_part_than_the_old_one_lets_the_old_piece_fade_out_and_starts_its_own_from_silence()
    {
        var rig = new Rig();
        rig.Run(MusicTrack.BossFight, FadeInFrames + 20);
        rig.Play(MusicTrack.None, 30);

        rig.Heard = MusicTrack.BossFight;
        rig.NewWorld();
        rig.Run(MusicTrack.Catacombs, FadeOutFrames + FadeInFrames);

        Assert.Equal(
            [(MusicTrack.BossFight, true), (MusicTrack.None, false), (MusicTrack.Catacombs, true)],
            rig.Starts.Select(start => (start.Track, start.Planned)));
        Assert.All(rig.Starts.Skip(1), start => Assert.Equal(0f, start.Volume));
        Assert.Equal(0, rig.Rebases);
    }

    [Fact]
    public void The_title_that_fades_out_into_a_run_does_not_follow_the_clock_of_the_new_world_until_the_run_starts()
    {
        var rig = new Rig();
        rig.Play(MusicTrack.Title, FadeInFrames + 20);
        var switched = rig.Frames;

        rig.Run(MusicTrack.Catacombs, FadeOutFrames + FadeInFrames);

        var started = rig.Starts[1].Frame;
        Assert.All(rig.Follows.Where(f => f.Frame >= switched && f.Frame < started), f => Assert.False(f.Follow));
        Assert.All(rig.Follows.Where(f => f.Frame > started), f => Assert.True(f.Follow));
    }

    [Fact]
    public void A_piece_without_a_file_is_started_but_nothing_else_is_done_with_it()
    {
        var rig = new Rig();
        rig.Missing.Add(MusicTrack.Catacombs);

        rig.Run(MusicTrack.Catacombs, 60);
        rig.Run(MusicTrack.Catacombs, 30, paused: true);

        Assert.Single(rig.Starts);
        Assert.Equal(MusicTrack.Catacombs, rig.Starts[0].Track);
        Assert.Equal(90, rig.Silents);
        Assert.Empty(rig.Pauses);
        Assert.Equal(0, rig.Rebases);
        Assert.All(rig.Follows, f => Assert.False(f.Follow));
    }

    [Fact]
    public void A_change_of_piece_inside_a_run_is_not_a_start_of_the_stream()
    {
        var rig = new Rig();
        rig.Run(MusicTrack.Catacombs, FadeInFrames + 20);

        rig.Run(MusicTrack.BossFight, FadeOutFrames + FadeInFrames);

        Assert.Single(rig.Starts);
        Assert.Equal(MusicTrack.Catacombs, rig.Starts[0].Track);
    }

    [Fact]
    public void The_menu_in_a_run_holds_the_stream_and_releases_it_without_a_restart()
    {
        var rig = new Rig();
        rig.Run(MusicTrack.Catacombs, FadeInFrames + 20);

        rig.Run(MusicTrack.Catacombs, 40, paused: true);
        rig.Run(MusicTrack.Catacombs, 40);

        Assert.Single(rig.Starts);
        Assert.Equal([true, false], rig.Pauses);
    }

    [Fact]
    public void A_second_run_under_the_same_piece_goes_on_with_a_rebase_while_the_piece_is_still_fading_out()
    {
        var rig = new Rig();
        rig.Run(MusicTrack.Catacombs, FadeInFrames + 20);
        rig.Play(MusicTrack.None, 30);

        rig.Heard = MusicTrack.Catacombs;
        rig.NewWorld();
        rig.Run(MusicTrack.Catacombs, 60);

        Assert.Single(rig.Starts);
        Assert.Equal(1, rig.Rebases);
    }

    [Fact]
    public void A_second_run_after_the_piece_has_faded_out_starts_the_piece_again_once()
    {
        var rig = new Rig();
        rig.Run(MusicTrack.Catacombs, FadeInFrames + 20);
        rig.Play(MusicTrack.None, FadeOutFrames + 30);

        rig.NewWorld();
        rig.Run(MusicTrack.Catacombs, 60);

        Assert.Equal(
            [(MusicTrack.Catacombs, true), (MusicTrack.None, false), (MusicTrack.Catacombs, true)],
            rig.Starts.Select(start => (start.Track, start.Planned)));
        Assert.Equal(0, rig.Rebases);
    }

    /// <summary>The real mixer and the director, one drawn frame at a time; records what the sound player would do.</summary>
    private sealed class Rig
    {
        private readonly MusicMixer mixer = new();
        private readonly MusicDirector director = new();
        private object run = new();

        public int Frames { get; private set; }

        public List<(int Frame, MusicTrack Track, bool Planned, float Volume)> Starts { get; } = [];

        public List<(int Frame, bool Follow)> Follows { get; } = [];

        /// <summary>Frames in which the director found no piece (or no file) to act on.</summary>
        public int Silents { get; private set; }

        /// <summary>The pieces that have no file.</summary>
        public HashSet<MusicTrack> Missing { get; } = [];

        public List<bool> Pauses { get; } = [];

        public int Rebases { get; private set; }

        /// <summary>The piece the stream plays when a new world takes over.</summary>
        public MusicTrack Heard { get; set; } = MusicTrack.Catacombs;

        /// <summary>The level begins again: a new world, so a new run.</summary>
        public void NewWorld() => run = new object();

        /// <summary>Free music (title screen, end screen) for <paramref name="frames"/> frames.</summary>
        public void Play(MusicTrack wish, int frames) => Step(new MusicWish(wish, false), null, null, frames);

        /// <summary>A run of one world: <paramref name="piece"/> is the piece its score is in.</summary>
        public void Run(MusicTrack piece, int frames, bool paused = false)
        {
            var score = MusicPlanAdapter.Idle(piece, 0);
            Step(new MusicWish(piece, paused), score, new CoreReading(0, 0f, run), frames);
        }

        private void Step(MusicWish wish, MusicScore? score, CoreReading? clock, int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                var plan = MusicDirector.Plans(wish, score is not null);
                var mix = mixer.Step(director.Wished(wish, plan), Frame);
                var direction = director.Step(mix, plan ? score : null, clock, () => Heard, track => !Missing.Contains(track));
                if (direction.Start)
                {
                    Starts.Add((Frames, direction.Track, direction.Planned, mix.Volume));
                }

                Follows.Add((Frames, direction.Follow));
                if (direction.Silent)
                {
                    Silents++;
                }

                if (direction.Pause is { } hold)
                {
                    Pauses.Add(hold);
                }

                if (direction.Rebase)
                {
                    Rebases++;
                }

                Frames++;
            }
        }
    }
}
