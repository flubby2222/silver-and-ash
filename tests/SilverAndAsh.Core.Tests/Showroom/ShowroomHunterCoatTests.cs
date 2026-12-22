using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.Tests.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Showroom;

/// <summary>
/// The coat of the showroom's hunter as the game draws it (issue #1135): now and then, but swinging as if stepped every tick.
/// </summary>
public class ShowroomHunterCoatTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    [Fact]
    public void Drawn_now_and_then_it_swings_as_if_drawn_every_tick()
    {
        var everyTick = new ShowroomHunterCoat(coat.Rig);
        var sometimes = new ShowroomHunterCoat(coat.Rig);
        for (var t = 0; t <= 200; t++)
        {
            everyTick.Follow(t, HunterCoat.Hunter, HunterCoat.Player);
        }

        foreach (var t in new[] { 0, 7, 150, 200 })
        {
            sometimes.Follow(t, HunterCoat.Hunter, HunterCoat.Player);
        }

        Assert.Equal(coat.CornersOf(everyTick.Sway), coat.CornersOf(sometimes.Sway));
    }

    [Fact]
    public void Drawn_the_first_time_mid_loop_it_has_swung_through_the_loop_so_far()
    {
        var fromStart = new ShowroomHunterCoat(coat.Rig);
        var late = new ShowroomHunterCoat(coat.Rig);
        fromStart.Follow(0, HunterCoat.Hunter, HunterCoat.Player);
        var pose = fromStart.Follow(211, HunterCoat.Hunter, HunterCoat.Player);

        Assert.Equal(pose, late.Follow(211, HunterCoat.Hunter, HunterCoat.Player));
        Assert.False(late.Sway.AtRest);
        Assert.Equal(coat.CornersOf(fromStart.Sway), coat.CornersOf(late.Sway));
    }

    [Fact]
    public void After_the_world_went_back_or_a_long_gap_it_swings_through_the_last_loop_again()
    {
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        var fresh = new ShowroomHunterCoat(coat.Rig);
        var back = new ShowroomHunterCoat(coat.Rig);
        var gap = new ShowroomHunterCoat(coat.Rig);
        fresh.Follow((3 * length) + 211, HunterCoat.Hunter, HunterCoat.Player);
        back.Follow((5 * length) + 40, HunterCoat.Hunter, HunterCoat.Player);
        back.Follow((3 * length) + 211, HunterCoat.Hunter, HunterCoat.Player);
        gap.Follow(length + 40, HunterCoat.Hunter, HunterCoat.Player);
        gap.Follow((3 * length) + 211, HunterCoat.Hunter, HunterCoat.Player);

        Assert.Equal(coat.CornersOf(fresh.Sway), coat.CornersOf(back.Sway));
        Assert.Equal(coat.CornersOf(fresh.Sway), coat.CornersOf(gap.Sway));
    }
}
