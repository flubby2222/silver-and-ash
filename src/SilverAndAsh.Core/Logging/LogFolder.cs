using SilverAndAsh.Core.Photos;

namespace SilverAndAsh.Core.Logging;

/// <summary>
/// Where a game start writes its log (issue #1295). The folder of the real rounds (<c>%LOCALAPPDATA%\SilverAndAsh\logs</c>)
/// keeps only the newest <see cref="FileLog.DefaultFilesToKeep"/> files, so every start that is no round - a photo or clip
/// run, the bench, the smoke test - would push the log of a real round out. Those starts get a folder of their own.
/// A pure function: both folders come in as parameters, nothing is read from the environment.
/// </summary>
public static class LogFolder
{
    /// <summary>
    /// The options that make a start a tool run and not a round. A table: a new one is one more entry (the option itself
    /// is parsed by <see cref="LaunchOptions"/> and <see cref="SmokeCheck"/>).
    /// </summary>
    private static readonly string[] ToolOptions = ["--photo", "--clip", "--bench", SmokeCheck.Option];

    /// <summary>
    /// <paramref name="toolFolder"/> if <paramref name="args"/> start a tool run, otherwise <paramref name="roundFolder"/>.
    /// Looked at before the arguments are parsed, because the log must exist before a wrong argument can be reported in it.
    /// </summary>
    public static string For(IReadOnlyList<string> args, string roundFolder, string toolFolder) =>
        IsToolRun(args) ? toolFolder : roundFolder;

    /// <summary>True if one of <paramref name="args"/> is an option of a tool run.</summary>
    public static bool IsToolRun(IReadOnlyList<string> args) =>
        args.Any(arg => ToolOptions.Contains(arg, StringComparer.Ordinal));
}
