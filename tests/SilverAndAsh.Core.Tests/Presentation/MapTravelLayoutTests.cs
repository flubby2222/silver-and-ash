using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The teleporters on the map page (issue #980): where they stand, the button under the map and the line instead of it.</summary>
public class MapTravelLayoutTests
{
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly MapTravelLayout Layout = new(Font.Width, Font.CapHeight);

    private static readonly MenuLayout Menus = MenuLayout.For(
        Font, new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));

    // The two teleporters stand at the far left and the far right of a long hall, so one name has no room to the right.
    private static readonly IReadOnlyList<Teleporter> Two = new GameWorld(
        LevelParser.Parse("#########\n#.P.....#\n#.......#\n#########"),
        1,
        Balance.Default,
        teleporters: [new(1, 1, 0, TeleporterSite.Start), new(7, 2, 0, TeleporterSite.BossGate)]).Teleporters;

    private static List<TravelChoice> Choices(params TravelState[] states) =>
        states.Select((state, i) => new TravelChoice(Two[i], state)).ToList();

    public static TheoryData<int, int> Windows => new() { { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 1024, 768 } };

    public static TheoryData<MapTravelBlock, string> Reasons => new()
    {
        { MapTravelBlock.SealedRoom, "No travel: the room is sealed" },
        { MapTravelBlock.Hunted, "No travel: an enemy is after you" },
    };

    // The page of a window with the whole hall fitted into its map area, as MapView does it.
    private static (MenuCanvas Canvas, MenuRect Area, MapTravelPage Page) PageOf(
        int windowWidth, int windowHeight, IReadOnlyList<TravelChoice> choices, MapTravelBlock block, int? selected)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var area = Menus.Map(canvas).MapArea;
        var cells = choices.Select(choice => (choice.Teleporter.Plan.X, choice.Teleporter.Plan.Z)).ToList();
        var map = MapTravelLayout.Fit(
            cells, canvas.Screen.X + (area.X * canvas.Scale), canvas.ToWindowY(area.Y), area.Width * canvas.Scale, area.Height * canvas.Scale);
        return (canvas, area, Layout.Page(canvas, area, map, choices, block, selected));
    }

    [Fact]
    public void The_fit_keeps_a_margin_of_one_cell_in_the_middle_of_the_area()
    {
        var map = MapTravelLayout.Fit([(2, 3), (5, 4)], 100f, 50f, 600f, 200f);

        // Cells 1..6 x 2..5 with the margin: six by four cells of the largest size, centred.
        Assert.Equal(MapTravelLayout.MaxCellPixels, map.Size);
        Assert.Equal(new Vector2(100f + ((600f - (6 * 28f)) / 2f), 50f + ((200f - (4 * 28f)) / 2f)), map.ToCanvas(1, 2));
    }

    [Fact]
    public void A_wide_level_shrinks_to_the_area()
    {
        var map = MapTravelLayout.Fit([(0, 0), (97, 0)], 0f, 0f, 500f, 400f);

        Assert.Equal(5f, map.Size);
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_button_stands_under_the_map_inside_the_canvas(int windowWidth, int windowHeight)
    {
        var (canvas, area, page) = PageOf(windowWidth, windowHeight, Choices(TravelState.Ready, TravelState.Ready), MapTravelBlock.None, null);

        var button = Assert.NotNull(page.Button);
        Assert.True(button.Y >= area.Bottom, $"button {button} over the map {area}");
        Assert.True(button.Bottom <= canvas.Height && button.X >= 0 && button.Right <= canvas.Width, $"button {button} outside");
        var text = Assert.Single(page.Frame.Texts);
        Assert.Equal("Travel to Start Hall [Enter]", text.Text);
        Assert.InRange(text.X, button.X, button.Right);
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void Every_mark_and_name_stays_inside_the_map_area(int windowWidth, int windowHeight)
    {
        var (_, area, page) = PageOf(windowWidth, windowHeight, Choices(TravelState.Ready, TravelState.Ready), MapTravelBlock.None, null);

        Assert.Equal(2, page.Spots.Count);
        Assert.All(page.Spots, spot =>
        {
            Assert.True(area.Contains(spot.Centre), $"mark {spot.Centre} outside {area}");
            Assert.InRange(spot.Name.X, area.X, area.Right - Font.Width(spot.Name.Text, 1));
        });
    }

    [Fact]
    public void A_name_without_room_to_the_right_stands_left_of_its_mark()
    {
        var canvas = MenuCanvas.For(854, 480);
        var area = new MenuRect(0, 0, 200, 100);
        var map = new TravelMap(0f, 0f, 25f, 0, 0);

        var page = Layout.Page(canvas, area, map, Choices(TravelState.Ready, TravelState.Ready), MapTravelBlock.None, null);

        Assert.True(page.Spots[0].Name.X > page.Spots[0].Centre.X);
        Assert.True(page.Spots[1].Name.X < page.Spots[1].Centre.X);
    }

    [Fact]
    public void The_button_names_the_chosen_destination()
    {
        var (_, _, page) = PageOf(854, 480, Choices(TravelState.Ready, TravelState.Ready), MapTravelBlock.None, 1);

        Assert.Equal("Travel to Boss Gate [Enter]", Assert.Single(page.Frame.Texts).Text);
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    public void Without_travel_a_line_says_why_and_there_is_no_button(MapTravelBlock block, string line)
    {
        var (_, area, page) = PageOf(854, 480, Choices(TravelState.Ready, TravelState.Ready), block, 1);

        Assert.Null(page.Button);
        var text = Assert.Single(page.Frame.Texts);
        Assert.Equal(line, text.Text);
        Assert.True(text.Top >= area.Bottom);
        Assert.Null(MapTravelLayout.Selection(Choices(TravelState.Ready), block, 0));
    }

    [Fact]
    public void Every_block_has_its_line_or_deliberately_none()
    {
        foreach (var block in Enum.GetValues<MapTravelBlock>())
        {
            var line = MapTravelLayout.BlockText(block);

            Assert.Equal(block is MapTravelBlock.None or MapTravelBlock.Dead or MapTravelBlock.NoDestination, line is null);
        }
    }

    [Fact]
    public void Without_a_destination_nothing_stands_under_the_map()
    {
        var (_, _, page) = PageOf(854, 480, Choices(TravelState.Here, TravelState.Sealed), MapTravelBlock.NoDestination, null);

        Assert.Null(page.Button);
        Assert.Empty(page.Frame.Texts);
        Assert.Empty(page.Frame.Cursors);
        Assert.Equal(2, page.Spots.Count);
    }

    [Fact]
    public void The_first_free_destination_is_chosen_until_the_player_chooses()
    {
        var choices = Choices(TravelState.Here, TravelState.Ready);

        Assert.Equal(1, MapTravelLayout.Selection(choices, MapTravelBlock.None, null));
        Assert.Equal(1, MapTravelLayout.Selection(choices, MapTravelBlock.None, 0));
    }

    [Fact]
    public void A_point_on_a_mark_finds_its_teleporter()
    {
        var (_, _, page) = PageOf(854, 480, Choices(TravelState.Ready, TravelState.Ready), MapTravelBlock.None, null);

        Assert.Equal(1, MapTravelLayout.SpotAt(page, page.Spots[1].Centre + new Vector2(3, -3)));
        Assert.Null(MapTravelLayout.SpotAt(page, page.Spots[1].Centre + new Vector2(0, 3 * TravelLayout.MarkReach)));
    }
}
