using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The flash in the eyes of an enemy that can be countered (issue #1087): it is there exactly while its
/// <see cref="CounterWindow"/> is open - it begins in the tick the window opens and is gone with the attack or the counter.
/// Quick up, quick away: after half of the window only an ember in each eye is left, which says that it still stands open.
/// Hard steps, no soft fading (art bible, "Effekte"). Its form: <see cref="CounterStarShape"/>, the eyes: <see cref="EnemyEyes"/>.
/// Provisional until the playtest.
/// </summary>
public static class CounterStar
{
    // Up to which share of the window which size: the burst, the full flash, two steps down, the ember.
    private static readonly (float Until, float Size)[] Steps = [(0.05f, 0.75f), (0.33f, 1f), (0.44f, 0.6f), (0.55f, 0.3f), (1f, 0.08f)];

    /// <summary>
    /// How far the rays of an enemy with this <paramref name="window"/> reach: 1 at their longest, 0 for no flash. A dead
    /// enemy has none, unless it still stands in the picture (<paramref name="stillStands"/>, <see cref="HitStop.Stands"/>):
    /// then the flash stands with it.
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
