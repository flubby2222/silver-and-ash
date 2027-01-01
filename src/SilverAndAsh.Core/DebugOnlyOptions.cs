namespace SilverAndAsh.Core;

/// <summary>
/// The launch options that only the debug version of the game honours (<c>dotnet run</c>). The release version stops with a
/// clear line instead of ignoring them (issue #1177: <c>--give</c> was dropped without a word there). One table row per
/// option, so a new debug option is one more row, not one more branch in <c>Program.cs</c>; the order is the order in which
/// the first match is reported, as the branches in <c>Program.cs</c> had it. Plain logic without Raylib: the release branch
/// of <c>Program.cs</c> only calls <see cref="RejectAll"/>, and tests reach it in either build configuration.
/// </summary>
public static class DebugOnlyOptions
{
    private sealed record Entry(string Option, Func<LaunchOptions, bool, bool> IsGiven);

    private static readonly IReadOnlyList<Entry> Table =
    [
        new(Photos.SmokeCheck.Option, (_, smoke) => smoke),
        new("--showroom", (options, _) => options.Showroom),
        new("--course", (options, _) => options.Course),
        new("--bench", (options, _) => options.Bench is not null),
        new("--photo", (options, _) => options.Photo is not null),
        new("--clip", (options, _) => options.Clip is not null),
        new("--clip-times", (options, _) => options.ClipTimes),
        new("--hidden", (options, _) => options.Hidden),
        new("--look", (options, _) => options.Look is not null),
        new("--window", (options, _) => options.Window is not null),
        new("--speed", (options, _) => options.Speed is not null),
        new("--give", (options, _) => options.Give is { Count: > 0 }),
        new("--input-script", (options, _) => options.InputScriptPath is not null),
    ];

    /// <summary>Every option that only the debug version honours, in the order <see cref="RejectAll"/> checks them.</summary>
    public static IReadOnlyList<string> Names { get; } = Table.Select(entry => entry.Option).ToList();

    /// <summary>
    /// For the release version: throws if <paramref name="options"/> (or <paramref name="smoke"/>, which is read apart from
    /// them) carries an option that works only in the debug version. Names the first one found.
    /// </summary>
    /// <exception cref="ArgumentException">If such an option was given.</exception>
    public static void RejectAll(LaunchOptions options, bool smoke)
    {
        ArgumentNullException.ThrowIfNull(options);
        var found = Table.FirstOrDefault(entry => entry.IsGiven(options, smoke));
        if (found is not null)
        {
            throw new ArgumentException($"'{found.Option}' works only in the debug version (dotnet run).");
        }
    }
}
