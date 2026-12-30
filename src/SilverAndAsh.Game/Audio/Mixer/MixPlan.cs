namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>
/// A decoded clip: interleaved stereo, 16 bit - exactly what the OGG decoder delivers, so keeping it as shorts loses
/// nothing and takes half the memory of floats (issue #1205).
/// </summary>
internal sealed class PcmClip
{
    /// <summary>A clip of <paramref name="samples"/> (left, right, left, right, ...).</summary>
    public PcmClip(short[] samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        Samples = samples;
    }

    /// <summary>The samples, interleaved.</summary>
    public short[] Samples { get; }

    /// <summary>Frames (one sample of each channel) in the clip.</summary>
    public int Frames => Samples.Length / 2;

    /// <summary>A clip of <paramref name="frames"/> frames with the same value (-1 to 1) in each channel - a test signal.</summary>
    public static PcmClip Constant(int frames, float left, float right)
    {
        var samples = new short[frames * 2];
        for (var i = 0; i < frames; i++)
        {
            samples[i * 2] = ToShort(left);
            samples[(i * 2) + 1] = ToShort(right);
        }

        return new PcmClip(samples);
    }

    /// <summary>A silent clip with one click (value 1) per <paramref name="every"/> frames in one channel (0 = left, 1 = right).</summary>
    public static PcmClip Clicks(int frames, int every, int channel)
    {
        var samples = new short[frames * 2];
        for (var i = 0; i < frames; i += every)
        {
            samples[(i * 2) + channel] = ToShort(1f);
        }

        return new PcmClip(samples);
    }

    /// <summary>
    /// <paramref name="clip"/> with <paramref name="end"/> from frame <paramref name="at"/> on (issue #1208): the samples of
    /// both as they were decoded. A clip of another length than <paramref name="at"/> is cut or filled up with silence, so
    /// the end always sits on its bar line.
    /// </summary>
    public static PcmClip Join(PcmClip clip, PcmClip end, int at)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(end);
        var samples = new short[(at * 2) + end.Samples.Length];
        Array.Copy(clip.Samples, samples, Math.Min(clip.Samples.Length, at * 2));
        end.Samples.CopyTo(samples, at * 2);
        return new PcmClip(samples);
    }

    private static short ToShort(float value) => (short)Math.Round(Math.Clamp(value, -1f, 1f) * short.MaxValue);
}

/// <summary>
/// The combat layer's volume moves to <paramref name="Level"/> (0 to 1) from <paramref name="Tick"/> on, over
/// <paramref name="Ticks"/> ticks (0 = at once), from wherever it stood.
/// </summary>
internal sealed record LayerRamp(long Tick, float Level, int Ticks);

/// <summary>
/// One stretch of the music (issue #1205): from <paramref name="StartTick"/> on <paramref name="Frames"/> frames of
/// <paramref name="Base"/> are heard from frame <paramref name="FirstFrame"/> on, over and over if
/// <paramref name="Loops"/>, until the next segment begins. <paramref name="Layer"/> is the combat layer on the same
/// grid, heard at the volume <paramref name="Ramps"/> make from <paramref name="LayerStart"/>. A segment with
/// <paramref name="CrossFadeTicks"/> fades in over that time while the one before it plays on and fades out.
/// <paramref name="GridOrigin"/> and <paramref name="GridTicks"/> are the grid (beat or bar) a catch-up jump lands on
/// (0 ticks: no grid, jump at once). <paramref name="Gain"/> is the volume of the piece the segment belongs to (issue
/// #1294), on top of the volume the stream has: a piece louder or softer than the others keeps that in a cross-fade, since
/// each voice of the fade carries its own. <paramref name="Elapsed"/> are the ticks of the piece already past when the
/// segment begins (the combat music taken up where it would stand, issue #1208). <paramref name="LetsEnd"/>: the segment
/// before is not faded out but plays to its own end under this one. <paramref name="FullFade"/>: the cross-fade keeps its
/// length however short the piece before was heard.
/// </summary>
internal sealed record MixSegment(
    long StartTick,
    PcmClip? Base,
    PcmClip? Layer,
    int FirstFrame,
    int Frames,
    bool Loops,
    int CrossFadeTicks = 0,
    long GridOrigin = 0,
    int GridTicks = 0,
    float LayerStart = 0f,
    IReadOnlyList<LayerRamp>? Ramps = null,
    long? PieceStart = null,
    float Gain = 1f,
    long Elapsed = 0,
    bool LetsEnd = false,
    bool FullFade = false);

/// <summary>What the mixer plays: the segments, earliest start first. No game rules - Core's plan, translated.</summary>
internal sealed record MixPlan(IReadOnlyList<MixSegment> Segments)
{
    /// <summary>A plan that plays nothing.</summary>
    public static MixPlan Empty { get; } = new([]);
}

/// <summary>What Core's clock says right now: the world's tick count, the part of the next tick that has passed, and which run it is.</summary>
internal readonly record struct CoreReading(long Tick, float Alpha, object Run);
