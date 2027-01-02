namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The folder of <c>--photo ... --out &lt;folder&gt;</c> must be empty or not there yet (issue #639): pictures of an
/// earlier run lying next to the new ones are easily compared with them by mistake. The standard folder (no
/// <c>--out</c>) is not checked; there every scene simply overwrites its own two files. Every folder pictures go into,
/// the standard one too, must also take a new file (<see cref="EnsureWritable"/>).
/// </summary>
public static class PhotoFolder
{
    /// <summary>Throws if <paramref name="folder"/> exists and holds anything (a file or a folder).</summary>
    /// <exception cref="PhotoFolderNotEmptyException">The folder is not empty; the message names it and what to do.</exception>
    public static void EnsureEmpty(string folder)
    {
        if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            return;
        }

        throw new PhotoFolderNotEmptyException(
            $"The folder for the pictures is not empty: '{folder}'. Pictures of an earlier run would lie next to the new ones - " +
            "choose a new folder with '--out' or empty this one first.");
    }

    /// <summary>
    /// Makes <paramref name="folder"/> if it is not there and tries that a file can be made in it; the file is gone again
    /// at once (issue #231). Asked before a window opens, so a folder nothing can be written into is a line on the console
    /// and not a crash at the first picture.
    /// </summary>
    /// <exception cref="PhotoFolderNotWritableException">The message names the folder and the reason.</exception>
    public static void EnsureWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $"write-test-{Guid.NewGuid():N}.tmp");
            using var file = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        }
        catch (Exception reason) when (reason is IOException or UnauthorizedAccessException)
        {
            throw new PhotoFolderNotWritableException(
                $"Cannot write into the folder '{folder}': {reason.Message} Choose another folder with '--out'.", reason);
        }
    }
}
