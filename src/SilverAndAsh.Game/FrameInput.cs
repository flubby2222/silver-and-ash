using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game;

/// <summary>
/// The input of the game loop (issue #1160, step 6): what Esc closes first, the mouse capture, the bonus window, the
/// menu keys, the destination choice and the inventory click - and what of it waits for the next tick. A key pressed in a
/// frame without a tick must not get lost, so every choice is kept here until a tick has taken it. Presentation only: the
/// rules (what a boon, a menu key or a destination does) stay in Core, which takes the choices as input of the tick.
/// The loop calls <see cref="HandleEscape"/>, then <see cref="Collect"/> once per frame, and <see cref="TickInput"/> once per tick.
/// </summary>
internal sealed class FrameInput
{
    private readonly RunSession session;
    private readonly RaylibInput input;
    private readonly MenuController menus;

    // The bonus window: the chosen boon waits for the next tick.
    private float boonOpenSeconds;
    private Boon? chosenBoon;

    // The chosen destination of the teleporters waits for the next tick, like a chosen bonus.
    private int? travelTo;

    // The menu with the map page (Tab) and the equipment page (G): Core keeps which page is open; the key and a click wait
    // for the next tick, like a chosen bonus.
    private MenuKey? menuKey;
    private float inventoryOpenSeconds;
    private InventoryClick? inventoryClick;

    // F pressed in a frame without a tick must not get lost: it waits for the next tick, like a chosen bonus.
    // So do 1 / 2 / 3 and the mouse wheel (switching the ranged weapon).
    private bool interactPressed;
    private int? slotChosen;
    private int wheelSteps;
    private int? quickSwapChosen;

    // What this frame has read (set by Collect).
    private PlayerInput playerInput;

    public FrameInput(RunSession session, RaylibInput input, MenuController menus)
    {
        this.session = session;
        this.input = input;
        this.menus = menus;
    }

    /// <summary>The first line in view of the item list on the equipment page (issue #976); back to the top once it closes.</summary>
    public int InventoryScroll { get; private set; }

    /// <summary>The window to choose a level-up bonus is open (X).</summary>
    public bool BoonOpen { get; private set; }

    /// <summary>The destination choice of the teleporters (issue #480, T at an unlocked teleporter).</summary>
    public TravelWindow TravelWindow { get; } = new();

    /// <summary>Q is held and the bag lies open over the weapon fields (issue #1634) - display and what the digits mean.</summary>
    public bool QuickSwapOpen { get; private set; }

    /// <summary>The world stands still this frame: the Esc menu is open or the end screen is up.</summary>
    public bool Frozen { get; private set; }

    /// <summary>
    /// Esc first closes an open overlay (bonus choice, the menu with map and equipment page) and opens the menu only on
    /// the next press (issue #346); with the menu open it closes the menu - or first goes back from the settings or the
    /// question before quitting (issue #349). Leaving the window (Alt+Tab) opens the menu, too. Not on the end screen.
    /// Returns whether this Esc closed an overlay: then the keys of the other windows stay quiet for this frame.
    /// </summary>
    public bool HandleEscape()
    {
        var escClosedOverlay = false;
        if (session.EndSummary is not null)
        {
            menus.MenuOpen = false;
        }
        else if (Controls.IsKeyPressed(KeyboardKey.Escape))
        {
            if (!menus.MenuOpen && (BoonOpen || session.Player.Menu.IsOpen || TravelWindow.IsOpen))
            {
                TravelWindow.Close();
                // The menu lives in Core: it closes with the next tick, like with Tab or G.
                if (session.Player.Menu.IsOpen)
                {
                    menuKey = MenuKey.Close;
                }

                BoonOpen = false;
                escClosedOverlay = true;
            }
            else if (menus.MenuOpen && menus.Page != MenuPage.Main)
            {
                menus.Page = MenuPage.Main;
            }
            else
            {
                menus.MenuOpen = !menus.MenuOpen;
            }
        }
        else
        {
            // Alt+Tab: the run holds and the mouse is free for the other window (issue #428).
            menus.MenuOpen = FocusPause.MenuOpen(menus.MenuOpen, Controls.IsWindowFocused());
        }

        return escClosedOverlay;
    }

    /// <summary>
    /// Reads this frame's input (after the menus have been updated): the mouse capture, looking around, and the windows -
    /// bonus choice, map and equipment page, destination choice, inventory click. What waits for a tick is kept.
    /// </summary>
    public void Collect(bool escClosedOverlay)
    {
        // The mouse is captured only while playing: free in the menu, on the end screen and while the bonus choice
        // is open (a click chooses; you walk on with the keys; only the player closes it, issue #346).
        Frozen = menus.MenuOpen || session.EndSummary is not null;
        var inventoryOpen = session.Player.IsInventoryOpen;

        // Both pages of the menu free the mouse, so it can click the tabs (issue #390).
        var playerMenuOpen = session.Player.Menu.IsOpen;
        var capture = FocusPause.CapturesMouse(menus.MenuOpen, session.EndSummary is not null, menus.OnTitle, BoonOpen || playerMenuOpen || TravelWindow.IsOpen);
        if (capture && !input.IsMouseCaptured)
        {
            input.CaptureMouse();
        }
        else if (!capture && input.IsMouseCaptured)
        {
            input.ReleaseMouse();
        }

        // 1. Input: looking around happens every frame, so it feels immediate.
        playerInput = input.Read(
            keysWithFreeMouse: (BoonOpen || playerMenuOpen || TravelWindow.IsOpen) && !Frozen,
            quickSwapOpen: IsQuickSwapOpen());
        session.GameWorld.Look(session.Player, playerInput, menus.Settings.MouseSensitivity);
        interactPressed |= playerInput.Interact;
        slotChosen = playerInput.SelectSlot ?? slotChosen;
        wheelSteps += playerInput.CycleSlot;
        quickSwapChosen = playerInput.QuickSwap ?? quickSwapChosen;

        UpdateBoonWindow(escClosedOverlay);
        UpdatePlayerMenu(escClosedOverlay, playerMenuOpen);
        UpdateTravelWindow(escClosedOverlay);
        QuickSwapOpen = IsQuickSwapOpen();   // after the windows: one opened in this frame shuts the bag at once

        inventoryOpenSeconds = inventoryOpen ? inventoryOpenSeconds + Raylib.GetFrameTime() : 0f;
        if (inventoryOpen && !Frozen)
        {
            inventoryClick ??= InventoryWindow.Pick(inventoryOpenSeconds);
            InventoryScroll = InventoryWindow.Scroll(session.GameWorld, session.Player, InventoryScroll);
        }
        else if (!inventoryOpen)
        {
            InventoryScroll = 0;
        }
    }

    /// <summary>
    /// The input for one tick: this frame's reading with what has been chosen and not yet taken. A chosen bonus is kept
    /// until a tick has taken it - not every frame has a tick. After this call the choices are cleared.
    /// </summary>
    public PlayerInput TickInput()
    {
        var tickInput = playerInput with
        {
            ChooseBoon = chosenBoon, Interact = interactPressed, Paused = Frozen,
            SelectSlot = slotChosen, CycleSlot = Math.Sign(wheelSteps), QuickSwap = quickSwapChosen,
            PressMenu = menuKey, InventoryClick = inventoryClick, TeleportTo = travelTo,
        };
        tickInput = menus.Settings.Applied(tickInput);   // the player's setting goes in as input (issue #1579)
        chosenBoon = null;
        travelTo = null;
        menuKey = null;
        inventoryClick = null;
        interactPressed = false;
        slotChosen = null;
        wheelSteps = 0;
        quickSwapChosen = null;
        return tickInput;
    }

    // Q held, unless a window, the menu or death is in the way (issue #1634).
    private bool IsQuickSwapOpen() => QuickSwapRules.IsOpen(
        Controls.IsKeyDown(KeyboardKey.Q), session.Player.IsDead, Frozen, BoonOpen, session.Player.Menu.IsOpen, TravelWindow.IsOpen);

    // The bonus choice (decision record 0008): X opens and closes it while boons wait; it stays open while walking
    // and when hit - only X or Esc close it (issue #346). Several level ups come one after the other. A dead
    // player takes no boon (Core), so the window closes and X stays locked - display only.
    private void UpdateBoonWindow(bool escClosedOverlay)
    {
        if (BoonWindowRules.MayToggle(Frozen, session.Player.Menu.IsOpen, TravelWindow.IsOpen, escClosedOverlay, session.Player.IsDead, session.Player.PendingBoons)
            && Controls.IsKeyPressed(KeyboardKey.X))
        {
            BoonOpen = !BoonOpen;
        }

        BoonOpen = BoonWindowRules.StaysOpen(BoonOpen, session.Player.PendingBoons, session.Player.IsDead);

        boonOpenSeconds = BoonOpen ? boonOpenSeconds + Raylib.GetFrameTime() : 0f;
        if (BoonOpen && !Frozen)
        {
            chosenBoon ??= BoonWindow.Pick(session.GameWorld, session.Player, boonOpenSeconds);
        }
    }

    // The menu (issue #348): Tab opens the map page, G the equipment page (the inventory of decision record 0008);
    // the same key closes, the other turns the page - not while the bonus choice is open. Only the player closes it,
    // neither moving nor a hit (issue #346). Not Tab with Alt held: Alt+Tab leaves the window. A click is picked
    // only once the equipment page has been open for a moment.
    private void UpdatePlayerMenu(bool escClosedOverlay, bool playerMenuOpen)
    {
        if (!Frozen && !BoonOpen && !TravelWindow.IsOpen && !escClosedOverlay)
        {
            if (Controls.IsKeyPressed(KeyboardKey.G))
            {
                menuKey ??= MenuKey.Equipment;
            }
            else if (Controls.IsKeyPressed(KeyboardKey.Tab) && !Controls.IsKeyDown(KeyboardKey.LeftAlt)
                && !Controls.IsKeyDown(KeyboardKey.RightAlt))
            {
                menuKey ??= MenuKey.Map;
            }
            else if (playerMenuOpen)
            {
                // A click on a tab turns to its page (issue #390) - as input in the tick, like the keys.
                menuKey ??= MenuTabs.Pick();
            }
        }
    }

    // The destination choice (issue #480): T at an unlocked teleporter, not over another window. Which destinations
    // there are and whether they are free comes from Core; the travel goes into the tick as input.
    private void UpdateTravelWindow(bool escClosedOverlay)
    {
        if (!Frozen && !BoonOpen && !session.Player.Menu.IsOpen && !escClosedOverlay)
        {
            var choices = session.GameWorld.TravelChoices(session.Player);
            TravelWindow.Toggle(choices);
            travelTo ??= TravelWindow.Update(session.GameWorld, choices, Raylib.GetFrameTime());
        }
        else
        {
            // Under another window, the menu or the end screen it closes - so it never stays over a new run.
            TravelWindow.Close();
        }
    }
}
