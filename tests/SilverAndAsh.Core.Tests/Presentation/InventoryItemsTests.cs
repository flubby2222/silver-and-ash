using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The item list on the equipment page (issue #976): which lines, in which order, and where they stand.</summary>
public class InventoryItemsTests
{
    private const string Map = "...\n.P.\n...";

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));

    /// <summary>16:9 (854, 1280 and 1920 wide, issue #976), 16:10, 21:9, 32:9, 4:3, 5:4 and a window dragged upright.</summary>
    public static TheoryData<int, int> Windows => new()
    {
        { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 1280, 800 }, { 2240, 960 }, { 3840, 1080 }, { 1024, 768 },
        { 1280, 1024 }, { 800, 600 }, { 600, 900 },
    };

    private static IReadOnlyList<InventoryItemRow> EveryItem => InventoryItems.Rows(
        [.. Enum.GetValues<ItemKind>(), ItemKind.IronFlask, ItemKind.IronFlask, ItemKind.Leech]);

    /// <summary>A list far longer than the game has items today.</summary>
    private static IReadOnlyList<InventoryItemRow> Many(int count) =>
        Enumerable.Range(0, count).Select(i => EveryItem[i % EveryItem.Count] with { Name = $"Relic {i}", Count = 1 }).ToList();

    [Fact]
    public void Each_kind_is_listed_once_with_its_number_in_the_order_first_taken()
    {
        var rows = InventoryItems.Rows(
            [ItemKind.SilverRosary, ItemKind.IronFlask, ItemKind.SilverRosary, ItemKind.HuntersBoots, ItemKind.SilverRosary]);

        Assert.Equal([ItemKind.SilverRosary, ItemKind.IronFlask, ItemKind.HuntersBoots], rows.Select(row => row.Kind));
        Assert.Equal([3, 1, 1], rows.Select(row => row.Count));
        Assert.Equal(["Silver Rosary x3", "Iron Flask", "Hunter's Boots"], rows.Select(row => row.Label));
    }

    [Fact]
    public void A_line_names_the_item_its_tier_and_its_effect_with_the_values_of_the_game()
    {
        var values = Balance.Default.Items with { SilverRosaryHeal = 17 };

        var row = Assert.Single(InventoryItems.Rows([ItemKind.SilverRosary], values));

        Assert.Equal("Silver Rosary", row.Name);
        Assert.Equal(ItemTier.Rare, row.Tier);
        Assert.Equal("Every kill heals 17.", row.Effect);
    }

    [Fact]
    public void Nothing_carried_gives_no_line() => Assert.Empty(InventoryItems.Rows([]));

    [Fact]
    public void Items_taken_from_the_floor_appear_in_the_list_and_doubles_are_counted()
    {
        var level = LevelParser.Parse(Map);
        var feet = level.CellCenter(1, 1);
        var world = new GameWorld(level, 1)
        {
            Showroom = new ShowroomExhibits(null, [], [], [],
                [new ExhibitItem(ItemKind.IronFlask, feet), new ExhibitItem(ItemKind.Leech, feet), new ExhibitItem(ItemKind.IronFlask, feet)]),
        };
        world.Player.Look(PlayerInput.None with { Look = new System.Numerics.Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });

        for (var i = 0; i < 3; i++)
        {
            world.Tick(PlayerInput.None with { Interact = true });
        }

        var rows = InventoryItems.Rows(world.Player.Items, world.Balance.Items);
        Assert.Equal(["Iron Flask x2", "Leech"], rows.Select(row => row.Label).Order());
    }

    [Theory]
    [InlineData(0, 8, 5, 0)]
    [InlineData(2, 8, 5, 2)]
    [InlineData(99, 8, 5, 3)]
    [InlineData(-1, 8, 5, 0)]
    [InlineData(4, 3, 5, 0)]
    public void The_first_line_in_view_never_leaves_room_empty(int asked, int total, int capacity, int first) =>
        Assert.Equal(first, InventoryItems.First(asked, total, capacity));

    [Theory]
    [InlineData(0, 1, 8, 5, 1)]
    [InlineData(3, 1, 8, 5, 3)]
    [InlineData(0, -1, 8, 5, 0)]
    // The list grew shorter while it was turned down: the first step up shows at once.
    [InlineData(20, -1, 8, 5, 2)]
    public void The_wheel_turns_the_list_from_what_is_in_view(int first, int steps, int total, int capacity, int after) =>
        Assert.Equal(after, InventoryItems.Scroll(first, steps, total, capacity));

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void Eight_items_at_most_are_in_view_at_once_on_a_wide_window(int width, int height)
    {
        var page = Layout.Equipment(MenuCanvas.For(width, height));
        var panel = page.Frame.Panels.Single().Rect;

        // Issue #1830, changed rule 1 (the verdict in #1632, rule 4): at most eight niches, the wheel reaches the rest.
        Assert.Equal(Math.Min(Enum.GetValues<ItemKind>().Length, 8), page.Items.Count);
        Assert.All(page.Items, niche => Assert.True(panel.Encloses(niche), $"{niche} is out of view"));
        Assert.DoesNotContain(page.Frame.Texts, text => text.Text.StartsWith("Wheel:", StringComparison.Ordinal));
        Assert.DoesNotContain(page.Frame.Texts, text => text.Text == "No items yet");
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_lines_keep_inside_the_panel_and_clear_of_everything_else(int width, int height)
    {
        // Issue #1632, rule 4: each line of the list is now the niche of an item, at its right.
        var page = Layout.Equipment(MenuCanvas.For(width, height));
        var panel = page.Frame.Panels.Single().Rect;
        var niches = page.Items;
        var others = page.Frame.Texts.Select(Layout.Bounds).ToList();

        // Issue #1830, changed rule 1: at most eight niches, however many kinds are carried.
        Assert.Equal(Math.Min(EveryItem.Count, 8), niches.Count);
        Assert.All(niches, niche =>
        {
            Assert.True(panel.Encloses(niche), $"{niche} leaves the panel {panel}");
            Assert.All(others, other => Assert.False(niche.Overlaps(other), $"{niche} runs into a text"));
            Assert.All(page.Hands, box => Assert.False(niche.Overlaps(box), $"{niche} covers a weapon niche"));
            Assert.False(niche.Overlaps(page.Window), $"{niche} covers the window");
        });
        for (var i = 0; i < niches.Count; i++)
        {
            Assert.All(niches.Skip(i + 1), other => Assert.False(niches[i].Overlaps(other), $"niche {i} overlaps another"));
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_wheel_reaches_every_kind_of_item(int width, int height)
    {
        // Issue #1830, changed rule 1: more kinds than niches, so the wheel turns to the rest.
        var page = Layout.Equipment(MenuCanvas.For(width, height));
        var rows = InventoryItems.Rows(Enum.GetValues<ItemKind>());
        var seen = new List<ItemKind>();
        var first = 0;

        for (var step = 0; step <= rows.Count; step++)
        {
            foreach (var niche in page.Items)
            {
                var centre = new System.Numerics.Vector2(niche.CentreX, niche.CentreY);
                if (MenuLayout.ItemAt(page, centre, rows.Count, first) is { } index)
                {
                    seen.Add(rows[index].Kind);
                }
            }

            first = MenuLayout.ScrollItems(first, 1, rows.Count);
        }

        Assert.Equal(Enum.GetValues<ItemKind>().Order(), seen.Distinct().Order());
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_heading_the_note_and_the_hint_of_the_wheel_keep_apart(int width, int height)
    {
        // Issue #1632, rule 4: the hint of the wheel is now the bar beside the item niches.
        var page = Layout.Equipment(MenuCanvas.For(width, height));
        var panel = page.Frame.Panels.Single().Rect;
        var texts = page.Frame.Texts.Where(text => !MenuLayout.TabLabels.Contains(text.Text)).ToList();
        var bar = MenuLayout.ScrollBar(page, 40, 99)!.Value.Track;

        Assert.True(panel.Encloses(bar));
        Assert.All(texts, text => Assert.False(bar.Overlaps(Layout.Bounds(text)), $"the bar runs into '{text.Text}'"));
        Assert.All(page.Items.Concat(page.Hands).Append(page.Window), box => Assert.False(bar.Overlaps(box)));
        for (var i = 0; i < texts.Count; i++)
        {
            Assert.All(texts.Skip(i + 1), other =>
                Assert.False(Layout.Bounds(texts[i]).Overlaps(Layout.Bounds(other)), $"'{texts[i].Text}' runs into '{other.Text}'"));
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void Turning_the_wheel_reaches_every_line_of_a_long_list(int width, int height)
    {
        // Issue #1632, rule 4: the wheel turns the item niches row by row.
        var page = Layout.Equipment(MenuCanvas.For(width, height));
        var rows = Many(40);
        var seen = new HashSet<string>();
        var first = 0;

        for (var step = 0; step <= rows.Count; step++)
        {
            var shown = page.Items
                .Select(niche => MenuLayout.ItemAt(page, new System.Numerics.Vector2(niche.CentreX, niche.CentreY), rows.Count, first))
                .ToList();
            Assert.Equal(page.Items.Count, shown.Count(index => index is not null));
            seen.UnionWith(shown.Select(index => rows[index!.Value].Label));
            first = MenuLayout.ScrollItems(first, 1, rows.Count);
        }

        Assert.Equal(rows.Select(row => row.Label).Order(), seen.Order());
        Assert.Equal((rows.Count / MenuLayout.ItemColumns) - MenuLayout.ItemRowsShown, first);
    }

    [Fact]
    public void A_list_longer_than_the_room_says_which_lines_are_in_view()
    {
        var canvas = MenuCanvas.For(1280, 800);
        var page = Layout.Equipment(canvas, EveryItem, 2);

        Assert.InRange(page.ItemCapacity, 1, Enum.GetValues<ItemKind>().Length - 1);
        Assert.Equal(page.ItemCapacity, page.Items.Count);
        Assert.Equal(2, page.FirstItem);
        Assert.Equal(EveryItem[2].Label, page.Items[0].Name.Text);
        Assert.Contains(page.Frame.Texts, text => text.Text == $"Wheel: 3-{2 + page.ItemCapacity} of {EveryItem.Count}");
    }

    [Fact]
    public void The_effects_start_in_one_column_that_does_not_move_with_the_wheel()
    {
        var canvas = MenuCanvas.For(1280, 800);
        var rows = EveryItem;
        var top = Layout.Equipment(canvas, rows);
        var bottom = Layout.Equipment(canvas, rows, 99);

        var column = Assert.Single(top.Items.Concat(bottom.Items).Select(line => line.Effect.X).Distinct());
        Assert.All(rows, row => Assert.True(column > top.Items[0].Name.X + Font.Width(row.Label, 1)));
    }

    [Fact]
    public void Without_items_the_page_says_so()
    {
        var page = Layout.Equipment(MenuCanvas.For(854, 480), []);

        Assert.Empty(page.Items);
        Assert.Contains(page.Frame.Texts, text => text.Text == "No items yet");
    }
}
