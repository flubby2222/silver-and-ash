using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issues #1015 and #1017: the messages over the crosshair.</summary>
public class EventNoticesTests
{
    private static readonly int KillTicks = SimulationClock.SecondsToTicks(EventNotices.KillSeconds);
    private static readonly int LevelUpTicks = SimulationClock.SecondsToTicks(EventNotices.LevelUpSeconds);

    [Theory]
    [InlineData(2, 0.25f, "Double kill +25% XP")]
    [InlineData(3, 0.5f, "Triple kill +50% XP")]
    [InlineData(4, 0.5f, "4 kills +50% XP")]
    [InlineData(5, 0.75f, "Multikill +75% XP")]
    [InlineData(9, 0.75f, "Multikill +75% XP")]
    public void A_multi_kill_says_its_size_and_its_bonus(int kills, float bonus, string text)
    {
        Assert.Equal(text, EventNotices.TextFor(kills, bonus));
    }

    [Theory]
    [InlineData(0.25f, "Combo XP +25%")]
    [InlineData(0.5f, "Combo XP +50%")]
    [InlineData(0.75f, "Combo XP +75%")]
    public void A_kill_in_a_combo_says_what_it_brought_in_the_place_of_the_multi_kill(float bonus, string text)
    {
        var notices = new EventNotices(0);
        var other = new EventNotices(1);
        notices.OnEvent(new MultiKill(0, 2, 0.25f));
        Pass(notices, KillTicks - 2);

        notices.OnEvent(new ComboKill(0, 1, bonus));
        other.OnEvent(new ComboKill(0, 1, bonus));

        Assert.Equal(text, notices.Kill);
        Assert.True(notices.KillPopStep > 0, "the new message does not appear anew");
        Assert.Null(other.Kill);
        Pass(notices, KillTicks - 1);
        Assert.Equal(text, notices.Kill);
        Pass(notices, 1);
        Assert.Null(notices.Kill);
    }

    [Fact]
    public void One_kill_has_no_text()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EventNotices.TextFor(1, 0f));
    }

    [Fact]
    public void A_message_stays_its_time_and_then_goes()
    {
        var notices = new EventNotices(0);
        notices.OnEvent(new MultiKill(0, 2, 0.25f));
        notices.OnEvent(new LevelUp(0, 1));

        Pass(notices, KillTicks - 1);
        Assert.Equal("Double kill +25% XP", notices.Kill);
        Pass(notices, 1);
        Assert.Null(notices.Kill);

        // The level up stays longer.
        Assert.True(LevelUpTicks > KillTicks);
        Pass(notices, LevelUpTicks - KillTicks - 1);
        Assert.Equal(EventNotices.LevelUpText, notices.LevelUp);
        Pass(notices, 1);
        Assert.Null(notices.LevelUp);
    }

    [Fact]
    public void A_new_multi_kill_replaces_the_one_shown_and_starts_its_own_time()
    {
        var notices = new EventNotices(0);
        notices.OnEvent(new MultiKill(0, 2, 0.25f));
        Pass(notices, KillTicks - 2);

        notices.OnEvent(new MultiKill(0, 3, 0.5f));

        Assert.Equal("Triple kill +50% XP", notices.Kill);
        Pass(notices, KillTicks - 1);
        Assert.Equal("Triple kill +50% XP", notices.Kill);
    }

    [Fact]
    public void A_multi_kill_and_a_level_up_show_together()
    {
        var notices = new EventNotices(0);

        notices.OnEvent(new LevelUp(0, 2));
        notices.OnEvent(new MultiKill(0, 3, 0.5f));

        Assert.NotNull(notices.LevelUp);
        Assert.NotNull(notices.Kill);
    }

    [Fact]
    public void The_news_of_another_player_is_not_shown()
    {
        var notices = new EventNotices(1);

        notices.OnEvent(new MultiKill(0, 2, 0.25f));
        notices.OnEvent(new LevelUp(0, 2));

        Assert.Null(notices.Kill);
        Assert.Null(notices.LevelUp);
    }

    [Fact]
    public void Every_message_can_be_written_in_the_game_font()
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var texts = Enumerable.Range(2, 8).Select(kills => EventNotices.TextFor(kills, 0.75f)).Append(EventNotices.LevelUpText);

        Assert.All(texts, text => Assert.Empty(font.Missing(text)));
    }

    [Fact]
    public void The_combo_message_can_be_written_in_the_game_font()
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

        Assert.Empty(font.Missing(EventNotices.ComboTextFor(0.25f) + EventNotices.ComboTextFor(0.5f) + EventNotices.ComboTextFor(0.75f)));
    }

    private static void Pass(EventNotices notices, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            notices.Tick();
        }
    }
}

/// <summary>Issue #1017: the messages have their lines over the crosshair, clear of it, of each other and of the boss bar.</summary>
public class NoticeLinesTests
{
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    public static TheoryData<int> Heights => new() { HudTextLines.SmallestScreenHeight, 720, 1080, 1440 };

    [Theory]
    [MemberData(nameof(Heights))]
    public void Both_messages_lie_well_over_the_crosshair_even_while_the_multi_kill_appears(int height)
    {
        var level = HudTextLines.Of(HudText.LevelUpNotice, height);
        var rest = HudTextLines.Of(HudText.KillNotice, height);
        for (var step = 0; step <= HudTextLines.KillPopSteps; step++)
        {
            var kill = HudTextLines.KillNoticeAt(step, height);
            Assert.True(kill.Bottom <= (height / 2) - (height / 6), $"kill line ends at {kill.Bottom} of {height}");
            Assert.True(level.Bottom < kill.Top, $"level up ends at {level.Bottom}, kill line starts at {kill.Top}");
        }

        Assert.True(level.FontSize > rest.FontSize);
        Assert.True(rest.FontSize > HudTextLines.Of(HudText.ReloadHint, height).FontSize);
    }

    [Theory]
    [MemberData(nameof(Heights))]
    public void The_level_up_stays_under_the_boss_bar(int height)
    {
        // The HUD is designed 480 lines high and grows with the window.
        var layout = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font);
        var world = new GameWorld(LevelParser.Parse("P"));
        var readout = HudReadout.Of(world, world.Player) with { Boss = new HudBoss(Gorm.Name, 0.5f) };
        var fight = layout.Arrange(readout, null, new HudCanvas(854, 480));
        var boss = layout.BodyOf(Assert.Single(fight.Parts, part => part.Name == "frame_boss"));
        // Issue #1711: his name stands under the bar, so the level up keeps under the name as well.
        var name = layout.Bounds(Assert.Single(fight.Texts, text => text.Text == Gorm.Name));
        var lowest = Math.Max(boss.Bottom, name.Bottom);

        var level = HudTextLines.Of(HudText.LevelUpNotice, height);

        Assert.True(level.Top >= lowest * height / 480, $"level up starts at {level.Top}, the boss bar and name end at {lowest * height / 480}");
    }

    [Theory]
    [MemberData(nameof(Heights))]
    public void The_longest_message_fits_a_window_four_to_three_wide_even_while_it_appears(int height)
    {
        var line = HudTextLines.KillNoticeAt(HudTextLines.KillPopSteps, height);
        var width = Font.Width(EventNotices.TextFor(2, 0.25f), PixelFont.ScaleFor(line.FontSize));

        Assert.True(width < height * 4 / 3, $"{width} pixels of {height * 4 / 3}");
    }

    [Fact]
    public void A_multi_kill_appears_large_and_settles_within_a_few_ticks()
    {
        var notices = new EventNotices(0);
        Assert.Equal(0, notices.KillPopStep);

        notices.OnEvent(new MultiKill(0, 2, 0.25f));
        var steps = new List<int>();
        for (var tick = 0; tick < 3 * EventNotices.PopTicksPerStep; tick++)
        {
            steps.Add(notices.KillPopStep);
            notices.Tick();
        }

        var expected = Enumerable.Repeat(2, EventNotices.PopTicksPerStep)
            .Concat(Enumerable.Repeat(1, EventNotices.PopTicksPerStep))
            .Concat(Enumerable.Repeat(0, EventNotices.PopTicksPerStep));
        Assert.Equal(expected, steps);
        Assert.True(EventNotices.KillSeconds - (2f * EventNotices.PopTicksPerStep / SimulationClock.TicksPerSecond) >= 1f);
    }
}
