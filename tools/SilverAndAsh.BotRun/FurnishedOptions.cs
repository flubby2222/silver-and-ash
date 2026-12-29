using System.Globalization;

namespace SilverAndAsh.BotRun;

/// <summary>The command line options of mode "furnished" (issue #1509).</summary>
internal static class FurnishedOptions
{
    /// <summary>The longest walk <c>--walk</c> takes.</summary>
    public const int MostWalkSeconds = 600;

    public const string Usage = "       furnished also: [--density 0..1] [--hall FILE] [--walk SECONDS (the player walks about first)] [--parallel N (default 1)]";

    // A new option is a new line here: its name, and what takes its value (null, or the message why it cannot).
    private static readonly Dictionary<string, Func<FurnishedMode, string, string?>> ByName = new()
    {
        ["--density"] = Density,
        ["--hall"] = (furnished, value) => furnished.LoadHall(value),
        ["--walk"] = Walk,
        ["--parallel"] = SideBySide,
    };

    /// <summary>
    /// True if <paramref name="name"/> is for this class to read: an option of mode furnished. <c>--parallel</c> belongs
    /// to mode fight too and is only read here with mode furnished.
    /// </summary>
    public static bool Claims(string mode, string name) =>
        ByName.ContainsKey(name) && (mode == "furnished" || name != "--parallel");

    /// <summary>Reads the option at <paramref name="at"/> and its value; null, or the message why it cannot.</summary>
    public static string? Read(FurnishedMode furnished, string mode, string[] args, ref int at)
    {
        var name = args[at];
        if (mode != "furnished")
        {
            return $"{name} goes with mode furnished only, not with '{mode}'.";
        }

        return at + 1 < args.Length ? ByName[name](furnished, args[++at]) : $"{name} needs a value.";
    }

    private static string? Density(FurnishedMode furnished, string value)
    {
        if (!double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var share) || !(share <= 1))
        {
            return $"--density takes the share of cells with a prop from 0 to 1, not '{value}'.";
        }

        furnished.Density = share;
        return null;
    }

    private static string? Walk(FurnishedMode furnished, string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) || seconds is < 1 or > MostWalkSeconds)
        {
            return $"--walk takes the seconds the player walks first, a whole number from 1 to {MostWalkSeconds}, not '{value}'.";
        }

        furnished.WalkSeconds = seconds;
        return null;
    }

    private static string? SideBySide(FurnishedMode furnished, string value)
    {
        if (!FightOptions.TryParallel(value, out var count, out var error))
        {
            return error;
        }

        furnished.Parallel = count;
        return null;
    }
}
