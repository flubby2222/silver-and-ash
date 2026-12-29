using System.Diagnostics;
using System.Text;

namespace SilverAndAsh.Core.Tests;

/// <summary>tools/diff-umbenennung.py (issue #749): two test lists in, only new, gone and renamed tests out.</summary>
public class DiffUmbenennungScriptTests
{
    [Fact]
    public void The_same_tests_in_another_order_are_no_difference()
    {
        var result = Compare(["N.A.One", "N.B.Two"], ["N.B.Two", "N.A.One"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["old 2 test(s), new 2: 0 new, 0 gone, 0 renamed"], result.Lines);
    }

    [Fact]
    public void A_test_in_another_class_counts_as_renamed()
    {
        var result = Compare(["N.Old.It_opens_the_door"], ["N.Fresh.It_opens_the_door"]);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(
            ["renamed:", "  N.Old.It_opens_the_door -> N.Fresh.It_opens_the_door",
             "old 1 test(s), new 1: 0 new, 0 gone, 1 renamed"],
            result.Lines);
    }

    [Fact]
    public void A_method_with_most_words_kept_counts_as_renamed_and_the_rest_as_new_and_gone()
    {
        var result = Compare(
            ["N.A.A_dead_ghoul_does_nothing", "N.A.The_key_opens_the_chest"],
            ["N.A.A_dead_ghoul_does_nothing_at_all", "N.A.Silver_burns_a_bat"]);

        Assert.Equal(
            ["renamed:", "  N.A.A_dead_ghoul_does_nothing -> N.A.A_dead_ghoul_does_nothing_at_all",
             "new:", "  N.A.Silver_burns_a_bat",
             "gone:", "  N.A.The_key_opens_the_chest",
             "old 2 test(s), new 2: 1 new, 1 gone, 1 renamed"],
            result.Lines);
    }

    [Fact]
    public void A_changed_data_row_is_new_and_gone_and_a_renamed_theory_keeps_its_rows_apart()
    {
        var result = Compare(
            ["N.A.Row_is_read(x: 1)", "N.A.Walls_stop_the_ghoul(x: 1)", "N.A.Walls_stop_the_ghoul(x: 2)"],
            ["N.A.Row_is_read(x: 3)", "N.A.Walls_stop_the_bat(x: 1)", "N.A.Walls_stop_the_bat(x: 2)"]);

        Assert.Equal(
            ["renamed:",
             "  N.A.Walls_stop_the_ghoul(x: 1) -> N.A.Walls_stop_the_bat(x: 1)",
             "  N.A.Walls_stop_the_ghoul(x: 2) -> N.A.Walls_stop_the_bat(x: 2)",
             "new:", "  N.A.Row_is_read(x: 3)",
             "gone:", "  N.A.Row_is_read(x: 1)",
             "old 3 test(s), new 3: 1 new, 1 gone, 2 renamed"],
            result.Lines);
    }

    [Fact]
    public void A_name_that_stood_twice_and_now_once_is_gone_once()
    {
        var result = Compare(["N.A.One", "N.A.One"], ["N.A.One"]);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(["gone:", "  N.A.One", "old 2 test(s), new 1: 0 new, 1 gone, 0 renamed"], result.Lines);
    }

    [Fact]
    public void The_output_of_dotnet_is_read_as_it_is_also_in_utf_16()
    {
        var dotnet = new[]
        {
            "  SilverAndAsh.Core -> C:\\somewhere\\SilverAndAsh.Core.dll",
            "Die folgenden Tests sind verfügbar:",
            "    N.A.One",
            "    N.A.Row(text: \"two words\")",
            "",
        };

        var result = Compare(dotnet, ["N.A.Row(text: \"two words\")", "N.A.One"], Encoding.Unicode);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["old 2 test(s), new 2: 0 new, 0 gone, 0 renamed"], result.Lines);
    }

    [Theory]
    [InlineData("", "holds no test name")]
    [InlineData("Build FAILED.", "is no list of test names")]
    public void A_file_without_test_names_is_no_comparison(string content, string says)
    {
        // Two such files would otherwise be "the same tests".
        var result = Compare([content], [content]);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains(says, result.Error);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void A_missing_file_stops_with_a_message()
    {
        var folder = Directory.CreateTempSubdirectory("silverash-diff-test-").FullName;
        try
        {
            var result = Run(Path.Combine(folder, "absent.txt"), Path.Combine(folder, "absent.txt"));

            Assert.Equal(2, result.ExitCode);
            Assert.Contains("cannot read absent.txt", result.Error);
            Assert.DoesNotContain("Traceback", result.Error);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ScriptResult Compare(string[] old, string[] current, Encoding? oldEncoding = null)
    {
        var folder = Directory.CreateTempSubdirectory("silverash-diff-test-").FullName;
        try
        {
            var first = Path.Combine(folder, "old.txt");
            var second = Path.Combine(folder, "new.txt");
            File.WriteAllLines(first, old, oldEncoding ?? new UTF8Encoding(false));
            File.WriteAllLines(second, current);
            return Run(first, second);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ScriptResult Run(string old, string current)
    {
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add(RepositoryFiles.Find("tools/diff-umbenennung.py"));
        start.ArgumentList.Add(old);
        start.ArgumentList.Add(current);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "diff-umbenennung.py did not finish within a minute.");
        return new ScriptResult(
            process.ExitCode,
            output.Result.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries),
            error.Result);
    }

    private sealed record ScriptResult(int ExitCode, string[] Lines, string Error);
}
