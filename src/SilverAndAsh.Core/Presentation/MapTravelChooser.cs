using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What a player's devices ask of the map page in one frame (issue #980): <paramref name="Step"/> is +1 for the next
/// destination, -1 for the one before and 0 for neither; <paramref name="Confirm"/> is Enter or the A button;
/// <paramref name="Click"/> is where the left mouse button was pressed, in canvas pixels, or null.
/// </summary>
public readonly record struct MapTravelControls(int Step, bool Confirm, Vector2? Click);

/// <summary>
/// The choice of a teleporter on the map page (issue #980): which destination is chosen after keys, D-pad and clicks, and
/// when the journey starts. Pure arithmetic: the Game project reads the devices and draws; whether a player may travel
/// comes from Core (<see cref="GameWorld.MapTravelBlockOf"/>).
/// </summary>
public sealed class MapTravelChooser
{
    /// <summary>A second click on the same mark within this time travels.</summary>
    public const float DoubleClickSeconds = 0.4f;

    private readonly float _clickDelaySeconds;
    private bool _open;
    private float _openSeconds;
    private int? _lastClicked;
    private float _lastClickTime;

    /// <summary>A choice that ignores clicks for <paramref name="clickDelaySeconds"/> after the map was opened.</summary>
    public MapTravelChooser(float clickDelaySeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clickDelaySeconds);
        _clickDelaySeconds = clickDelaySeconds;
    }

    /// <summary>The chosen destination (a teleporter number), or null.</summary>
    public int? Selected { get; private set; }

    /// <summary>The map is not shown: forget the choice and the last click.</summary>
    public void Close()
    {
        _open = false;
        Selected = null;
    }

    /// <summary>
    /// A frame of <paramref name="frameSeconds"/> with the map page open: moves the choice and returns the destination the
    /// player travels to in this frame, or null. <paramref name="page"/> is the page as the player sees it; it is only
    /// needed in a frame with a click.
    /// </summary>
    public int? Update(
        IReadOnlyList<TravelChoice> choices, MapTravelBlock block, MapTravelControls controls, MapTravelPage? page, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(choices);
        if (!_open)
        {
            _open = true;
            _openSeconds = 0f;
            _lastClicked = null;
        }

        _openSeconds += frameSeconds;
        Selected = MapTravelLayout.Selection(choices, block, Selected);
        if (block != MapTravelBlock.None)
        {
            return null;
        }

        if (controls.Step != 0)
        {
            Selected = TravelCursor.Step(choices, Selected, controls.Step);
        }

        var travel = controls.Confirm;
        if (controls.Click is { } point && page is not null && _openSeconds >= _clickDelaySeconds)
        {
            travel |= Click(choices, page, point);
        }

        return travel && choices.Any(choice => choice.CanTravel && choice.Teleporter.Id == Selected) ? Selected : null;
    }

    // A click on a free mark chooses it; a second click on it soon after, or a click on the button, travels.
    private bool Click(IReadOnlyList<TravelChoice> choices, MapTravelPage page, Vector2 point)
    {
        if (page.Button is { } button && button.Contains(point))
        {
            return true;
        }

        if (MapTravelLayout.SpotAt(page, point) is not { } target)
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
