using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

public class HudTextLinesTests
{
    // The crosshair's arms reach this far below the screen centre (gap 4 + length 6 in CombatHud, plus the outline).
    private const int CrosshairReach = 11;

    // The dark outline drawn around a text reaches one pixel beyond it on every side.
    private const int Outline = 1;

    // The notices are drawn with an outline of two pixels.
    private const int NoticeOutline = 2;

    public static TheoryData<int> ScreenHeights => [HudTextLines.SmallestScreenHeight, 720, 768, 1080, 1440, 2160];

    private static HudText[] AllTexts => Enum.GetValues<HudText>();

    [Theory]
    [MemberData(nameof(ScreenHeights))]
    public void No_two_texts_overlap_even_with_their_outlines(int screenHeight)
    {
        var texts = AllTexts;
        for (var i = 0; i < texts.Length; i++)
        {
            for (var j = i + 1; j < texts.Length; j++)
            {
                var a = HudTextLines.Of(texts[i], screenHeight);
                var b = HudTextLines.Of(texts[j], screenHeight);
                var apart = a.Bottom + Outline < b.Top - Outline || b.Bottom + Outline < a.Top - Outline;
                Assert.True(apart, $"{texts[i]} ({a.Top}..{a.Bottom}) and {texts[j]} ({b.Top}..{b.Bottom}) overlap at height {screenHeight}.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(ScreenHeights))]
    public void Every_text_lies_on_the_screen(int screenHeight)
    {
        foreach (var text in AllTexts)
        {
            var line = HudTextLines.Of(text, screenHeight);
            Assert.InRange(line.Top, 0, screenHeight - line.FontSize);
        }
    }

    [Theory]
    [MemberData(nameof(ScreenHeights))]
    public void The_texts_under_the_crosshair_start_below_its_arms(int screenHeight)
    {
        foreach (var text in new[] { HudText.ReloadHint, HudText.InteractionPrompt })
        {
            Assert.True(
                HudTextLines.Of(text, screenHeight).Top > (screenHeight / 2) + CrosshairReach,
                $"{text} touches the crosshair at height {screenHeight}.");
        }
    }

    // Issue #1797: the damage of the combo hangs from the centre row down, right of the crosshair - past its arms, and
    // clear of the reload hint, of a multi-kill also while that one pops up larger, and of a level up. It has no place of
    // its own for a level up, so it does not jump then. Where it lies against the enemies' life bars: ComboNoticePlaceTests.
    // The rule at the top of the issue: "the line lies on no life bar; tests that pin its old place follow the new one".
    [Theory]
    [MemberData(nameof(ScreenHeights))]
    public void The_combo_damage_stands_beside_the_crosshair_clear_of_the_other_messages(int screenHeight)
    {
        var line = HudTextLines.Of(HudText.ComboNotice, screenHeight);
        var width = screenHeight * 4 / 3;

        Assert.Equal(screenHeight / 2, line.Top);
        Assert.True(HudTextLines.ComboNoticeLeft(width, screenHeight) - NoticeOutline > (width / 2) + CrosshairReach);
        Assert.Equal(0, line.FontSize % 10);
        Assert.InRange(line.FontSize, 20, (HudTextLines.NoticeScale(screenHeight) - 1) * 10);
        AssertApart(line, HudTextLines.Of(HudText.ReloadHint, screenHeight), Outline);
        AssertApart(line, HudTextLines.Of(HudText.LevelUpNotice, screenHeight), NoticeOutline);
        for (var step = 0; step <= HudTextLines.KillPopSteps; step++)
        {
            AssertApart(line, HudTextLines.KillNoticeAt(step, screenHeight), NoticeOutline);
        }
    }

    // The combo's damage has an outline of two pixels, the other text the one given.
    private static void AssertApart(HudTextLine combo, HudTextLine other, int outline) =>
        Assert.True(
            combo.Bottom + NoticeOutline < other.Top - outline || other.Bottom + outline < combo.Top - NoticeOutline,
            $"({combo.Top}..{combo.Bottom}) and ({other.Top}..{other.Bottom}) overlap.");

    [Fact]
    public void The_reload_hint_is_the_first_line_under_the_crosshair()
    {
        var height = HudTextLines.SmallestScreenHeight;

        Assert.True(HudTextLines.Of(HudText.ReloadHint, height).Top < HudTextLines.Of(HudText.InteractionPrompt, height).Top);
    }

    [Fact]
    public void An_unknown_text_has_no_line()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HudTextLines.Of((HudText)99, HudTextLines.SmallestScreenHeight));
    }
}
