using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The Bausteine of a new window (issue #1669) give the same picture as the windows of the game: what is put together
/// from them looks like the accepted menus, not merely similar. And the sample page shows them without one lying on another.
/// </summary>
public class MenuBlocksTests
{
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
    private static readonly MenuLayout Layout = new(Font.Width, Font.CapHeight, MenuLayout.SheetMargin);

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 1024)]
    public void The_pause_menu_put_together_from_the_Bausteine_is_the_pause_menu(int width, int height)
    {
        var pause = Layout.Pause(MenuCanvas.For(width, height), selected: 2, life: 0.5f);
        var body = pause.Panels[0].Rect;

        var blocks = Layout.NewWindow();
        blocks.AddArched(body);
        blocks.List(MenuLayout.PauseItems, body.CentreX, pause.Rows[0].Y, selected: 2);
        blocks.Heading("Paused", body.CentreX, body.Y);
        blocks.Hint("Esc: back to the game", body.CentreX, body);
        blocks.Life(0.5f);
        var built = blocks.Build();

        Assert.Equal(pause.Panels, built.Panels);
        Assert.Equal(pause.Cursors, built.Cursors);
        Assert.Equal(pause.Rows, built.Rows);
        Assert.Equal(pause.Rules, built.Rules);
        Assert.Equal(pause.Texts, built.Texts);
        Assert.Equal(pause.Life, built.Life);
    }

    [Fact]
    public void The_niches_and_the_window_are_those_of_the_inventory()
    {
        var page = Layout.Equipment(MenuCanvas.For(854, 480));

        Assert.Equal(page.Items, MenuLayout.NicheGrid(page.Items[0].X, page.Items[0].Y));
        Assert.Equal(page.Window, MenuLayout.DetailWindow(page.Window.X, page.Window.Y));
    }

    // A niche of an item is 60 by 70; the fractions come from canvases of another width than 854.
    [Theory]
    [InlineData(100f, 200f, 104f, 216f)]
    [InlineData(100.5f, 200.75f, 104f, 216f)]
    public void The_picture_of_an_item_stands_in_the_middle_of_its_niche_on_whole_pixels(
        float nicheX, float nicheY, float x, float y)
    {
        var niche = MenuLayout.NicheGrid(nicheX, nicheY)[0];

        Assert.Equal(new MenuRect(x, y, 52, 39), MenuLayout.ItemPicture(niche));
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 1024)]
    [InlineData(800, 600)]
    [InlineData(2240, 960)]
    public void On_the_sample_page_list_niches_and_window_stand_beside_each_other_on_the_board(int width, int height)
    {
        var page = Layout.Sample(MenuCanvas.For(width, height), selected: 0);
        var board = Assert.Single(page.Frame.Panels, panel => panel.Board).Rect;

        Assert.All(page.Frame.Rows.Concat(page.Items).Append(page.Window), box => AssertInside(board, box));
        Assert.All(page.Frame.Texts, text => AssertInside(board, Layout.Bounds(text)));
        Assert.True(page.Frame.Rows.Max(row => row.Right) < page.Items.Min(niche => niche.X));
        Assert.True(page.Items.Max(niche => niche.Right) < page.Window.X);
    }

    private static void AssertInside(MenuRect outer, MenuRect inner)
    {
        Assert.True(
            inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom,
            $"{inner} does not lie inside {outer}.");
    }
}
