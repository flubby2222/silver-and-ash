using Raylib_cs;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Game.Audio;

/// <summary>Decodes a music file with Raylib into a <see cref="PcmClip"/> (44.1 kHz, stereo) once at load; the mixer then reads memory only.</summary>
internal static unsafe class MusicDecoder
{
    /// <summary>The clip of the file at <paramref name="path"/>, or null if Raylib cannot read it.</summary>
    public static PcmClip? Load(string path)
    {
        var wave = Raylib.LoadWave(path);
        if (!Raylib.IsWaveValid(wave))
        {
            return null;
        }

        try
        {
            Raylib.WaveFormat(ref wave, MusicStream.SampleRate, 32, 2);
            var floats = Raylib.LoadWaveSamples(wave);
            try
            {
                var samples = new short[(int)wave.FrameCount * 2];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = (short)Math.Round(Math.Clamp(floats[i], -1f, 1f) * short.MaxValue);
                }

                return new PcmClip(samples);
            }
            finally
            {
                Raylib.UnloadWaveSamples(floats);
            }
        }
        finally
        {
            Raylib.UnloadWave(wave);
        }
    }
}
