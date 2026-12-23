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

    /// <summary>
    /// For each span the window is open: level and highs (above 1 kHz) before, during and after it, each against the same
    /// stretch without the window, and the biggest step from sample to sample on the ways there and back (issue #1269).
    /// </summary>
    public static string BoonReport(float[] plain, float[] muffled, IReadOnlyList<(double From, double To)> spans, double fadeSeconds)
    {
        var plainHighs = Highs(plain);
        var muffledHighs = Highs(muffled);
        var settle = fadeSeconds + 0.05;
        var lines = new List<string>();
        foreach (var (from, to) in spans)
        {
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"Fenster offen {from:0.00}-{to:0.00} s"));
            foreach (var (name, a, b) in new[] { ("davor", Math.Max(0, from - 2), from), ("währenddessen", from + settle, to), ("danach", to + settle, to + settle + 2) })
            {
                if (b <= a)
                {
                    continue;
                }

                var (i, j) = ((int)(a * Renderer.SampleRate), (int)(b * Renderer.SampleRate));
                var (dry, wet) = (Db(Measure(plain, i, j).Rms), Db(Measure(muffled, i, j).Rms));
                var (dryHigh, wetHigh) = (Db(Measure(plainHighs, i, j).Rms), Db(Measure(muffledHighs, i, j).Rms));
                lines.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {name,-14} Pegel {dry:0.00} -> {wet:0.00} dBFS ({wet - dry:+0.00;-0.00;0.00} dB), Höhen {dryHigh:0.00} -> {wetHigh:0.00} dBFS ({wetHigh - dryHigh:+0.00;-0.00;0.00} dB)"));
            }

            foreach (var (name, edge) in new[] { ("Übergang hin", from), ("Übergang zurück", to) })
            {
                var (i, j) = ((int)(edge * Renderer.SampleRate), (int)((edge + settle) * Renderer.SampleRate));
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"  {name,-15} größter Schritt ohne {BiggestStep(plain, i, j):0.00000}, mit {BiggestStep(muffled, i, j):0.00000}"));
            }
        }

        return string.Join(Environment.NewLine, lines);
    }

    // Two one-pole high-pass stages at 1 kHz.
    private static float[] Highs(float[] samples)
    {
        var follow = 1f - MathF.Exp(-MathF.Tau * 1000f / Renderer.SampleRate);
        var result = (float[])samples.Clone();
        for (var channel = 0; channel < 2; channel++)
        {
            float first = 0f, second = 0f;
            for (var i = channel; i < result.Length; i += 2)
            {
                first += (result[i] - first) * follow;
                var high = result[i] - first;
                second += (high - second) * follow;
                result[i] = high - second;
            }
        }

        return result;
    }

    private static float BiggestStep(float[] samples, int fromFrame, int toFrame)
    {
        var biggest = 0f;
        for (var i = Math.Max(2, fromFrame * 2); i < Math.Min(toFrame * 2, samples.Length); i++)
        {
            biggest = Math.Max(biggest, Math.Abs(samples[i] - samples[i - 2]));
        }

        return biggest;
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
