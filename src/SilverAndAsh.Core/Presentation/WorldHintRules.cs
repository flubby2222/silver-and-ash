namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// When the hints about what a player looks at in the world - the key hint under the crosshair, the card of a piece of
/// equipment with the stat panel (issue #1311) - may be drawn: never behind a window that lies over the picture (the
/// level up window, the player menu with the inventory and the map, the travel window). The look of the player stays
/// where it was while such a window is open, so the target is still there; only the drawing must keep still. The rules
/// need no window: the game passes what is open.
/// </summary>
public static class WorldHintRules
{
    /// <summary>Whether the hints about the target may be drawn: when no window is open over the picture and the world is not frozen.</summary>
    public static bool MayShow(bool frozen, bool boonWindowOpen, bool playerMenuOpen, bool travelWindowOpen) =>
        !frozen && !boonWindowOpen && !playerMenuOpen && !travelWindowOpen;
}
