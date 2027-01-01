namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Whether the picture of the world is drawn anew in a frame (issue #1851). In the pause menu the world stands, and so does
/// its picture: the last one stays on the screen, with nothing of it stepped on, so no pixel changes and everything goes on
/// from exactly there. Only what would leave that picture wrong draws it once more: another window size, another setting of
/// the player, another world, or no picture yet.
/// </summary>
public sealed class StandingPicture
{
    private (object World, int Width, int Height, GameSettings Settings)? _drawn;

    /// <summary>The seconds of a frame that the picture moves on by: none in the pause menu.</summary>
    public static float Seconds(bool paused, float frameSeconds) => paused ? 0f : frameSeconds;

    /// <summary>
    /// Once per frame of a run: true if the views are to be stepped and the world drawn. Without <paramref name="paused"/>
    /// always; with it only if <paramref name="world"/>, the window's size or <paramref name="settings"/> differ from what
    /// the picture on the screen was drawn with.
    /// </summary>
    public bool Draws(bool paused, object world, int windowWidth, int windowHeight, GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(settings);
        var now = (world, windowWidth, windowHeight, settings);
        if (paused && _drawn == now)
        {
            return false;
        }

        _drawn = now;
        return true;
    }
}
