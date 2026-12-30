using System.Text.Json;
using SilverAndAsh.Core.Presentation;
using Xunit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The tabs of the settings, the map and the equipment (issue #1805): parts of one kind in the style of the gothic panel, all
/// equally high, the writing in the middle of the field as it is seen, and room for a fourth page of the settings.
/// </summary>
public class MenuTabTests
{
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly (int Width, int Height, byte[] Rgba) Glyphs =
        TestPng.Read(RepositoryFiles.Find("assets/fonts/" + Font.Image));

    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));

    /// <summary>The windows the pictures of the issue are taken in.</summary>
    public static TheoryData<int, int> Windows => new() { { 854, 480 }, { 1280, 720 }, { 1920, 1080 } };

    private static IEnumerable<(string Page, MenuPicture Picture)> Pages(MenuCanvas canvas)
    {
        yield return ("map", Layout.Map(canvas).Frame);
        yield return ("equipment", Layout.Equipment(canvas).Frame);
        for (var page = 0; page < SettingsRows.Pages.Count; page++)
        {
            yield return (SettingsRows.Pages[page].Title, Layout.Settings(canvas, SettingsRows.All.Count - 1, new GameSettings(), page));
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_writing_stands_in_the_middle_of_its_field(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        foreach (var atlas in new[] { "menu_parts", "menu_parts_x2" })
        {
            var (parts, pixels, scale) = Atlas(atlas);
            var seen = new HashSet<(string, bool)>();
            foreach (var (page, picture) in Pages(canvas))
            {
                foreach (var tab in picture.Tabs)
                {
                    var outline = MenuLayout.TabOutline(tab.Index, tab.Left, tab.Top);
                    var label = Assert.Single(picture.Texts, text => outline.Contains(new(text.X + 1, text.Top + 1)));
                    var ink = Ink(label);
                    var field = Field(parts, pixels, scale, tab, ink);
                    var where = $"'{label.Text}' on the {page} page, {atlas}, {(tab.Open ? "open" : "closed")}";

                    var offX = ((ink.X + ink.Right) / 2f) - ((field.X + field.Right) / 2f);
                    var offY = ((ink.Y + ink.Bottom) / 2f) - ((field.Y + field.Bottom) / 2f);
                    Assert.True(Math.Abs(offX) <= 1f, $"{where}: {offX} beside the middle");
                    Assert.True(Math.Abs(offY) <= 1.6f, $"{where}: {offY} below the middle");
                    seen.Add((label.Text, tab.Open));
                }
            }

            // Every tab was met open and closed.
            Assert.Equal(2 * (MenuLayout.TabLabels.Count + SettingsRows.Pages.Count), seen.Count);
        }
    }

    [Fact]
    public void The_open_tab_is_the_closed_one_in_gold()
    {
        foreach (var atlas in new[] { "menu_parts", "menu_parts_x2" })
        {
            var (parts, pixels, scale) = Atlas(atlas);
            for (var shape = 0; shape < MenuLayout.TabShapes.Count; shape++)
            {
                var closed = parts.Tab(shape, false, 40 * scale, 16 * scale);
                var open = parts.Tab(shape, true, 40 * scale, 16 * scale);

                // Same place and size, the same outline pixel for pixel: only the colours of the frame differ.
                Assert.Equal(closed.Target, open.Target);
                var (gold, silver) = (0, 0);
                for (var y = 0; y < (int)closed.Source.Height; y++)
                {
                    for (var x = 0; x < (int)closed.Source.Width; x++)
                    {
                        var a = Pixel(pixels, (int)closed.Source.X + x, (int)closed.Source.Y + y);
                        var b = Pixel(pixels, (int)open.Source.X + x, (int)open.Source.Y + y);
                        Assert.InRange(Math.Abs(a.Alpha - b.Alpha), 0, 24);
                        if (b.Alpha > 250)
                        {
                            gold += b.Red > b.Blue + 60 ? 1 : 0;
                            silver += a.Red > a.Blue + 60 ? 1 : 0;
                        }
                    }
                }

                Assert.True(gold > 100 * scale, $"shape {shape}, {atlas}: {gold} golden pixels on the open tab");
                Assert.True(silver < gold / 20, $"shape {shape}, {atlas}: {silver} golden pixels on the closed tab");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_row_of_the_settings_has_room_for_a_fourth_tab(int windowWidth, int windowHeight)
    {
        // "Video" is to be the fourth page (issue #1824).
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var panel = Assert.Single(Layout.Settings(canvas, SettingsRows.All.Count - 1, new GameSettings(), 0).Panels).Rect;
        var first = MenuLayout.SettingsTabTarget(canvas, 0);
        var step = MenuLayout.SettingsTabTarget(canvas, 1).X - first.X;
        var four = (3 * step) + first.Width;

        Assert.True(four <= panel.Width - (2 * 8), $"four tabs take {four} of the {panel.Width} of the window");
        Assert.True(step > first.Width, "a gap between them");
        Assert.True(Font.Width("Video", 2) <= first.Width - 16, "the name of the fourth page on its tab");
    }

    private static (MenuParts Parts, (int Width, int Height, byte[] Rgba) Pixels, int Scale) Atlas(string name)
    {
        var json = File.ReadAllText(RepositoryFiles.Find($"assets/menu/{name}.json"));
        using var table = JsonDocument.Parse(json);
        var parts = MenuParts.Parse(json);
        var scale = (int)Math.Round(parts.TabShapes[0].Width / MenuLayout.TabShapes[0].Width);
        return (parts, TestPng.Read(RepositoryFiles.Find("assets/menu/" + parts.Image)), scale);
    }

    private static (int Red, int Blue, int Alpha) Pixel((int Width, int Height, byte[] Rgba) picture, int x, int y)
    {
        var at = ((y * picture.Width) + x) * 4;
        return (picture.Rgba[at], picture.Rgba[at + 2], picture.Rgba[at + 3]);
    }

    /// <summary>What is seen of a text: the box of the pixels its letters set, without the shadow.</summary>
    private static MenuRect Ink(MenuText text)
    {
        var (left, top, right, bottom) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        foreach (var (cell, pen) in Font.Layout(text.Text))
        {
            for (var y = 0; y < Font.LineHeight; y++)
            {
                for (var x = 0; x < cell.Width; x++)
                {
                    if (Pixel(Glyphs, cell.X + x, cell.Y + y).Alpha > 128)
                    {
                        left = Math.Min(left, pen + x);
                        top = Math.Min(top, y);
                        right = Math.Max(right, pen + x + 1);
                        bottom = Math.Max(bottom, y + 1);
                    }
                }
            }
        }

        var scale = text.Scale;
        return MenuRect.FromEdges(
            text.X + (left * scale), text.Top + (top * scale), text.X + (right * scale), text.Top + (bottom * scale));
    }

    /// <summary>
    /// The field of a tab as it is seen, in the columns of its writing: from the inner edge of the frame above to the one
    /// below, on average over the columns (the upper edge is a flat gable), and from the frame at the left to that at the
    /// right. Read from the atlas: the frame is opaque, the field inside it lets the picture through.
    /// </summary>
    private static MenuRect Field(MenuParts parts, (int Width, int Height, byte[] Rgba) pixels, int scale, MenuTab tab, MenuRect ink)
    {
        var piece = parts.Tab(tab.Index, tab.Open, tab.Left * scale, tab.Top * scale);
        bool Open(float x, float y) => Pixel(pixels,
            (int)piece.Source.X + (int)(x - piece.Target.X), (int)piece.Source.Y + (int)(y - piece.Target.Y)).Alpha < 240;

        var middle = MathF.Round((piece.Target.Y + piece.Target.Bottom) / 2f);
        var (tops, bottoms, columns) = (0f, 0f, 0);
        for (var x = (ink.X * scale) + 0.5f; x < ink.Right * scale; x++)
        {
            var (up, down) = (middle, middle);
            while (Open(x, up - 1))
            {
                up--;
            }

            while (Open(x, down + 1))
            {
                down++;
            }

            tops += up;
            bottoms += down + 1;
            columns++;
        }

        var (from, to) = (MathF.Round((piece.Target.X + piece.Target.Right) / 2f), MathF.Round((piece.Target.X + piece.Target.Right) / 2f));
        while (Open(from - 1, middle))
        {
            from--;
        }

        while (Open(to + 1, middle))
        {
            to++;
        }

        return MenuRect.FromEdges(from / scale, tops / columns / scale, (to + 1) / scale, bottoms / columns / scale);
    }
}
