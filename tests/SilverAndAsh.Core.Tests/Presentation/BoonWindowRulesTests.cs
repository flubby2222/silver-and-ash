using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>When the bonus window may be toggled and when it goes shut (issue #1160, step 7).</summary>
public class BoonWindowRulesTests
{
    [Fact]
    public void X_may_toggle_while_a_boon_waits_and_nothing_else_is_in_the_way()
    {
        Assert.True(BoonWindowRules.MayToggle(
            frozen: false, menuOpen: false, travelWindowOpen: false, escClosedOverlay: false, isDead: false, pendingBoons: 1));
        Assert.True(BoonWindowRules.MayToggle(
            frozen: false, menuOpen: false, travelWindowOpen: false, escClosedOverlay: false, isDead: false, pendingBoons: 3));
    }

    [Theory]
    [InlineData(true, false, false, false, false, 1)]
    [InlineData(false, true, false, false, false, 1)]
    [InlineData(false, false, true, false, false, 1)]
    [InlineData(false, false, false, true, false, 1)]
    [InlineData(false, false, false, false, true, 1)]
    [InlineData(false, false, false, false, false, 0)]
    public void X_stays_locked_when_any_one_condition_fails(
        bool frozen, bool menuOpen, bool travelWindowOpen, bool escClosedOverlay, bool isDead, int pendingBoons)
    {
        Assert.False(BoonWindowRules.MayToggle(frozen, menuOpen, travelWindowOpen, escClosedOverlay, isDead, pendingBoons));
    }

    [Fact]
    public void An_open_window_stays_open_while_a_boon_waits_for_a_living_player()
    {
        Assert.True(BoonWindowRules.StaysOpen(open: true, pendingBoons: 1, isDead: false));
        Assert.True(BoonWindowRules.StaysOpen(open: true, pendingBoons: 2, isDead: false));
    }

    [Fact]
    public void The_window_goes_shut_when_the_last_boon_is_chosen_or_the_player_dies()
    {
        Assert.False(BoonWindowRules.StaysOpen(open: true, pendingBoons: 0, isDead: false));
        Assert.False(BoonWindowRules.StaysOpen(open: true, pendingBoons: 1, isDead: true));
        Assert.False(BoonWindowRules.StaysOpen(open: true, pendingBoons: 0, isDead: true));
    }

    [Fact]
    public void A_shut_window_never_opens_by_itself()
    {
        Assert.False(BoonWindowRules.StaysOpen(open: false, pendingBoons: 2, isDead: false));
    }
}
