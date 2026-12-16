using Raylib_cs;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Game.Audio;

/// <summary>
/// The thin Raylib shell around <see cref="MusicEngine"/> (issue #1205): one <see cref="AudioStream"/>, fed block by
/// block with what the engine mixes. It decides nothing - no piece, no fade, no position; the engine and the plan do.
/// Lesson of the experiment #1202: first <c>PlayAudioStream</c>, then fill - blocks written before were lost.
/// </summary>
internal sealed unsafe class MusicStream : IDisposable
{
    /// <summary>Frames per block, and so per half of the stream's buffer (two of them: 186 ms at 44.1 kHz).</summary>
    public const int BlockFrames = 4096;

    /// <summary>The rate the music is mixed at; the device resamples.</summary>
    public const int SampleRate = 44100;

    private readonly AudioStream _stream;
    private readonly float[] _block = new float[BlockFrames * 2];
    private int _filled;
    private bool _playing;
    private bool _paused;

    private MusicStream(AudioStream stream, int sampleRate)
    {
        _stream = stream;
        Engine = new MusicEngine(sampleRate);
    }

    /// <summary>The engine whose blocks this stream plays.</summary>
    public MusicEngine Engine { get; }

    /// <summary>Told after each block handed to the stream: the number of the block (from 0) - for measuring, not for the game.</summary>
    public Action<int>? BlockWritten { get; set; }

    /// <summary>How many blocks have been handed over since the start of the piece.</summary>
    public int BlocksWritten => _filled;

    /// <summary>Opens the stream (the audio device must be open), or returns null if Raylib cannot make one.</summary>
    public static MusicStream? Open(int sampleRate = SampleRate)
    {
        Raylib.SetAudioStreamBufferSizeDefault(BlockFrames);
        var stream = Raylib.LoadAudioStream((uint)sampleRate, 32, 2);
        return Raylib.IsAudioStreamValid(stream) ? new MusicStream(stream, sampleRate) : null;
    }

    /// <summary>Starts the piece with <paramref name="plan"/>; <paramref name="clock"/> is Core's clock if the engine shall follow it.</summary>
    public void Start(MixPlan plan, CoreReading? clock)
    {
        Stop();
        Engine.Begin(plan, clock);
        Raylib.SetAudioStreamVolume(_stream, 0f);
        Raylib.PlayAudioStream(_stream);
        _playing = true;
        _paused = false;
        _filled = 0;
        Pump();
    }

    /// <summary>Stops the music; the buffer is dropped.</summary>
    public void Stop()
    {
        if (_playing)
        {
            Raylib.StopAudioStream(_stream);
            _playing = false;
        }
    }

    /// <summary>Holds the music at the place it is, or lets it go on from there.</summary>
    public void Pause(bool paused)
    {
        if (!_playing || paused == _paused)
        {
            return;
        }

        if (paused)
        {
            Raylib.PauseAudioStream(_stream);
        }
        else
        {
            Raylib.ResumeAudioStream(_stream);
        }

        _paused = paused;
    }

    /// <summary>The volume of the whole stream, 0 to 1.</summary>
    public void SetVolume(float volume) => Raylib.SetAudioStreamVolume(_stream, volume);

    /// <summary>Hands the stream a block as long as it has room for one (call once per drawn frame).</summary>
    public void Pump()
    {
        if (!_playing || _paused)
        {
            return;
        }

        // After the start both halves of the buffer are free, so the first two blocks go in at once; later one more each
        // time a half has played. Behind the first block nothing waits; behind every later one, a block does.
        while (Raylib.IsAudioStreamProcessed(_stream))
        {
            Engine.Fill(_block, BlockFrames, _filled == 0 ? 0 : BlockFrames);
            fixed (float* samples = _block)
            {
                Raylib.UpdateAudioStream(_stream, samples, BlockFrames);
            }

            BlockWritten?.Invoke(_filled);
            _filled++;
        }
    }

    public void Dispose()
    {
        Stop();
        Raylib.UnloadAudioStream(_stream);
    }
}
