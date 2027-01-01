namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #1177: the release version stops with "works only in the debug version" for every debug option - <c>--give</c>
/// was ignored without a word. <see cref="DebugOnlyOptions"/> is plain Core logic, so these tests reach it in the Release
/// build, the configuration the release branch of <c>Program.cs</c> (<c>#else</c>) is compiled in; the source tests hold
/// down that Program.cs asks it. The real call (release build, <c>--give club</c>, exit code 1, no window) is in the pull
/// request.
/// </summary>
public class DebugOnlyOptionsTests
{
    private static readonly string Program = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Program.cs"));

    public static TheoryData<string, string[]> Cases() => new()
    {
        { "--give", ["--give", "club"] },
        { "--give", ["--give", "rifle:stun"] },
        { "--showroom", ["--showroom"] },
        { "--course", ["--course"] },
        { "--bench", ["--bench", "room-combat"] },
        { "--photo", ["--photo", "all"] },
        { "--clip", ["--clip", "all"] },
        { "--look", ["--look", "3"] },
        { "--window", ["--window", "1280x720"] },
        { "--speed", ["--speed", "1.25"] },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_debug_option_is_refused_with_the_same_line(string option, string[] args)
    {
        var error = Assert.Throws<ArgumentException>(() => DebugOnlyOptions.RejectAll(LaunchOptions.Parse(args), smoke: false));

        Assert.Equal($"'{option}' works only in the debug version (dotnet run).", error.Message);
    }

    [Fact]
    public void Smoke_is_refused_with_the_same_line()
    {
        var error = Assert.Throws<ArgumentException>(() => DebugOnlyOptions.RejectAll(LaunchOptions.Parse([]), smoke: true));

        Assert.Equal("'--smoke' works only in the debug version (dotnet run).", error.Message);
    }

    [Fact]
    public void Options_for_everybody_pass()
    {
        DebugOnlyOptions.RejectAll(LaunchOptions.Parse([]), smoke: false);
        DebugOnlyOptions.RejectAll(LaunchOptions.Parse(["--seed", "7"]), smoke: false);
        DebugOnlyOptions.RejectAll(LaunchOptions.Parse(["--level", "test"]), smoke: false);
    }

    [Fact]
    public void The_table_names_every_option_the_wiki_calls_debug_only()
    {
        Assert.Equal(
            ["--smoke", "--showroom", "--course", "--bench", "--photo", "--clip", "--clip-times", "--hidden", "--look", "--window", "--speed", "--give", "--input-script"],
            DebugOnlyOptions.Names);
    }

    [Fact]
    public void The_release_branch_of_the_start_asks_the_table_and_has_no_branch_of_its_own()
    {
        var release = Program.IndexOf("#else", StringComparison.Ordinal);
        var end = Program.IndexOf("#endif", release, StringComparison.Ordinal);

        Assert.True(release >= 0 && end > release, "Program.cs lost its #else branch: this test must follow it.");
        var branch = Program[release..end];
        Assert.Contains("DebugOnlyOptions.RejectAll(options, smoke);", branch, StringComparison.Ordinal);
        Assert.DoesNotContain("works only in the debug version", Program, StringComparison.Ordinal);
    }
}
