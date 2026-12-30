using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

// Issue #1808: the mirror pane over the picture of a player who travels between teleporters.
public class TravelPaneTests
{
    private const int Width = 854;
    private const int Height = 480;

    private static PlayerTeleported Travel(int playerId) => new(playerId, 0, 1, Vector3.Zero, Vector3.One);

    [Fact]
    public void Only_the_travel_of_its_own_player_starts_the_pane_and_it_lasts_three_quarters_of_a_second()
    {
        var pane = new TravelPane(playerId: 1);
        pane.OnEvent(Travel(2), 100);
        Assert.Null(pane.AgeAt(100));

        pane.OnEvent(Travel(1), 200);

        Assert.Null(pane.AgeAt(199));
        Assert.Equal(0, pane.AgeAt(200));
        Assert.Equal(TravelPane.Duration - 1, pane.AgeAt(200 + TravelPane.Duration - 1));
        Assert.Null(pane.AgeAt(200 + TravelPane.Duration));
        Assert.Equal(0.75f, TravelPane.Duration / (float)SimulationClock.TicksPerSecond);
    }

    [Fact]
    public void A_second_travel_starts_the_pane_again()
    {
        var pane = new TravelPane(playerId: 0);
        pane.OnEvent(Travel(0), 10);

        pane.OnEvent(Travel(0), 30);

        Assert.Equal(5, pane.AgeAt(35));
    }

    [Fact]
    public void The_destination_stays_hidden_until_the_second_edge_and_is_whole_at_the_end()
    {
        var firstSeen = Enumerable.Range(0, TravelPane.Duration).First(age => TravelPane.SecondEdge(age, Width) is not null);
        Assert.Equal(TravelPane.SweepTicks + TravelPane.HoldTicks, firstSeen);

        // Both edges only move to the right.
        var first = Enumerable.Range(0, TravelPane.Duration).Select(age => TravelPane.FirstEdge(age, Width)).ToList();
        var second = Enumerable.Range(firstSeen, TravelPane.Duration - firstSeen).Select(age => TravelPane.SecondEdge(age, Width)!.Value).ToList();
        Assert.Equal(first.Order(), first);
        Assert.Equal(second.Order(), second);

        // At the last picture every pixel lies behind the second edge (assets/shaders/travel_pane.fs: more than 6 left of it).
        var end = second[^1];
        Assert.All(new[] { 0, Height - 1 }, y =>
            Assert.True(Width - 1 - (end + (TravelPane.Slant * (y - (Height / 2f)))) < -6f, $"row {y}: edge at {end}"));
    }

    // With the events of the clip's own travel, tick by tick.
    [Fact]
    public void A_travel_in_the_game_starts_the_pane_in_its_tick_and_it_is_gone_three_quarters_of_a_second_later()
    {
        var scene = MotionScenes.Find("teleporter-travel")!;
        var setup = scene.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var world = setup.World;
        var pane = new TravelPane(world.Player.Id);
        var ages = new List<int?>();
        var travelled = 0L;

        setup.Film(scene.FrameEvery, _ => ages.Add(pane.AgeAt(world.Ticks)), afterTick: () =>
        {
            foreach (var gameEvent in world.Events)
            {
                pane.OnEvent(gameEvent, world.Ticks);
                travelled = gameEvent is PlayerTeleported ? world.Ticks : travelled;
            }
        });

        Assert.NotEqual(0, travelled);
        Assert.Equal(Enumerable.Range(0, TravelPane.Duration).Cast<int?>(), ages.Where(age => age is not null));
    }
}
