using System.Globalization;

namespace SilverAndAsh.Core.Input;

/// <summary>A mouse button of an input script.</summary>
public enum ScriptButton
{
    /// <summary>The left button.</summary>
    Left,

    /// <summary>The right button.</summary>
    Right,
}

/// <summary>One thing an input script does at its frame.</summary>
public abstract record ScriptAction;

/// <summary>Presses <see cref="Key"/> (a name from <see cref="InputScript.KeyNames"/>) and holds it for <see cref="Hold"/> frames.</summary>
public sealed record KeyAction(string Key, int Hold) : ScriptAction;

/// <summary>Moves the mouse to (<see cref="X"/>, <see cref="Y"/>) in window pixels, presses <see cref="Button"/> and holds it for <see cref="Hold"/> frames.</summary>
public sealed record ClickAction(ScriptButton Button, float X, float Y, int Hold) : ScriptAction;

/// <summary>Moves the mouse to (<see cref="X"/>, <see cref="Y"/>) in window pixels and leaves it there.</summary>
public sealed record MoveAction(float X, float Y) : ScriptAction;

/// <summary>Turns the view as a mouse movement of (<see cref="X"/>, <see cref="Y"/>) pixels would, in this one frame.</summary>
public sealed record LookAction(float X, float Y) : ScriptAction;

/// <summary>Turns the mouse wheel by <see cref="Steps"/> (negative: towards you), in this one frame.</summary>
public sealed record WheelAction(int Steps) : ScriptAction;

/// <summary>Closes the window, like its X button.</summary>
public sealed record CloseAction : ScriptAction;

/// <summary>One line of an input script: what happens in which frame, and where in the file it stands.</summary>
public sealed record ScriptStep(int Frame, ScriptAction Action, int Line);

/// <summary>
/// A script of inputs for the running game (<c>--input-script &lt;file&gt;</c>, issue #1194): what the keyboard and the mouse do,
/// frame by frame, so that a test drive needs neither the real keyboard and mouse nor a window in front. Plain text without
/// Raylib - reading and checking is done here, the playing in <see cref="InputScriptPlayer"/>, the hookup to the window in
/// the game project. The format is described in docs/eingabe-skript.md.
/// </summary>
public sealed class InputScript
{
    /// <summary>The longest a key or a button can be held, in frames (10 minutes at 60 frames a second).</summary>
    public const int LongestHold = 36000;

    /// <summary>The last frame a step can stand in (about 4.6 hours at 60 frames a second).</summary>
    public const int LastFrameAllowed = 1_000_000;

    /// <summary>
    /// The keys the game reads, spelled as Raylib names them. A script can use only these: a typo is better found
    /// before the window opens than as a key that does nothing.
    /// </summary>
    public static IReadOnlyList<string> KeyNames { get; } =
    [
        "Escape", "Enter", "KpEnter", "Space", "Tab", "Up", "Down", "Left", "Right", "LeftShift", "LeftAlt", "RightAlt",
        "W", "A", "S", "D", "Q", "E", "F", "G", "X", "R", "T", "N", "K", "L", "F5", "F9",
        "One", "Two", "Three", "Four", "Kp1", "Kp2", "Kp3", "Kp4",
    ];

    private static readonly Dictionary<string, string> KeysByLowerName =
        KeyNames.ToDictionary(name => name.ToLowerInvariant(), StringComparer.Ordinal);

    /// <summary>One entry per word of the script and the way to read its arguments; a new word is one more row.</summary>
    private static readonly IReadOnlyDictionary<string, Func<IReadOnlyList<string>, ScriptAction>> Words =
        new Dictionary<string, Func<IReadOnlyList<string>, ScriptAction>>(StringComparer.Ordinal)
        {
            ["key"] = ReadKey,
            ["click"] = ReadClick,
            ["move"] = ReadMove,
            ["look"] = ReadLook,
            ["wheel"] = ReadWheel,
            ["close"] = ReadClose,
        };

    private InputScript(string name, IReadOnlyList<ScriptStep> steps)
    {
        Name = name;
        Steps = steps;
    }

    /// <summary>What the script is called in messages (the file name as it was given).</summary>
    public string Name { get; }

    /// <summary>The steps, in the order of their frames.</summary>
    public IReadOnlyList<ScriptStep> Steps { get; }

    /// <summary>The frame of the last step; -1 for a script without steps.</summary>
    public int LastFrame => Steps.Count == 0 ? -1 : Steps[^1].Frame;

    /// <summary>
    /// The first frame in which the script has nothing left to do: every step is played and every key and button it holds
    /// is let go again, so the game has seen that too. 0 for a script without steps.
    /// </summary>
    public int EndFrame => Steps.Count == 0 ? 0 : Steps.Max(step => step.Frame + Lasts(step.Action));

    /// <summary>The words a script line can start with after its frame, for messages.</summary>
    public static string KnownWords => string.Join(", ", Words.Keys);

    /// <summary>Reads the script in <paramref name="path"/>.</summary>
    /// <exception cref="InputScriptException">If the file cannot be read or a line is wrong; the message names file and line.</exception>
    public static InputScript Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new InputScriptException($"Input script '{path}' not found.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InputScriptException($"Input script '{path}' cannot be read: {exception.Message}");
        }

        return Parse(text, path);
    }

    /// <summary>Reads a script from its <paramref name="text"/>; <paramref name="name"/> stands in the messages.</summary>
    /// <exception cref="InputScriptException">If a line is wrong; the message names the script and the line.</exception>
    public static InputScript Parse(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(name);
        var steps = new List<ScriptStep>();
        var previous = 0;
        var lineNumber = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNumber++;
            var words = SplitLine(raw);
            if (words.Count == 0)
            {
                continue;
            }

            try
            {
                var frame = ReadFrame(words[0], previous);
                if (words.Count < 2)
                {
                    throw new FormatException($"nothing to do in frame {frame}. Words: {KnownWords}.");
                }

                if (!Words.TryGetValue(words[1], out var read))
                {
                    throw new FormatException($"unknown word '{words[1]}'. Words: {KnownWords}.");
                }

                steps.Add(new ScriptStep(frame, read(words.Skip(2).ToList()), lineNumber));
                previous = frame;
            }
            catch (FormatException problem)
            {
                throw new InputScriptException($"Input script '{name}', line {lineNumber}: {problem.Message}");
            }
        }

        return new InputScript(name, steps);
    }

    // How many frames a step is at work: a key or button as long as it is held, anything else its one frame.
    private static int Lasts(ScriptAction action) => action switch
    {
        KeyAction key => key.Hold,
        ClickAction click => click.Hold,
        _ => 1,
    };

    // Everything after '#' is a comment; the rest is split at blanks.
    private static List<string> SplitLine(string raw)
    {
        var hash = raw.IndexOf('#', StringComparison.Ordinal);
        var line = hash >= 0 ? raw[..hash] : raw;
        return line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    // "120" is frame 120, "+30" is 30 frames after the line before (the first line counts from frame 0).
    private static int ReadFrame(string text, int previous)
    {
        var relative = text.StartsWith('+');
        if (!int.TryParse(relative ? text[1..] : text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number > LastFrameAllowed)
        {
            throw new FormatException($"'{text}' is not a frame. A frame is a whole number from 0 to {LastFrameAllowed}, or '+<n>' after the line before.");
        }

        var frame = relative ? previous + number : number;
        if (frame > LastFrameAllowed)
        {
            throw new FormatException($"frame {frame} is after the last allowed frame {LastFrameAllowed}.");
        }

        if (frame < previous)
        {
            throw new FormatException($"frame {frame} comes after frame {previous}: the lines must go forward in time.");
        }

        return frame;
    }

    private static ScriptAction ReadKey(IReadOnlyList<string> arguments)
    {
        var (positional, hold) = SplitHold(arguments, "key", "key <name> [hold=<frames>]");
        if (positional.Count != 1)
        {
            throw new FormatException("'key' needs one key name, e.g. 'key Enter' or 'key W hold=30'.");
        }

        if (!KeysByLowerName.TryGetValue(positional[0].ToLowerInvariant(), out var key))
        {
            throw new FormatException($"unknown key '{positional[0]}'. Keys: {string.Join(", ", KeyNames)}.");
        }

        return new KeyAction(key, hold);
    }

    private static ScriptAction ReadClick(IReadOnlyList<string> arguments)
    {
        var (positional, hold) = SplitHold(arguments, "click", "click <left|right> <x> <y> [hold=<frames>]");
        if (positional.Count != 3 || !Enum.TryParse<ScriptButton>(positional[0], ignoreCase: true, out var button)
            || !Enum.IsDefined(button) || !char.IsLetter(positional[0][0]) || positional[0].Contains(','))
        {
            throw new FormatException("'click' needs a button and a place, e.g. 'click left 640 360'.");
        }

        var (x, y) = ReadPlace(positional[1], positional[2], "click");
        return new ClickAction(button, x, y, hold);
    }

    private static ScriptAction ReadMove(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 2)
        {
            throw new FormatException("'move' needs a place, e.g. 'move 640 360'.");
        }

        var (x, y) = ReadPlace(arguments[0], arguments[1], "move");
        return new MoveAction(x, y);
    }

    private static ScriptAction ReadLook(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 2)
        {
            throw new FormatException("'look' needs a movement in pixels, e.g. 'look 40 -10'.");
        }

        var (x, y) = ReadPlace(arguments[0], arguments[1], "look", allowNegative: true);
        return new LookAction(x, y);
    }

    private static ScriptAction ReadWheel(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1 || !int.TryParse(arguments[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var steps)
            || steps == 0 || Math.Abs(steps) > 100)
        {
            throw new FormatException("'wheel' needs a number of steps from -100 to 100 (not 0), e.g. 'wheel -1'.");
        }

        return new WheelAction(steps);
    }

    private static ScriptAction ReadClose(IReadOnlyList<string> arguments) =>
        arguments.Count == 0 ? new CloseAction() : throw new FormatException("'close' takes nothing after it.");

    // The "hold=<frames>" among the arguments (default 1 frame) and the other arguments in their order.
    private static (List<string> Positional, int Hold) SplitHold(IReadOnlyList<string> arguments, string word, string usage)
    {
        var positional = new List<string>();
        var hold = 1;
        foreach (var argument in arguments)
        {
            if (!argument.StartsWith("hold=", StringComparison.Ordinal))
            {
                positional.Add(argument);
            }
            else if (!int.TryParse(argument[5..], NumberStyles.None, CultureInfo.InvariantCulture, out hold) || hold is < 1 or > LongestHold)
            {
                throw new FormatException($"'{word}': '{argument}' is not a hold time. Use {usage} with 1 to {LongestHold} frames.");
            }
        }

        return (positional, hold);
    }

    private static (float X, float Y) ReadPlace(string x, string y, string word, bool allowNegative = false)
    {
        var style = allowNegative ? NumberStyles.AllowLeadingSign : NumberStyles.None;
        if (!int.TryParse(x, style, CultureInfo.InvariantCulture, out var px) || !int.TryParse(y, style, CultureInfo.InvariantCulture, out var py)
            || Math.Abs(px) > 100_000 || Math.Abs(py) > 100_000)
        {
            throw new FormatException($"'{word}': '{x} {y}' is not a pair of whole numbers{(allowNegative ? string.Empty : " from 0")} (pixels).");
        }

        return (px, py);
    }
}

/// <summary>An input script that cannot be read or has a wrong line; the message says which file and which line.</summary>
public sealed class InputScriptException : ArgumentException
{
    /// <summary>Creates the exception with the finished message.</summary>
    public InputScriptException(string message)
        : base(message)
    {
    }
}
