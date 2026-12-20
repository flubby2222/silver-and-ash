using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Tests.Logging;

/// <summary>
/// Issue #1295: photo and clip runs, the bench and the smoke test must not write into the log folder of the real rounds
/// (it keeps only the newest ten files). The choice is a pure function; <see cref="LogFolderSourceTests"/> holds that the
/// game start really uses it.
/// </summary>
public class LogFolderTests
{
    private static readonly string Data = Path.Combine("base", "data");
    private static readonly string Temp = Path.Combine("base", "temp");
    private static readonly string Round = Path.Combine(Data, "SilverAndAsh", "logs");
    private static readonly string Tool = Path.Combine(Temp, "SilverAndAsh-tools", "logs");

    [Theory]
    [InlineData("--photo", "all")]
    [InlineData("--clip", "all")]
    [InlineData("--bench", "room-combat")]
    [InlineData("--smoke")]
    [InlineData("--seed", "7", "--photo", "rest-sleeve")]
    [InlineData("--window", "854x480", "--clip", "melee")]
    public void A_tool_run_gets_its_own_folder(params string[] args) =>
        Assert.Equal(Tool, LogFolder.For(args, Data, Temp));

    [Theory]
    [InlineData]
    [InlineData("--seed", "123")]
    [InlineData("--level", "test")]
    [InlineData("--showroom")]
    [InlineData("--input-script", "tools/fahrten/titel-spiel-pause-ende.txt")]
    [InlineData("--photograph")]
    [InlineData("--PHOTO", "all")]
    public void A_real_start_keeps_the_round_folder(params string[] args) =>
        Assert.Equal(Round, LogFolder.For(args, Data, Temp));

    [Fact]
    public void The_folders_are_built_from_the_two_base_folders_only()
    {
        Assert.Equal(Path.Combine("base", "data", "SilverAndAsh", "logs"), LogFolder.For([], Data, Temp));
        Assert.Equal(Path.Combine("base", "temp", "SilverAndAsh-tools", "logs"), LogFolder.For(["--smoke"], Data, Temp));
        Assert.NotEqual(LogFolder.RoundFolder(Data), LogFolder.ToolFolder(Temp));
        Assert.StartsWith(Temp, LogFolder.ToolFolder(Temp), StringComparison.Ordinal);
        Assert.DoesNotContain(Data, LogFolder.ToolFolder(Temp), StringComparison.Ordinal);
    }
}
