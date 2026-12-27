using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The star that flashes in the eyes of an enemy that can be countered (issue #1087): it is there exactly while its
/// <see cref="CounterWindow"/> is open - it begins in the tick the window opens and is gone with the attack or the counter.
/// It bursts open and shrinks in hard steps, so the first picture already shows it big; no soft fading (art bible,
/// "Effekte"). Provisional until the playtest.
/// </summary>
public static class CounterStar
{
    // Up to which share of the window which size: the burst, the full star, two steps down.
    private static readonly (float Until, float Size)[] Steps = [(0.13f, 0.75f), (0.47f, 1f), (0.73f, 0.7f), (1f, 0.45f)];

    /// <summary>
    /// How big the star of an enemy with this <paramref name="window"/> is drawn: 1 at its biggest, 0 for none. A dead
    /// enemy has none, unless it still stands in the picture (<paramref name="stillStands"/>, <see cref="HitStop.Stands"/>):
    /// then the star stands with it.
    /// </summary>
    public static float Size(CounterWindow window, bool isDead = false, bool stillStands = false)
    {
        if (!window.IsOpen || (isDead && !stillStands))
        {
            return 0f;
        }

        return Steps.First(step => window.Progress < step.Until).Size;
    }
}
