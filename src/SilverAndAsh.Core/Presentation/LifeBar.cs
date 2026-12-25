namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A tick mark on the life bar (issue #435): <paramref name="X"/> columns right of the bar's left end, long on every
/// fourth one (<see cref="LifeBar.LongTickEvery"/>), dark while it lies over the filled part (<paramref name="IsOverFill"/>), grey over the empty part.
/// </summary>
public readonly record struct LifeBarTick(int X, bool IsLong, bool IsOverFill);

/// <summary>
/// The shape of the life bar (issue #435, layout B): <paramref name="Length"/> columns with its right end cap,
/// <paramref name="Filled"/> columns of the bar before the cap filled from the left, the cap itself filled only while
/// <paramref name="IsFull"/>, the tick marks, and the columns of the rivets on the frame's lower rim (issue #1058).
/// </summary>
public sealed record LifeBarShape(int Length, int Filled, bool IsFull, IReadOnlyList<LifeBarTick> Ticks, IReadOnlyList<int> Rivets);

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
    /// Where the first rivet of the frame stands (issue #1058): half way between two long tick marks, that is at 50 points
    /// of health, then every <see cref="HealthPerTick"/> times <see cref="LongTickEvery"/> points (150, 250 ...), so each
    /// rivet sits under the tick mark in the middle between two long ones.
    /// </summary>
    public const int FirstRivetHealth = HealthPerTick * LongTickEvery / 2;

    /// <summary>
    /// The highest health at which the bar is <see cref="ReferenceLength"/> columns long (issue #973): the highest health a
    /// run starts with. A display value of the HUD, not a balancing value; another start health only shifts the curve.
    /// </summary>
    public const int ReferenceLife = 100;

    /// <summary>The length of the bar, caps included, at <see cref="ReferenceLife"/> (lance of issue #1630: its glass starts under the shield).</summary>
    public const int ReferenceLength = 144;

    /// <summary>
    /// How many columns the bar grows when the highest health grows by a factor of e (issue #973): the length is
    /// <see cref="ReferenceLength"/> plus this times the natural logarithm of the health over <see cref="ReferenceLife"/>, so every
    /// upgrade lengthens the bar less than the one before.
    /// </summary>
    public const float GrowthPerLogStep = 70.2f;

    /// <summary>
    /// The longest the bar ever gets, caps included, whatever the highest health is (issue #973). Chosen so that the
    /// boss bar stays in the middle of the narrowest canvas next to the longest life bar (tested in HudLayoutTests) and
    /// above the length at the highest health a run can reach (tested in LifeBarTests).
    /// </summary>
    public const int LongestLength = 204;

    /// <summary>
    /// The life bar of a player with the highest health <paramref name="maxLife"/> and <paramref name="life"/> of it left
    /// (0 to 1), as long as <see cref="Length"/> says, between the end caps <paramref name="capWidth"/> wide and at most
    /// <paramref name="longest"/> long. The fill runs between the two caps and stands for the whole of
    /// <paramref name="maxLife"/>; a tick mark stands at every <paramref name="lifePerTick"/> points of health
    /// (<see cref="HealthPerTick"/> in the game) where the fill reaches that many points, none without a step and none
    /// on the right cap.
    /// </summary>
    public static LifeBarShape Shape(int maxLife, float life, int lifePerTick, int capWidth, int longest)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capWidth);
        ArgumentOutOfRangeException.ThrowIfLessThan(longest, (2 * capWidth) + 1);

        var length = Length(maxLife, capWidth, longest);
        var inner = length - (2 * capWidth);
        var share = float.IsNaN(life) ? 0f : Math.Clamp(life, 0f, 1f);
        var reached = (int)MathF.Round(inner * share, MidpointRounding.AwayFromZero);
        var isFull = share > 0f && reached == inner;
        var edge = capWidth + reached;
        var filled = share <= 0f ? 0 : edge;

        var ticks = new List<LifeBarTick>();
        var rivets = new List<int>();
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

        for (var health = FirstRivetHealth; health < maxLife; health += HealthPerTick * LongTickEvery)
        {
            var x = TickColumn(health, maxLife, capWidth, inner);
            if (x >= length - capWidth)
            {
                break;
            }

            rivets.Add(x);
        }

        return new LifeBarShape(length, filled, isFull, ticks, rivets);
    }

    /// <summary>
    /// The length of the bar for the highest health <paramref name="maxLife"/> (issue #973): <see cref="ReferenceLength"/> at
    /// <see cref="ReferenceLife"/>, growing with the logarithm of the health (<see cref="GrowthPerLogStep"/>) so that each
    /// step adds less than the one before, rounded to whole columns and held between the two caps and
    /// <paramref name="longest"/>. A health of 0 or less gives the shortest bar.
    /// </summary>
    public static int Length(int maxLife, int capWidth, int longest)
    {
        var shortest = (2 * capWidth) + 1;
        if (maxLife <= 0)
        {
            return shortest;
        }

        var grown = ReferenceLength + (GrowthPerLogStep * MathF.Log((float)maxLife / ReferenceLife));
        return Math.Clamp((int)MathF.Round(grown, MidpointRounding.AwayFromZero), shortest, longest);
    }

    /// <summary>
    /// The column, counted from the bar's left end, where <paramref name="health"/> points of
    /// <paramref name="maxLife"/> end: the fill's <paramref name="inner"/> columns between the caps stand for all of
    /// <paramref name="maxLife"/>, so a tick mark and the fill's edge at the same health are in the same place (issue #972).
    /// </summary>
    public static int TickColumn(int health, int maxLife, int capWidth, int inner) =>
        capWidth + (int)MathF.Round((float)health * inner / maxLife, MidpointRounding.AwayFromZero);
}
