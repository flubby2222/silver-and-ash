using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.Tests.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Showroom;

/// <summary>
/// The showroom hunter's coat is only started over when it has to be (issue #1135, mutation testing of #1374): drawn again
/// at the same tick or a loop later it goes on from where it hangs, as a game drawn every frame. Started over, it would
/// assume a coat at rest in the middle of a walk, where the real one swings: slightly different links, tick after tick.
/// </summary>
public class ShowroomHunterCoatReplayTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    // Mid walk, just after the first quarter turn: the coat swings hard.
    private const long MidWalk = ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks + 14;

    private static int Length => ShowroomHunterCycle.Length(HunterCoat.Player);

    [Fact]
    public void Drawn_again_at_the_same_tick_the_coat_stays_as_it_is()
    {
        var coatOfTheGame = new ShowroomHunterCoat(coat.Rig);
        var tick = Length + MidWalk;
        foreach (var t in new[] { 0, 150, Length, tick })
        {
            coatOfTheGame.Follow(t, HunterCoat.Hunter, HunterCoat.Player);
        }

        var drawnOnce = Snapshot(coatOfTheGame.Sway);
        coatOfTheGame.Follow(tick, HunterCoat.Hunter, HunterCoat.Player);

        Assert.Equal(drawnOnce, Snapshot(coatOfTheGame.Sway));
        Assert.Equal(Snapshot(EveryTickTo(tick)), Snapshot(coatOfTheGame.Sway));
    }

    [Fact]
    public void Drawn_a_whole_loop_later_it_goes_on_from_where_it_hung()
    {
        var coatOfTheGame = new ShowroomHunterCoat(coat.Rig);
        coatOfTheGame.Follow(MidWalk, HunterCoat.Hunter, HunterCoat.Player);
        coatOfTheGame.Follow(MidWalk + Length, HunterCoat.Hunter, HunterCoat.Player);

        Assert.Equal(Snapshot(EveryTickTo(MidWalk + Length)), Snapshot(coatOfTheGame.Sway));
    }

    [Fact]
    public void Drawn_every_few_ticks_over_a_loop_and_more_it_never_starts_over()
    {
        var coatOfTheGame = new ShowroomHunterCoat(coat.Rig);
        var tick = Length + MidWalk;
        for (var t = 0L; t <= tick; t += 50)
        {
            coatOfTheGame.Follow(t, HunterCoat.Hunter, HunterCoat.Player);
        }

        coatOfTheGame.Follow(tick, HunterCoat.Hunter, HunterCoat.Player);

        Assert.Equal(Snapshot(EveryTickTo(tick)), Snapshot(coatOfTheGame.Sway));
    }

    // The coat of a game drawn at every tick of the loop up to tick.
    private CoatSway EveryTickTo(long tick)
    {
        var sway = coat.AtLoopStart();
        HunterCoat.Run(sway, 0, tick);
        return sway;
    }

    // Every link (in double precision) and every corner of the coat now.
    private IReadOnlyList<object> Snapshot(CoatSway sway) =>
        [.. Enumerable.Range(0, CoatRig.Points).Select(sway.Link).Cast<object>(), .. coat.CornersOf(sway).Cast<object>()];
}
