namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the arrow keys do on the end screen (issue #1690): while every line is in view Up and Down choose the button;
/// while the list turns they turn it, and Left and Right choose the button.
/// </summary>
/// <param name="Turn">Rows the list turns by; positive: further down.</param>
/// <param name="Move">Buttons the choice moves by; positive: further down.</param>
public readonly record struct EndScreenKeys(int Turn, int Move)
{
    public static EndScreenKeys For(bool turns, bool up, bool down, bool left, bool right)
    {
        var vertical = (down ? 1 : 0) - (up ? 1 : 0);
        var sideways = (right ? 1 : 0) - (left ? 1 : 0);
        return turns ? new EndScreenKeys(vertical, sideways) : new EndScreenKeys(0, vertical);
    }
}
