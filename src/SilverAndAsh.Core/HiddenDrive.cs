using System.Globalization;

namespace SilverAndAsh.Core;

/// <summary>How a hidden drive comes to its end by itself.</summary>
public enum DriveEnd
{
    /// <summary>The input script has nothing left to do: a good end, exit code 0.</summary>
    ScriptOver,

    /// <summary>The drive ran into its time limit: exit code <see cref="HiddenDrive.TimeUpExitCode"/>.</summary>
    TimeUp,
}

/// <summary>
/// A drive with an input script in a window that is never shown (<c>--input-script</c> with <c>--hidden</c>, issue #1866):
/// testers play through menus, pause and restarts on a computer somebody is working at. Nobody can see or close such a
/// window, so the drive ends by itself; nothing of it goes to the screen or the speakers, and its settings, logs and
/// progress stay in the folder <c>--out</c> names, never in the player's. Plain logic without Raylib; the game project
/// opens the window and asks here. Only the debug version has it (see <see cref="DebugOnlyOptions"/>).
/// </summary>
public sealed class HiddenDrive
{
    /// <summary>Exit code of a drive that ran into its time limit (1 is a start or a game that failed).</summary>
    public const int TimeUpExitCode = 2;

    /// <summary>
    /// Frames a second of a hidden drive. No monitor sets the pace of a window that is not shown, and the script counts
    /// frames: without a limit of its own it would race through.
    /// </summary>
    public const int FramesPerSecond = 60;

    /// <summary>The longest a hidden drive plays.</summary>
    public static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(10);

    /// <summary>How long after <see cref="TimeLimit"/> the watchdog ends a drive whose frames no longer come.</summary>
    public static readonly TimeSpan WatchdogGrace = TimeSpan.FromSeconds(30);

    private string stand = string.Empty;

    private HiddenDrive(string folder) => Folder = folder;

    /// <summary>The full path of the folder for the settings, the progress, the recordings and (below <c>logs</c>) the logs.</summary>
    public string Folder { get; }

    /// <summary>The hidden drive <paramref name="options"/> ask for, or null if they ask for none.</summary>
    /// <exception cref="ArgumentException">If its folder is the player's data folder or inside it.</exception>
    public static HiddenDrive? For(LaunchOptions options, string localAppData)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Hidden || options.InputScriptPath is null)
        {
            return null;
        }

        var folder = Path.GetFullPath(options.PhotoFolder!);
        return DataFolder.IsPlayers(folder, localAppData)
            ? throw new ArgumentException(
                $"'--out {options.PhotoFolder}' lies in the player's data folder; a hidden drive needs a folder of its own.")
            : new HiddenDrive(folder);
    }

    /// <summary>
    /// The folder of the hidden drive that <paramref name="args"/> ask for, read before they are parsed (the log must exist
    /// before a wrong argument can be reported in it). Null if they ask for none, name no folder or name the player's.
    /// </summary>
    public static string? FolderIn(IReadOnlyList<string> args, string localAppData)
    {
        ArgumentNullException.ThrowIfNull(args);
        var list = args.ToList();
        var at = list.LastIndexOf("--out") + 1; // a repeated --out: the last one wins, as in LaunchOptions.Parse
        if (!list.Contains("--hidden") || !list.Contains("--input-script") || at == 0 || at == list.Count
            || string.IsNullOrWhiteSpace(list[at]))
        {
            return null;
        }

        var folder = Path.GetFullPath(list[at]);
        return DataFolder.IsPlayers(folder, localAppData) ? null : folder;
    }

    /// <summary>
    /// Whether the drive ends now, after <paramref name="elapsed"/> time of play: null while it goes on. A script that is
    /// over counts first: it has done all it was to do.
    /// </summary>
    public static DriveEnd? End(bool scriptOver, TimeSpan elapsed) =>
        scriptOver ? DriveEnd.ScriptOver
        : elapsed >= TimeLimit ? DriveEnd.TimeUp
        : null;

    /// <summary>
    /// Where the game stands, in words: the screen and, on the title screen and in the pause menu, the open page
    /// (<paramref name="page"/>, "Main" for the buttons themselves).
    /// </summary>
    public static string Stand(bool onTitle, bool menuOpen, bool runOver, string page)
    {
        var screen = onTitle ? "title screen" : runOver ? "end screen" : menuOpen ? "pause menu" : "run";
        return (onTitle || menuOpen) && page != "Main" ? $"{screen}, page {page}" : screen;
    }

    /// <summary>
    /// The log line for this frame if the game stands somewhere else than in the frame before, else null. With the ticks of
    /// the world next to the frame: a tester sees that a pause held the world, which no picture can show here.
    /// </summary>
    public string? Note(int frame, long tick, string now)
    {
        if (now == stand)
        {
            return null;
        }

        stand = now;
        return string.Create(CultureInfo.InvariantCulture, $"Drive: frame {frame}, tick {tick}: {now}.");
    }

    /// <summary>
    /// A clock of its own that calls <paramref name="end"/> once, <paramref name="after"/> from now: for a drive whose
    /// frames no longer come, which the loop cannot end. Without <paramref name="after"/>: the limit and its grace. It runs
    /// during loading too, so a start that hangs ends as well; <see cref="CountAnew"/> when the loading is over.
    /// </summary>
    public static Timer Watchdog(Action end, TimeSpan? after = null)
    {
        ArgumentNullException.ThrowIfNull(end);
        var watchdog = new Timer(_ => end(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        CountAnew(watchdog, after);
        return watchdog;
    }

    /// <summary>
    /// Lets <paramref name="watchdog"/> count from now: the loading is over, and its time, like <see cref="TimeLimit"/>,
    /// is the time of play - so a slow start does not bring it in before the orderly end of the loop.
    /// </summary>
    public static void CountAnew(Timer watchdog, TimeSpan? after = null)
    {
        ArgumentNullException.ThrowIfNull(watchdog);
        watchdog.Change(after ?? TimeLimit + WatchdogGrace, Timeout.InfiniteTimeSpan);
    }
}
