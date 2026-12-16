using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Tests.Input;

/// <summary>
/// Issue #1194: reading an input script. The text format is in docs/eingabe-skript.md; a wrong line must stop the start
/// with the file and the line named, before any window opens.
/// </summary>
public class InputScriptTests
{
    [Fact]
    public void Every_word_is_read_with_its_arguments()
    {
        var script = InputScript.Parse(
            "10 key Enter\n20 key w hold=30\n25 click left 640 360\n26 click RIGHT 1 2 hold=4\n27 move 5 6\n28 look -40 10\n29 wheel -1\n30 close\n",
            "drive.txt");

        Assert.Equal(
            [
                new ScriptStep(10, new KeyAction("Enter", 1), 1),
                new ScriptStep(20, new KeyAction("W", 30), 2),
                new ScriptStep(25, new ClickAction(ScriptButton.Left, 640, 360, 1), 3),
                new ScriptStep(26, new ClickAction(ScriptButton.Right, 1, 2, 4), 4),
                new ScriptStep(27, new MoveAction(5, 6), 5),
                new ScriptStep(28, new LookAction(-40, 10), 6),
                new ScriptStep(29, new WheelAction(-1), 7),
                new ScriptStep(30, new CloseAction(), 8),
            ],
            script.Steps);
        Assert.Equal(30, script.LastFrame);
        Assert.Equal("drive.txt", script.Name);
    }

    [Fact]
    public void Relative_frames_count_from_the_line_before_and_the_first_from_zero()
    {
        var script = InputScript.Parse("+5 key Tab\n+10 key Tab\n100 key Tab\n+0 key G\n", "x");

        Assert.Equal([5, 15, 100, 100], script.Steps.Select(step => step.Frame));
    }

    [Fact]
    public void Comments_blank_lines_tabs_and_windows_line_ends_are_ignored_and_line_numbers_stay_true()
    {
        var script = InputScript.Parse("# a drive\r\n\r\n  \t5\tkey\tEnter   # start\r\n   # nothing\r\n9 close\r\n", "x");

        Assert.Equal([(5, 3), (9, 5)], script.Steps.Select(step => (step.Frame, step.Line)));
    }

    [Fact]
    public void An_empty_script_has_no_steps()
    {
        var script = InputScript.Parse(string.Empty, "x");

        Assert.Empty(script.Steps);
        Assert.Equal(-1, script.LastFrame);
    }

    [Theory]
    [InlineData("abc key Enter", "line 1: 'abc' is not a frame.")]
    [InlineData("-3 key Enter", "line 1: '-3' is not a frame.")]
    [InlineData("+ key Enter", "line 1: '+' is not a frame.")]
    [InlineData("1000001 key Enter", "line 1: '1000001' is not a frame.")]
    [InlineData("10", "line 1: nothing to do in frame 10.")]
    [InlineData("10 jump", "line 1: unknown word 'jump'.")]
    [InlineData("10 key", "line 1: 'key' needs one key name")]
    [InlineData("10 key Enter Tab", "line 1: 'key' needs one key name")]
    [InlineData("10 key Enterr", "line 1: unknown key 'Enterr'.")]
    [InlineData("10 key Enter hold=0", "line 1: 'key': 'hold=0' is not a hold time.")]
    [InlineData("10 key Enter hold=36001", "line 1: 'key': 'hold=36001' is not a hold time.")]
    [InlineData("10 key Enter hold=x", "line 1: 'key': 'hold=x' is not a hold time.")]
    [InlineData("10 click middle 1 2", "line 1: 'click' needs a button and a place")]
    [InlineData("10 click left 1", "line 1: 'click' needs a button and a place")]
    [InlineData("10 click left 1 -2", "line 1: 'click': '1 -2' is not a pair of whole numbers from 0")]
    [InlineData("10 click left,right 1 1", "line 1: 'click' needs a button and a place")]
    [InlineData("10 click 0 1 2", "line 1: 'click' needs a button and a place")]
    [InlineData("10 move 1", "line 1: 'move' needs a place")]
    [InlineData("10 move a b", "line 1: 'move': 'a b' is not a pair of whole numbers from 0")]
    [InlineData("10 look 1", "line 1: 'look' needs a movement in pixels")]
    [InlineData("10 look 1.5 2", "line 1: 'look': '1.5 2' is not a pair of whole numbers")]
    [InlineData("10 wheel 0", "line 1: 'wheel' needs a number of steps")]
    [InlineData("10 wheel 101", "line 1: 'wheel' needs a number of steps")]
    [InlineData("10 wheel", "line 1: 'wheel' needs a number of steps")]
    [InlineData("10 close now", "line 1: 'close' takes nothing after it.")]
    public void A_broken_line_stops_with_script_and_line_named(string text, string expectedEnd)
    {
        var error = Assert.Throws<InputScriptException>(() => InputScript.Parse(text, "drive.txt"));

        Assert.StartsWith("Input script 'drive.txt', ", error.Message);
        Assert.Contains(expectedEnd, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_line_number_is_the_broken_one_after_good_lines_and_comments()
    {
        var error = Assert.Throws<InputScriptException>(() => InputScript.Parse("# top\n1 key Enter\n\n2 key Nope\n3 key Enter\n", "d.txt"));

        Assert.StartsWith("Input script 'd.txt', line 4: unknown key 'Nope'. Keys: Escape, Enter,", error.Message);
    }

    [Fact]
    public void Lines_must_go_forward_in_time()
    {
        var error = Assert.Throws<InputScriptException>(() => InputScript.Parse("10 key Enter\n9 key Enter\n", "d.txt"));

        Assert.Equal("Input script 'd.txt', line 2: frame 9 comes after frame 10: the lines must go forward in time.", error.Message);
    }

    [Fact]
    public void A_relative_frame_past_the_last_allowed_one_is_refused()
    {
        var error = Assert.Throws<InputScriptException>(() => InputScript.Parse("1000000 key Enter\n+1 key Enter\n", "d.txt"));

        Assert.Equal("Input script 'd.txt', line 2: frame 1000001 is after the last allowed frame 1000000.", error.Message);
    }

    [Fact]
    public void Key_names_are_found_in_any_case_and_every_listed_name_is_unique()
    {
        Assert.Equal(InputScript.KeyNames.Count, InputScript.KeyNames.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var name in InputScript.KeyNames)
        {
            var step = Assert.Single(InputScript.Parse($"1 key {name.ToUpperInvariant()}", "x").Steps);
            Assert.Equal(new KeyAction(name, 1), step.Action);
        }
    }

    [Fact]
    public void A_missing_file_stops_with_its_name()
    {
        var path = Path.Combine(Path.GetTempPath(), "sa-no-such-script-" + Guid.NewGuid().ToString("N") + ".txt");

        var error = Assert.Throws<InputScriptException>(() => InputScript.Load(path));

        Assert.Equal($"Input script '{path}' not found.", error.Message);
    }

    [Fact]
    public void A_folder_instead_of_a_file_stops_with_a_line_not_a_crash()
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetTempPath());

        var error = Assert.Throws<InputScriptException>(() => InputScript.Load(folder));

        Assert.StartsWith($"Input script '{folder}' cannot be read: ", error.Message);
    }

    [Fact]
    public void A_file_is_read_with_its_path_as_the_name()
    {
        var path = Path.Combine(Path.GetTempPath(), "sa-input-script-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, "# x\n4 key Escape\n");
        try
        {
            var script = InputScript.Load(path);

            Assert.Equal(path, script.Name);
            Assert.Equal(new KeyAction("Escape", 1), Assert.Single(script.Steps).Action);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_start_failure_of_a_script_keeps_its_own_words_and_is_a_start_argument_error()
    {
        var error = new InputScriptException("Input script 'a', line 1: x.");

        Assert.IsAssignableFrom<ArgumentException>(error);
        Assert.Equal("Input script 'a', line 1: x.", StartFailure.Describe(error));
        Assert.StartsWith(StartFailure.LevelPrefix, StartFailure.Describe(new ArgumentException("other")), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_ready_made_drive_in_the_repository_is_a_good_script()
    {
        var folder = RepositoryFiles.Find("tools/fahrten");
        var files = Directory.GetFiles(folder, "*.txt");

        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var script = InputScript.Load(file);
            Assert.NotEmpty(script.Steps);
            // A drive must end by itself even if the game does not quit: a closing step is the net below the menu keys.
            Assert.IsType<CloseAction>(script.Steps[^1].Action);
        }
    }
}
