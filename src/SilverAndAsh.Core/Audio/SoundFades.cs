namespace SilverAndAsh.Core.Audio;

/// <summary>What one frame does with a voice that fades: its volume now; with <paramref name="Done"/> it is stopped.</summary>
public readonly record struct FadeStep(string File, int Voice, float Volume, bool Done);

/// <summary>
/// The sounds that fade out before they stop (issue #1559) - the decision only, without a sound device: raylib stops a
/// sound at once, in the middle of its wave, which clicks. The player of the sounds starts a fade for a stop cue with
/// <see cref="SoundCue.FadeSeconds"/> and does once per frame what <see cref="Step"/> says.
/// </summary>
public sealed class SoundFades
{
    /// <summary>A fade has at least so many steps, however long a frame takes.</summary>
    public const int MinimumSteps = 4;

    private readonly Dictionary<(string File, int Voice), (float From, float Left, float Seconds)> _fading = [];

    /// <summary>The voice <paramref name="voice"/> of <paramref name="file"/> fades from <paramref name="volume"/> to silence over <paramref name="seconds"/>.</summary>
    public void Start(string file, int voice, float volume, float seconds)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
        _fading[(file, voice)] = (volume, seconds, seconds);
    }

    /// <summary>The voice <paramref name="voice"/> of <paramref name="file"/> plays something new, or is stopped: its fade is off.</summary>
    public void Forget(string file, int voice) => _fading.Remove((file, voice));

    /// <summary>Lets the <paramref name="frameSeconds"/> of one frame pass.</summary>
    public IReadOnlyList<FadeStep> Step(float frameSeconds)
    {
        var steps = new List<FadeStep>(_fading.Count);
        foreach (var (key, fade) in _fading.ToList())
        {
            var left = fade.Left - Math.Clamp(frameSeconds, 0f, fade.Seconds / MinimumSteps);
            var done = left <= fade.Seconds * 1e-3f;
            steps.Add(new FadeStep(key.File, key.Voice, done ? 0f : fade.From * (left / fade.Seconds), done));
            if (done)
            {
                _fading.Remove(key);
            }
            else
            {
                _fading[key] = fade with { Left = left };
            }
        }

        return steps;
    }
}
