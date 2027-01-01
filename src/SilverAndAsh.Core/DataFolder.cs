namespace SilverAndAsh.Core;

/// <summary>
/// Where one start of the game keeps its own files: <c>settings.json</c>, <c>runs.log</c>, <c>discovered.json</c> and the
/// recordings. Normally that is the player's folder <c>%LOCALAPPDATA%\SilverAndAsh</c>. A hidden run (<c>--hidden</c>,
/// issue #1434) is no game of the player: it must neither read nor write that folder, so it gets one below the temporary
/// folder - there are no settings there, the run takes the standard ones. A hidden drive with an input script (issue #1866)
/// writes settings and progress and therefore takes the folder <c>--out</c> names (<see cref="HiddenDrive"/>), so what it
/// writes never reaches the next photo run. The logs have their own choice, <see cref="Logging.LogFolder"/>. Pure functions:
/// the base folders come in as parameters.
/// </summary>
public static class DataFolder
{
    /// <summary>
    /// <c>SilverAndAsh</c> below <paramref name="localAppData"/>, or <c>SilverAndAsh-tools\hidden-data</c> below
    /// <paramref name="tempFolder"/> if the run is <paramref name="hidden"/>.
    /// </summary>
    public static string For(bool hidden, string localAppData, string tempFolder) =>
        hidden ? Path.Combine(tempFolder, "SilverAndAsh-tools", "hidden-data") : Path.Combine(localAppData, "SilverAndAsh");

    /// <summary>
    /// The folder of a start that may be a hidden drive (issue #1866): with a <paramref name="drive"/> its own folder, whatever
    /// else holds - never the player's - else as without one.
    /// </summary>
    public static string For(bool hidden, string localAppData, string tempFolder, HiddenDrive? drive) =>
        drive?.Folder ?? For(hidden, localAppData, tempFolder);

    /// <summary>True if <paramref name="folder"/> is the player's data folder below <paramref name="localAppData"/> or lies in it.</summary>
    public static bool IsPlayers(string folder, string localAppData)
    {
        var players = Path.GetFullPath(For(hidden: false, localAppData, tempFolder: string.Empty)) + Path.DirectorySeparatorChar;
        var asked = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        return asked.StartsWith(players, StringComparison.OrdinalIgnoreCase);
    }
}
