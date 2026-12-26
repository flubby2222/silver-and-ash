using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The settings (issue #349), from the title screen and from the Esc menu; its rows stand in <see cref="SettingsRows.All"/>.
/// Left/Right change a value, the mouse drags a slider (issue #426); every change counts at once. With more settings
/// than are in view the list turns with the mouse wheel and follows the selection, "Back" stays below it (issue #1030).
/// What a value means and where it may go is decided by <see cref="GameSettings"/>.
/// </summary>
internal static class SettingsMenu
{
    /// <summary>The row "Back".</summary>
    public static int Back => SettingsRows.All.Count - 1;

    private static readonly Color Shade = new(0, 0, 0, 160);

    /// <summary>The menu of the settings; where its rows sit decides <see cref="MenuLayout.Settings"/>.</summary>
    public static MenuView NewMenu() => new();

    /// <summary>
    /// <see cref="Back"/> if "Back" was chosen this frame, otherwise -1. <paramref name="changed"/> holds the settings
    /// after this frame - with the nudged or dragged value changed, or window and full screen swapped.
    /// <paramref name="drag"/> remembers the slider the mouse holds from one frame to the next (issue #426).
    /// </summary>
    public static int Update(MenuView menu, SettingsSliderDrag drag, GameSettings settings, out GameSettings changed)
    {
        var canvas = MenuArt.Canvas;

        // The wheel turns the list (issue #1030) - not while a slider is held, so it cannot turn away under the hand.
        if (!drag.IsDragging)
        {
            var turned = MenuLayout.TurnSettings(canvas, canvas.ToCanvas(Controls.GetMousePosition()),
                Controls.GetMouseWheelMove(), menu.FirstRow, menu.Selected);
            (menu.FirstRow, menu.Selected) = turned;
        }

        var picture = MenuArt.Layout.Settings(canvas, menu.Selected, settings, menu.FirstRow);
        var chosen = menu.Update(picture.Rows, canvas, out var step, picture.RowEntries, SettingsRows.All.Count);
        // Left/Right nudge the value of the selected row; Enter or a click move a switch on (a slider stays as it is).
        changed = step == 0 && chosen < 0 ? settings : SettingsRows.All[menu.Selected].Changed(settings, step);

        // The mouse on a slider: a press puts the value at the pointer, holding the button drags it both ways.
        changed = drag.Update(changed, picture.Sliders, canvas.ToCanvas(Controls.GetMousePosition()),
            Controls.IsMouseButtonPressed(MouseButton.Left), Controls.IsMouseButtonDown(MouseButton.Left));
        menu.Hold(drag.Row);
        menu.FirstRow = MenuLayout.SettingsFirstInView(picture.FirstRow, menu.Selected);
        return chosen == Back ? Back : -1;
    }

    /// <summary>Draws the settings in the gothic panel (issue #1631): a slider per value, the display in use framed.</summary>
    public static void Draw(MenuView menu, GameSettings settings)
    {
        MenuArt.Shade(Shade);
        var canvas = MenuArt.Canvas;
        var picture = MenuArt.Layout.Settings(canvas, menu.Selected, settings, menu.FirstRow);
        MenuArt.Draw(picture, canvas);

        // The bar of the inventory (issue #1632), beside the rows.
        MenuArt.Begin(canvas);
        InventoryWindow.DrawScrollBar(picture.ScrollBar);
        MenuArt.End();
    }
}
