using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The hints about the target (key hint, card, stat panel) keep still behind every window over the picture (issue #1311).</summary>
public class WorldHintRulesTests
{
    [Fact]
    public void The_hints_show_while_nothing_lies_over_the_picture()
    {
        Assert.True(WorldHintRules.MayShow(frozen: false, boonWindowOpen: false, playerMenuOpen: false, travelWindowOpen: false));
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Each_window_and_a_frozen_world_hold_the_hints_back(bool frozen, bool boon, bool menu, bool travel)
    {
        Assert.False(WorldHintRules.MayShow(frozen, boon, menu, travel));
    }
}
