using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The level name keeps out of every window over the picture, which would let it show through (issue #1444).</summary>
public class LevelNameBannerTests
{
    [Fact]
    public void The_name_shows_while_nothing_lies_over_the_picture()
    {
        Assert.True(LevelNameBanner.MayShow(frozen: false, boonWindowOpen: false, playerMenuOpen: false, travelWindowOpen: false));
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Each_window_and_a_frozen_world_hold_the_name_back(bool frozen, bool boon, bool menu, bool travel)
    {
        Assert.False(LevelNameBanner.MayShow(frozen, boon, menu, travel));
    }

    [Theory]
    [InlineData(MenuKey.Equipment)]
    [InlineData(MenuKey.Map)]
    public void The_name_of_a_new_run_keeps_out_of_the_menu_page_and_returns_once_it_is_closed(MenuKey key)
    {
        var templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
        var world = new LevelZero(templates).NewRun(77, Balance.Default);
        var secondsLeft = LevelNameBanner.Seconds;

        // One frame per tick, as at 60 frames per second: the world takes the key, then the screen is drawn.
        bool Frame(MenuKey? pressed)
        {
            world.Tick(PlayerInput.None with { PressMenu = pressed });
            secondsLeft = LevelNameBanner.After(secondsLeft, SimulationClock.SecondsPerTick);
            return LevelNameBanner.MayShow(frozen: false, boonWindowOpen: false, world.Player.Menu.IsOpen, travelWindowOpen: false);
        }

        Assert.NotNull(world.LevelName);
        Assert.True(Frame(null));
        Assert.False(Frame(key));
        Assert.False(Frame(null));
        Assert.True(Frame(key));
        Assert.True(LevelNameBanner.IsShown(secondsLeft));
    }
}
