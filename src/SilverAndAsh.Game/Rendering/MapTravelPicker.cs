using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The choice of a teleporter on the map page (issue #980): arrows or the D-pad choose, Enter, the A button, a
/// double-click or the button travel; the B button closes the map (Tab and Esc do so as the map always did). Pure
/// presentation: whether a player may travel and where to comes from Core (<see cref="GameWorld.MapTravelBlockOf"/>), and
/// the travel goes to Core as input (<see cref="Core.Input.PlayerInput.TravelFromMapTo"/>).
/// </summary>
internal sealed class MapTravelPicker
{
    private const float ClickDelaySeconds = BoonWindow.ClickDelaySeconds;
    private const float DoubleClickSeconds = 0.4f;

    private bool _open;
    private float _openSeconds;
    private int? _lastClicked;
    private float _lastClickTime;

    /// <summary>The chosen destination (a teleporter number), or null.</summary>
    public int? Selected { get; private set; }

    /// <summary>The map is not shown: forget the choice.</summary>
    public void Close()
    {
        _open = false;
        Selected = null;
    }

    /// <summary>
    /// A frame with the map page open: moves the choice and returns the destination the player travels to in this frame,
    /// or null. <paramref name="closeAsked"/> is true if the B button asks to close the map.
    /// </summary>
    public int? Update(GameWorld world, Player player, float frameSeconds, out bool closeAsked)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        if (!_open)
        {
            _open = true;
            _openSeconds = 0f;
            _lastClicked = null;
        }

        _openSeconds += frameSeconds;
        closeAsked = TravelWindow.Pressed(GamepadButton.RightFaceRight);
        var block = world.MapTravelBlockOf(player);
        var choices = world.MapTravelChoices(player);
        Selected = MapTravelLayout.Selection(choices, block, Selected);
        if (block != MapTravelBlock.None)
        {
            return null;
        }

        Selected = TravelWindow.Stepped(choices, Selected);
        var travel = TravelWindow.ConfirmPressed();
        if (_openSeconds >= ClickDelaySeconds && Controls.IsMouseButtonPressed(MouseButton.Left))
        {
            travel |= Click(world, choices);
        }

        return travel && choices.Any(choice => choice.CanTravel && choice.Teleporter.Id == Selected) ? Selected : null;
    }

    // A click on a free mark chooses it; a second click on it soon after, or a click on the button, travels.
    private bool Click(GameWorld world, IReadOnlyList<TravelChoice> choices)
    {
        var canvas = MenuArt.Canvas;
        var page = MapView.TravelPageOf(world, canvas, choices, MapTravelBlock.None, Selected);
        if (page is null)
        {
            return false;
        }

        var mouse = canvas.ToCanvas(Controls.GetMousePosition());
        if (page.Button is { } button && button.Contains(mouse))
        {
            return true;
        }

        if (MapTravelLayout.SpotAt(page, mouse) is not { } target)
        {
            return false;
        }

        var twice = target == _lastClicked && _openSeconds - _lastClickTime <= DoubleClickSeconds;
        Selected = TravelCursor.Click(choices, Selected, target);
        _lastClicked = target;
        _lastClickTime = _openSeconds;
        return twice && Selected == target;
    }
}
