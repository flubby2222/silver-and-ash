namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #886: the game is a window application without a console of its own, so the line of a failed start
/// (<see cref="StartFailure"/>) was invisible in the terminal. <c>ParentConsole.Attach</c> (SilverAndAsh.Game) hooks the
/// process to the console of the program that started it. That needs a real console, which no test can open, so this reads
/// the source, as <see cref="Presentation.WeaponDepthPassSourceTests"/> does: taking the call out of Program, or moving
/// it to the start of every run, turns a test red. Which streams count as missing is <see cref="StandardHandles"/>, tested
/// directly. The real effect (same command, silent before, a line after; no log lines on a normal start) is in the pull
/// request.
/// </summary>
public class StartConsoleSourceTests
{
    private static readonly string Program = Read("src/SilverAndAsh.Game/Program.cs");
    private static readonly string Console = Read("src/SilverAndAsh.Game/ParentConsole.cs");
    private static readonly string Project = Read("src/SilverAndAsh.Game/SilverAndAsh.Game.csproj");

    [Fact]
    public void The_game_attaches_only_right_before_it_writes_a_line()
    {
        var attaches = System.Text.RegularExpressions.Regex.Matches(Program, @"ParentConsole\.Attach\(\);");

        Assert.NotEmpty(attaches);
        foreach (System.Text.RegularExpressions.Match attach in attaches)
        {
            var next = Program[(attach.Index + attach.Length)..].TrimStart();
            Assert.True(
                next.StartsWith("Console.", StringComparison.Ordinal) || next.StartsWith("foreach (var scene in ", StringComparison.Ordinal),
                $"ParentConsole.Attach() at {attach.Index} is not directly followed by an output: the game would hang on the terminal without writing there.");
        }
    }

    [Fact]
    public void A_normal_start_and_the_photo_clip_and_bench_runs_do_not_attach()
    {
        // Attached, the game would get Ctrl+C and the closing of the terminal, and Raylib would write ~490 log lines into it.
        var firstAttach = Program.IndexOf("ParentConsole.Attach();", StringComparison.Ordinal);
        var logStart = Program.IndexOf("log = FileLog.Start(", StringComparison.Ordinal);
        var runGame = Program.IndexOf("static void RunGame(", StringComparison.Ordinal);

        Assert.True(logStart >= 0 && runGame > logStart, "Program.cs changed its shape: this test must follow it.");
        Assert.True(firstAttach > logStart, "ParentConsole.Attach() runs before the start has failed or written anything.");
        Assert.DoesNotContain("ParentConsole", Program[runGame..], StringComparison.Ordinal);
    }

    [Fact]
    public void The_failed_start_attaches_and_then_prints_its_line_to_the_error_output()
    {
        var describe = Program.IndexOf("StartFailure.Describe(", StringComparison.Ordinal);
        var attach = Program.IndexOf("ParentConsole.Attach();", describe, StringComparison.Ordinal);
        var print = Program.IndexOf("Console.Error.WriteLine(failure);", describe, StringComparison.Ordinal);

        Assert.True(describe >= 0 && attach > describe, "A failed start no longer attaches to the terminal: its line is silent again.");
        Assert.True(print > attach, "A failed start no longer writes its line with Console.Error.WriteLine(failure) after attaching.");
    }

    [Fact]
    public void The_attach_joins_the_parent_without_opening_a_window_and_leaves_redirected_streams_alone()
    {
        Assert.Contains("AttachConsole(StandardHandles.ParentProcess)", Console, StringComparison.Ordinal);
        Assert.DoesNotContain("AllocConsole", Console, StringComparison.Ordinal);
        Assert.Contains("StandardHandles.Missing(which => GetStdHandle(which).ToInt64())", Console, StringComparison.Ordinal);
        Assert.Contains("SetStdHandle(which, console)", Console, StringComparison.Ordinal);
        Assert.Contains("StandardHandles.HasTarget(console.ToInt64())", Console, StringComparison.Ordinal);
    }

    [Fact]
    public void The_game_stays_a_window_application_so_a_normal_start_opens_no_console_window()
    {
        Assert.Contains("<OutputType>WinExe</OutputType>", Project, StringComparison.Ordinal);
    }

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));
}
