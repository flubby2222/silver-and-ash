using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Input;

/// <summary>
/// Translates keyboard and mouse (via Raylib) into a <see cref="PlayerInput"/> for Core,
/// and manages whether the mouse is "captured" by the window.
/// </summary>
internal sealed class RaylibInput
{
    // After capturing or releasing the mouse, Raylib reports one big jump in mouse movement.
    // Ignoring the very next frame's delta avoids the view snapping around.
    private bool _ignoreNextMouseDelta = true;

    // The left click that captures the mouse must not also swing the blade.
    private readonly CaptureClickFilter _captureClick = new();

    /// <summary>
    /// True while the mouse is captured: the cursor is hidden and every movement turns the view.
    /// </summary>
    public bool IsMouseCaptured { get; private set; }

    /// <summary>Captures the mouse (hides the cursor, mouse movement turns the view).</summary>
    public void CaptureMouse()
    {
        // An input script has its own mouse: the real cursor stays where it is, free for the person at the computer (issue #1194).
        if (!Controls.Scripted)
        {
            Raylib.DisableCursor();
        }

        IsMouseCaptured = true;
        _ignoreNextMouseDelta = true;
        _captureClick.MouseCaptured();
    }

    /// <summary>Releases the mouse (normal cursor again, the view stays still).</summary>
    public void ReleaseMouse()
    {
        if (!Controls.Scripted)
        {
            Raylib.EnableCursor();
        }

        IsMouseCaptured = false;
        _ignoreNextMouseDelta = true;
    }

    /// <summary>
    /// Reads the input of the current frame. Whether the mouse is captured decides the game (captured while
    /// playing; free on the title screen, in the Esc menu and while a bonus is chosen).
    /// <paramref name="keysWithFreeMouse"/>: the mouse is free for a window in the running game (the bonus choice) -
    /// keys still count (you walk on while choosing), the mouse neither turns the view nor attacks.
    /// <paramref name="quickSwapOpen"/>: Q is held and the bag lies open (issue #1634), so a digit names a bag place.
    /// </summary>
    public PlayerInput Read(bool keysWithFreeMouse = false, bool quickSwapOpen = false)
    {
        var look = Vector2.Zero;
        if (IsMouseCaptured && !_ignoreNextMouseDelta)
        {
            look = Controls.GetMouseDelta();
        }

        _ignoreNextMouseDelta = false;

        if (!IsMouseCaptured && keysWithFreeMouse)
        {
            return new PlayerInput(
                ReadMoveKeys(), Vector2.Zero,
                Jump: Controls.IsKeyDown(KeyboardKey.Space),
                Dash: Controls.IsKeyDown(KeyboardKey.LeftShift),
                Interact: Controls.IsKeyPressed(KeyboardKey.F),
                Reload: Controls.IsKeyDown(KeyboardKey.R));
        }

        // With the mouse released the player is "away from the game": no walking or jumping either.
        if (!IsMouseCaptured)
        {
            return PlayerInput.None;
        }

        var digit = QuickSwapRules.Digit(ReadDigitKeys(), quickSwapOpen);
        return new PlayerInput(
            ReadMoveKeys(),
            look,
            Jump: Controls.IsKeyDown(KeyboardKey.Space),
            Dash: Controls.IsKeyDown(KeyboardKey.LeftShift),
            Melee: _captureClick.Filter(Controls.IsMouseButtonDown(MouseButton.Left)),
            Shoot: Controls.IsMouseButtonDown(MouseButton.Right),
            Interact: Controls.IsKeyPressed(KeyboardKey.F),
            Reload: Controls.IsKeyDown(KeyboardKey.R),
            SelectSlot: digit.SelectSlot,
            CycleSlot: ReadWheel(),
            QuickSwap: digit.QuickSwap);
    }

    // 1 to 6 pressed this frame, as 0 to 5; what it means depends on the quick swap (QuickSwapRules).
    private static int? ReadDigitKeys() =>
        Controls.IsKeyPressed(KeyboardKey.One) ? 0
        : Controls.IsKeyPressed(KeyboardKey.Two) ? 1
        : Controls.IsKeyPressed(KeyboardKey.Three) ? 2
        : Controls.IsKeyPressed(KeyboardKey.Four) ? 3
        : Controls.IsKeyPressed(KeyboardKey.Five) ? 4
        : Controls.IsKeyPressed(KeyboardKey.Six) ? 5
        : null;

    // Mouse wheel this frame: towards you (down) = the next weapon, away (up) = the one before.
    private static int ReadWheel()
    {
        var wheel = Controls.GetMouseWheelMove();
        return wheel < 0f ? 1 : wheel > 0f ? -1 : 0;
    }

    private static Vector2 ReadMoveKeys()
    {
        var move = Vector2.Zero;
        if (Controls.IsKeyDown(KeyboardKey.W))
        {
            move.Y += 1f;
        }

        if (Controls.IsKeyDown(KeyboardKey.S))
        {
            move.Y -= 1f;
        }

        if (Controls.IsKeyDown(KeyboardKey.D))
        {
            move.X += 1f;
        }

        if (Controls.IsKeyDown(KeyboardKey.A))
        {
            move.X -= 1f;
        }

        return move;
    }
}
