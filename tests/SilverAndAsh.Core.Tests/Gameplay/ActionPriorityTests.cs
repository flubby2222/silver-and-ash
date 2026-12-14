using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The one table of which action breaks off which (issue #1025, docs/design/eingabe-rangfolge.md).</summary>
public class ActionPriorityTests
{
    [Theory]
    [InlineData(StartingAction.Dodge, RunningAction.MeleeRecovery, true)]
    [InlineData(StartingAction.Dash, RunningAction.MeleeRecovery, true)]
    [InlineData(StartingAction.WeaponSwitch, RunningAction.MeleeRecovery, false)]
    [InlineData(StartingAction.Dodge, RunningAction.ShotRecovery, false)]
    [InlineData(StartingAction.Dash, RunningAction.ShotRecovery, false)]
    [InlineData(StartingAction.WeaponSwitch, RunningAction.ShotRecovery, false)]
    [InlineData(StartingAction.Dodge, RunningAction.Reload, true)]
    [InlineData(StartingAction.Dash, RunningAction.Reload, true)]
    [InlineData(StartingAction.WeaponSwitch, RunningAction.Reload, true)]
    public void The_table_says_what_breaks_off_what(StartingAction starting, RunningAction running, bool breaks)
    {
        Assert.Equal(breaks, ActionPriority.BreaksOff(starting, running));
    }

    [Fact]
    public void Every_pair_has_a_rule()
    {
        // A new action without entries would throw in the middle of a fight - this finds it first.
        foreach (var starting in Enum.GetValues<StartingAction>())
        {
            foreach (var running in Enum.GetValues<RunningAction>())
            {
                _ = ActionPriority.BreaksOff(starting, running);
            }
        }
    }

    [Fact]
    public void A_pair_without_a_rule_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionPriority.BreaksOff(StartingAction.Dash, (RunningAction)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionPriority.BreaksOff((StartingAction)99, RunningAction.Reload));
    }
}
