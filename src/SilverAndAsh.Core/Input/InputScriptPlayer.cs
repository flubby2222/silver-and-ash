using System.Numerics;

namespace SilverAndAsh.Core.Input;

/// <summary>
/// Plays an <see cref="InputScript"/> frame by frame (issue #1194): says which keys and buttons are pressed or held, where the
/// mouse stands and whether the window is to be closed - the answers the real keyboard, mouse and window give to the game,
/// as long as a script runs. The game calls <see cref="BeginFrame"/> once at the start of every drawn frame; everything it asks
/// afterwards is about that frame. Plain logic without Raylib, so the timing is checked without a window.
/// </summary>
public sealed class InputScriptPlayer
{
    private readonly InputScript script;
    private readonly HashSet<string> pressed = [];
    private readonly Dictionary<string, int> heldUntil = new(StringComparer.Ordinal);
    private readonly HashSet<ScriptButton> buttonsPressed = [];
    private readonly Dictionary<ScriptButton, int> buttonsHeldUntil = [];
    private int next;

    /// <summary>Creates the player; no frame has begun yet.</summary>
    public InputScriptPlayer(InputScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        this.script = script;
    }

    /// <summary>The frame that has begun last, counted from 0; -1 before the first <see cref="BeginFrame"/>.</summary>
    public int Frame { get; private set; } = -1;

    /// <summary>Where the mouse stands, in window pixels: (0, 0) until a step moves it, then where the last step left it.</summary>
    public Vector2 MousePosition { get; private set; }

    /// <summary>The mouse movement of this frame that turns the view (a <see cref="LookAction"/>), else zero.</summary>
    public Vector2 MouseDelta { get; private set; }

    /// <summary>The wheel steps of this frame, else 0.</summary>
    public int Wheel { get; private set; }

    /// <summary>True once a <see cref="CloseAction"/> has been played: the window is to be closed.</summary>
    public bool CloseRequested { get; private set; }

    /// <summary>True once every step has been played (also for a script without steps, from the first frame on).</summary>
    public bool Finished => Frame >= 0 && Frame >= script.LastFrame;

    /// <summary>True once <see cref="InputScript.EndFrame"/> has begun: nothing is left to play or to let go.</summary>
    public bool Over => Frame >= 0 && Frame >= script.EndFrame;

    /// <summary>Moves on to the next frame and plays the steps that stand in it.</summary>
    public void BeginFrame()
    {
        Frame++;
        pressed.Clear();
        buttonsPressed.Clear();
        MouseDelta = Vector2.Zero;
        Wheel = 0;
        while (next < script.Steps.Count && script.Steps[next].Frame <= Frame)
        {
            Play(script.Steps[next].Action);
            next++;
        }
    }

    /// <summary>True in the one frame in which the key (a name from <see cref="InputScript.KeyNames"/>) goes down.</summary>
    public bool IsKeyPressed(string key) => pressed.Contains(key);

    /// <summary>True while the key is held: from its press for the number of frames the step asked for.</summary>
    public bool IsKeyDown(string key) => heldUntil.TryGetValue(key, out var until) && Frame < until;

    /// <summary>True in the one frame in which the button goes down.</summary>
    public bool IsButtonPressed(ScriptButton button) => buttonsPressed.Contains(button);

    /// <summary>True while the button is held: from its press for the number of frames the step asked for.</summary>
    public bool IsButtonDown(ScriptButton button) => buttonsHeldUntil.TryGetValue(button, out var until) && Frame < until;

    private void Play(ScriptAction action)
    {
        switch (action)
        {
            case KeyAction key:
                pressed.Add(key.Key);
                heldUntil[key.Key] = Frame + key.Hold;
                break;
            case ClickAction click:
                MousePosition = new Vector2(click.X, click.Y);
                buttonsPressed.Add(click.Button);
                buttonsHeldUntil[click.Button] = Frame + click.Hold;
                break;
            case MoveAction move:
                MousePosition = new Vector2(move.X, move.Y);
                break;
            case LookAction look:
                MouseDelta += new Vector2(look.X, look.Y);
                break;
            case WheelAction wheel:
                Wheel += wheel.Steps;
                break;
            case CloseAction:
                CloseRequested = true;
                break;
        }
    }
}
