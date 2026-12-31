using System.Globalization;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>The command line options of mode "hunt" (issue #1509).</summary>
internal static class HuntOptions
{
    /// <summary>The most tries per level and hunter <c>--tries</c> takes.</summary>
    public const int MostTries = 1000;

    public const string Usage = "       hunt also: [--tries N (default 3)] [--site Start|BossGate|Midway|Far] [--parallel N (default 1)]";

    // A new option is a new line here: its name, and what takes its value (null, or the message why it cannot).
    private static readonly Dictionary<string, Func<HuntMode, string, string?>> ByName = new()
    {
        ["--tries"] = Tries,
        ["--site"] = Site,
        ["--parallel"] = SideBySide,
    };

    /// <summary>
    /// True if <paramref name="name"/> is for this class to read. <c>--parallel</c> belongs to other modes too and is
    /// only read here with mode hunt.
    /// </summary>
    public static bool Claims(string mode, string name) => ByName.ContainsKey(name) && (mode == "hunt" || name != "--parallel");

    /// <summary>Reads the option at <paramref name="at"/> and its value; null, or the message why it cannot.</summary>
    public static string? Read(HuntMode hunt, string mode, string[] args, ref int at)
    {
        var name = args[at];
        if (mode != "hunt")
        {
            return $"{name} goes with mode hunt only, not with '{mode}'.";
        }

        return at + 1 < args.Length ? ByName[name](hunt, args[++at]) : $"{name} needs a value.";
    }

    private static string? Tries(HuntMode hunt, string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 1 || count > MostTries)
        {
            return $"--tries takes a whole number from 1 to {MostTries}, not '{value}'.";
        }

        hunt.Tries = count;
        return null;
    }

    private static string? Site(HuntMode hunt, string value)
    {
        if (!Enum.TryParse<TeleporterSite>(value, ignoreCase: true, out var site) || !Enum.IsDefined(site))
        {
            return $"--site takes {string.Join(", ", Enum.GetNames<TeleporterSite>())}, not '{value}'.";
        }

        hunt.Site = site;
        return null;
    }

    private static string? SideBySide(HuntMode hunt, string value)
    {
        if (!FightOptions.TryParallel(value, out var count, out var error))
        {
            return error;
        }

        hunt.Parallel = count;
        return null;
    }
}
