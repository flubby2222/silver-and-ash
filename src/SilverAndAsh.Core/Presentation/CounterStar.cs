using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The flash in the eyes of an enemy that can be countered (issue #1087): it is there exactly while its
/// <see cref="CounterWindow"/> is open - it begins in the tick the window opens and is gone with the attack or the counter.
/// Quick up, quick away: after a sixth of a second only an ember in each eye is left, which says that it still stands open.
/// The burst lasts as long however long the window is; only the ember lasts with the window. Hard steps, no soft fading (art bible, "Effekte"). Its form: <see cref="CounterStarShape"/>, the eyes: <see cref="EnemyEyes"/>.
/// Provisional until the playtest.
/// </summary>
public static class CounterStar
{
    // Until which tick after the window has opened which size: the burst, the full flash, two steps down; then the ember.
    private static readonly (int Until, float Size)[] Steps = [(1, 0.75f), (6, 1f), (8, 0.6f), (10, 0.3f)];
    private const float Ember = 0.08f;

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

        var open = window.Ticks - window.TicksLeft;
        foreach (var (until, size) in Steps)
        {
            if (open < until)
            {
                return size;
            }
        }

        return Ember;
    }
}
