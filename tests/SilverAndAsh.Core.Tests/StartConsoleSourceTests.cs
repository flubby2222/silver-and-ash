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
        // What RunGame built before its loop moved to GameStart (issue #1160, step 8): it must not attach either.
        Assert.DoesNotContain("ParentConsole", Read("src/SilverAndAsh.Game/GameStart.cs"), StringComparison.Ordinal);
        // Nor may the loop that moved to GameLoop (step 9).
        Assert.DoesNotContain("ParentConsole", Read("src/SilverAndAsh.Game/GameLoop.cs"), StringComparison.Ordinal);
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

    // Issue #899: the five outputs of Program.cs before RunGame. Each must be preceded directly by Attach(): the first
    // test above only checks what follows an Attach, so taking an Attach away (the line then goes into the void) stayed green.
    [Theory]
    [InlineData("Console.Error.WriteLine($\"Could not create log file")]
    [InlineData("foreach (var scene in PhotoScenes.All)")]
    [InlineData("foreach (var scene in MotionScenes.All)")]
    [InlineData("Console.Error.WriteLine(failure);")]
    [InlineData("Console.Error.WriteLine(exception);")]
    public void Every_output_of_the_start_is_directly_preceded_by_the_attach(string output)
    {
        var index = Program.IndexOf(output, StringComparison.Ordinal);

        Assert.True(index >= 0, $"Program.cs changed its shape: '{output}' is gone, this test must follow it.");
        Assert.EndsWith("ParentConsole.Attach();", Program[..index].TrimEnd(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_start_has_exactly_as_many_attaches_as_outputs_and_no_other_console_call_before_RunGame()
    {
        var runGame = Program.IndexOf("static void RunGame(", StringComparison.Ordinal);
        var start = Program[..runGame];
        var writes = System.Text.RegularExpressions.Regex.Matches(start, @"(?<![A-Za-z])Console\.(Error\.|Out\.)?\w+\(");
        var attaches = System.Text.RegularExpressions.Regex.Matches(start, @"ParentConsole\.Attach\(\);");

        // One Attach for each of the five writes (the two listings write inside a loop right after theirs).
        Assert.Equal(5, attaches.Count);
        Assert.Equal(5, writes.Count);
    }

    [Fact]
    public void Nothing_touches_the_console_between_the_start_decision_and_RunGame()
    {
        // The old fault of #886: an Attach (and a Flush) on the way to RunGame hangs every normal start on the terminal.
        var decision = Program.IndexOf("if (newWorld is not null && nextWorld is not null)", StringComparison.Ordinal);
        var call = Program.IndexOf("RunGame(newWorld", StringComparison.Ordinal);

        Assert.True(decision >= 0 && call > decision, "Program.cs changed its shape: this test must follow it.");
        var between = Program[decision..call];
        Assert.DoesNotContain("ParentConsole", between, StringComparison.Ordinal);
        Assert.DoesNotContain("Console.", between, StringComparison.Ordinal);
    }

    [Fact]
    public void The_attach_points_only_the_missing_streams_at_the_console_and_gives_up_without_any()
    {
        // A redirected stream keeps its target: only the streams Missing() named get the console's handle.
        Assert.Matches(@"foreach \(var which in missing\)\s*\{\s*SetStdHandle\(which, console\);\s*\}", Console);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(Console, @"SetStdHandle\(").Count); // the call and the import
        Assert.DoesNotContain("StandardHandles.Output", Console, StringComparison.Ordinal);
        Assert.DoesNotContain("StandardHandles.Error", Console, StringComparison.Ordinal);
        Assert.Contains("missing.Count == 0 || !AttachConsole(", Console, StringComparison.Ordinal);
    }

    [Fact]
    public void The_game_stays_a_window_application_so_a_normal_start_opens_no_console_window()
    {
        Assert.Contains("<OutputType>WinExe</OutputType>", Project, StringComparison.Ordinal);
    }

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));
}
