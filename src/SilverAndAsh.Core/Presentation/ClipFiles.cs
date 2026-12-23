using System.Globalization;
using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The GIF files of the recording in their folder (issue #1039): their names, writing one and keeping the folder from
/// growing for ever. Only files with a name that <see cref="NameFor"/> gives are ever deleted - a file that was renamed
/// stays, and so does everything else.
/// </summary>
public static class ClipFiles
{
    /// <summary>How many GIF files of the recording stay in the folder; a new one takes the place of the oldest.</summary>
    public const int FilesToKeep = 20;

    private const string Start = "clip-";
    private const string Ending = ".gif";

    // A file that is not yet whole carries this after its name.
    private const string Unfinished = ".part";

    private const string Stamp = "yyyyMMdd-HHmmss-fff";

    /// <summary>The file name of a recording taken at <paramref name="time"/>; sorted by name, the newest comes last.</summary>
    public static string NameFor(DateTime time) => Start + time.ToString(Stamp, CultureInfo.InvariantCulture) + Ending;

    /// <summary>Whether <paramref name="fileName"/> is exactly a name of <see cref="NameFor"/>.</summary>
    public static bool IsOwnName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return fileName.Length == Start.Length + Stamp.Length + Ending.Length
            && fileName.StartsWith(Start, StringComparison.Ordinal)
            && fileName.EndsWith(Ending, StringComparison.Ordinal)
            && DateTime.TryParseExact(
                fileName.AsSpan(Start.Length, Stamp.Length), Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    /// <summary><paramref name="path"/> as the game shows it: short, and without the name of the user in it.</summary>
    public static string Shown(string path, string localAppData)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(localAppData);
        return localAppData.Length > 0 && path.StartsWith(localAppData + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? "%LOCALAPPDATA%" + path[localAppData.Length..]
            : path;
    }

    /// <summary>
    /// Writes <paramref name="clip"/> as the GIF <paramref name="path"/> and then removes old recordings beside it. A full
    /// disk or a locked folder costs the recording, never the game: the log says why (if it still takes a line), and
    /// nothing half written stays. The file gets its name only once it is whole. <paramref name="create"/> makes the new file (tests stand in a full disk).
    /// </summary>
    /// <returns>Whether the GIF is there.</returns>
    public static bool Save(ClipSnapshot clip, string path, FileLog? log, Func<string, Stream>? create = null)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(path);
        create ??= file => new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16);
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var part = path + Unfinished;
        var made = false;
        try
        {
            Directory.CreateDirectory(folder);
            long bytes;
            using (var file = create(part))
            {
                made = true;
                GifWriter.Write(clip, file);
                bytes = file.Length;
            }

            File.Move(part, path);
            var (width, height, framesPerSecond) = clip.Format;
            Tell(() => log?.Info(
                $"Clip: {clip.Frames.Count} pictures of {width} x {height}, {framesPerSecond} per second, {bytes} bytes, in '{path}'."));
        }
        catch (Exception exception)
        {
            // Whatever it is: this runs beside the game, and the game must go on.
            // First the half file, then the line in the log: on a full disk that makes room for it.
            if (made)
            {
                TryDelete(part, File.Delete);
            }

            Tell(() => log?.Error($"Clip: could not write '{path}'.", exception));
            return false;
        }

        DeleteOldest(folder, FilesToKeep, path, log);
        return true;
    }

    /// <summary>
    /// Keeps the <paramref name="filesToKeep"/> newest GIF files of the recording in <paramref name="folder"/>,
    /// <paramref name="justWritten"/> always among them, and removes unfinished ones an earlier run left. Folders and
    /// files with other names are never touched; a file that cannot be deleted is skipped.
    /// </summary>
    /// <returns>The paths of the files that were deleted.</returns>
    public static IReadOnlyList<string> DeleteOldest(
        string folder, int filesToKeep, string justWritten, FileLog? log = null, Action<string>? delete = null)
    {
        delete ??= File.Delete;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(filesToKeep);
        string[] files;
        try
        {
            files = Directory.GetFiles(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Tell(() => log?.Warning($"Clip: could not look for old recordings in '{folder}'.", exception));
            return [];
        }

        var kept = Path.GetFileName(justWritten);
        var others = files.Where(file => !string.Equals(Path.GetFileName(file), kept, StringComparison.OrdinalIgnoreCase));
        var outdated = others
            .Where(file => IsOwnName(Path.GetFileName(file)))
            .OrderByDescending(file => Path.GetFileName(file), StringComparer.Ordinal)
            .Skip(filesToKeep - 1)
            .Concat(others.Where(IsOwnUnfinished));

        var deleted = outdated.Where(file => TryDelete(file, delete)).ToList();
        if (deleted.Count > 0)
        {
            Tell(() => log?.Info($"Clip: removed {deleted.Count} old files from '{folder}'; the newest {filesToKeep} recordings stay."));
        }

        return deleted;
    }

    // A line in the log about the recording. The log lies on the same disk as the GIF: when that is full, the line fails
    // as well, and that must not cost more than the line.
    internal static void Tell(Action line)
    {
        try
        {
            line();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nowhere left to say it.
        }
    }

    private static bool IsOwnUnfinished(string path)
    {
        var name = Path.GetFileName(path);
        return name.EndsWith(Unfinished, StringComparison.Ordinal) && IsOwnName(name[..^Unfinished.Length]);
    }

    private static bool TryDelete(string path, Action<string> delete)
    {
        try
        {
            delete(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Open in another program, or not allowed: leave it alone.
            return false;
        }
    }
}
