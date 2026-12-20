using Raylib_cs;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

/// <summary>The decoded files of the pieces the recording plays, the way the game's loader reads them (44.1 kHz, stereo, 16 bit).</summary>
internal sealed class MusicClips
{
    private readonly Dictionary<MusicTrack, MusicSource> _sources;

    private MusicClips(Dictionary<MusicTrack, MusicSource> sources) => _sources = sources;

    /// <summary>The source of a piece, or null (the piece is silent).</summary>
    public MusicSource? Of(MusicTrack track) => _sources.GetValueOrDefault(track);

    /// <summary>The piece a decoded file belongs to.</summary>
    public MusicTrack TrackOf(PcmClip? clip) => _sources.FirstOrDefault(pair => pair.Value.Base == clip).Key;

    /// <summary>Decodes the pieces of the run from <paramref name="directory"/>; null and a message in <paramref name="problem"/> when one is missing.</summary>
    public static unsafe MusicClips? Load(string directory, out string problem)
    {
        var sources = new Dictionary<MusicTrack, MusicSource>();
        foreach (var track in (MusicTrack[])[MusicTrack.Catacombs, MusicTrack.BossFight, MusicTrack.Antechamber])
        {
            var path = Path.Combine(directory, SoundBoard.MusicFile(track)!);
            var wave = Raylib.LoadWave(path);
            if (!Raylib.IsWaveValid(wave))
            {
                problem = $"The file '{path}' cannot be read.";
                return null;
            }

            Raylib.WaveFormat(ref wave, Renderer.SampleRate, 32, 2);
            var floats = Raylib.LoadWaveSamples(wave);
            var shorts = new short[(int)wave.FrameCount * 2];
            for (var i = 0; i < shorts.Length; i++)
            {
                shorts[i] = (short)Math.Round(Math.Clamp(floats[i], -1f, 1f) * short.MaxValue);
            }

            Raylib.UnloadWaveSamples(floats);
            Raylib.UnloadWave(wave);
            sources[track] = new MusicSource(new PcmClip(shorts), null);
        }

        problem = string.Empty;
        return new MusicClips(sources);
    }
}
