using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What one frame of input does to the end screen (issue #1690): where its list stands afterwards and by how many buttons
/// the choice moves. The Game project reads mouse and keys, asks here and hands the answer to its menu.
/// </summary>
/// <param name="FirstRow">The first line of the list in view after this frame.</param>
/// <param name="Move">Buttons the choice moves by; positive: further down.</param>
public readonly record struct EndScreenFrame(int FirstRow, int Move)
{
    /// <summary>
    /// The frame for the screen <paramref name="place"/> with <paramref name="lines"/> lines, the list standing at
    /// <paramref name="firstRow"/>, the pointer at <paramref name="pointer"/>, the wheel turned by <paramref name="wheel"/>
    /// and the arrow keys pressed this frame.
    /// </summary>
    public static EndScreenFrame For(
        EndScreenPlacement place, int windowWidth, int lines, int firstRow, Vector2 pointer, float wheel,
        bool up, bool down, bool left, bool right)
    {
        var keys = EndScreenKeys.For(place.RowsShown < lines, up, down, left, right);
        return new EndScreenFrame(
            EndScreenLayout.Turn(place, windowWidth, lines, firstRow, pointer, wheel, keys.Turn), keys.Move);
    }
}
