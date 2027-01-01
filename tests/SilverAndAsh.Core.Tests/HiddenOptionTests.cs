using System.Text.RegularExpressions;
using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #1434: <c>--hidden</c> takes photos, films clips or runs the bench with a window that is never shown, without sound
/// and without the player's data folder. Reading the option, its errors and the choice of folders are tested directly. The
/// window and the sound need a graphics card, which no test has, so those are read from the source, as <see
/// cref="StartConsoleSourceTests"/> does; the real effect (the window never visible, the folder unchanged) is measured in the
/// pull request.
/// </summary>
public class HiddenOptionTests
{
    [Theory]
    [InlineData("--photo", "all", "--hidden", "--out", "pictures")]
    [InlineData("--hidden", "--photo", "compare", "--out", "pictures")]
    [InlineData("--clip", "all", "--hidden", "--out", "pictures")]
    [InlineData("--bench", "ghoul-4m", "--hidden")]
    public void Hidden_goes_with_photo_clip_and_bench(params string[] args) => Assert.True(LaunchOptions.Parse(args).Hidden);

    [Theory]
    [InlineData("--photo", "list", "--hidden")]
    [InlineData("--clip", "list", "--hidden")]
    public void A_list_saves_nothing_so_it_needs_no_folder(params string[] args) => Assert.True(LaunchOptions.Parse(args).Hidden);

    [Fact]
    public void Without_the_option_nothing_is_hidden()
    {
        Assert.False(LaunchOptions.Parse([]).Hidden);
        Assert.False(LaunchOptions.Parse(["--photo", "all"]).Hidden);
    }

    [Theory]
    [InlineData("--hidden")]
    [InlineData("--hidden", "--showroom")]
    [InlineData("--hidden", "--level", "level0", "--window", "854x480")]
    public void Hidden_alone_or_with_a_real_start_is_an_error(params string[] args) =>
        Assert.Equal("'--hidden' only goes with '--photo', '--clip', '--bench' or '--input-script'.", MessageOf(args));

    [Theory]
    [InlineData("--photo", "all", "--hidden")]
    [InlineData("--photo", "compare", "--hidden")]
    [InlineData("--clip", "all", "--hidden")]
    public void Hidden_pictures_need_a_folder_of_their_own(params string[] args) => Assert.Equal(
        "'--hidden' needs '--out <folder>' - without it the pictures would go into the player's data folder.", MessageOf(args));

    [Fact]
    public void The_release_version_rejects_it_like_the_other_tool_options()
    {
        var hiddenOnly = new LaunchOptions("level0", Hidden: true);

        var error = Assert.Throws<ArgumentException>(() => DebugOnlyOptions.RejectAll(hiddenOnly, smoke: false));

        Assert.Equal("'--hidden' works only in the debug version (dotnet run).", error.Message);
    }

    [Fact]
    public void A_hidden_run_keeps_its_files_away_from_the_players_folder()
    {
        var players = Path.Combine("home", "appdata");
        var temp = Path.Combine("home", "temp");

        Assert.Equal(Path.Combine(players, "SilverAndAsh"), DataFolder.For(hidden: false, players, temp));
        Assert.Equal(Path.Combine(temp, "SilverAndAsh-tools", "hidden-data"), DataFolder.For(hidden: true, players, temp));
    }

    [Fact]
    public void A_start_with_the_option_logs_into_the_tool_folder_even_if_it_fails()
    {
        // The log folder is chosen before the arguments are read: "--hidden" alone fails, but must not write a log for it
        // into the player's folder.
        var folder = LogFolder.For(["--hidden"], "appdata", "temp");

        Assert.Equal(LogFolder.ToolFolder("temp"), folder);
    }

    [Fact]
    public void The_game_hides_the_window_before_it_opens_it_and_takes_the_folder_from_DataFolder()
    {
        var gameStart = Read("src/SilverAndAsh.Game/GameStart.cs");

        var hidden = Regex.Match(gameStart, @"\{ Hidden: true \} => ConfigFlags\.HiddenWindow \| ConfigFlags\.ResizableWindow,");
        Assert.True(hidden.Success, "A hidden run must open its window with ConfigFlags.HiddenWindow.");
        Assert.True(hidden.Index < gameStart.IndexOf("Raylib.InitWindow(", StringComparison.Ordinal), "The flag must be set before the window is opened.");
        Assert.Matches(@"DataFolder\.For\(\s*photos\?\.Hidden == true,", gameStart);
        // The one place that names a folder of the system: the call of DataFolder above.
        Assert.Single(Regex.Matches(gameStart, "GetFolderPath"));
    }

    [Fact]
    public void Program_passes_the_option_on_and_opens_sound_only_after_the_photo_modes_have_ended()
    {
        var program = Read("src/SilverAndAsh.Game/Program.cs");

        Assert.Matches(@"if \(options\.Hidden && photos is not null\)\s*\{\s*photos = photos with \{ Hidden = true \};", program);
        Assert.Matches(@"new PhotoRunner\([\s\S]*?\)\.Run\(\);\s*return;\s*\}[\s\S]*?start\.OpenSound\(\);", program);
        Assert.Single(Regex.Matches(program, @"OpenSound\(\)"));
    }

    private static string MessageOf(params string[] args) => Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args)).Message;

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));
}
