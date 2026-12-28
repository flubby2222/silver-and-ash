using System.Numerics;
using SilverAndAsh.Core.Course;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1606: the names of the teleporters in the travel window and on the map page never lie on each other, on a
/// mark, on the legend or beyond the map, and each stands nearer to its own mark than to any other. Checked over the
/// levels the game generates for 1000 seeds (and the test course), in the two window sizes of the issue, with the
/// layouts the game draws.
/// </summary>
public class TeleporterNamesTests
{
    private const int Seeds = 1000;

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly LevelZero Catacombs = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    // Generating is the slow part: once for both pages.
    private static readonly Lazy<(string Level, GameWorld World)[]> Worlds = new(() =>
        Enumerable.Range(0, Seeds)
            .Select(seed => ($"seed {seed}", Catacombs.NewRun(seed, Balance.Default)))
            .Append(("test course", Course()))
            .ToArray());

    public static TheoryData<int, int> Sizes => new() { { 854, 480 }, { 1920, 1080 } };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void In_the_travel_window_no_name_covers_another_a_mark_the_legend_or_the_edge(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var layout = new TravelLayout(Font.Width, Font.CapHeight);
        var faults = new List<string>();
        foreach (var (level, world) in Worlds.Value)
        {
            foreach (var (shown, cells) in Discoveries(world))
            {
                foreach (var here in Heres(world))
                {
                    var choices = Choices(world, here);
                    var page = layout.Page(canvas, choices, TravelCursor.First(choices), cells);
                    var others = page.Frame.Texts
                        .Where(text => text.Top + (Font.LineHeight * text.Scale) > page.MapArea.Y)
                        .Select(TextBox)
                        .Append(page.Detail)
                        .Append(page.Button)
                        .Concat(page.Legend.Select(entry => Around(entry.Centre, 10f)))
                        .ToList();
                    Check(faults, $"{level}, {shown}, at {here?.ToString() ?? "none"}", page.Spots, page.MapArea, others);
                }
            }
        }

        AssertNone(faults);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void On_the_map_page_no_name_covers_another_a_mark_the_button_or_the_edge(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var menus = new MenuLayout(Font.Width, Font.CapHeight, MenuLayout.SheetMargin);
        var layout = new MapTravelLayout(Font.Width, Font.CapHeight);
        var mapArea = menus.Map(canvas).MapArea;
        var faults = new List<string>();
        foreach (var (level, world) in Worlds.Value)
        {
            foreach (var (shown, cells) in Discoveries(world))
            {
                var map = MapTravelLayout.MapOf(canvas, mapArea, cells);
                foreach (var here in Heres(world))
                {
                    var choices = Choices(world, here);
                    var page = layout.Page(canvas, mapArea, map, choices, MapTravelBlock.None, TravelCursor.First(choices));
                    var others = page.Frame.Texts.Select(TextBox).ToList();
                    if (page.Button is { } button)
                    {
                        others.Add(button);
                    }

                    Check(faults, $"{level}, {shown}, at {here?.ToString() ?? "none"}", page.Spots, mapArea, others);
                }
            }
        }

        AssertNone(faults);
    }

    // The search's own cases, with marks made up for them: names 30 and 20 wide, capitals 7 high.
    [Fact]
    public void A_name_stands_right_of_its_mark_and_left_of_it_at_the_right_edge()
    {
        var places = TeleporterNames.Place([Mark(40f, 50f, 30), Mark(185f, 50f, 30)], new MenuRect(0f, 0f, 200f, 100f), 7);

        Assert.True(places[0].X > 40f, $"{places[0]}");
        Assert.True(places[1].X + 30 < 185f, $"{places[1]}");
    }

    [Fact]
    public void Where_two_marks_leave_no_place_of_their_own_a_third_name_still_keeps_clear()
    {
        // Two marks on the same spot: neither name can be nearer to its own. The third would stand left of its mark,
        // onto their names, and goes elsewhere.
        var places = TeleporterNames.Place(
            [Mark(50f, 50f, 30), Mark(50f, 50f, 30), Mark(104f, 50f, 20)], new MenuRect(0f, 0f, 130f, 100f), 7);

        var third = new MenuRect(places[2].X, places[2].Y, 20f, 10f);
        Assert.All(places.Take(2), place => Assert.False(Overlap(third, new MenuRect(place.X, place.Y, 30f, 10f)), $"{third} on {place}"));
        Assert.InRange(third.X, 0f, 110f);
        Assert.InRange(third.Y, 0f, 90f);
    }

    [Fact]
    public void In_an_area_with_no_place_beside_the_mark_the_name_is_pushed_into_it()
    {
        var place = Assert.Single(TeleporterNames.Place([Mark(20f, 10f, 30)], new MenuRect(0f, 0f, 40f, 20f), 7));

        Assert.InRange(place.X, 0f, 10f);
        Assert.InRange(place.Y, 0f, 10f);
    }

    // Two marks 36 apart in one row, the right one 32 from the edge (seed 700 with the props of issue #1443): its name fits
    // neither beside the mark nor centred under it, only slid along the edge.
    [Fact]
    public void A_name_cut_off_by_the_edge_is_slid_along_it()
    {
        TeleporterNameRequest[] marks = [Mark(132f, 50f, 53), Mark(168f, 50f, 60)];

        var places = TeleporterNames.Place(marks, new MenuRect(0f, 0f, 200f, 100f), 7, out var allClear);

        Assert.True(allClear);
        Assert.Equal(140f, places[1].X);
    }

    // The travel map of that level: in the middle of its area there is no place for both names, at its left edge there is.
    [Fact]
    public void The_travel_map_moves_aside_where_only_then_every_name_finds_a_place()
    {
        var canvas = MenuCanvas.For(854, 480);
        var layout = new TravelLayout(Font.Width, Font.CapHeight);
        List<(int X, int Z)> rooms = [(0, 0), (85, 11)];

        var close = layout.Page(canvas, At((74, 6), (83, 6)), null, rooms);
        var apart = layout.Page(canvas, At((20, 6), (60, 6)), null, rooms);

        Assert.Equal(close.MapArea.X, close.Map.Left);
        Assert.Equal(TravelLayout.Fit(rooms, apart.MapArea), apart.Map);
        var faults = new List<string>();
        Check(faults, "close, both ready", close.Spots, close.MapArea, []);
        AssertNone(faults);
    }

    private static List<TravelChoice> At((int X, int Z) start, (int X, int Z) midway)
    {
        var hall = LevelParser.Parse("P" + new string('.', 85) + string.Concat(Enumerable.Repeat("\n" + new string('.', 86), 11)));
        return
        [
            new(new Teleporter(0, new TeleporterPlan(start.X, start.Z, 0, TeleporterSite.Start), hall), TravelState.Ready),
            new(new Teleporter(1, new TeleporterPlan(midway.X, midway.Z, 0, TeleporterSite.Midway), hall), TravelState.Ready),
        ];
    }

    private static TeleporterNameRequest Mark(float x, float y, int width) => new(new Vector2(x, y), width, Arrow: false);

    private static GameWorld Course()
    {
        var built = TestCourse.Build(1, Balance.Default).Generated;
        return new GameWorld(
            built.Level, 1, Balance.Default, built.Doors, built.Rooms, built.Chests, built.Well, built.Teleporters);
    }

    // What a player may have found: every room, or no more than the rooms with a teleporter (the map is larger then).
    private static IEnumerable<(string Shown, List<(int X, int Z)> Cells)> Discoveries(GameWorld world)
    {
        var places = world.Teleporters.Select(teleporter => (teleporter.Plan.X, teleporter.Plan.Z)).ToList();
        var all = world.Rooms.SelectMany(room => room.Cells).ToList();
        yield return ("all rooms", [.. all, .. places]);
        yield return ("teleporter rooms", [.. world.Rooms.Where(room => places.Any(room.Cells.Contains)).SelectMany(room => room.Cells), .. places]);
    }

    // The player stands on none of the teleporters, or on each of them in turn (the arrowhead over its mark).
    private static IEnumerable<int?> Heres(GameWorld world) =>
        world.Teleporters.Select(teleporter => (int?)teleporter.Id).Prepend(null);

    private static List<TravelChoice> Choices(GameWorld world, int? here) =>
        world.Teleporters
            .Select(teleporter => new TravelChoice(teleporter, teleporter.Id == here ? TravelState.Here : TravelState.Ready))
            .ToList();

    private static void Check(
        List<string> faults, string where, IReadOnlyList<TravelSpot> spots, MenuRect mapArea, IReadOnlyList<MenuRect> others)
    {
        for (var i = 0; i < spots.Count; i++)
        {
            var spot = spots[i];
            var box = TextBox(spot.Name);
            var name = $"{where}: '{spot.Name.Text}'";
            if (box.X < mapArea.X || box.Y < mapArea.Y || box.Right > mapArea.Right || box.Bottom > mapArea.Bottom)
            {
                faults.Add($"{name} leaves the map");
            }

            if (others.Any(other => Overlap(box, other)))
            {
                faults.Add($"{name} covers the legend or the button");
            }

            for (var j = 0; j < spots.Count; j++)
            {
                if (j > i && Overlap(box, TextBox(spots[j].Name)))
                {
                    faults.Add($"{name} covers '{spots[j].Name.Text}'");
                }

                if (MarkBoxes(spots[j]).Any(mark => Overlap(box, mark)))
                {
                    faults.Add($"{name} covers the mark of '{spots[j].Name.Text}'");
                }

                if (j != i && Distance(spot.Centre, box) >= Distance(spots[j].Centre, box))
                {
                    faults.Add($"{name} is as near to the mark of '{spots[j].Name.Text}' as to its own");
                }
            }
        }
    }

    // The mark as TravelWindow draws it: the diamond in its gold corners, 10 around the middle, and the arrowhead 9 to 16
    // above the one the player stands on.
    private static IEnumerable<MenuRect> MarkBoxes(TravelSpot spot)
    {
        yield return Around(spot.Centre, 10f);
        if (spot.Choice.State == TravelState.Here)
        {
            yield return new MenuRect(spot.Centre.X - 5f, spot.Centre.Y - 16f, 10f, 7f);
        }
    }

    // The room a text takes, with its descenders and its shadow one pixel down and right.
    private static MenuRect TextBox(MenuText text) => new(
        text.X, text.Top, (Font.Width(text.Text, text.Scale)) + 1, (Font.LineHeight * text.Scale) + 1);

    private static MenuRect Around(Vector2 centre, float reach) => new(centre.X - reach, centre.Y - reach, 2 * reach, 2 * reach);

    private static bool Overlap(MenuRect a, MenuRect b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static float Distance(Vector2 point, MenuRect box) => Vector2.Distance(
        point, Vector2.Clamp(point, new Vector2(box.X, box.Y), new Vector2(box.Right, box.Bottom)));

    private static void AssertNone(List<string> faults)
    {
        var levels = faults.Select(fault => fault[..fault.IndexOf(',')]).Distinct().Count();
        Assert.True(faults.Count == 0, $"{faults.Count} faults in {levels} levels, the first:\n{string.Join('\n', faults.Take(12))}");
    }
}
