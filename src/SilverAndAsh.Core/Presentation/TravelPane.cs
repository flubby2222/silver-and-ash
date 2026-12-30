using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The passage of a traveller from one teleporter to another (issue #1808, "a mirror pane passes through him"): for
/// <see cref="Duration"/> ticks a first edge sweeps over the picture and leaves the place left behind it as its own
/// silver reflection, then a second edge follows and leaves the destination. Only the picture of the player who travels;
/// the world goes on as always. Pure presentation: the travel itself has already happened in the tick of the event.
/// </summary>
public sealed class TravelPane(int playerId)
{
    /// <summary>Ticks from the first picture after the travel to the last one with the pane (0.75 s).</summary>
    public const int Duration = 45;

    /// <summary>Ticks in which the first edge crosses the picture.</summary>
    public const int SweepTicks = 18;

    /// <summary>Ticks the reflection stands alone before the second edge starts.</summary>
    public const int HoldTicks = 6;

    /// <summary>How far the edges slant: pixels to the right for every pixel down from the middle of the picture.</summary>
    public const float Slant = 0.2f;

    // Both edges start and end this far outside the picture, so their bevel is never cut off at rest.
    private const float Margin = 70f;

    /// <summary>The tick of the latest travel of this player; null before the first one.</summary>
    public long? Start { get; private set; }

    /// <summary>Notes a travel of this player at <paramref name="ticks"/> of the world; other events change nothing.</summary>
    public void OnEvent(GameEvent gameEvent, long ticks)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);
        if (gameEvent is PlayerTeleported travel && travel.PlayerId == playerId)
        {
            Start = ticks;
        }
    }

    /// <summary>Ticks since the travel while the pane passes, else null.</summary>
    public int? AgeAt(long ticks) => ticks - Start is >= 0 and < Duration and var age ? (int)age : null;

    /// <summary>Where the first edge crosses the middle line of a picture <paramref name="width"/> pixels wide.</summary>
    public static float FirstEdge(int age, int width) => Sweep((age + 1f) / SweepTicks, width);

    /// <summary>The same for the second edge; null before it starts - until then the destination is not to be seen.</summary>
    public static float? SecondEdge(int age, int width) =>
        age + 1 > SweepTicks + HoldTicks
            ? Sweep((age + 1f - SweepTicks - HoldTicks) / (Duration - SweepTicks - HoldTicks), width)
            : null;

    private static float Sweep(float share, int width)
    {
        var t = Math.Clamp(share, 0f, 1f);
        return -Margin + ((width + (2f * Margin)) * t * t * (3f - (2f * t)));
    }
}
