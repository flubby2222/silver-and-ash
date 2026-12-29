namespace SilverAndAsh.Core.Presentation;

/// <summary>The drawn poses of a candle flame (trial piece #1419).</summary>
public enum CandlePose
{
    Rest,
    High,
    Wide,
    Left,
    Right,
    Draft,
}

/// <summary>
/// The course of the three flames of a candle stand (accepted trial piece #1419): every pose stands for 0.2 s, the three
/// candles run the same sequence 0, 3 and 7 poses apart, and each is caught by a draught once per loop of 2 s. The light
/// of the stand follows these poses (<see cref="LightFlicker"/>), so whoever draws the flames draws them from here.
/// </summary>
public static class CandleFlame
{
    /// <summary>Candles on one stand.</summary>
    public const int PerStand = 3;

    /// <summary>Ticks one pose stands.</summary>
    public const int PoseTicks = 12;

    /// <summary>Ticks after which the flames repeat.</summary>
    public const int LoopTicks = 120;

    private static readonly CandlePose[] Sequence =
    [
        CandlePose.Rest, CandlePose.Rest, CandlePose.High, CandlePose.Rest, CandlePose.Left,
        CandlePose.Rest, CandlePose.Wide, CandlePose.Rest, CandlePose.High, CandlePose.Right,
    ];

    private static readonly int[] Offsets = [0, 3, 7];
    private static readonly int[] DraftStarts = [72, 81, 90];

    /// <summary>The pose of candle <paramref name="candle"/> (0..2) of a stand at <paramref name="tick"/>.</summary>
    public static CandlePose PoseAt(int candle, long tick)
    {
        var t = (int)(((tick % LoopTicks) + LoopTicks) % LoopTicks);
        if (t >= DraftStarts[candle] && t < DraftStarts[candle] + PoseTicks)
        {
            return CandlePose.Draft;
        }

        return Sequence[((t / PoseTicks) + Offsets[candle]) % Sequence.Length];
    }
}
