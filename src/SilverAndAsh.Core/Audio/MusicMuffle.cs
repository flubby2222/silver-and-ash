namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The music behind the level-up window (issue #1269): while the window is open the music is quieter and duller, and it
/// comes back softly when the window closes. It works on the samples of the music stream only - sounds and loops do not
/// pass through it - and it scales what the mix holds, so the player's music volume stays the base of everything.
/// <para>
/// One number, <see cref="Amount"/>, moves from 0 (clear) to 1 (muffled) at an even pace, sample by sample; opened and
/// closed again in between, it turns round where it is. Its eased value blends the music with a low-passed copy of
/// itself and turns it down. At 0 the samples are not touched at all.
/// </para>
/// </summary>
public sealed class MusicMuffle
{
    private readonly int _sampleRate;
    private Stages _left;
    private Stages _right;

    /// <summary>A muffle for a stereo stream of <paramref name="sampleRate"/> frames per second.</summary>
    public MusicMuffle(int sampleRate) => _sampleRate = sampleRate;

    /// <summary>The volume, the cutoff and the fade time (<c>music.boonWindow…</c> in the balancing).</summary>
    public MusicBalance Music { get; set; } = Balance.Default.Music;

    /// <summary>Whether the music shall be muffled; the change begins with the next samples.</summary>
    public bool Wanted { get; set; }

    /// <summary>How far the music is muffled now: 0 clear, 1 fully.</summary>
    public float Amount { get; private set; }

    /// <summary>
    /// Whether the window calls for it: only while it can be seen over a run. The window may still count as open on the
    /// title screen or the end screen, when a run was left with it.
    /// </summary>
    public static bool Applies(bool boonWindowOpen, bool onTitle, bool runOver) => boonWindowOpen && !onTitle && !runOver;

    /// <summary>A new piece begins: it starts in the wanted state at once, with nothing left of the old one in the filter.</summary>
    public void Reset()
    {
        Amount = Wanted ? 1f : 0f;
        _left = default;
        _right = default;
    }

    /// <summary>Muffles <paramref name="samples"/> (interleaved stereo) in place, as far as the moment asks for.</summary>
    public void Process(Span<float> samples)
    {
        var target = Wanted ? 1f : 0f;
        var step = 1f / (Music.BoonWindowFadeSeconds * _sampleRate);
        var follow = 1f - MathF.Exp(-MathF.Tau * Music.BoonWindowCutoffHz / _sampleRate);
        var volume = Music.BoonWindowVolume;
        for (var i = 0; i + 1 < samples.Length; i += 2)
        {
            Amount = target > Amount ? Math.Min(target, Amount + step) : Math.Max(target, Amount - step);

            // The filter runs all the time, so it is already on the music when the window opens.
            var lowLeft = _left.Next(samples[i], follow);
            var lowRight = _right.Next(samples[i + 1], follow);
            if (Amount > 0f)
            {
                var eased = Amount * Amount * (3f - (2f * Amount));
                var gain = 1f + ((volume - 1f) * eased);
                samples[i] = (samples[i] + ((lowLeft - samples[i]) * eased)) * gain;
                samples[i + 1] = (samples[i + 1] + ((lowRight - samples[i + 1]) * eased)) * gain;
            }
        }
    }

    // Two one-pole low-pass stages in a row (12 dB an octave above the cutoff) for one channel.
    private struct Stages
    {
        private float _first;
        private float _second;

        public float Next(float input, float follow)
        {
            _first += (input - _first) * follow;
            _second += (_first - _second) * follow;
            return _second;
        }
    }
}
