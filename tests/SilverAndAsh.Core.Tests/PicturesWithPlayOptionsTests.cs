namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #231: the scenes of <c>--photo</c>, <c>--clip</c> and <c>--bench</c> bring their own worlds, so <c>--level</c>,
/// <c>--seed</c> and <c>--give</c> had no effect there and were taken without a word. Now they are refused - except with
/// <c>--room</c>, whose entrance photo uses the seed.
/// </summary>
public class PicturesWithPlayOptionsTests
{
    private const string Message =
        "'--photo', '--clip' and '--bench' build their own scenes; '--level', '--seed' and '--give' do nothing there - leave them out.";

    private static string MessageOf(params string[] args) =>
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args)).Message;

    [Theory]
    [InlineData("--photo", "all", "--level", "test")]
    [InlineData("--photo", "all", "--seed", "7")]
    [InlineData("--photo", "ghoul-4m", "--give", "club")]
    [InlineData("--photo", "list", "--seed", "7")]
    [InlineData("--clip", "all", "--level", "test")]
    [InlineData("--seed", "7", "--clip", "all", "--hidden", "--out", "x")]
    [InlineData("--bench", "room-combat", "--give", "club")]
    public void Pictures_refuse_a_level_a_seed_and_weapons(params string[] args) => Assert.Equal(Message, MessageOf(args));

    [Theory]
    [InlineData("--seed", "7")]
    [InlineData("--level", "test")]
    [InlineData("--give", "club")]
    public void A_game_without_pictures_takes_them_as_before(string option, string value)
    {
        var options = LaunchOptions.Parse([option, value]);

        Assert.Null(options.Photo);
    }

    [Fact]
    public void The_entrance_photo_without_a_room_is_still_told_to_name_one()
    {
        Assert.Contains("needs a room", MessageOf("--photo", "entrance", "--seed", "7"), StringComparison.Ordinal);
    }
}
