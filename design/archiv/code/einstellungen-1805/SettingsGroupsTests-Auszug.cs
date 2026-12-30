using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1805: the settings in the groups Gameplay, Audio and Controls under their headings, health bars and damage
/// numbers on as delivered, and a switch for the minimap, without which "Rotating minimap" does nothing.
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

    private static int Entry(string label) => MenuLayout.SettingsLabels.ToList().IndexOf(label);

    private static MenuPicture Settings(int selected, int first = 0, GameSettings? settings = null) =>
        Layout.Settings(Canvas, selected, settings ?? new GameSettings(), first);

    private static Vector2 Middle(MenuRect rect) => new(rect.CentreX, rect.CentreY);

    // What a frame does when the keys move the selection by `down`.
    private static (int First, int Selected) Key(int first, int selected, int down)
    {
        var next = (selected + down + SettingsRows.All.Count) % SettingsRows.All.Count;
        return (MenuLayout.SettingsFirstInView(first, next, withHeading: true), next);
    }

    [Fact]
    public void Every_setting_stands_in_exactly_one_of_the_three_groups()
    {
        Assert.Equal(["Gameplay", "Audio", "Controls"], SettingsRows.Groups.Select(group => group.Title));
        Assert.Equal(
            ["Camera shake", "Hit-stop", "Enemy health bars", "Damage numbers", "Minimap", "Rotating minimap",
                "Fast walk out of combat", "Clip recorder (F9)", "Display"],
            SettingsRows.Groups[0].Rows.Select(row => row.Label));
        Assert.Equal(["Master volume", "Effects volume", "Ambience volume"], SettingsRows.Groups[1].Rows.Select(row => row.Label));
        Assert.Equal(["Mouse sensitivity"], SettingsRows.Groups[2].Rows.Select(row => row.Label));

        var grouped = SettingsRows.Groups.SelectMany(group => group.Rows).ToList();
        Assert.Equal(grouped, SettingsRows.All.Take(Back));
        Assert.Equal(grouped.Count, grouped.Select(row => row.Label).Distinct().Count());
        Assert.IsType<BackRow>(SettingsRows.All[Back]);

        // Each heading stands right over the first row of its group in the list.
        foreach (var group in SettingsRows.Groups)
        {
            var line = SettingsRows.LineOf(SettingsRows.IndexOf(group.Rows[0]));
            Assert.Equal(group.Title, SettingsRows.Lines[line - 1].Heading);
        }

        Assert.Equal(grouped.Count + SettingsRows.Groups.Count, SettingsRows.Lines.Count);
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

    [Fact]
    public void A_heading_stands_in_its_own_line_between_two_rules_and_is_no_row()
    {
        var picture = Settings(selected: 0);
        var heading = Assert.Single(picture.Texts, text => text.Text == "Gameplay");
        var bounds = Layout.Bounds(heading);
        var panel = Assert.Single(picture.Panels).Rect;

        Assert.Equal(MenuTextColor.Quiet, heading.Color);
        Assert.True(bounds.Bottom <= picture.Rows[0].Y, "over the first row of its group");
        Assert.All(picture.Rows, row => Assert.False(row.Contains(Middle(bounds)), "the pointer never meets a heading"));
        Assert.Equal(2, picture.Rules.Count);
        Assert.True(picture.Rules[0].Right < bounds.X && picture.Rules[1].X > bounds.Right, "left and right of the word");
        Assert.All(picture.Rules, rule => Assert.True(rule.X > panel.X && rule.Right < panel.Right, "inside the panel"));

        // As delivered the whole of the first group is in view, and no other heading.
        Assert.Equal([.. Enumerable.Range(0, SettingsRows.Groups[0].Rows.Count), Back], picture.RowEntries);
        Assert.DoesNotContain(picture.Texts, text => text.Text is "Audio" or "Controls");
    }

    [Fact]
    public void The_arrows_pass_the_headings_and_bring_each_into_view_from_both_sides()
    {
        var (first, selected) = (0, 0);
        for (var press = 0; press < 2 * SettingsRows.All.Count; press++)
        {
            (first, selected) = Key(first, selected, +1);
            AssertInView(first, selected);
        }

        for (var press = 0; press < 2 * SettingsRows.All.Count; press++)
        {
            (first, selected) = Key(first, selected, -1);
            AssertInView(first, selected);

            // Going up: the first row of a group arrives with its heading.
            if (selected != Back && SettingsRows.Lines[SettingsRows.LineOf(selected) - 1].Heading is { } title)
            {
                Assert.Contains(Settings(selected, first).Texts, text => text.Text == title);
            }
        }

        static void AssertInView(int first, int selected)
        {
            var picture = Settings(selected, first);
            Assert.Equal(first, picture.FirstRow);
            Assert.Contains(selected, picture.RowEntries);
        }
    }

    [Fact]
    public void The_wheel_reaches_both_ends_and_never_selects_a_heading()
    {
        // The pointer on every one of the ten places of the list, and on the bar. A heading comes under only some of them
        // ("Audio" under the lower six, "Controls" under the lowest two), so one place alone would not show the rule.
        var row = Settings(selected: 0).Rows[0];   // the second place; the first one holds "Gameplay"
        var places = Enumerable.Range(0, MenuLayout.SettingsRowsShown)
            .Select(slot => Middle(row) + new Vector2(0f, (slot - 1) * MenuLayout.SettingsRowPitch))
            .ToArray();
        var bar = Middle(Assert.NotNull(Settings(selected: 0).ScrollBar).Track);
        var turns = SettingsRows.Lines.Count - MenuLayout.SettingsRowsShown;
        var headingsUnderThePointer = new HashSet<int>();

        foreach (var (at, slot) in places.Select((place, slot) => (place, slot)).Append((bar, -1)))
        {
            var (first, selected) = (0, 0);
            foreach (var (wheel, end) in new[] { (-1f, turns), (+1f, 0) })
            {
                for (var notch = 0; notch < turns; notch++)
                {
                    (first, selected) = MenuLayout.TurnSettings(Canvas, at, wheel, first, selected);
                    var picture = Settings(selected, first);
                    Assert.Equal(first, picture.FirstRow);   // the layout does not turn the list back
                    Assert.Contains(selected, picture.RowEntries);
                    if (slot >= 0 && SettingsRows.Lines[first + slot].Heading is not null)
                    {
                        headingsUnderThePointer.Add(first + slot);
                    }
                }

                Assert.Equal(end, first);
            }
        }

        // All three headings did pass under the pointer.
        Assert.Equal(SettingsRows.Lines.Count(line => line.Heading is not null), headingsUnderThePointer.Count);
    }

    /// <summary>The window has no tests of its own, so its wiring is read from the source.</summary>
    [Fact]
    public void The_window_brings_the_heading_along_for_the_keys_and_draws_the_minimap_only_when_on()
    {
        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/SettingsMenu.cs"));
        var painter = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/ScreenPainter.cs"));

        Assert.Contains("MenuLayout.SettingsFirstInView(picture.FirstRow, menu.Selected, byKey)", menu);
        Assert.Matches(@"if \(state\.Settings\.Minimap\)\s*\{[^}]*hud\?\.DrawMinimap\(", painter);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(painter, "DrawMinimap"));
    }
}
