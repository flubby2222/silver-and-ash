namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>
/// How many frames wait in the stream's buffer, not yet heard (issue #1205). Raylib does not say; it only says
/// "a half of the buffer is free". The device plays at its own steady pace, so the model counts: frames written minus
/// frames the device has played since the start by the clock, never below 0 - a game that stalled longer than the
/// buffer lasts lets it run dry, and the device then plays nothing, so the model counts that time as not played.
/// The time of a pause counts as not played, too. Measured at the device: the flag alone ("a half is free") leaves
/// the buffer anywhere between 2176 and 4011 frames when polled once per frame (docs/design/musik-architektur.md).
/// </summary>
internal sealed class QueueModel
{
    private readonly int sampleRate;
    private double lostSeconds;
    private double pausedAt = -1;
    private long written;

    /// <summary>A model for a stream of <paramref name="sampleRate"/>.</summary>
    public QueueModel(int sampleRate) => this.sampleRate = sampleRate;

    /// <summary>The stream starts playing at <paramref name="now"/> (seconds, any steady clock) with an empty buffer.</summary>
    public void Start(double now)
    {
        lostSeconds = now;
        pausedAt = -1;
        written = 0;
    }

    /// <summary>The frames waiting in the buffer at <paramref name="now"/>.</summary>
    public int Queued(double now)
    {
        var playedSeconds = (pausedAt >= 0 ? pausedAt : now) - lostSeconds;
        var queued = written - (long)(playedSeconds * sampleRate);
        if (queued >= 0)
        {
            return (int)Math.Min(queued, int.MaxValue);
        }

        // Ran dry: the time since then was not played.
        lostSeconds += (-queued) / (double)sampleRate;
        return 0;
    }

    /// <summary><paramref name="frames"/> frames went into the stream.</summary>
    public void Wrote(int frames) => written += frames;

    /// <summary>The stream is held from <paramref name="now"/> on.</summary>
    public void Pause(double now)
    {
        if (pausedAt < 0)
        {
            pausedAt = now;
        }
    }

    /// <summary>The stream goes on at <paramref name="now"/>.</summary>
    public void Resume(double now)
    {
        if (pausedAt >= 0)
        {
            lostSeconds += now - pausedAt;
            pausedAt = -1;
        }
    }
}
