using System.Collections.Immutable;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The rattle of the ghouls that announce a leap (issue #1581): the clock of the take-off. Each ghoul has a voice of its own. One that takes off
/// leaves it to ring out; one whose leap breaks off or that dies takes it with it, faded out. Fed by <see cref="SoundCues"/>, event by event in
/// the order of the tick, as <see cref="CrossbowSkeletonSpanning"/> is.
/// </summary>
internal sealed class GhoulLeapSounds
{
    /// <summary>Over so long a broken off sound fades: short enough to end at once, long enough not to click.</summary>
    public const float FadeSeconds = 0.08f;

    private readonly Dictionary<int, SoundCue> _playing = [];
    private readonly List<(int Ghoul, SoundMix Mix)> _begun = [];
    private int _lastVoice = -1;

    /// <summary>The files that play: they stand still with the world.</summary>
    public IEnumerable<string> Files => _playing.Values.Select(cue => cue.File).Distinct(StringComparer.Ordinal);

    /// <summary>Takes <paramref name="gameEvent"/> if a ghoul announces a leap with it; <see cref="Start"/> plays it.</summary>
    public bool Begins(GameEvent gameEvent, SoundMix mix)
    {
        if (gameEvent is not GhoulLeapAnnounced announced)
        {
            return false;
        }

        _begun.Add((announced.GhoulId, mix));
        return true;
    }

    /// <summary>Plays the sound of those that began in this tick.</summary>
    public void Start(SoundPack pack, Func<ImmutableArray<string>, string> pick, List<SoundCue> cues)
    {
        var files = pack.Variants(SoundKind.GhoulLeapAnnounced);
        foreach (var (ghoul, mix) in files.IsEmpty ? [] : _begun)
        {
            _lastVoice = SoundVoices.Next(_lastVoice, SoundVoices.Of(SoundKind.GhoulLeapAnnounced));
            var cue = new SoundCue(
                SoundKind.GhoulLeapAnnounced, pick(files), SoundBoard.VolumeOf(SoundKind.GhoulLeapAnnounced) * mix.Volume, mix.Pan, Voice: _lastVoice);

            // With every voice taken the one before on this voice makes way: its ghoul no longer has a sound to end.
            foreach (var other in _playing.Where(playing => playing.Value.Voice == _lastVoice).Select(playing => playing.Key).ToList())
            {
                _playing.Remove(other);
            }

            _playing[ghoul] = cue;
            cues.Add(cue);
        }

        _begun.Clear();
    }

    /// <summary>The end of an announcement, if <paramref name="gameEvent"/> is one: broken off or dead fades it out, the take-off lets it ring out.</summary>
    public void End(GameEvent gameEvent, List<SoundCue> cues)
    {
        switch (gameEvent)
        {
            case GhoulLeapBrokenOff broken:
                Leave(broken.GhoulId, cues);
                break;
            case GhoulDied died:
                Leave(died.GhoulId, cues);
                break;
            case GhoulLeapt leapt:
                _playing.Remove(leapt.GhoulId);
                break;
        }
    }

    /// <summary>Fades every one out (a new run replaces the world it belonged to).</summary>
    public void EndAll(List<SoundCue> cues)
    {
        cues.AddRange(_playing.Values.Select(Fading));
        _playing.Clear();
        _begun.Clear();
    }

    private void Leave(int ghoul, List<SoundCue> cues)
    {
        _begun.RemoveAll(begun => begun.Ghoul == ghoul);
        if (_playing.Remove(ghoul, out var cue))
        {
            cues.Add(Fading(cue));
        }
    }

    // The stop keeps the volume the sound began with: the fade starts there.
    private static SoundCue Fading(SoundCue cue) => cue with { Stop = true, FadeSeconds = FadeSeconds };
}
