using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The settings (issue #349), from the title screen and from the Esc menu; their pages and rows stand in
/// <see cref="SettingsRows.Pages"/>. Q, E and a click on a tab change the page (issue #1805), Left/Right change a value,
/// the mouse drags a slider (issue #426); every change counts at once. What a value means and where it may go is decided
/// by <see cref="GameSettings"/>.
/// </summary>
internal static class SettingsMenu
{
    /// <summary>The row "Back".</summary>
    public static int Back => SettingsRows.All.Count - 1;

    /// <summary>The menu of the settings; where its rows sit decides <see cref="MenuLayout.Settings"/>.</summary>
    public static MenuView NewMenu() => new();

    /// <summary>
    /// <see cref="Back"/> if "Back" was chosen this frame, otherwise -1. <paramref name="changed"/> holds the settings
    /// after this frame - with the nudged or dragged value changed, or window and full screen swapped.
    /// <paramref name="drag"/> remembers the slider the mouse holds from one frame to the next (issue #426).
    /// The selection of <paramref name="menu"/> counts the rows of the open page.
    /// </summary>
    public static int Update(MenuView menu, SettingsSliderDrag drag, GameSettings settings, out GameSettings changed)
    {
        var canvas = MenuArt.Canvas;

        // Another page first (issue #1805), so that the keys and the pointer of this frame meet its rows.
        var page = SettingsRows.PageAfter(
            menu.Tab,
            previous: Controls.IsKeyPressed(KeyboardKey.Q),
            next: Controls.IsKeyPressed(KeyboardKey.E),
            clicked: Controls.IsMouseButtonPressed(MouseButton.Left)
                ? MenuLayout.SettingsTabAt(canvas, canvas.ToCanvas(Controls.GetMousePosition()))
                : null);
        if (page != menu.Tab)
        {
            drag.End();
            menu.ShowTab(page);
        }

        var entries = SettingsRows.EntriesOf(menu.Tab);
        var picture = MenuArt.Layout.Settings(canvas, entries[menu.Selected], settings, menu.Tab);
        var chosen = menu.Update(picture.Rows, canvas, out var step);
        // Left/Right nudge the value of the selected row; Enter or a click move a switch on (a slider stays as it is).
        changed = step == 0 && chosen < 0 ? settings : SettingsRows.All[entries[menu.Selected]].Changed(settings, step);

        // The mouse on a slider: a press puts the value at the pointer, holding the button drags it both ways.
        changed = drag.Update(changed, picture.Sliders, canvas.ToCanvas(Controls.GetMousePosition()),
            Controls.IsMouseButtonPressed(MouseButton.Left), Controls.IsMouseButtonDown(MouseButton.Left));
        menu.Hold(drag.Row is { } held ? SettingsRows.PlaceOnPage(menu.Tab, held) : null);
        return chosen >= 0 && entries[chosen] == Back ? Back : -1;
    }

    /// <summary>Draws the settings in the gothic panel (issue #1631): the tabs, a slider per value, the display in use framed.</summary>
    public static void Draw(MenuView menu, GameSettings settings)
    {
        MenuArt.Shade(MenuArt.Veil);
        var canvas = MenuArt.Canvas;
        var selected = SettingsRows.EntriesOf(menu.Tab)[menu.Selected];
        MenuArt.Draw(MenuArt.Layout.Settings(canvas, selected, settings, menu.Tab), canvas);
    }
}
