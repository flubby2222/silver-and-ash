namespace SilverAndAsh.Core.Tests;

/// <summary>
/// <see cref="RepositoryFiles"/> stays in its own working copy (issue #1384). The tests build a main folder with a
/// second working copy inside it, as .claude/worktrees/ does.
/// </summary>
public sealed class RepositoryFilesTests : IDisposable
{
    private readonly string _main = Directory.CreateTempSubdirectory("silver-and-ash-repository-files").FullName;

    public void Dispose() => Directory.Delete(_main, recursive: true);

    /// <summary>The working copy inside the main folder and the folder the search starts in, deep inside that copy.</summary>
    private (string Copy, string Output) NestedCopy(bool gitIsFile)
    {
        Directory.CreateDirectory(Path.Combine(_main, ".git"));
        var copy = Path.Combine(_main, ".claude", "worktrees", "copy");
        var output = Directory.CreateDirectory(Path.Combine(copy, "tests", "bin", "Release")).FullName;
        if (gitIsFile)
        {
            File.WriteAllText(Path.Combine(copy, ".git"), "gitdir: elsewhere");
        }
        else
        {
            Directory.CreateDirectory(Path.Combine(copy, ".git"));
        }

        return (copy, output);
    }

    private static string Write(string root, string name)
    {
        var file = Path.Combine(root, "assets", name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, name);
        return file;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Files_and_folders_of_the_own_working_copy_are_found_up_to_its_root(bool gitIsFile)
    {
        var (copy, output) = NestedCopy(gitIsFile);
        var own = Write(copy, "level.txt");
        Write(_main, "level.txt");

        Assert.Equal(own, RepositoryFiles.FindFrom(output, "assets/level.txt"));
        Assert.Equal(Path.Combine(copy, "assets"), RepositoryFiles.FindFrom(output, "assets"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_file_that_only_the_folder_around_the_working_copy_has_is_missing(bool gitIsFile)
    {
        var (copy, output) = NestedCopy(gitIsFile);
        Write(_main, "level.txt");

        var error = Assert.Throws<FileNotFoundException>(() => RepositoryFiles.FindFrom(output, "assets/level.txt"));

        Assert.Contains("'assets/level.txt'", error.Message, StringComparison.Ordinal);
        Assert.Contains($"working copy '{copy}'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_git_entry_the_search_goes_on_upwards()
    {
        var file = Write(_main, "level.txt");
        var output = Directory.CreateDirectory(Path.Combine(_main, "tests", "bin")).FullName;

        Assert.Equal(file, RepositoryFiles.FindFrom(output, @"assets\level.txt"));
    }

    [Fact]
    public void A_file_that_is_nowhere_is_named()
    {
        var error = Assert.Throws<FileNotFoundException>(() => RepositoryFiles.FindFrom(_main, "no-such-file-1384.txt"));

        Assert.Contains("'no-such-file-1384.txt'", error.Message, StringComparison.Ordinal);
    }
}
