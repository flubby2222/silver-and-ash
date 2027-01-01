namespace SilverAndAsh.Core.Tests;

/// <summary>Issue #1860: <c>--clip-times</c> goes with a hidden clip run only - a window on screen waits for the monitor.</summary>
public class ClipTimesOptionTests
{
    private const string Refusal =
        "'--clip-times' only goes with '--clip <scene>' and '--hidden' - a window on screen would wait for the monitor.";

    [Theory]
    [InlineData("--clip", "all", "--hidden", "--out", "pictures", "--clip-times")]
    [InlineData("--clip-times", "--hidden", "--out", "pictures", "--clip", "all")]
    public void With_a_hidden_clip_run_the_times_are_asked_for(params string[] args) => Assert.True(LaunchOptions.Parse(args).ClipTimes);

    [Fact]
    public void Without_the_option_no_times_are_asked_for() =>
        Assert.False(LaunchOptions.Parse(["--clip", "all", "--hidden", "--out", "pictures"]).ClipTimes);

    [Theory]
    [InlineData("--clip-times")]
    [InlineData("--clip", "all", "--clip-times")]
    [InlineData("--clip", "all", "--clip-times", "--out", "pictures")]
    [InlineData("--clip", "list", "--hidden", "--clip-times")]
    [InlineData("--photo", "all", "--hidden", "--out", "pictures", "--clip-times")]
    [InlineData("--bench", "ghoul-4m", "--hidden", "--clip-times")]
    public void Anything_else_is_an_error(params string[] args) =>
        Assert.Equal(Refusal, Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args)).Message);

    [Fact]
    public void The_release_version_rejects_it_like_the_other_tool_options()
    {
        var timesOnly = new LaunchOptions("level0", ClipTimes: true);

        var error = Assert.Throws<ArgumentException>(() => DebugOnlyOptions.RejectAll(timesOnly, smoke: false));

        Assert.Equal("'--clip-times' works only in the debug version (dotnet run).", error.Message);
    }
}
