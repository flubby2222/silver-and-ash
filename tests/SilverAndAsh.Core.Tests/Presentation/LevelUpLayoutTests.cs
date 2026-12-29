using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Where the level up window stands (issue #1326): centred on any canvas, cards beside the panel, hit test.</summary>
public class LevelUpLayoutTests
{
    // Every letter six canvas pixels wide at scale 1, the capitals seven high - the real font's measures.
    private static int Measure(string text, int scale) => text.Length * 6 * scale;

    private static readonly LevelUpLayout Layout = new(Measure, 7);

    private static (GameWorld World, LevelUpContent Content) Waiting(int levels = 1, int chosen = 0)
    {
        var world = new GameWorld(LevelParser.Parse("P"), balance: Balance.Default);
        for (var i = 0; i < levels; i++)
        {
            world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience, []);
        }

        for (var i = 0; i < chosen; i++)
        {
            Assert.True(world.Player.Choose(world.Player.CurrentOffer[0], []));
        }

        return (world, LevelUpContent.Of(world, world.Player));
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 720)]
    public void The_window_stands_in_the_middle_of_the_canvas(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var (_, content) = Waiting();

        var page = Layout.Build(canvas, content, 1);

        Assert.InRange(page.Header.CentreX, (canvas.Width / 2f) - 1f, (canvas.Width / 2f) + 1f);
        Assert.Equal(page.Header.X, page.Cards[0].Rect.X);
        Assert.Equal(page.Header.Right, page.Panel.Right);
        Assert.True(page.Header.Y >= 0 && page.Panel.Bottom <= canvas.Height);
    }

    [Fact]
    public void The_cards_fill_the_height_of_the_panel_beside_it()
    {
        var canvas = MenuCanvas.For(854, 480);
        var (_, content) = Waiting();

        var page = Layout.Build(canvas, content, null);

        Assert.Equal(content.Cards.Count, page.Cards.Count);
        Assert.Equal(page.Panel.Y, page.Cards[0].Rect.Y);
        Assert.InRange(page.Cards[^1].Rect.Bottom, page.Panel.Bottom - 3f, page.Panel.Bottom);
        Assert.All(page.Cards, card => Assert.Equal(LevelUpLayout.CardWidth, card.Rect.Width));
        Assert.Equal(page.Cards[0].Rect.Right + LevelUpLayout.Gap, page.Panel.X);
    }

    [Fact]
    public void Only_the_pointed_card_is_targeted_and_the_pointer_stands_at_its_edge()
    {
        var (_, content) = Waiting();
        var canvas = MenuCanvas.For(854, 480);

        var pointed = Layout.Build(canvas, content, 1);
        var none = Layout.Build(canvas, content, null);

        Assert.Equal([false, true, false], pointed.Cards.Select(card => card.Targeted).ToArray());
        Assert.Equal(pointed.Cards[1].Rect.CentreY, pointed.Pointer!.Value.Y);
        Assert.Null(none.Pointer);
        Assert.DoesNotContain(none.Cards, card => card.Targeted);
    }

    [Fact]
    public void The_panel_is_as_wide_for_every_pointed_card_so_it_never_jumps()
    {
        var (_, content) = Waiting();
        var canvas = MenuCanvas.For(854, 480);

        var widths = Enumerable.Range(0, content.Cards.Count).Select(i => Layout.Build(canvas, content, i).Panel.Width).Append(Layout.Build(canvas, content, null).Panel.Width);

        Assert.Single(widths.Distinct());
    }

    [Fact]
    public void Every_row_of_every_pointed_card_fits_inside_the_panel_without_touching_its_label()
    {
        var (_, content) = Waiting();
        var canvas = MenuCanvas.For(854, 480);

        for (var target = 0; target < content.Cards.Count; target++)
        {
            var page = Layout.Build(canvas, content, target);
            foreach (var row in page.Rows)
            {
                var right = row.After is { } after ? after.X + Measure(after.Text, after.Scale) : row.Before.X + Measure(row.Before.Text, row.Before.Scale);
                Assert.True(right <= page.Panel.Right, $"{row.Label.Text} of card {target} sticks out of the panel");
                Assert.True(row.Label.X + Measure(row.Label.Text, row.Label.Scale) < row.Before.X, $"{row.Label.Text} of card {target} touches its value");
            }
        }
    }

    [Fact]
    public void The_changed_rows_of_the_pointed_card_carry_an_arrow_and_the_new_value()
    {
        var (_, content) = Waiting();
        var canvas = MenuCanvas.For(854, 480);

        var page = Layout.Build(canvas, content, 0);

        var changed = page.Rows.Where(row => row.Row.Changed).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, row => Assert.NotNull(row.Arrow));
        Assert.All(page.Rows.Where(row => !row.Row.Changed), row => Assert.Null(row.Arrow));
    }

    [Fact]
    public void A_click_finds_the_card_under_it_and_nothing_between_or_beside()
    {
        var (_, content) = Waiting();
        var canvas = MenuCanvas.For(854, 480);
        var page = Layout.Build(canvas, content, null);

        for (var i = 0; i < page.Cards.Count; i++)
        {
            var rect = page.Cards[i].Rect;
            Assert.Equal(i, page.CardAt(new Vector2(rect.CentreX, rect.CentreY)));
            Assert.Equal(i, page.CardAt(new Vector2(rect.X, rect.Y)));
        }

        Assert.Null(page.CardAt(new Vector2(page.Panel.CentreX, page.Panel.CentreY)));
        Assert.Null(page.CardAt(new Vector2(page.Cards[0].Rect.Right, page.Cards[0].Rect.CentreY)));
        Assert.Null(page.CardAt(new Vector2(page.Cards[0].Rect.CentreX, page.Cards[0].Rect.Y - 1)));
    }

    [Fact]
    public void The_late_case_with_a_skill_point_has_one_more_row_and_a_taller_panel()
    {
        var canvas = MenuCanvas.For(854, 480);
        var (_, early) = Waiting();
        var (_, late) = Waiting(Balance.Default.Skills.LevelsPerPoint, Balance.Default.Skills.LevelsPerPoint - 1);

        var earlyPage = Layout.Build(canvas, early, 0);
        var latePage = Layout.Build(canvas, late, 0);

        Assert.Equal(earlyPage.Rows.Count + 1, latePage.Rows.Count);
        Assert.True(latePage.Panel.Height > earlyPage.Panel.Height);
    }

    [Fact]
    public void The_hint_names_one_key_per_card()
    {
        Assert.Equal("[1] [2] [3] or click to choose    [X] later", LevelUpLayout.Hint(3));
        Assert.Equal("[1] [2] or click to choose    [X] later", LevelUpLayout.Hint(2));
    }

    [Fact]
    public void A_click_on_the_last_row_of_a_card_hits_it_and_one_below_does_not()
    {
        var (_, content) = Waiting();
        var canvas = MenuCanvas.For(854, 480);
        var page = Layout.Build(canvas, content, null);

        for (var i = 0; i < page.Cards.Count; i++)
        {
            var rect = page.Cards[i].Rect;
            Assert.Equal(i, page.CardAt(new Vector2(rect.CentreX, rect.Bottom - 1)));
            Assert.Equal(i, page.CardAt(new Vector2(rect.Right - 1, rect.Bottom - 1)));
            Assert.NotEqual(i, page.CardAt(new Vector2(rect.CentreX, rect.Bottom)));
        }
    }

    [Fact]
    public void Every_card_names_its_key_and_the_count_of_its_boon_before_and_after()
    {
        var all = Balance.Default with { Boons = Balance.Default.Boons with { Offered = Enum.GetValues<Boon>().Length } };
        var world = new GameWorld(LevelParser.Parse("P"), balance: all);
        for (var i = 0; i < 2; i++)
        {
            world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience, []);
        }

        Assert.True(world.Player.Choose(Boon.Damage, []));

        var cards = LevelUpContent.Of(world, world.Player).Cards;

        Assert.Equal(Enum.GetValues<Boon>().Length, cards.Count);
        Assert.Equal(["[1]", "[2]", "[3]", "[4]", "[5]", "[6]"], cards.Select(card => card.Key).ToArray());   // six boons since #1595
        Assert.Equal("1 > 2", cards.Single(card => card.Boon == Boon.Damage).Count);
        Assert.All(cards.Where(card => card.Boon != Boon.Damage), card => Assert.Equal("0 > 1", card.Count));
    }

    [Fact]
    public void The_long_blade_stands_left_of_the_other_pictures_so_its_tip_keeps_its_distance_to_the_text()
    {
        var all = Balance.Default with { Boons = Balance.Default.Boons with { Offered = Enum.GetValues<Boon>().Length } };
        var world = new GameWorld(LevelParser.Parse("P"), balance: all);
        world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience, []);
        var page = Layout.Build(MenuCanvas.For(854, 480), LevelUpContent.Of(world, world.Player), null);

        var blade = page.Cards.Single(card => card.Icon == LevelUpIcon.Blade);
        var eye = page.Cards.Single(card => card.Icon == LevelUpIcon.Eye);

        Assert.Equal(eye.IconX - 8, blade.IconX);
    }

    [Fact]
    public void A_name_and_its_value_keep_at_least_twenty_pixels_between_them_in_every_row()
    {
        var (_, content) = Waiting(Balance.Default.Skills.LevelsPerPoint, Balance.Default.Skills.LevelsPerPoint - 1);
        var canvas = MenuCanvas.For(854, 480);

        for (var target = 0; target < content.Cards.Count; target++)
        {
            foreach (var row in Layout.Build(canvas, content, target).Rows)
            {
                var gap = row.Before.X - (row.Label.X + Measure(row.Label.Text, row.Label.Scale));
                Assert.True(gap >= 20, $"{row.Label.Text} of card {target} is only {gap} px from its value");
            }
        }
    }
}
