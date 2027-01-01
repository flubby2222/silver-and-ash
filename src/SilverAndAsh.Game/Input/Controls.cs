using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Game.Input;

/// <summary>
/// Where the game asks for the keyboard, the mouse and the window's focus and close button (issue #1194). Without an input script
/// these are Raylib's own answers. With <c>--input-script</c> (debug version) they come from the script instead: the real
/// keyboard and mouse are not read, the window counts as focused (so it does not open the pause menu when another window
/// has the focus, issue #428) and the mouse is not captured - a test drive then neither needs the foreground nor bothers
/// the person at the computer. Every input of the game goes through here, so a script reaches menus, pause, F5 and the
/// settings the way real keys do; a source test holds that no other file asks Raylib directly. Like Raylib itself this is
/// the one window-wide state of the host, set once before the loop starts (<see cref="UseScript"/>) and never during play.
/// </summary>
internal static class Controls
{
    private static InputScriptPlayer? script;

    /// <summary>True while an input script stands in for the keyboard and the mouse.</summary>
    public static bool Scripted => script is not null;

    /// <summary>The script that plays the inputs from now on; null (the start) leaves them to the real devices.</summary>
    /// <exception cref="InvalidOperationException">If a key name a script may use is no Raylib key: a typo in the list, found at the start.</exception>
    public static void UseScript(InputScriptPlayer? player)
    {
        foreach (var name in InputScript.KeyNames)
        {
            if (!Enum.TryParse<KeyboardKey>(name, out _))
            {
                throw new InvalidOperationException($"The input script key '{name}' is no Raylib key.");
            }
        }

        script = player;
    }

    /// <summary>Starts a drawn frame: the script moves on to its next frame. Nothing to do without a script.</summary>
    public static void BeginFrame() => script?.BeginFrame();

    /// <summary>True once the script has played its last step; false without a script.</summary>
    public static bool ScriptFinished => script?.Finished ?? false;

    /// <summary>True once the script has also let go of everything it held (<see cref="InputScriptPlayer.Over"/>); false without one.</summary>
    public static bool ScriptOver => script?.Over ?? false;

    /// <summary>The frame the script is in, counted from 0; -1 without one.</summary>
    public static int ScriptFrame => script?.Frame ?? -1;

    /// <summary>The key went down in this frame.</summary>
    public static bool IsKeyPressed(KeyboardKey key) => script is null ? Raylib.IsKeyPressed(key) : script.IsKeyPressed(key.ToString());

    /// <summary>The key is held.</summary>
    public static bool IsKeyDown(KeyboardKey key) => script is null ? Raylib.IsKeyDown(key) : script.IsKeyDown(key.ToString());

    /// <summary>The mouse button went down in this frame.</summary>
    public static bool IsMouseButtonPressed(MouseButton button) =>
        script is null ? Raylib.IsMouseButtonPressed(button) : ScriptButtonOf(button) is { } own && script.IsButtonPressed(own);

    /// <summary>The mouse button is held.</summary>
    public static bool IsMouseButtonDown(MouseButton button) =>
        script is null ? Raylib.IsMouseButtonDown(button) : ScriptButtonOf(button) is { } own && script.IsButtonDown(own);

    /// <summary>Where the mouse stands in the window, in pixels.</summary>
    public static Vector2 GetMousePosition() => script is null ? Raylib.GetMousePosition() : script.MousePosition;

    /// <summary>How far the mouse has moved since the last frame, in pixels.</summary>
    public static Vector2 GetMouseDelta() => script is null ? Raylib.GetMouseDelta() : script.MouseDelta;

    /// <summary>How far the mouse wheel has turned in this frame (negative: towards you).</summary>
    public static float GetMouseWheelMove() => script is null ? Raylib.GetMouseWheelMove() : script.Wheel;

    /// <summary>The window has the focus and Windows shows it in front; always, while a script plays.</summary>
    public static bool IsWindowFocused() =>
        FocusPause.InFront(Scripted, Raylib.IsWindowFocused(), WindowHandle(), ForegroundWindow());

    /// <summary>The window is to close: its X button was pressed, or the script has a <c>close</c> step.</summary>
    public static bool WindowShouldClose() => Raylib.WindowShouldClose() || (script?.CloseRequested ?? false);

    // Windows' own handles for FocusPause.InFront; zero (unknown) anywhere else, where there is no user32 to ask.
    private static unsafe nint WindowHandle() => OperatingSystem.IsWindows() ? (nint)Raylib.GetWindowHandle() : 0;

    private static nint ForegroundWindow() => OperatingSystem.IsWindows() ? GetForegroundWindow() : 0;

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private static ScriptButton? ScriptButtonOf(MouseButton button) => button switch
    {
        MouseButton.Left => ScriptButton.Left,
        MouseButton.Right => ScriptButton.Right,
        _ => null,
    };
}
