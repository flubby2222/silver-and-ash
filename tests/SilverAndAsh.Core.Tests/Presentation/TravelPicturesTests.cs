using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

// Issue #1808: which kept picture of the world the mirror pane of a travel shows.
public class TravelPicturesTests
{
    [Fact]
    public void The_place_left_is_the_picture_taken_last_before_the_travel()
    {
        var pictures = new TravelPictures();
        var taken = new string[2];
        void Frame(long? travel, string world) => taken[pictures.Next(travel)] = world;

        Frame(null, "hall 1");
        Assert.Null(pictures.Left);
        Frame(null, "hall 2");

        Frame(10, "gate 1");
        Frame(10, "gate 2");
        Assert.Equal("hall 2", taken[pictures.Left!.Value]);

        // A second travel while the pane still passes: from the gate, not from the hall again.
        Frame(30, "midway 1");
        Assert.Equal("gate 2", taken[pictures.Left!.Value]);
        Frame(30, "midway 2");
        Assert.Equal("gate 2", taken[pictures.Left!.Value]);
    }

    [Fact]
    public void Pictures_made_anew_show_no_place_left_until_the_next_travel()
    {
        var pictures = new TravelPictures();
        pictures.Next(null);
        pictures.Next(10);

        pictures.Forget();
        pictures.Next(10);
        Assert.Null(pictures.Left);

        var last = pictures.Next(10);
        pictures.Next(50);
        Assert.Equal(last, pictures.Left);
    }

    // The clip's own two travels, tick by tick, taken the way WorldPainter takes them: a picture is where the player stood.
    [Fact]
    public void A_second_travel_in_the_game_leaves_from_the_place_just_reached()
    {
        var scene = MotionScenes.Find("teleporter-travel-again")!;
        var setup = scene.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var world = setup.World;
        var pane = new TravelPane(world.Player.Id);
        var pictures = new TravelPictures();
        var taken = new Vector3[2];
        var places = new List<Vector3>();
        var travels = new List<(long Start, Vector3 Shown)>();

        setup.Film(
            scene.FrameEvery,
            _ =>
            {
                taken[pictures.Next(pane.Start)] = world.Player.Position;
                if (places.Count == 0 || places[^1] != world.Player.Position)
                {
                    places.Add(world.Player.Position);
                }

                if (pane.Start is { } start && (travels.Count == 0 || travels[^1].Start != start))
                {
                    travels.Add((start, taken[pictures.Left!.Value]));
                }
            },
            afterTick: () =>
            {
                foreach (var gameEvent in world.Events)
                {
                    pane.OnEvent(gameEvent, world.Ticks);
                }
            });

        Assert.Equal(3, places.Count);
        Assert.Equal(2, travels.Count);
        Assert.InRange(travels[1].Start - travels[0].Start, 1, TravelPane.Duration - 1);
        Assert.Equal(places[0], travels[0].Shown);
        Assert.Equal(places[1], travels[1].Shown);
    }

    // The window itself cannot be tested: that the game feeds and draws the pane and lets the mirrors be watched is
    // checked on the source (as in HitReactionTests).
    [Theory]
    [InlineData("RunEvents.cs", "session.TravelPane.OnEvent(gameEvent, session.GameWorld.Ticks);")]
    [InlineData("WorldPainter.cs", "var travelling = DrawTravelPane(camera);")]
    [InlineData("WorldPainter.cs", "travelPaneView.Keep(picture, session.TravelPane.Start);")]
    [InlineData("WorldPainter.cs", "var drawn = travelPaneView.Draw(age, picture);")]
    [InlineData("Rendering/TeleporterView.cs", "openings.Observe(teleporter.Id, state, world.Ticks);")]
    public void The_game_uses_the_transitions(string file, string call)
    {
        var source = File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), file));

        Assert.Contains(call, source, StringComparison.Ordinal);
    }
}
