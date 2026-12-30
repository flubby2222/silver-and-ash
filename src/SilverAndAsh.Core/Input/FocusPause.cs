namespace SilverAndAsh.Core.Input;

/// <summary>
/// What a frame of the running game does when its window loses the focus, e.g. with Alt+Tab (issue #428): the Esc menu
/// opens, so the run holds (the tick gets <c>Paused</c>) and the mouse is free for the other window. Back in the game the
/// menu stays open until the player resumes. Pure rules, so they can be checked without a window.
/// </summary>
public static class FocusPause
{
    /// <summary>
    /// Whether the Esc menu is open after this frame: an open menu stays open, a window without focus opens it.
    /// </summary>
    public static bool MenuOpen(bool menuOpen, bool windowFocused) => menuOpen || !windowFocused;

    /// <summary>
    /// Whether the window is in front (issues #428 and #1807). Raylib only remembers focus events: a window that never had
    /// the focus - another one was clicked while the game loaded - still counts as focused. So Windows' own answer counts,
    /// too: <paramref name="foreground"/> is the window in front, <paramref name="window"/> the game's. Zero means unknown
    /// (not Windows, or no window is in front for a moment), then Raylib's answer stands alone. An input script is always
    /// in front.
    /// </summary>
    public static bool InFront(bool scripted, bool reportsFocus, nint window, nint foreground) =>
        scripted || (reportsFocus && (window == 0 || foreground == 0 || foreground == window));

    /// <summary>
    /// Whether the game is silent (issue #1807): while the window is not in front or while a player has muted it. The
    /// volume setting itself stays, so it is back with the focus - and a muted game stays muted then. An input script
    /// counts as in front (<c>Controls.IsWindowFocused</c>), so test drives keep their sound.
    /// </summary>
    public static bool Silent(bool muted, bool windowFocused) => muted || !windowFocused;

    /// <summary>
    /// Whether the window captures the mouse: only while a run is played - not in the Esc menu, on the end screen, on the
    /// title screen or while an overlay (bonus choice, the player's menu) wants the cursor.
    /// </summary>
    public static bool CapturesMouse(bool menuOpen, bool onEndScreen, bool onTitle, bool overlayOpen) =>
        !menuOpen && !onEndScreen && !onTitle && !overlayOpen;
}
