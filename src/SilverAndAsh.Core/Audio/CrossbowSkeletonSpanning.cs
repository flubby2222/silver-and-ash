using System.Collections.Immutable;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The sounds of spanning crossbow skeletons that play (issue #1559). Each is the clock of its own shot, so two skeletons
/// that begin one after the other have a voice each; those of one tick share one. A skeleton that breaks off or dies takes
/// its sound with it, faded out (<see cref="FadeSeconds"/>) once none of the others it stands for still spans; one that
/// shoots leaves it to ring out. Fed by <see cref="SoundCues"/>, event by event in the order of the tick.
/// </summary>
internal sealed class CrossbowSkeletonSpanning
{
    /// <summary>Over so long a broken off sound fades: short enough to end at once, long enough not to click.</summary>
    public const float FadeSeconds = 0.08f;

    private sealed record Playing(SoundCue Cue, HashSet<int> Skeletons);

    private readonly List<Playing> _playing = [];   // in the order they began
    private readonly HashSet<int> _begun = [];      // the skeletons that begin in this tick ...
    private SoundMix _loudest;                      // ... and the nearest of them
    private int _lastVoice = -1;

    /// <summary>The files that play: they stand still with the world.</summary>
    public IEnumerable<string> Files => _playing.Select(playing => playing.Cue.File).Distinct(StringComparer.Ordinal);

    /// <summary>Takes <paramref name="gameEvent"/> if a skeleton begins to span with it; <see cref="Start"/> plays it.</summary>
    public bool Begins(GameEvent gameEvent, SoundMix mix)
    {
        if (gameEvent is not CrossbowSkeletonWindUp windUp)
        {
            return false;
        }

        if (_begun.Count == 0 || mix.Volume > _loudest.Volume)
        {
            _loudest = mix;
        }

        _begun.Add(windUp.SkeletonId);
        return true;
    }

    /// <summary>Plays the sound for those that began in this tick; with all voices taken, the oldest makes way.</summary>
    public void Start(SoundPack pack, Func<ImmutableArray<string>, string> pick, List<SoundCue> cues)
    {
        var files = pack.Variants(SoundKind.CrossbowSkeletonWindUp);
        if (_begun.Count > 0 && !files.IsEmpty)
        {
            var cue = new SoundCue(
                SoundKind.CrossbowSkeletonWindUp, pick(files), SoundBoard.VolumeOf(SoundKind.CrossbowSkeletonWindUp) * _loudest.Volume,
                _loudest.Pan, Voice: FreeVoice());
            _playing.Add(new Playing(cue, [.. _begun]));
            cues.Add(cue);
        }

        _begun.Clear();
    }

    /// <summary>The end of a spanning, if <paramref name="gameEvent"/> is one: broken off (a player too near, stun, counter) or dead fades it out.</summary>
    public void End(GameEvent gameEvent, List<SoundCue> cues)
    {
        switch (gameEvent)
        {
            case CrossbowSkeletonBrokeOff broke:
                Leave(broke.SkeletonId, cues);
                break;
            case CrossbowSkeletonDied died:
                Leave(died.SkeletonId, cues);
                break;
            case CrossbowSkeletonShot shot:
                Leave(shot.SkeletonId, stops: null);
                break;
        }
    }

    /// <summary>Fades every one out (a new run replaces the world it belonged to).</summary>
    public void EndAll(List<SoundCue> cues)
    {
        cues.AddRange(_playing.Select(playing => Fading(playing.Cue)));
        _playing.Clear();
        _begun.Clear();
    }

    private void Leave(int skeletonId, List<SoundCue>? stops)
    {
        _begun.Remove(skeletonId);
        for (var i = _playing.Count - 1; i >= 0; i--)
        {
            if (_playing[i].Skeletons.Remove(skeletonId) && _playing[i].Skeletons.Count == 0)
            {
                stops?.Add(Fading(_playing[i].Cue));
                _playing.RemoveAt(i);
            }
        }
    }

    // So many skeletons can span one after the other without cutting each other off.
    private static int Voices => SoundVoices.Of(SoundKind.CrossbowSkeletonWindUp);

    // The stop keeps the volume the sound began with: the fade starts there.
    private static SoundCue Fading(SoundCue cue) => cue with { Stop = true, FadeSeconds = FadeSeconds };

    private int FreeVoice()
    {
        for (var tried = 0; tried < Voices; tried++)
        {
            _lastVoice = SoundVoices.Next(_lastVoice, Voices);
            if (_playing.TrueForAll(playing => playing.Cue.Voice != _lastVoice))
            {
                return _lastVoice;
            }
        }

        _lastVoice = _playing[0].Cue.Voice;
        _playing.RemoveAt(0);
        return _lastVoice;
    }
}
