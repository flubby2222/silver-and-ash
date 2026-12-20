using System.Globalization;
using SilverAndAsh.Core.Audio;

/// <summary>The command line of the recording.</summary>
internal sealed record RenderOptions(
    string AssetsDirectory, string Out, string Marks, string RiserIn, double RiserAfterSeconds, bool Ending,
    double CatacombsSeconds, double AntechamberSeconds, float Master)
{
    /// <summary>The sections the riser may be called in (the two it can follow in phase 1).</summary>
    private static readonly string[] RiserSections = [BossSections.Percussion, BossSections.Phase1Loop];

    /// <summary>Reads <paramref name="args"/>; null and a message in <paramref name="problem"/> when they are wrong.</summary>
    public static RenderOptions? Parse(string[] args, out string problem)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
            {
                problem = $"Unknown or incomplete argument '{args[i]}'. {Usage}";
                return null;
            }

            values[args[i]] = args[++i];
        }

        if (!values.TryGetValue("--out", out var output) || !values.TryGetValue("--marks", out var marks))
        {
            problem = $"--out and --marks are needed. {Usage}";
            return null;
        }

        var riserIn = values.GetValueOrDefault("--riser-in", BossSections.Percussion);
        var culture = CultureInfo.InvariantCulture;
        if (!RiserSections.Contains(riserIn)
            || !double.TryParse(values.GetValueOrDefault("--riser-after-s", "4"), culture, out var after)
            || !double.TryParse(values.GetValueOrDefault("--catacombs-s", "6"), culture, out var catacombs)
            || !double.TryParse(values.GetValueOrDefault("--antechamber-s", "12"), culture, out var antechamber)
            || !float.TryParse(values.GetValueOrDefault("--master", "0.7"), culture, out var master))
        {
            problem = $"A value is wrong. {Usage}";
            return null;
        }

        problem = string.Empty;
        return new RenderOptions(
            values.GetValueOrDefault("--assets", Path.Combine("assets", "audio")), output, marks, riserIn, after,
            values.GetValueOrDefault("--ending", "yes") == "yes", catacombs, antechamber, master);
    }

    private static string Usage =>
        "Usage: --out <file.wav> --marks <marks.txt> [--assets dir] [--riser-in percussion|phase1-loop] [--riser-after-s n] [--ending yes|no] [--catacombs-s n] [--antechamber-s n] [--master n]";
}
