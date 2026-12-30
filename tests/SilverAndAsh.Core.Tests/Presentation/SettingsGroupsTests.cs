using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1805: the settings on the pages Gameplay, Audio and Controls with their tabs (the judgement of 2026-12-30, in
/// place of headings over one list), health bars and damage numbers on as delivered, and a switch for the minimap,
/// without which "Rotating minimap" does nothing.
/// </summary>
public sealed class SettingsGroupsTests : IDisposable
{
    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));
    private static readonly MenuCanvas Canvas = MenuCanvas.For(854, 480);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"settings-groups-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static int Back => SettingsRows.All.Count - 1;

    private static MenuPicture Settings(int selected, int? page = null, GameSettings? settings = null) =>
        Layout.Settings(Canvas, selected, settings ?? new GameSettings(), page);

    private static Vector2 Middle(MenuRect rect) => new(rect.CentreX, rect.CentreY);

    [Fact]
    public void Every_setting_stands_on_exactly_one_of_the_three_pages()
    {
        Assert.Equal(["Gameplay", "Audio", "Controls"], SettingsRows.Pages.Select(page => page.Title));
        Assert.Equal(
            ["Camera shake", "Hit-stop", "Enemy health bars", "Damage numbers", "Minimap", "Rotating minimap",
                "Fast walk out of combat", "Clip recorder (F9)", "Display"],
            SettingsRows.Pages[0].Rows.Select(row => row.Label));
        Assert.Equal(["Master volume", "Effects volume", "Ambience volume"], SettingsRows.Pages[1].Rows.Select(row => row.Label));
        Assert.Equal(["Mouse sensitivity"], SettingsRows.Pages[2].Rows.Select(row => row.Label));

        var paged = SettingsRows.Pages.SelectMany(page => page.Rows).ToList();
        Assert.Equal(paged, SettingsRows.All.Take(Back));
        Assert.Equal(paged.Count, paged.Select(row => row.Label).Distinct().Count());
        Assert.IsType<BackRow>(SettingsRows.All[Back]);

        // Each page shows its own rows and "Back", and no label of another page.
        for (var page = 0; page < SettingsRows.Pages.Count; page++)
        {
            var texts = Settings(Back, page).Texts.Select(text => text.Text).ToList();
            foreach (var row in paged)
            {
                Assert.Equal(SettingsRows.Pages[page].Rows.Contains(row), texts.Contains(row.Label));
            }
        }
    }

    [Fact]
    public void Health_bars_damage_numbers_and_minimap_are_on_as_delivered_and_for_a_file_without_them()
    {
        Assert.True(GameSettings.Default.EnemyHealthBars);
        Assert.True(GameSettings.Default.DamageNumbers);
        Assert.True(GameSettings.Default.Minimap);

        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "masterVolume": 0.5 }""");
        var read = SettingsFile.Load(FilePath);

        Assert.True(read.EnemyHealthBars);
        Assert.True(read.DamageNumbers);
        Assert.True(read.Minimap);
        Assert.Equal(0.5f, read.MasterVolume);
    }

    [Fact]
    public void A_saved_off_stays_off()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "enemyHealthBars": false, "damageNumbers": false }""");
        var old = SettingsFile.Load(FilePath);

        Assert.False(old.EnemyHealthBars);
        Assert.False(old.DamageNumbers);
        Assert.True(old.Minimap);

        Assert.True(SettingsFile.Save(old with { Minimap = false }, FilePath));
        var again = SettingsFile.Load(FilePath);
        Assert.False(again.Minimap);
        Assert.False(again.EnemyHealthBars);
        Assert.False(again.DamageNumbers);
    }

    [Fact]
    public void The_minimap_row_switches_the_minimap()
    {
        var off = SettingsRows.Minimap.Changed(GameSettings.Default, 0);

        Assert.False(off.Minimap);
        Assert.True(SettingsRows.Minimap.Changed(off, -1).Minimap);
        Assert.Equal("Minimap", MenuLayout.SettingsLabels[MenuLayout.MinimapRow]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Without_the_minimap_rotating_does_nothing(int step)
    {
        var off = new GameSettings { Minimap = false };

        Assert.False(SettingsRows.RotatingMinimap.IsActive(off));
        Assert.Equal(off, SettingsRows.RotatingMinimap.Changed(off, step));
        Assert.False(SettingsRows.RotatingMinimap.Changed(GameSettings.Default, step).RotatingMinimap);
    }

    [Theory]
    [InlineData(true, MenuTextColor.Second, MenuTextColor.Main)]
    [InlineData(false, MenuTextColor.Quiet, MenuTextColor.Quiet)]
    public void Without_the_minimap_the_rotating_row_is_quiet(bool minimap, MenuTextColor label, MenuTextColor value)
    {
        var settings = new GameSettings { Minimap = minimap };
        var picture = Settings(selected: 0, settings: settings);
        var row = picture.RowOf(MenuLayout.RotatingMinimapRow);
        var texts = picture.Texts.Where(text => row.Encloses(Layout.Bounds(text))).ToList();

        Assert.Equal(["Rotating minimap", "On"], texts.Select(text => text.Text));
        Assert.Equal([label, value], texts.Select(text => text.Color));

        // Under the cursor the label is gold like any selected row, the value stays as it was.
        var selected = Settings(MenuLayout.RotatingMinimapRow, settings: settings);
        Assert.Equal(
            [MenuTextColor.Selected, value],
            selected.Texts.Where(text => row.Encloses(Layout.Bounds(text))).Select(text => text.Color));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_tabs_name_the_three_pages_and_the_open_one_is_golden(int open)
    {
        var picture = Settings(Back, open);

        Assert.Equal(3, picture.Tabs.Count);
        Assert.Equal([open == 0, open == 1, open == 2], picture.Tabs.Select(tab => tab.Open));
        // The tab of the settings, narrower than that of the map so that a fourth one fits, three times side by side.
        Assert.All(picture.Tabs, tab => Assert.Equal(2, tab.Index));
        for (var page = 0; page < 3; page++)
        {
            var label = Assert.Single(picture.Texts, text => text.Text == SettingsRows.Pages[page].Title);
            Assert.Equal(page == open ? MenuTextColor.Selected : MenuTextColor.Quiet, label.Color);
            var tab = picture.Tabs[page];
            var outline = MenuLayout.TabOutline(tab.Index, tab.Left, tab.Top);
            Assert.True(outline.Encloses(Layout.Bounds(label)), "the label on its tab");
        }
    }

    [Fact]
    public void A_page_has_no_heading_over_its_rows()
    {
        for (var page = 0; page < SettingsRows.Pages.Count; page++)
        {
            var picture = Settings(Back, page);

            // Apart from the tabs no line names a page, and there is no rule beside one.
            Assert.All(SettingsRows.Pages, named => Assert.Single(picture.Texts, text => text.Text == named.Title));
            Assert.Empty(picture.Rules);
        }
    }

    [Fact]
    public void A_click_on_every_tab_opens_its_page_from_every_page()
    {
        for (var open = 0; open < SettingsRows.Pages.Count; open++)
        {
            for (var tab = 0; tab < SettingsRows.Pages.Count; tab++)
            {
                var clicked = MenuLayout.SettingsTabAt(Canvas, Middle(MenuLayout.SettingsTabTarget(Canvas, tab)));

                Assert.Equal(tab, SettingsRows.PageAfter(open, previous: false, next: false, clicked));
            }
        }
    }

    /// <summary>The window has no tests of its own, so its wiring is read from the source.</summary>
    [Fact]
    public void The_window_draws_the_minimap_only_when_on()
    {
        var painter = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/ScreenPainter.cs"));

        Assert.Matches(@"if \(state\.Settings\.Minimap\)\s*\{[^}]*hud\?\.DrawMinimap\(", painter);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(painter, "DrawMinimap"));
    }
}
