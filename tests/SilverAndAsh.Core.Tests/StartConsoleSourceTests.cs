namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #886: the game is a window application without a console of its own, so the line of a failed start
/// (<see cref="StartFailure"/>) was invisible in the terminal. <c>ParentConsole.Attach</c> (SilverAndAsh.Game) hooks the
/// process to the console of the program that started it. That needs a real console, which no test can open, so this reads
/// the source, as <see cref="Presentation.WeaponDepthPassSourceTests"/> does: taking the call out of Program, or moving
/// it behind the first output, turns a test red. The real effect (same command, silent before, a line after) is in the pull
/// request.
/// </summary>
public class StartConsoleSourceTests
{
    private static readonly string Program = Read("src/SilverAndAsh.Game/Program.cs");
    private static readonly string Console = Read("src/SilverAndAsh.Game/ParentConsole.cs");
    private static readonly string Project = Read("src/SilverAndAsh.Game/SilverAndAsh.Game.csproj");

    [Fact]
    public void The_game_attaches_to_the_parent_console_once_before_any_output_or_log()
    {
        const string Call = "ParentConsole.Attach();";
        var attach = Program.IndexOf(Call, StringComparison.Ordinal);

        Assert.True(attach >= 0, "Program.cs no longer calls ParentConsole.Attach(): a failed start is silent in the terminal again.");
        Assert.Equal(attach, Program.LastIndexOf(Call, StringComparison.Ordinal));
        var firstConsoleUse = System.Text.RegularExpressions.Regex.Match(Program, @"(?<![A-Za-z])Console\.").Index;
        Assert.True(attach < firstConsoleUse, "ParentConsole.Attach() comes after the first use of Console.");
        foreach (var first in (string[])["FileLog.Start(", "StartFailure.Describe("])
        {
            Assert.True(attach < Program.IndexOf(first, StringComparison.Ordinal), $"ParentConsole.Attach() comes after the first '{first}'.");
        }
    }

    [Fact]
    public void The_failed_start_still_prints_its_line_to_the_error_output()
    {
        var describe = Program.IndexOf("StartFailure.Describe(", StringComparison.Ordinal);
        var print = Program.IndexOf("Console.Error.WriteLine(failure);", describe, StringComparison.Ordinal);

        Assert.True(describe >= 0 && print > describe, "A failed start no longer writes its line with Console.Error.WriteLine(failure).");
    }

    [Fact]
    public void The_attach_joins_the_parent_without_opening_a_window_and_leaves_redirected_streams_alone()
    {
        Assert.Contains("AttachConsole(AttachParentProcess)", Console, StringComparison.Ordinal);
        Assert.Contains("AttachParentProcess = -1", Console, StringComparison.Ordinal);
        Assert.DoesNotContain("AllocConsole", Console, StringComparison.Ordinal);
        Assert.Contains("Where(which => !HasTarget(GetStdHandle(which)))", Console, StringComparison.Ordinal);
        Assert.Contains("SetStdHandle(which, console)", Console, StringComparison.Ordinal);
    }

    [Fact]
    public void The_game_stays_a_window_application_so_a_normal_start_opens_no_console_window()
    {
        Assert.Contains("<OutputType>WinExe</OutputType>", Project, StringComparison.Ordinal);
    }

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));
}
