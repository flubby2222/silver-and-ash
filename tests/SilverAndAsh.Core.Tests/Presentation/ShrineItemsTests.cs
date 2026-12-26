using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The items on the equipment page (issue #1632): small square niches, eight in view, turned row by row. There are only
/// eight kinds today, so the longer lists here repeat them.
/// </summary>
public class ShrineItemsTests
{
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));

    public static TheoryData<int, int> Windows => new() { { 854, 480 }, { 1920, 1080 }, { 1280, 800 }, { 1024, 768 }, { 600, 900 } };

    private static EquipmentPage Page(int width = 854, int height = 480) => Layout.Equipment(MenuCanvas.For(width, height));

    private static Vector2 Middle(MenuRect box) => new(box.CentreX, box.CentreY);

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_items_are_eight_niches_of_the_same_size_in_two_rows_of_four(int width, int height)
    {
        var page = Page(width, height);

        Assert.Equal(8, page.Items.Count);
        Assert.All(page.Items, niche => Assert.Equal((60f, 70f), (niche.Width, niche.Height)));
        Assert.Equal(64f, page.Items[1].X - page.Items[0].X);
        Assert.Equal(74f, page.Items[4].Y - page.Items[0].Y);
        var area = MenuLayout.ItemArea(page);
        Assert.True(page.Frame.Panels.Single().Rect.Encloses(area), $"{area} leaves the board");
        Assert.All(page.Hands.Append(page.Window), other => Assert.False(area.Overlaps(other), $"{other} under the items"));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(8, 0)]
    [InlineData(9, 1)]
    [InlineData(24, 4)]
    public void The_wheel_turns_row_by_row_and_stops_at_both_ends(int count, int last)
    {
        Assert.Equal(Math.Min(1, last), MenuLayout.ScrollItems(0, 1, count));
        Assert.Equal(last, MenuLayout.ScrollItems(0, 99, count));
        Assert.Equal(0, MenuLayout.ScrollItems(0, -1, count));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Up_to_eight_items_there_is_no_bar(int count) => Assert.Null(MenuLayout.ScrollBar(Page(), count, 0));

    [Theory]
    [InlineData(9)]
    [InlineData(24)]
    public void With_more_the_bar_runs_from_the_top_to_the_end_beside_the_niches(int count)
    {
        var page = Page();
        var top = MenuLayout.ScrollBar(page, count, 0)!.Value;
        var end = MenuLayout.ScrollBar(page, count, 99)!.Value;

        Assert.Equal(top.Track.Y, top.Thumb.Y);
        Assert.Equal(end.Track.Bottom, end.Thumb.Bottom, 1f);
        Assert.True(end.Thumb.Y > top.Thumb.Y);
        Assert.True(top.Thumb.Height < top.Track.Height);
        Assert.All(page.Items, niche => Assert.False(niche.Overlaps(top.Track), $"{niche} under the bar"));
        Assert.True(MenuLayout.ItemArea(page).Encloses(top.Track));
    }

    [Theory]
    [InlineData(0, 0, 0, null)]
    [InlineData(8, 0, 7, 7)]
    // Nine items: turned down by a row the first niche holds the fifth item, and only five are in view.
    [InlineData(9, 1, 0, 4)]
    [InlineData(9, 1, 4, 8)]
    [InlineData(9, 1, 5, null)]
    [InlineData(24, 4, 0, 16)]
    [InlineData(24, 4, 7, 23)]
    [InlineData(24, 2, 1, 9)]
    public void A_click_on_a_turned_niche_hits_the_item_shown_there(int count, int row, int niche, int? item)
    {
        var page = Page();

        Assert.Equal(item, MenuLayout.ItemAt(page, Middle(page.Items[niche]), count, row));
    }

    [Fact]
    public void A_row_kept_from_a_longer_list_answers_for_the_shorter_one()
    {
        var page = Page();

        Assert.Equal(1, MenuLayout.ItemTopRow(4, 9));
        Assert.Equal(0, MenuLayout.ItemTopRow(4, 8));
        Assert.Equal(0, MenuLayout.ItemAt(page, Middle(page.Items[0]), 8, row: 4));
        Assert.Equal(0, MenuLayout.ScrollItems(4, -1, 9)); // the first step up shows at once
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_wheel_of_a_frame_turns_only_over_the_items_down_and_up_again(int width, int height)
    {
        var page = Page(width, height);
        var over = Middle(page.Items[5]);
        var area = MenuLayout.ItemArea(page);

        // Towards you (negative) turns further down, away turns back; both ends hold.
        Assert.Equal(1, MenuLayout.TurnItems(page, over, -1f, 0, 14));
        Assert.Equal(2, MenuLayout.TurnItems(page, over, -1f, 1, 14));
        Assert.Equal(2, MenuLayout.TurnItems(page, over, -1f, 2, 14));
        Assert.Equal(1, MenuLayout.TurnItems(page, over, 1f, 2, 14));
        Assert.Equal(0, MenuLayout.TurnItems(page, over, 1f, 0, 14));
        Assert.Equal(1, MenuLayout.TurnItems(page, over, 0f, 1, 14));

        foreach (var beside in new[]
        {
            Middle(page.Window), Middle(page.Hands[0]),
            new Vector2(page.Hands[0].CentreX, page.Hands[0].Bottom + 80),   // the free room under the hands (issue #1665)
            new Vector2(area.CentreX, area.Y - 2), new Vector2(area.CentreX, area.Bottom + 2),
            new Vector2(area.X - 2, area.CentreY), new Vector2(area.Right + 2, area.CentreY),
        })
        {
            Assert.Equal(1, MenuLayout.TurnItems(page, beside, -1f, 1, 14));
            Assert.Equal(1, MenuLayout.TurnItems(page, beside, 1f, 1, 14));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(8, 8)]
    [InlineData(9, 9)]
    [InlineData(24, 24)]
    public void Photos_repeat_the_kinds_to_fill_a_long_list(int asked, int shown)
    {
        var rows = InventoryItems.Rows(Enum.GetValues<ItemKind>().Take(asked == 0 ? 0 : 8).ToList());

        Assert.Equal(shown, InventoryItems.Filled(rows, asked).Count);
    }
}
