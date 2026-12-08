namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A tick mark on the life bar (issue #435): <paramref name="X"/> columns right of the bar's left end, long on every
/// fourth one (<see cref="LifeBar.LongTickEvery"/>), dark while it lies over the filled part (<paramref name="IsOverFill"/>), grey over the empty part.
/// </summary>
public readonly record struct LifeBarTick(int X, bool IsLong, bool IsOverFill);

/// <summary>
/// The shape of the life bar (issue #435, layout B): <paramref name="Length"/> columns with its right end cap,
/// <paramref name="Filled"/> columns of the bar before the cap filled from the left, the cap itself filled only while
/// <paramref name="IsFull"/>, and the tick marks.
/// </summary>
public sealed record LifeBarShape(int Length, int Filled, bool IsFull, IReadOnlyList<LifeBarTick> Ticks);

/// <summary>The life bar that grows with the highest health: pure arithmetic, the HUD layout places its parts.</summary>
public static class LifeBar
{
    /// <summary>
    /// What one tick mark stands for (issue #972): 25 points of health, whatever the highest health is. A display value of
    /// the HUD, not a balancing value; a higher maximum adds tick marks, it never changes this.
    /// </summary>
    public const int HealthPerTick = 25;

    /// <summary>Every so many tick marks one is long - every fourth one, so a long tick stands for 100 points.</summary>
    public const int LongTickEvery = 4;

    /// <summary>
    /// The life bar of a player with the highest health <paramref name="maxLife"/> and <paramref name="life"/> of it left
    /// (0 to 1), one column per point of health, between the end caps <paramref name="capWidth"/> wide and at most
    /// <paramref name="longest"/> long. The fill runs between the two caps and stands for the whole of
    /// <paramref name="maxLife"/>; a tick mark stands at every <paramref name="lifePerTick"/> points of health
    /// (<see cref="HealthPerTick"/> in the game) where the fill reaches that many points, none without a step and none
    /// on the right cap.
    /// </summary>
    public static LifeBarShape Shape(int maxLife, float life, int lifePerTick, int capWidth, int longest)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capWidth);
        ArgumentOutOfRangeException.ThrowIfLessThan(longest, (2 * capWidth) + 1);

        var length = Math.Clamp(maxLife, (2 * capWidth) + 1, longest);
        var inner = length - (2 * capWidth);
        var share = float.IsNaN(life) ? 0f : Math.Clamp(life, 0f, 1f);
        var reached = (int)MathF.Round(inner * share, MidpointRounding.AwayFromZero);
        var isFull = share > 0f && reached == inner;
        var edge = capWidth + reached;
        var filled = share <= 0f ? 0 : edge;

        var ticks = new List<LifeBarTick>();
        if (lifePerTick > 0 && maxLife > 0)
        {
            for (var i = 1; lifePerTick * i < maxLife; i++)
            {
                var x = TickColumn(lifePerTick * i, maxLife, capWidth, inner);
                if (x >= length - capWidth)
                {
                    break;
                }

                ticks.Add(new LifeBarTick(x, i % LongTickEvery == 0, x < filled));
            }
        }

        return new LifeBarShape(length, filled, isFull, ticks);
    }

    /// <summary>
    /// The column, counted from the bar's left end, where <paramref name="health"/> points of
    /// <paramref name="maxLife"/> end: the fill's <paramref name="inner"/> columns between the caps stand for all of
    /// <paramref name="maxLife"/>, so a tick mark and the fill's edge at the same health are in the same place (issue #972).
    /// </summary>
    public static int TickColumn(int health, int maxLife, int capWidth, int inner) =>
        capWidth + (int)MathF.Round((float)health * inner / maxLife, MidpointRounding.AwayFromZero);
}
