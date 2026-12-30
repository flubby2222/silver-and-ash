using System.Collections.Immutable;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The sounds of one kind of announcement that play (issues #1559 and #1567): the spanning of the crossbow skeletons, the
/// call of the crypt wardens. Each is the clock of what its enemy announces, so two enemies that begin one after the other
/// have a voice each; those of one tick share one. An enemy that breaks off or dies takes its sound with it, faded out over
/// <paramref name="fadeSeconds"/> once none of the others it stands for still announces; one that does what it announced
/// leaves it to ring out. Fed by <see cref="SoundCues"/>, event by event in the order of the tick.
/// </summary>
internal abstract class AnnouncementSounds(SoundKind kind, float fadeSeconds)
{
    /// <summary>What an event means for the announcement of the enemy it tells of.</summary>
    protected enum Step
    {
        Begins,
        BreaksOff,
        IsDone,
    }

    private sealed record Playing(SoundCue Cue, HashSet<int> Enemies);

    private readonly List<Playing> _playing = [];   // in the order they began
    private readonly HashSet<int> _begun = [];      // the enemies that begin in this tick ...
    private SoundMix _loudest;                      // ... and the nearest of them
    private int _lastVoice = -1;

    /// <summary>The files that play: they stand still with the world.</summary>
    public IEnumerable<string> Files => _playing.Select(playing => playing.Cue.File).Distinct(StringComparer.Ordinal);

    /// <summary>What <paramref name="gameEvent"/> means and for which enemy, or null if it is none of theirs.</summary>
    protected abstract (Step Step, int Enemy)? StepOf(GameEvent gameEvent);

    /// <summary>Takes <paramref name="gameEvent"/> if an enemy begins to announce with it; <see cref="Start"/> plays it.</summary>
    public bool Begins(GameEvent gameEvent, SoundMix mix)
    {
        if (StepOf(gameEvent) is not (Step.Begins, var enemy))
        {
            return false;
        }

        if (_begun.Count == 0 || mix.Volume > _loudest.Volume)
        {
            _loudest = mix;
        }

        _begun.Add(enemy);
        return true;
    }

    /// <summary>Plays the sound for those that began in this tick; with all voices taken, the oldest makes way.</summary>
    public void Start(SoundPack pack, Func<ImmutableArray<string>, string> pick, List<SoundCue> cues)
    {
        var files = pack.Variants(kind);
        if (_begun.Count > 0 && !files.IsEmpty)
        {
            var cue = new SoundCue(kind, pick(files), SoundBoard.VolumeOf(kind) * _loudest.Volume, _loudest.Pan, Voice: FreeVoice());
            _playing.Add(new Playing(cue, [.. _begun]));
            cues.Add(cue);
        }

        _begun.Clear();
    }

    /// <summary>The end of an announcement, if <paramref name="gameEvent"/> is one: broken off or dead fades it out.</summary>
    public void End(GameEvent gameEvent, List<SoundCue> cues)
    {
        switch (StepOf(gameEvent))
        {
            case (Step.BreaksOff, var enemy):
                Leave(enemy, cues);
                break;
            case (Step.IsDone, var enemy):
                Leave(enemy, stops: null);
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

    private void Leave(int enemy, List<SoundCue>? stops)
    {
        _begun.Remove(enemy);
        for (var i = _playing.Count - 1; i >= 0; i--)
        {
            if (_playing[i].Enemies.Remove(enemy) && _playing[i].Enemies.Count == 0)
            {
                stops?.Add(Fading(_playing[i].Cue));
                _playing.RemoveAt(i);
            }
        }
    }

    // So many enemies can announce one after the other without cutting each other off.
    private int Voices => SoundVoices.Of(kind);

    // The stop keeps the volume the sound began with: the fade starts there.
    private SoundCue Fading(SoundCue cue) => cue with { Stop = true, FadeSeconds = fadeSeconds };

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
