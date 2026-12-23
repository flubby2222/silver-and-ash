using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

/// <summary>Adds up a plan into samples with <see cref="MixRenderer"/> - the code the game's mixer runs - and writes WAV files.</summary>
internal static class Renderer
{
    /// <summary>The rate of the game's music stream.</summary>
    public const int SampleRate = 44100;

    /// <summary>Frames in one tick of the 60-tick clock.</summary>
    public const int FramesPerTick = SampleRate / 60;

    /// <summary>The plan from tick 0 to <paramref name="ticks"/> as interleaved stereo floats, at <paramref name="gain"/> (the master volume).</summary>
    public static float[] Render(MixPlan plan, long ticks, float gain)
    {
        var total = (int)(ticks * FramesPerTick);
        var samples = new float[total * 2];
        const int block = 4096;
        var buffer = new float[block * 2];
        for (var at = 0; at < total; at += block)
        {
            var count = Math.Min(block, total - at);
            Array.Clear(buffer);
            MixRenderer.Add(plan, FramesPerTick, at, count, buffer, 0, gain, gain);
            Array.Copy(buffer, 0, samples, at * 2, count * 2);
        }

        return samples;
    }
}

/// <summary>The level-up window over a rendered recording (issue #1269): <see cref="MusicMuffle"/>, the code the game runs.</summary>
internal static class Boon
{
    /// <summary>A copy of <paramref name="samples"/> with the window open in each of the <paramref name="spans"/> (seconds).</summary>
    public static float[] Apply(float[] samples, IReadOnlyList<(double From, double To)> spans, MusicBalance music)
    {
        var muffle = new MusicMuffle(Renderer.SampleRate) { Music = music };
        var result = (float[])samples.Clone();
        var frames = result.Length / 2;
        var edges = spans.SelectMany(s => new[] { s.From, s.To })
            .Select(seconds => (int)Math.Min(seconds * Renderer.SampleRate, frames)).Append(frames).Order().ToList();
        var at = 0;
        foreach (var edge in edges)
        {
            var middle = (at + edge) / 2.0 / Renderer.SampleRate;
            muffle.Wanted = spans.Any(s => middle >= s.From && middle < s.To);
            muffle.Process(result.AsSpan(at * 2, (edge - at) * 2));
            at = edge;
        }

        return result;
    }
}

/// <summary>A 16-bit stereo WAV file.</summary>
internal static class WavFile
{
    /// <summary>Writes <paramref name="samples"/> (interleaved, -1 to 1, clipped) to <paramref name="path"/>.</summary>
    public static void Write(string path, float[] samples, int rate)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        var bytes = samples.Length * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(rate);
        writer.Write(rate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        foreach (var sample in samples)
        {
            writer.Write((short)Math.Round(Math.Clamp(sample, -1f, 1f) * short.MaxValue));
        }
    }
}
