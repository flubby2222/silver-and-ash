using System.Globalization;

/// <summary>Measures the rendered samples (before the WAV file clips them): peak and RMS level in dBFS.</summary>
internal static class Levels
{
    /// <summary>One line: the peak of the whole recording, and peak and RMS of the boss fight (<paramref name="boss"/> in ticks).</summary>
    public static string Report(float[] samples, (long From, long To) boss, int framesPerTick)
    {
        var all = Measure(samples, 0, samples.Length / 2);
        var window = Measure(samples, (int)(boss.From * framesPerTick), (int)(boss.To * framesPerTick));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Pegel (vor dem Begrenzen): gesamt Spitze {Db(all.Peak):0.00} dBFS ({all.Peak:0.000}); Bosskampf Spitze {Db(window.Peak):0.00} dBFS ({window.Peak:0.000}), RMS {Db(window.Rms):0.00} dBFS.");
    }

    private static (float Peak, double Rms) Measure(float[] samples, int fromFrame, int toFrame)
    {
        toFrame = Math.Min(toFrame, samples.Length / 2);
        var peak = 0f;
        var sum = 0.0;
        var count = 0;
        for (var i = fromFrame * 2; i < toFrame * 2; i++)
        {
            peak = Math.Max(peak, Math.Abs(samples[i]));
            sum += (double)samples[i] * samples[i];
            count++;
        }

        return (peak, count == 0 ? 0 : Math.Sqrt(sum / count));
    }

    private static double Db(double level) => level <= 0 ? double.NegativeInfinity : 20 * Math.Log10(level);
}
