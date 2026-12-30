using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Tests.Input;

public class FocusPauseTests
{
    // One frame of the running game as Program does it: first the menu, then whether the mouse is captured.
    private static (bool MenuOpen, bool CapturesMouse) Frame(bool menuOpen, bool windowFocused, bool overlayOpen = false)
    {
        var open = FocusPause.MenuOpen(menuOpen, windowFocused);
        return (open, FocusPause.CapturesMouse(open, onEndScreen: false, onTitle: false, overlayOpen));
    }

    [Fact]
    public void While_the_window_has_the_focus_the_run_goes_on_with_a_captured_mouse()
    {
        var frame = Frame(menuOpen: false, windowFocused: true);

        Assert.False(frame.MenuOpen);
        Assert.True(frame.CapturesMouse);
    }

    [Fact]
    public void Alt_tab_opens_the_menu_frees_the_mouse_and_it_stays_open_after_coming_back()
    {
        // Playing, then Alt+Tab (focus lost for a few frames), then back in the game.
        var focus = new[] { true, true, false, false, true, true };
        var menuOpen = false;
        var menu = new List<bool>();
        var capture = new List<bool>();
        foreach (var focused in focus)
        {
            (menuOpen, var captures) = Frame(menuOpen, focused);
            menu.Add(menuOpen);
            capture.Add(captures);
        }

        Assert.Equal([false, false, true, true, true, true], menu);
        Assert.Equal([true, true, false, false, false, false], capture);
    }

    [Fact]
    public void Losing_the_focus_with_an_overlay_open_still_opens_the_menu()
    {
        var frame = Frame(menuOpen: false, windowFocused: false, overlayOpen: true);

        Assert.True(frame.MenuOpen);
        Assert.False(frame.CapturesMouse);
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Menu_end_screen_title_and_overlays_leave_the_mouse_free(
        bool menuOpen, bool onEndScreen, bool onTitle, bool overlayOpen)
    {
        Assert.False(FocusPause.CapturesMouse(menuOpen, onEndScreen, onTitle, overlayOpen));
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    public void The_game_is_silent_in_the_background_and_while_muted(bool muted, bool windowFocused, bool silent)
    {
        Assert.Equal(silent, FocusPause.Silent(muted, windowFocused));
    }

    /// <summary>
    /// The window has no tests of its own, so the wiring of issue #1807 is read from the source: every frame the sound
    /// learns whether the window is in front, the key's mute is kept apart from that, and both reach the device.
    /// </summary>
    [Fact]
    public void The_window_tells_the_sound_every_frame_and_the_mute_of_the_key_is_kept_apart()
    {
        var sound = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Audio/SoundPlayer.cs"));
        var loop = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/GameLoop.cs"));

        Assert.Contains("public bool IsMuted => FocusPause.Silent(_mutedByKey, _windowFocused);", sound);
        Assert.Contains("_mutedByKey = !_mutedByKey;", sound);
        Assert.Matches(@"void SetWindowFocus\(bool focused\)[\s\S]*?_windowFocused = focused;\s*ApplyMaster\(\);", sound);
        Assert.Contains("sounds.SetWindowFocus(Controls.IsWindowFocused());", loop);
    }

    // Raylib only remembers focus events, so a window that never had the focus counts as focused (issue #1807): the game's
    // window is 7, another program's is 9, zero is unknown.
    [Theory]
    [InlineData(false, true, 7, 7, true)]    // in front
    [InlineData(false, true, 7, 9, false)]   // started behind another window: no focus event ever came
    [InlineData(false, false, 7, 7, false)]  // Raylib heard of the lost focus
    [InlineData(false, false, 7, 9, false)]  // Alt+Tab
    [InlineData(false, true, 0, 9, true)]    // no handle of its own (not Windows): Raylib's answer
    [InlineData(false, true, 7, 0, true)]    // no window in front for a moment: no pause out of nothing
    [InlineData(false, false, 0, 0, false)]
    [InlineData(true, false, 7, 9, true)]    // an input script is always in front
    public void The_window_is_in_front_only_when_Windows_says_so_too(
        bool scripted, bool reportsFocus, int window, int foreground, bool inFront)
    {
        Assert.Equal(inFront, FocusPause.InFront(scripted, reportsFocus, window, foreground));
    }

    /// <summary>The window has no tests of its own, so its wiring is read from the source.</summary>
    [Fact]
    public void Controls_asks_Raylib_and_Windows_which_window_is_in_front()
    {
        var controls = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Input/Controls.cs"));

        Assert.Contains("FocusPause.InFront(Scripted, Raylib.IsWindowFocused(), WindowHandle(), ForegroundWindow());", controls);
        Assert.Contains("OperatingSystem.IsWindows() ? (nint)Raylib.GetWindowHandle() : 0;", controls);
        Assert.Contains("OperatingSystem.IsWindows() ? GetForegroundWindow() : 0;", controls);
    }
}
