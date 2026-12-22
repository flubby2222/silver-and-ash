using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// The swinging coat (issue #1135), driven tick by tick through the showroom's loop as the game draws it: standing,
/// a quarter turn, walking, stopping, turning round.
/// </summary>
public class CoatSwayTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    private const int Hem = CoatRig.Links;

    // The ticks where the parts of the loop end (Balance.Default: walks of 24 ticks).
    private static readonly long TurnedRight = ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks;
    private static readonly long WalkedOff = TurnedRight + WalkTicks;
    private static readonly long TurnedRound = WalkedOff + ShowroomHunterCycle.PauseTicks + ShowroomHunterCycle.TurnTicks;

    private static long WalkTicks =>
        (ShowroomHunterCycle.Length(HunterCoat.Player) - ShowroomHunterCycle.StandTicks - (3 * ShowroomHunterCycle.TurnTicks) - (2 * ShowroomHunterCycle.PauseTicks)) / 2;

    [Fact]
    public void A_standing_hunter_keeps_the_coat_still_as_it_hangs()
    {
        var sway = coat.AtLoopStart();
        var hanging = coat.CornersOf(sway);

        for (var t = 1; t <= ShowroomHunterCycle.StandTicks; t++)
        {
            HunterCoat.Run(sway, t - 1, t);
            Assert.True(sway.AtRest, $"tick {t}");
        }

        Assert.Equal(hanging, coat.CornersOf(sway));
        Assert.Equal(coat.Rig.Hanging.Select(c => c.ToVector3()), hanging);
    }

    [Fact]
    public void The_hanging_coat_stays_clear_of_the_legs_where_the_model_does_too()
    {
        Assert.Equal(0, coat.LegCuts(coat.Rig.Corners.Select(c => c.ToVector3()).ToArray()));
        Assert.Equal(0, coat.LegCuts(coat.CornersOf(coat.AtLoopStart())));
    }

    [Fact]
    public void Walking_drags_the_hem_behind_the_hunter()
    {
        var sway = coat.AtLoopStart();
        HunterCoat.Run(sway, 0, TurnedRight + (WalkTicks / 2));

        // After the quarter turn the hunter walks ahead, along its own +z: the hem hangs back, towards -z.
        var lag = HemShifts(sway).Average(shift => shift.Z);

        Assert.False(sway.AtRest);
        Assert.True(lag < -0.03, $"the hem moved {lag:F4} m along the walk");
    }

    [Fact]
    public void Turning_round_swings_the_hem_out()
    {
        var sway = coat.AtLoopStart();
        HunterCoat.Run(sway, 0, TurnedRound - ShowroomHunterCycle.TurnTicks);
        var before = HemShifts(sway).Max(shift => shift.Length);
        var widest = 0.0;
        for (var t = TurnedRound - ShowroomHunterCycle.TurnTicks + 1; t <= TurnedRound; t++)
        {
            HunterCoat.Run(sway, t - 1, t);
            widest = Math.Max(widest, HemShifts(sway).Max(shift => shift.Length));
        }

        Assert.True(widest > 0.15, $"the hem swung out {widest:F4} m");
        Assert.True(widest > 3 * before, $"before the turn {before:F4} m, during it {widest:F4} m");
    }

    [Fact]
    public void After_a_whole_loop_the_coat_comes_to_rest_again()
    {
        var sway = coat.AtLoopStart();
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        HunterCoat.Run(sway, 0, length + ShowroomHunterCycle.StandTicks);

        var left = HemShifts(sway).Max(shift => shift.Length);
        Assert.True(left < 0.02, $"after standing {ShowroomHunterCycle.StandTicks} ticks the hem is still {left:F4} m off");

        // Standing on (the loop would walk off again): the coat hangs still again, as the model shows it.
        var standing = ShowroomHunterCycle.Pose(length, HunterCoat.Hunter, HunterCoat.Player);
        var ticks = 0;
        while (!sway.AtRest && ticks < 3600)
        {
            sway.Step(standing.Position, standing.Yaw);
            ticks++;
        }

        Assert.True(ticks < ShowroomHunterCycle.StandTicks, $"still swinging after {ticks} more ticks");
        Assert.Equal(coat.Rig.Hanging.Select(c => c.ToVector3()), coat.CornersOf(sway));
    }

    [Fact]
    public void Over_a_whole_loop_the_coat_never_passes_through_the_legs()
    {
        var sway = coat.AtLoopStart();
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        var cuts = new List<string>();
        for (var t = 1; t <= length; t++)
        {
            HunterCoat.Run(sway, t - 1, t);
            if (t % 3 == 0 && coat.LegCuts(coat.CornersOf(sway)) is var count and > 0)
            {
                cuts.Add($"tick {t}: {count} triangles");
            }
        }

        Assert.Empty(cuts);
    }

    [Fact]
    public void The_same_ticks_give_the_same_coat()
    {
        var first = coat.AtLoopStart();
        var second = coat.AtLoopStart();
        HunterCoat.Run(first, 0, TurnedRound);
        HunterCoat.Run(second, 0, TurnedRound);

        Assert.Equal(coat.CornersOf(first), coat.CornersOf(second));
    }

    [Fact]
    public void Turning_the_whole_coat_with_the_hunter_keeps_its_shape()
    {
        var here = new CoatSway(coat.Rig);
        var there = new CoatSway(coat.Rig);
        here.Reset(Vector3.Zero, 0f);
        there.Reset(new Vector3(5f, 0f, -3f), 1.2f);

        Assert.Equal(coat.CornersOf(here), coat.CornersOf(there));
    }

    [Fact]
    public void Corners_need_room_for_every_corner()
    {
        var sway = new CoatSway(coat.Rig);

        Assert.Throws<ArgumentException>(() => sway.Corners(new Vector3[coat.Rig.CornerCount - 1]));
    }

    // How far each lane's lowest link hangs from its rest, in the hunter's frame.
    private Point3d[] HemShifts(CoatSway sway) =>
        [.. Enumerable.Range(0, CoatRig.Lanes).Select(lane => sway.Link((lane * CoatRig.PerLane) + Hem) - coat.Rig.RestPoints[(lane * CoatRig.PerLane) + Hem])];
}
