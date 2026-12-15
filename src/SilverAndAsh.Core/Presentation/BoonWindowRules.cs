namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// When the bonus window (decision record 0008) may be toggled and when it must close (issue #1160, step 7). The rules do
/// not need a window or a key: the game only adds the key press and the picture. A player who is dead takes no boon
/// (<see cref="Gameplay.GameWorld"/>), so for one the window closes and X stays locked - display only.
/// </summary>
public static class BoonWindowRules
{
    /// <summary>
    /// Whether a press of X may open or close the window for one player: while boons wait, the world is not frozen, no
    /// other window (the menu, the travel window) is open, Esc did not just close an overlay in this frame, and the
    /// player is alive.
    /// </summary>
    public static bool MayToggle(
        bool frozen, bool menuOpen, bool travelWindowOpen, bool escClosedOverlay, bool isDead, int pendingBoons) =>
        !frozen && !menuOpen && !travelWindowOpen && !escClosedOverlay && !isDead && pendingBoons > 0;

    /// <summary>
    /// Whether the window is still open after this frame: it stays as it is while a boon waits for one living player,
    /// and goes shut when none waits (the last one was chosen) or the player died.
    /// </summary>
    public static bool StaysOpen(bool open, int pendingBoons, bool isDead) =>
        open && pendingBoons > 0 && !isDead;
}
