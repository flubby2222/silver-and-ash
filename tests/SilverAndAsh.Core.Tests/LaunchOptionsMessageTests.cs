using SilverAndAsh.Core.Photos;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Pins the exact wording and the order of the errors of <see cref="LaunchOptions.Parse"/> (issue #486), so the option
/// table cannot change a message or which error wins when two things are wrong.
/// </summary>
public class LaunchOptionsMessageTests
{
    private static string MessageOf(params string[] args) =>
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args)).Message;

    private static string PhotoSceneNames => string.Join(", ", PhotoScenes.All.Select(scene => scene.Name));

    private static string MotionSceneNames => string.Join(", ", MotionScenes.All.Select(scene => scene.Name));

    [Fact]
    public void Level_errors_have_their_wording()
    {
        Assert.Equal("'--level' needs a level name, e.g. '--level heights'.", MessageOf("--level"));
        Assert.Equal("Invalid level name 'Heights'. Allowed: lowercase letters, digits and '-'.", MessageOf("--level", "Heights"));
        Assert.Equal("'con' is a reserved name on Windows and cannot be a level.", MessageOf("--level", "con"));
    }

    [Fact]
    public void Seed_errors_have_their_wording()
    {
        Assert.Equal("'--seed' needs a number, e.g. '--seed 123'.", MessageOf("--seed"));
        Assert.Equal("Invalid seed 'abc'. A seed is a whole number, e.g. '--seed 123'.", MessageOf("--seed", "abc"));
    }

    [Fact]
    public void Photo_bench_and_clip_errors_have_their_wording()
    {
        Assert.Equal($"'--photo' needs a scene, 'all', 'compare' or 'list'. Scenes: {PhotoSceneNames}.", MessageOf("--photo"));
        Assert.Equal($"Unknown photo scene 'nope'. Scenes: {PhotoSceneNames}.", MessageOf("--photo", "nope"));
        Assert.Equal($"'--bench' needs one photo scene, e.g. '--bench room-combat'. Scenes: {PhotoSceneNames}.", MessageOf("--bench"));
        Assert.Equal($"'--bench' needs one photo scene, e.g. '--bench room-combat'. Scenes: {PhotoSceneNames}.", MessageOf("--bench", "nope"));
        Assert.Equal($"'--clip' needs a motion scene, 'all' or 'list'. Scenes: {MotionSceneNames}.", MessageOf("--clip"));
        Assert.Equal($"Unknown motion scene 'nope'. Scenes: {MotionSceneNames}.", MessageOf("--clip", "nope"));
    }

    [Fact]
    public void Out_look_and_window_errors_have_their_wording()
    {
        Assert.Equal("'--out' needs a folder for the pictures, e.g. '--out photos'.", MessageOf("--out"));
        Assert.Equal("'--out' needs a folder for the pictures, e.g. '--out photos'.", MessageOf("--out", " "));
        Assert.Equal("'--look' needs a picture variant from 1 to 4, e.g. '--look 3'.", MessageOf("--look"));
        Assert.Equal("'--look' needs a picture variant from 1 to 4, e.g. '--look 3'.", MessageOf("--look", "5"));
        const string window = "'--window' needs a size like '2520x1080', each side from 200 to 7680 pixels.";
        Assert.Equal(window, MessageOf("--window"));
        Assert.Equal(window, MessageOf("--window", "100x100"));
    }

    [Fact]
    public void Combination_errors_have_their_wording()
    {
        Assert.Equal("'--out' only goes with '--photo', '--clip' or '--hidden --input-script'.", MessageOf("--out", "x"));
        Assert.Equal("'--clip' cannot be combined with '--photo' or '--bench' - one after the other.", MessageOf("--clip", "all", "--photo", "all"));
        Assert.Equal("'--bench' and '--photo' cannot be combined - measure and take pictures one after the other.",
            MessageOf("--bench", "room-combat", "--photo", "all"));
        Assert.StartsWith("'--showroom' has its own room and every weapon; only '--look' goes with it.", MessageOf("--showroom", "--seed", "1"));
        Assert.Equal("'--photo compare' takes every picture variant; leave out '--look'.", MessageOf("--photo", "compare", "--look", "2"));
    }

    [Fact]
    public void Unknown_option_message_lists_every_option_in_its_order()
    {
        Assert.Equal(
            "Unknown option '--nope'. Known: --level <name>, --seed <number>, --give <weapon or item>[:<effect>], --photo <scene>, --bench <scene>, --clip <scene>, --clip-times, --out <folder>, --hidden, --look <1-4>, --showroom, --course, --window <width>x<height>, --speed <0.5-2>, --input-script <file>, --room <file>, --no-enemies, --smoke (alone).",
            MessageOf("--nope"));
        Assert.StartsWith("Unknown option '--smoke'.", MessageOf("--smoke"));
        Assert.StartsWith("Unknown option 'heights'.", MessageOf("heights"));
    }

    [Fact]
    public void Give_without_a_weapon_names_the_known_ones()
    {
        Assert.Equal($"'--give' needs a weapon, e.g. '--give club'. Known: {GiveOptions.Known}.", MessageOf("--give"));
    }

    [Fact]
    public void The_first_error_in_the_command_line_wins_before_the_combination_checks()
    {
        Assert.StartsWith("Invalid seed", MessageOf("--clip", "all", "--photo", "all", "--seed", "x"));
        Assert.StartsWith("Unknown option", MessageOf("--out", "x", "--nope"));
        Assert.StartsWith("'--out' only goes", MessageOf("--out", "x", "--bench", "room-combat", "--showroom"));
        Assert.StartsWith("'--clip' cannot", MessageOf("--clip", "all", "--photo", "all", "--bench", "room-combat"));
        Assert.StartsWith("'--bench' and", MessageOf("--bench", "room-combat", "--photo", "all", "--showroom"));
        Assert.StartsWith("'--showroom' has", MessageOf("--showroom", "--photo", "compare", "--look", "2"));
    }

    [Fact]
    public void The_last_of_a_repeated_option_wins_and_level_or_seed_counts_for_the_showroom()
    {
        var options = LaunchOptions.Parse(["--seed", "1", "--seed", "2", "--level", "a", "--level", "b", "--look", "1", "--look", "3"]);

        Assert.Equal(2, options.Seed);
        Assert.Equal("b", options.LevelName);
        Assert.Equal(3, options.Look);
        Assert.StartsWith("'--showroom' has", MessageOf("--showroom", "--level", "heights"));
    }

    [Fact]
    public void A_value_is_taken_even_if_it_looks_like_an_option()
    {
        Assert.Equal("--look", LaunchOptions.Parse(["--out", "--look", "--photo", "all"]).PhotoFolder);
    }
}
