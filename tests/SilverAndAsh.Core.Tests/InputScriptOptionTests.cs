namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #1194: the start option <c>--input-script &lt;file&gt;</c>. It is one row of the option table, one of the table of
/// debug-only options and one combination rule; the release version stops with the same line as for every debug option.
/// </summary>
public class InputScriptOptionTests
{
    private static string MessageOf(params string[] args) => Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args)).Message;

    [Fact]
    public void The_file_is_taken_as_given()
    {
        Assert.Equal("tools/fahrten/a.txt", LaunchOptions.Parse(["--input-script", "tools/fahrten/a.txt"]).InputScriptPath);
        Assert.Null(LaunchOptions.Parse([]).InputScriptPath);
    }

    [Fact]
    public void It_goes_with_level_seed_and_window_options()
    {
        var options = LaunchOptions.Parse(["--seed", "7", "--input-script", "a.txt", "--window", "854x480", "--give", "club"]);

        Assert.Equal("a.txt", options.InputScriptPath);
        Assert.Equal(7, options.Seed);
        Assert.Equal(new WindowSize(854, 480), options.Window);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_file_name_is_refused(string name)
    {
        Assert.Equal("'--input-script' needs a script file, e.g. '--input-script drive.txt'.", MessageOf("--input-script", name));
    }

    [Fact]
    public void Without_a_file_the_option_says_what_it_needs()
    {
        Assert.Equal("'--input-script' needs a script file, e.g. '--input-script drive.txt'.", MessageOf("--input-script"));
    }

    [Theory]
    [InlineData("--photo", "all")]
    [InlineData("--bench", "room-combat")]
    [InlineData("--clip", "all")]
    public void It_does_not_go_with_the_modes_that_take_pictures_without_input(string option, string value)
    {
        Assert.Equal(
            "'--input-script' plays keys and mouse in the running game; '--photo', '--bench' and '--clip' take none.",
            MessageOf("--input-script", "a.txt", option, value));
    }

    [Fact]
    public void The_release_version_refuses_it_like_every_debug_option()
    {
        var options = LaunchOptions.Parse(["--input-script", "a.txt"]);

        var error = Assert.Throws<ArgumentException>(() => DebugOnlyOptions.RejectAll(options, smoke: false));

        Assert.Equal("'--input-script' works only in the debug version (dotnet run).", error.Message);
    }
}
