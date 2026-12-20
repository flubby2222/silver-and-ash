using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Tests.Logging;

/// <summary>
/// Issue #1295: photo and clip runs, the bench and the smoke test must not write into the log folder of the real rounds
/// (it keeps only the newest ten files). The choice is a pure function; <see cref="LogFolderSourceTests"/> holds that the
/// game start really uses it.
/// </summary>
public class LogFolderTests
{
    private const string Round = "round-logs";
    private const string Tool = "tool-logs";

    [Theory]
    [InlineData("--photo", "all")]
    [InlineData("--clip", "all")]
    [InlineData("--bench", "room-combat")]
    [InlineData("--smoke")]
    [InlineData("--seed", "7", "--photo", "rest-sleeve")]
    [InlineData("--window", "854x480", "--clip", "melee")]
    public void A_tool_run_gets_its_own_folder(params string[] args) =>
        Assert.Equal(Tool, LogFolder.For(args, Round, Tool));

    [Theory]
    [InlineData]
    [InlineData("--seed", "123")]
    [InlineData("--level", "test")]
    [InlineData("--showroom")]
    [InlineData("--input-script", "tools/fahrten/titel-spiel-pause-ende.txt")]
    [InlineData("--photograph")]
    [InlineData("--PHOTO", "all")]
    public void A_real_start_keeps_the_round_folder(params string[] args) =>
        Assert.Equal(Round, LogFolder.For(args, Round, Tool));

    [Fact]
    public void The_two_folders_are_given_back_unchanged()
    {
        Assert.Equal("a/b", LogFolder.For([], "a/b", "c/d"));
        Assert.Equal("c/d", LogFolder.For(["--smoke"], "a/b", "c/d"));
    }
}
