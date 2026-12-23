namespace SilverAndAsh.Core;

/// <summary>
/// Where one start of the game keeps its own files: <c>settings.json</c>, <c>runs.log</c>, <c>discovered.json</c> and the
/// recordings. Normally that is the player's folder <c>%LOCALAPPDATA%\SilverAndAsh</c>. A hidden run (<c>--hidden</c>,
/// issue #1434) is no game of the player: it must neither read nor write that folder, so it gets one below the temporary
/// folder - there are no settings there, the run takes the standard ones. The logs have their own choice, <see
/// cref="Logging.LogFolder"/>. A pure function: both base folders come in as parameters.
/// </summary>
public static class DataFolder
{
    /// <summary>
    /// <c>SilverAndAsh</c> below <paramref name="localAppData"/>, or <c>SilverAndAsh-tools\hidden-data</c> below
    /// <paramref name="tempFolder"/> if the run is <paramref name="hidden"/>.
    /// </summary>
    public static string For(bool hidden, string localAppData, string tempFolder) =>
        hidden ? Path.Combine(tempFolder, "SilverAndAsh-tools", "hidden-data") : Path.Combine(localAppData, "SilverAndAsh");
}
