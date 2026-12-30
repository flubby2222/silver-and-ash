using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

// Issue #1808: the mirrors of a teleporter pass from one picture to the next instead of jumping.
public class TeleporterOpeningsTests
{
    private const int Clear = TeleporterOpenings.Clear;
    private const int Open = TeleporterOpenings.Open;

    [Theory]
    [InlineData(TeleporterState.Dormant)]
    [InlineData(TeleporterState.Active)]
    [InlineData(TeleporterState.InUse)]
    public void The_first_look_at_a_teleporter_shows_its_state_at_once(TeleporterState state)
    {
        var openings = new TeleporterOpenings();

        openings.Observe(0, state, 500);

        Assert.Equal(TeleporterOpenings.StageFor(state), openings.StageOf(0, 500));
    }

    [Fact]
    public void A_change_of_state_is_followed_one_stage_a_tick_in_about_half_a_second()
    {
        var openings = new TeleporterOpenings();
        openings.Observe(0, TeleporterState.Active, 0);

        openings.Observe(0, TeleporterState.InUse, 100);
        var shown = Enumerable.Range(100, 40).Select(tick => openings.StageOf(0, tick)).ToList();

        Assert.Equal(Enumerable.Range(0, 40).Select(tick => Math.Min(Clear + tick, Open)), shown);
        Assert.InRange(TeleporterOpenings.OpenTicks / (float)SimulationClock.TicksPerSecond, 0.4f, 0.6f);
    }

    [Fact]
    public void An_interrupted_change_turns_round_from_the_stage_reached()
    {
        var openings = new TeleporterOpenings();
        openings.Observe(0, TeleporterState.Active, 0);
        openings.Observe(0, TeleporterState.InUse, 100);

        openings.Observe(0, TeleporterState.Active, 110);
        Assert.Equal(Clear + 10, openings.StageOf(0, 110));
        Assert.Equal(Clear + 7, openings.StageOf(0, 113));

        openings.Observe(0, TeleporterState.InUse, 113);
        Assert.Equal(Clear + 9, openings.StageOf(0, 115));
    }

    [Fact]
    public void Looking_again_at_the_same_state_does_not_start_over_and_every_teleporter_has_its_own_course()
    {
        var openings = new TeleporterOpenings();
        openings.Observe(0, TeleporterState.Active, 0);
        openings.Observe(1, TeleporterState.Active, 0);

        for (var tick = 100; tick < 112; tick++)
        {
            openings.Observe(0, TeleporterState.InUse, tick);
            openings.Observe(1, TeleporterState.Active, tick);
        }

        Assert.Equal(Clear + 11, openings.StageOf(0, 111));
        Assert.Equal(Clear, openings.StageOf(1, 111));
    }

    [Fact]
    public void A_first_find_clears_the_silver_and_then_opens_the_way()
    {
        var openings = new TeleporterOpenings();
        openings.Observe(0, TeleporterState.Dormant, 0);

        openings.Observe(0, TeleporterState.InUse, 10);

        Assert.Equal(Clear, openings.StageOf(0, 10 + TeleporterOpenings.WakeTicks));
        Assert.Equal(Open, openings.StageOf(0, 10 + Open));
    }

    // The clip's own walk, tick by tick: on the plate, off it, and on and off again before the way is open.
    [Fact]
    public void Walking_on_and_off_the_plate_never_moves_the_picture_more_than_one_stage_a_tick()
    {
        var scene = MotionScenes.Find("teleporter-way")!;
        var setup = scene.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var openings = new TeleporterOpenings();
        var stages = new List<int>();
        var states = new List<TeleporterState>();

        setup.Film(scene.FrameEvery, _ =>
        {
            var state = setup.World.StateOf(setup.World.Teleporters[0]);
            openings.Observe(0, state, setup.World.Ticks);
            states.Add(state);
            stages.Add(openings.StageOf(0, setup.World.Ticks));
        });

        Assert.All(stages.Zip(stages.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, -1, 1));
        var changes = states.Where((state, i) => i == 0 || state != states[i - 1]).ToArray();
        Assert.Equal(
            [TeleporterState.Active, TeleporterState.InUse, TeleporterState.Active, TeleporterState.InUse, TeleporterState.Active], changes);

        // The first visit opens the way fully and closes it again; the second one is left before it is open.
        var secondVisit = states.FindIndex(150, state => state == TeleporterState.InUse);
        Assert.Contains(Open, stages.Take(secondVisit));
        Assert.InRange(stages.Skip(secondVisit).Max(), Clear + 2, Open - 2);
        Assert.Equal(Clear, stages[^1]);
    }
}
