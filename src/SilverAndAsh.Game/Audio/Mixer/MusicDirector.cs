using SilverAndAsh.Core.Audio;

namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>What the sound player has to do with the music stream in this frame (issue #1205). It only executes this.</summary>
/// <param name="Start">Stop the stream and begin <paramref name="Track"/> from its first frame.</param>
/// <param name="Track">The piece that begins (for <paramref name="Start"/>); <see cref="MusicTrack.None"/> stops the stream.</param>
/// <param name="Planned">The piece begins with the plan of the world's score (otherwise it runs free).</param>
/// <param name="Pause">Hold (true) or release (false) the stream; null: leave it.</param>
/// <param name="Rebase">A new world under the same piece: the piece goes on, Core's ticks begin again from 0.</param>
/// <param name="Follow">The stream follows Core's clock in this frame (otherwise it runs free).</param>
/// <param name="Silent">There is no piece (or no file for it): nothing else to do in this frame.</param>
internal readonly record struct MusicDirection(
    bool Start, MusicTrack Track, bool Planned, bool? Pause, bool Rebase, bool Follow, bool Silent)
{
    /// <summary>Nothing to do.</summary>
    public static MusicDirection Nothing { get; } = default;
}

/// <summary>
/// Decides, frame by frame, what happens to the one music stream (issue #1205) - pure logic without Raylib, testable
/// without a device. The fades come from Core's <see cref="MusicMixer"/>; it names the track it is on, and a change of
/// <em>that</em> track is the one reason to start the stream anew (the old track has faded out, the new one comes in from
/// silence). Between plan and free music (title screen, end screen, the menu) nothing restarts: the piece that is
/// playing is faded out where it is. The pieces and their sections inside a run come from Core's plan and change on the
/// running stream.
/// <para>
/// A new case (another kind of change on the stream) is a new method with its own test, not another branch in
/// <see cref="Step"/>.
/// </para>
/// </summary>
internal sealed class MusicDirector
{
    private MusicTrack mixerTrack = MusicTrack.None;
    private bool paused;
    private object? followRun;

    // A new world wants another piece than the one that is playing: the mixer fades that one out to silence first, and
    // only then does the new piece start (never a cut at an audible volume).
    private bool fadingOut;

    /// <summary>The piece on the stream (started, not stopped); for a world's music the piece the world began with.</summary>
    public MusicTrack Playing { get; private set; } = MusicTrack.None;

    /// <summary>Whether the stream plays by the plan of a world's score (otherwise free).</summary>
    public bool Planned { get; private set; }

    /// <summary>Whether the stream is held.</summary>
    public bool Paused => paused;

    /// <summary>
    /// Whether the world's plan takes over the music: a run is heard (the screen asks for a piece of the run) and there is
    /// a world and its clock to follow.
    /// </summary>
    public static bool Plans(MusicWish wish, bool hasWorldAndClock) =>
        hasWorldAndClock && wish.Track is MusicTrack.Catacombs or MusicTrack.BossFight or MusicTrack.Merchant;

    /// <summary>
    /// What <see cref="MusicMixer"/> is asked for: while the plan runs, the mixer only fades the run in and out (one
    /// track), so a change of piece inside the run does not fade the stream out - the plan changes the piece on it.
    /// </summary>
    public MusicWish Wished(MusicWish wish, bool plans) =>
        fadingOut ? new MusicWish(MusicTrack.None, false) : plans ? wish with { Track = MusicTrack.Catacombs } : wish;

    /// <summary>
    /// One drawn frame. <paramref name="mix"/> is what <see cref="MusicMixer"/> says; <paramref name="score"/> the score
    /// of the world's music while a run is heard (null: free music); <paramref name="clock"/> Core's clock, if the
    /// stream follows one; <paramref name="heard"/> says which piece the stream plays at this moment (only asked when a
    /// new world takes over); <paramref name="hasFile"/> whether a piece has a file.
    /// </summary>
    public MusicDirection Step(
        MusicMix mix, MusicScore? score, CoreReading? clock, Func<MusicTrack> heard, Func<MusicTrack, bool> hasFile)
    {
        var start = false;
        var track = MusicTrack.None;
        var planned = false;
        if (mix.Track != mixerTrack)
        {
            mixerTrack = mix.Track;
            (start, track, planned) = Begin(mix.Track, mix.Track == MusicTrack.None ? null : score, clock, hasFile);
        }

        if (!hasFile(Playing))
        {
            return new MusicDirection(start, track, planned, null, false, false, Silent: true);
        }

        bool? pause = null;
        if (mix.Paused != paused)
        {
            paused = mix.Paused;
            pause = paused;
        }

        var rebase = false;
        if (clock is { } fresh && followRun is not null && !ReferenceEquals(fresh.Run, followRun))
        {
            (start, track, planned, rebase) = NewWorld(score, fresh, heard, hasFile, start, track, planned);
        }

        var follow = clock is { } now && followRun is not null && ReferenceEquals(now.Run, followRun);
        return new MusicDirection(start, track, planned, pause, rebase, follow, Silent: false);
    }

    /// <summary>The mixer began a track (or ended the last one): the stream starts anew, planned while a run is heard.</summary>
    private (bool Start, MusicTrack Track, bool Planned) Begin(
        MusicTrack mixed, MusicScore? score, CoreReading? clock, Func<MusicTrack, bool> hasFile)
    {
        Planned = score is not null;
        Playing = score?.Track ?? mixed;
        // Not testable on its own: the mixer reports Paused only for its current track, and a change of track already
        // releases a hold in the frame before the new one starts, so this reset is equivalent to leaving it out.
        paused = false;
        fadingOut = false;
        followRun = hasFile(Playing) ? clock?.Run : null;
        return (true, Playing, Planned);
    }

    /// <summary>
    /// The player died and the level began again: a new world, Core's ticks start from 0. The piece goes on, unless the
    /// old world was in another part (the boss fight) than the new one: then the old piece fades out where it is and the
    /// new one starts from silence (the mixer is wished <see cref="MusicTrack.None"/> meanwhile).
    /// </summary>
    private (bool Start, MusicTrack Track, bool Planned, bool Rebase) NewWorld(
        MusicScore? score, CoreReading fresh, Func<MusicTrack> heard, Func<MusicTrack, bool> hasFile,
        bool start, MusicTrack track, bool planned)
    {
        if (fadingOut)
        {
            return (start, track, planned, false);
        }

        if (score is not null && score.Track != heard())
        {
            // The old piece goes on, free, and fades out; the start of the new one comes with the mixer's next track.
            fadingOut = true;
            return (start, track, planned, false);
        }

        followRun = fresh.Run;
        return (start, track, planned, true);
    }
}
