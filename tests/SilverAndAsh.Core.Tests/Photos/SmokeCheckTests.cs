using SilverAndAsh.Core.Photos;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>
/// The smoke test of the game (<c>--smoke</c>, issue #329): the game draws every photo scene in a hidden window and hands
/// the pixels over; whether a picture is a single colour, which scene failed and the exit code are decided here.
/// </summary>
public sealed class SmokeCheckTests
{
    private static readonly byte[] Grey = [40, 40, 40, 255];

    [Fact]
    public void Without_the_option_the_arguments_stay_as_they_are()
    {
        var (others, smoke) = SmokeCheck.Extract(["--seed", "7"]);

        Assert.False(smoke);
        Assert.Equal(["--seed", "7"], others);
    }

    [Fact]
    public void The_option_alone_is_taken_out()
    {
        var (others, smoke) = SmokeCheck.Extract([SmokeCheck.Option]);

        Assert.True(smoke);
        Assert.Empty(others);
    }

    [Fact]
    public void The_option_twice_is_refused()
    {
        var error = Assert.Throws<ArgumentException>(() => SmokeCheck.Extract([SmokeCheck.Option, SmokeCheck.Option]));

        Assert.Equal("'--smoke' may come only once.", error.Message);
    }

    [Fact]
    public void The_option_with_another_one_is_refused_and_names_it()
    {
        var error = Assert.Throws<ArgumentException>(() => SmokeCheck.Extract(["--look", "3", SmokeCheck.Option]));

        Assert.Equal(
            "'--smoke' goes alone - it draws every photo scene in the standard window. Found also: --look 3.", error.Message);
    }

    [Fact]
    public void The_option_with_a_single_other_switch_is_refused()
    {
        var error = Assert.Throws<ArgumentException>(() => SmokeCheck.Extract([SmokeCheck.Option, "--course"]));

        Assert.Equal(
            "'--smoke' goes alone - it draws every photo scene in the standard window. Found also: --course.", error.Message);
    }

    [Fact]
    public void A_picture_of_one_colour_is_a_single_colour()
    {
        Assert.True(SmokeCheck.IsSingleColour(Pixels(Grey, Grey, Grey)));
    }

    [Fact]
    public void A_picture_with_one_pixel_or_none_is_a_single_colour()
    {
        Assert.True(SmokeCheck.IsSingleColour(Grey));
        Assert.True(SmokeCheck.IsSingleColour([]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void One_channel_of_the_last_pixel_differing_makes_two_colours(int channel)
    {
        var other = (byte[])Grey.Clone();
        other[channel]++;

        Assert.False(SmokeCheck.IsSingleColour(Pixels(Grey, Grey, other)));
    }

    [Fact]
    public void A_picture_differing_only_in_alpha_is_a_single_colour()
    {
        byte[] seeThrough = [40, 40, 40, 0];

        Assert.True(SmokeCheck.IsSingleColour(Pixels(Grey, seeThrough)));
    }

    [Fact]
    public void Bytes_that_are_no_whole_pixels_are_refused()
    {
        var error = Assert.Throws<ArgumentException>(() => SmokeCheck.IsSingleColour(new byte[6]));

        Assert.Equal("rgba", error.ParamName);
    }

    [Fact]
    public void Two_pictures_with_more_than_one_colour_pass()
    {
        var mixed = Pixels(Grey, [200, 10, 10, 255]);

        Assert.Null(SmokeCheck.Judge(mixed, mixed));
    }

    [Fact]
    public void A_flat_3D_picture_fails_and_names_its_colour()
    {
        Assert.Equal(
            "the 3D picture is a single colour (40, 40, 40)",
            SmokeCheck.Judge(Pixels(Grey, Grey), Pixels(Grey, [200, 10, 10, 255])));
    }

    [Fact]
    public void A_flat_window_fails_and_names_its_colour()
    {
        Assert.Equal(
            "the window is a single colour (0, 0, 0)",
            SmokeCheck.Judge(Pixels(Grey, [200, 10, 10, 255]), Pixels([0, 0, 0, 255], [0, 0, 0, 255])));
    }

    [Fact]
    public void Both_pictures_flat_name_both_and_a_picture_without_pixels_says_so()
    {
        Assert.Equal(
            "the 3D picture is a single colour (no pixels); the window is a single colour (40, 40, 40)",
            SmokeCheck.Judge([], Grey));
    }

    [Fact]
    public void A_scene_that_threw_names_the_exception_and_its_message()
    {
        Assert.Equal(
            "threw InvalidOperationException: no ghoul in the room",
            SmokeCheck.Crashed(new InvalidOperationException("no ghoul in the room")));
    }

    [Fact]
    public void A_run_without_failures_passes_with_exit_code_0()
    {
        var summary = SmokeCheck.Summarise([new("ghoul-4m", null), new("room-combat", null)]);

        Assert.Equal(SmokeCheck.PassedExitCode, summary.ExitCode);
        Assert.Equal(0, SmokeCheck.PassedExitCode);
        Assert.Equal(["SMOKE 2 scene(s) drawn, 0 failed."], summary.Lines);
    }

    [Fact]
    public void Every_failed_scene_gets_a_line_in_its_order_and_the_run_fails()
    {
        var summary = SmokeCheck.Summarise(
        [
            new("ghoul-4m", "threw NullReferenceException: boom"),
            new("room-combat", null),
            new("bat-2m", "the window is a single colour (0, 0, 0)"),
        ]);

        Assert.Equal(SmokeCheck.FailedExitCode, summary.ExitCode);
        Assert.NotEqual(0, SmokeCheck.FailedExitCode);
        Assert.Equal(
            [
                "FAILED ghoul-4m: threw NullReferenceException: boom",
                "FAILED bat-2m: the window is a single colour (0, 0, 0)",
                "SMOKE 3 scene(s) drawn, 2 failed.",
            ],
            summary.Lines);
    }

    [Fact]
    public void A_single_failed_scene_among_passed_ones_fails_the_run()
    {
        var summary = SmokeCheck.Summarise(
        [
            new("ghoul-4m", null),
            new("room-combat", "the 3D picture is a single colour (16, 8, 16)"),
            new("bat-2m", null),
        ]);

        Assert.Equal(SmokeCheck.FailedExitCode, summary.ExitCode);
        Assert.Equal(
            ["FAILED room-combat: the 3D picture is a single colour (16, 8, 16)", "SMOKE 3 scene(s) drawn, 1 failed."],
            summary.Lines);
    }

    [Fact]
    public void A_run_without_any_scene_fails()
    {
        var summary = SmokeCheck.Summarise([]);

        Assert.Equal(SmokeCheck.FailedExitCode, summary.ExitCode);
        Assert.Equal(["SMOKE no photo scene was drawn - nothing checked."], summary.Lines);
    }

    [Fact]
    public void A_window_that_does_not_open_has_its_own_exit_code()
    {
        Assert.NotEqual(SmokeCheck.PassedExitCode, SmokeCheck.NoWindowExitCode);
        Assert.NotEqual(SmokeCheck.FailedExitCode, SmokeCheck.NoWindowExitCode);
    }

    // Issue #853: the flash must show in exactly its palette colours in the rendered picture.

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_flash_in_its_palette_colours_passes(bool consecrated)
    {
        var picture = Flash(consecrated, SmokeCheck.FlashPixelsMinimum, SmokeCheck.FlashPixelsMinimum);

        Assert.Null(SmokeCheck.JudgeFlash(picture, consecrated));
    }

    [Fact]
    public void A_flash_brightened_by_its_own_light_fails_in_both_colours_with_the_count()
    {
        // The defect of PR #864: the normal flash measured (255, 255, 123) and (255, 255, 181) instead of Messing 6 and 7.
        byte[] picture = [.. Repeated(100, 255, 255, 123), .. Repeated(100, 255, 255, 181)];

        var failure = SmokeCheck.JudgeFlash(picture, consecrated: false);

        Assert.NotNull(failure);
        Assert.Contains("0 pixel(s) in the outer flash colour (227, 202, 111)", failure);
        Assert.Contains("0 pixel(s) in the inner flash colour (238, 228, 160)", failure);
    }

    [Fact]
    public void One_missing_flash_colour_fails_alone()
    {
        var picture = Flash(consecrated: false, SmokeCheck.FlashPixelsMinimum, SmokeCheck.FlashPixelsMinimum - 1);

        var failure = SmokeCheck.JudgeFlash(picture, consecrated: false);

        Assert.NotNull(failure);
        Assert.DoesNotContain("outer", failure);
        Assert.Contains($"{SmokeCheck.FlashPixelsMinimum - 1} pixel(s) in the inner flash colour (238, 228, 160)", failure);
    }

    [Fact]
    public void The_pale_flash_of_a_consecrated_shot_is_not_taken_for_a_normal_one_and_the_other_way_round()
    {
        var consecratedPicture = Flash(consecrated: true, 50, 50);
        var normalPicture = Flash(consecrated: false, 50, 50);

        Assert.NotNull(SmokeCheck.JudgeFlash(consecratedPicture, consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash(normalPicture, consecrated: true));
    }

    [Fact]
    public void A_flash_colour_counts_up_to_a_tolerance_in_every_channel_and_not_beyond()
    {
        // The picture is rasterised to 5 bits per channel, so a palette colour shows one step either side of itself.
        const int Tolerance = SmokeCheck.FlashTolerance;
        byte[] near = [.. Repeated(30, 227 + Tolerance, 202 - Tolerance, 111 + Tolerance), .. Repeated(30, 238, 228, 160)];
        byte[] nearBelow = [.. Repeated(30, 227 - Tolerance, 202 + Tolerance, 111 - Tolerance), .. Repeated(30, 238, 228, 160)];
        byte[] beyondRed = [.. Repeated(30, 227 + Tolerance + 1, 202, 111), .. Repeated(30, 238, 228, 160)];
        byte[] beyondGreen = [.. Repeated(30, 227, 202 - Tolerance - 1, 111), .. Repeated(30, 238, 228, 160)];
        byte[] beyondBlue = [.. Repeated(30, 227, 202, 111 + Tolerance + 1), .. Repeated(30, 238, 228, 160)];

        Assert.Null(SmokeCheck.JudgeFlash(near, consecrated: false));
        Assert.Null(SmokeCheck.JudgeFlash(nearBelow, consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash(beyondRed, consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash([.. Repeated(30, 227 - Tolerance - 1, 202, 111), .. Repeated(30, 238, 228, 160)], consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash([.. Repeated(30, 227, 202 + Tolerance + 1, 111), .. Repeated(30, 238, 228, 160)], consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash([.. Repeated(30, 227, 202, 111 - Tolerance - 1), .. Repeated(30, 238, 228, 160)], consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash(beyondGreen, consecrated: false));
        Assert.NotNull(SmokeCheck.JudgeFlash(beyondBlue, consecrated: false));
    }

    [Fact]
    public void Only_the_flash_scenes_are_judged_for_their_flash()
    {
        var plain = Pixels([10, 20, 30, 255], [90, 80, 70, 255]);

        Assert.Null(SmokeCheck.JudgeScene("start-room", plain, plain));
        Assert.Contains("palette colours", SmokeCheck.JudgeScene("pistol-recoil", plain, plain));
        Assert.Contains("palette colours", SmokeCheck.JudgeScene("pistol-recoil-consecrated", plain, plain));
    }

    [Fact]
    public void A_flat_picture_and_a_wrong_flash_are_both_named()
    {
        var flat = Pixels([40, 40, 40, 255], [40, 40, 40, 255]);

        var failure = SmokeCheck.JudgeScene("pistol-recoil", flat, flat);

        Assert.Contains("single colour", failure);
        Assert.Contains("palette colours", failure);
    }

    [Fact]
    public void The_flash_scenes_are_photo_scenes_of_the_game_with_the_matching_consecration()
    {
        foreach (var (name, _) in SmokeCheck.FlashScenes)
        {
            Assert.Contains(PhotoScenes.All, scene => scene.Name == name);
        }

        Assert.False(SmokeCheck.FlashScenes["pistol-recoil"]);
        Assert.True(SmokeCheck.FlashScenes["pistol-recoil-consecrated"]);
    }

    // A picture of `outer` pixels in the outer flash colour, `inner` in the inner one, and some other colours around.
    private static byte[] Flash(bool consecrated, int outer, int inner)
    {
        var (or, og, ob) = SilverAndAsh.Core.Presentation.MuzzleBlast.Colour(SilverAndAsh.Core.Presentation.BlastShade.FlashOuter, consecrated);
        var (ir, ig, ib) = SilverAndAsh.Core.Presentation.MuzzleBlast.Colour(SilverAndAsh.Core.Presentation.BlastShade.FlashInner, consecrated);
        return [.. Repeated(outer, or, og, ob), .. Repeated(inner, ir, ig, ib), 5, 6, 7, 255];
    }

    private static byte[] Repeated(int count, byte r, byte g, byte b) => [.. Enumerable.Range(0, count).SelectMany(_ => new byte[] { r, g, b, 255 })];

    private static byte[] Pixels(params byte[][] pixels) => [.. pixels.SelectMany(pixel => pixel)];
}
