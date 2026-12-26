using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The devices of the teleporter choice on the map page (issue #980): arrows or the D-pad choose, Enter, the A button, a
/// double-click or the button travel; the B button closes the map (Tab and Esc do so as the map always did). What that
/// does to the choice is <see cref="MapTravelChooser"/>'s; the travel goes to Core as input
/// (<see cref="Core.Input.PlayerInput.TravelFromMapTo"/>).
/// </summary>
internal sealed class MapTravelPicker
{
    private readonly MapTravelChooser _chooser = new(BoonWindow.ClickDelaySeconds);

    /// <summary>The chosen destination (a teleporter number), or null.</summary>
    public int? Selected => _chooser.Selected;

    /// <summary>The map is not shown: forget the choice.</summary>
    public void Close() => _chooser.Close();

    /// <summary>
    /// A frame with the map page open: returns the destination the player travels to in this frame, or null.
    /// <paramref name="closeAsked"/> is true if the B button asks to close the map.
    /// </summary>
    public int? Update(GameWorld world, Player player, float frameSeconds, out bool closeAsked)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        closeAsked = TravelWindow.Pressed(GamepadButton.RightFaceRight);
        var block = world.MapTravelBlockOf(player);
        var choices = world.MapTravelChoices(player);
        var canvas = MenuArt.Canvas;
        var controls = new MapTravelControls(
            TravelWindow.StepAsked(),
            TravelWindow.ConfirmPressed(),
            Controls.IsMouseButtonPressed(MouseButton.Left) ? canvas.ToCanvas(Controls.GetMousePosition()) : null);
        // The page is only asked for where a click lands.
        var page = controls.Click is null ? null : MapView.TravelPageOf(world, canvas, choices, block, Selected);
        return _chooser.Update(choices, block, controls, page, frameSeconds);
    }
}
