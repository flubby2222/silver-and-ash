using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Logging;

/// <summary>
/// Issue #1295: no test set-up and no C# tool may use the real data folder <c>%LOCALAPPDATA%\SilverAndAsh</c> (logs,
/// runs.log, settings.json) - a run of the test suite would push the logs of real rounds out (the folder keeps only ten).
/// Tests work in their own temporary folders. Only the game itself (<c>SilverAndAsh.Game</c>) may name that folder; a test
/// that needs a place for files takes <see cref="Path.GetTempPath"/> and deletes it again. The game start must choose its
/// log folder through <see cref="LogFolder"/>. Reads the source, as <see cref="StartConsoleSourceTests"/> does,
/// because the game cannot be started in a test.
/// </summary>
public class LogFolderSourceTests
{
    private static readonly string[] RealFolderMarks = ["SpecialFolder.LocalApplicationData", "GetEnvironmentVariable(\"LOCALAPPDATA\")", "LocalAppData"];

    [Fact]
    public void No_test_and_no_cs_tool_names_the_real_data_folder()
    {
        var offenders = SourceFiles("tests", "tools")
            .Where(path => !path.EndsWith(nameof(LogFolderSourceTests) + ".cs", StringComparison.Ordinal))
            .Where(path => NamesRealFolder(File.ReadAllText(path)))
            .ToList();

        Assert.True(offenders.Count == 0, "These files name the real data folder (LOCALAPPDATA); use a temporary folder: " + string.Join(", ", offenders));
    }

    [Fact]
    public void The_check_recognises_the_real_folder_in_every_spelling()
    {
        Assert.True(NamesRealFolder("Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)"));
        Assert.True(NamesRealFolder("Environment.GetEnvironmentVariable(\"LOCALAPPDATA\")"));
        Assert.True(NamesRealFolder("var x = LocalAppData;"));
        Assert.False(NamesRealFolder("Path.Combine(Path.GetTempPath(), \"logs\")"));
    }

    [Fact]
    public void The_game_start_picks_its_log_folder_through_LogFolder()
    {
        var program = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Program.cs"));

        // Which folders go in is tested in LogFolderTests: Program hands over only the two base folders.
        Assert.Matches(new Regex(@"var logDirectory = LogFolder\.For\(\s*args,\s*Environment\.GetFolderPath\(Environment\.SpecialFolder\.LocalApplicationData\),\s*Path\.GetTempPath\(\)\);"), program);
        Assert.Single(Regex.Matches(program, @"FileLog\.Start\("));
        Assert.Contains("FileLog.Start(logDirectory)", program, StringComparison.Ordinal);
    }

    private static bool NamesRealFolder(string text) => RealFolderMarks.Any(mark => text.Contains(mark, StringComparison.Ordinal));

    private static IEnumerable<string> SourceFiles(params string[] roots) =>
        roots.SelectMany(root => Directory.EnumerateFiles(RepositoryFiles.Find(root), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
}
