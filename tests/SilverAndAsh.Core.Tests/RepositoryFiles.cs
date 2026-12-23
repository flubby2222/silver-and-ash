namespace SilverAndAsh.Core.Tests;

/// <summary>Finds files of the repository from inside the test output folder.</summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// Returns the full path of the file or folder <paramref name="relativePath"/> (e.g. "assets/levels/test.txt"),
    /// searching upwards from the test output directory to the root of the working copy (see <see cref="FindFrom"/>).
    /// </summary>
    public static string Find(string relativePath) => FindFrom(AppContext.BaseDirectory, relativePath);

    /// <summary>
    /// Like <see cref="Find"/>, starting at <paramref name="startDirectory"/>. The search ends at the first folder that
    /// holds <c>.git</c> - a folder in a clone, a file in a worktree: a worktree can lie inside the main folder
    /// (.claude/worktrees/), whose copy would otherwise stand in for a file that is missing here (issue #1384).
    /// </summary>
    public static string FindFrom(string startDirectory, string relativePath)
    {
        var parts = relativePath.Split('/', '\\');
        var directory = new DirectoryInfo(startDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine([directory.FullName, .. parts]);
            if (File.Exists(candidate) || Directory.Exists(candidate))
            {
                return candidate;
            }

            var git = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(git) || File.Exists(git))
            {
                throw new FileNotFoundException(
                    $"Could not find '{relativePath}' in the working copy '{directory.FullName}' "
                    + $"(searched from '{startDirectory}' up to the folder with .git, not above it).");
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not find '{relativePath}' in '{startDirectory}' or any folder above it.");
    }
}
