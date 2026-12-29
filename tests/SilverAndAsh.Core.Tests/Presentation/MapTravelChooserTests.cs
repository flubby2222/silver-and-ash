using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The choice on the map page (issue #980): keys, D-pad, clicks and double-clicks, and when the journey starts.</summary>
public class MapTravelChooserTests
{
    private const float Delay = 0.25f;

    private const float Frame = 1f / 60f;

    private static readonly IReadOnlyList<Teleporter> Three = new GameWorld(
        LevelParser.Parse("#########\n#.P.....#\n#.......#\n#########"),
        1,
        Balance.Default,
        teleporters: [new(1, 1, 0, TeleporterSite.Start), new(4, 2, 0, TeleporterSite.BossGate), new(7, 1, 0, TeleporterSite.Start)]).Teleporters;

    // Where the page below has its marks and its button.
    private static readonly Vector2[] Marks = [new(100, 100), new(200, 100), new(300, 100)];

    private static readonly Vector2 Button = new(200, 210);

    private static readonly Vector2 Elsewhere = new(500, 400);

    private static readonly MapTravelPage Page = new(
        new MenuPicture([], [], [], [], [], []),
        new MenuRect(150, 200, 100, 20),
        Three.Select((teleporter, i) => new TravelSpot(
            new TravelChoice(teleporter, TravelState.Ready),
            Marks[i],
            new MenuRect(Marks[i].X - 9, Marks[i].Y - 9, 18, 18),
            new MenuText(string.Empty, 0, 0, 1, MenuTextColor.Second))).ToList());

    private static readonly IReadOnlyList<TravelChoice> Free = Choices(TravelState.Ready, TravelState.Ready, TravelState.Ready);

    public static TheoryData<MapTravelBlock> Blocks => new()
    {
        MapTravelBlock.Dead, MapTravelBlock.NoDestination, MapTravelBlock.SealedRoom, MapTravelBlock.Hunted,
    };

    private static List<TravelChoice> Choices(params TravelState[] states) =>
        states.Select((state, i) => new TravelChoice(Three[i], state)).ToList();

    // A chooser whose map has been open long enough for clicks to count.
    private static MapTravelChooser Opened(IReadOnlyList<TravelChoice>? choices = null)
    {
        var chooser = new MapTravelChooser(Delay);
        chooser.Update(choices ?? Free, MapTravelBlock.None, default, null, Delay);
        return chooser;
    }

    private static int? Press(MapTravelChooser chooser, int step = 0, bool confirm = false, IReadOnlyList<TravelChoice>? choices = null) =>
        chooser.Update(choices ?? Free, MapTravelBlock.None, new MapTravelControls(step, confirm, null), null, Frame);

    private static int? Click(
        MapTravelChooser chooser, Vector2 point, float after = Frame, IReadOnlyList<TravelChoice>? choices = null) =>
        chooser.Update(choices ?? Free, MapTravelBlock.None, new MapTravelControls(0, false, point), Page, after);

    [Fact]
    public void Opening_the_map_chooses_the_first_free_destination_and_travels_nowhere()
    {
        var chooser = new MapTravelChooser(Delay);

        var travel = Press(chooser, choices: Choices(TravelState.Here, TravelState.Ready, TravelState.Ready));

        Assert.Null(travel);
        Assert.Equal(1, chooser.Selected);
    }

    [Theory]
    [InlineData(+1, 2)]
    [InlineData(-1, 2)]
    public void A_step_goes_round_the_free_destinations_without_travelling(int step, int expected)
    {
        var choices = Choices(TravelState.Ready, TravelState.Here, TravelState.Ready);
        var chooser = Opened(choices);

        var travel = Press(chooser, step, choices: choices);

        Assert.Null(travel);
        Assert.Equal(expected, chooser.Selected);
    }

    [Fact]
    public void Confirm_travels_to_the_chosen_destination()
    {
        var chooser = Opened();
        Press(chooser, +1);

        Assert.Equal(1, Press(chooser, confirm: true));
    }

    [Fact]
    public void One_click_on_a_mark_chooses_it_only()
    {
        var chooser = Opened();

        Assert.Null(Click(chooser, Marks[2]));
        Assert.Equal(2, chooser.Selected);
    }

    [Theory]
    [InlineData(0.3f, 2)]
    [InlineData(0.5f, null)]
    public void A_second_click_on_the_mark_travels_only_soon_after(float pause, int? expected)
    {
        var chooser = Opened();
        Click(chooser, Marks[2]);

        Assert.Equal(expected, Click(chooser, Marks[2], pause));
    }

    [Fact]
    public void Clicks_on_two_different_marks_are_no_double_click()
    {
        var chooser = Opened();
        Click(chooser, Marks[1]);

        Assert.Null(Click(chooser, Marks[2]));
        Assert.Equal(2, chooser.Selected);
    }

    [Fact]
    public void A_click_on_the_button_travels()
    {
        var chooser = Opened();
        Click(chooser, Marks[1]);

        Assert.Equal(1, Click(chooser, Button, after: 1f));
    }

    [Fact]
    public void A_click_elsewhere_does_nothing()
    {
        var chooser = Opened();

        Assert.Null(Click(chooser, Elsewhere));
        Assert.Equal(0, chooser.Selected);
    }

    [Fact]
    public void A_click_right_after_opening_is_ignored()
    {
        var chooser = new MapTravelChooser(Delay);

        Assert.Null(Click(chooser, Button));
    }

    [Fact]
    public void A_teleporter_underfoot_or_sealed_is_neither_chosen_nor_travelled_to()
    {
        var choices = Choices(TravelState.Here, TravelState.Ready, TravelState.Sealed);
        var chooser = Opened(choices);

        foreach (var mark in new[] { Marks[0], Marks[0], Marks[2], Marks[2] })
        {
            Assert.Null(Click(chooser, mark, choices: choices));
            Assert.Equal(1, chooser.Selected);
        }
    }

    [Theory]
    [MemberData(nameof(Blocks))]
    public void While_travel_is_blocked_nothing_is_chosen_and_no_input_travels(MapTravelBlock block)
    {
        var chooser = Opened();
        var inputs = new MapTravelControls[]
        {
            new(0, true, null), new(1, true, null), new(0, false, Button), new(0, false, Marks[1]), new(0, false, Marks[1]),
        };

        foreach (var input in inputs)
        {
            Assert.Null(chooser.Update(Free, block, input, Page, Frame));
            Assert.Null(chooser.Selected);
        }
    }

    [Fact]
    public void Closing_the_map_forgets_the_choice_and_the_last_click()
    {
        var chooser = Opened();
        Click(chooser, Marks[2]);

        chooser.Close();

        Assert.Null(chooser.Selected);
        chooser.Update(Free, MapTravelBlock.None, default, null, Delay);
        Assert.Equal(0, chooser.Selected);
        Assert.Null(Click(chooser, Marks[2]));
    }
}
