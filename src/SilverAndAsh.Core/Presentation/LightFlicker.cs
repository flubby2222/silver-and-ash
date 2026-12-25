using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>A light at one tick: how bright against its strength, and how far its middle has moved.</summary>
public readonly record struct FlickerSample(float Factor, Vector3 Offset);

/// <summary>
/// The flicker of the fixed lights (issue #1409). It comes from the tick and a number of the light alone, so the same
/// tick always looks the same (photos, co-op) and there is no chance of its own anywhere.
/// </summary>
public static class LightFlicker
{
    /// <summary>A fire's brightness swings this far around 1 (art bible: about 25 %).</summary>
    public const float FireSwing = 0.25f;

    /// <summary>Metres a fire's middle wanders sideways at most (art bible: about 3.5 cm).</summary>
    public const float FireSideMetres = 0.035f;

    /// <summary>Metres a fire's middle wanders up and down at most (art bible: about 2.7 cm).</summary>
    public const float FireUpMetres = 0.027f;

    // New values of a fire: 20 a second for its brightness, 10 for its middle, as in the trial piece.
    private const int BrightnessTicks = 3;
    private const int MiddleTicks = 6;

    // A candle stand's light is smoothed over this many ticks, so it never jumps (trial piece #1419).
    private const int CandleSmoothTicks = 8;

    private static readonly IReadOnlyDictionary<LightFlickerKind, Func<long, int, FlickerSample>> Courses =
        new Dictionary<LightFlickerKind, Func<long, int, FlickerSample>>
        {
            [LightFlickerKind.Candles] = Candles,
            [LightFlickerKind.Fire] = Fire,
        };

    /// <summary>The light of a flame of <paramref name="kind"/> and number <paramref name="seed"/> at <paramref name="tick"/>.</summary>
    public static FlickerSample At(LightFlickerKind kind, long tick, int seed) => Courses[kind](tick, seed);

    /// <summary>
    /// The tick of the flames of the candle stand of number <paramref name="seed"/> (<see cref="CandleFlame.PoseAt"/>):
    /// every stand runs the loop from its own point.
    /// </summary>
    public static long CandleTick(long tick, int seed) => tick + (long)((uint)seed % CandleFlame.LoopTicks);

    private static FlickerSample Fire(long tick, int seed)
    {
        // The side swing is shared by the two flat axes, so the middle stays within FireSideMetres of its place.
        var side = FireSideMetres / MathF.Sqrt(2f);
        var offset = new Vector3(
            side * Noise(tick, MiddleTicks, seed, 1),
            FireUpMetres * Noise(tick, MiddleTicks, seed, 2),
            side * Noise(tick, MiddleTicks, seed, 3));
        return new FlickerSample(1f + (FireSwing * Noise(tick, BrightnessTicks, seed, 0)), offset);
    }

    private static FlickerSample Candles(long tick, int seed)
    {
        var flame = CandleTick(tick, seed);
        var factor = 0f;
        var up = 0f;
        for (var candle = 0; candle < CandleFlame.PerStand; candle++)
        {
            for (var back = 0; back < CandleSmoothTicks; back++)
            {
                var (light, rise) = Motion(CandleFlame.PoseAt(candle, flame - back));
                factor += light;
                up += rise;
            }
        }

        const int Samples = CandleFlame.PerStand * CandleSmoothTicks;
        return new FlickerSample(factor / Samples, new Vector3(0f, up / Samples, 0f));
    }

    // How bright a pose shines and how far it lifts the light (trial piece #1419).
    private static (float Light, float Up) Motion(CandlePose pose) => pose switch
    {
        CandlePose.High => (1.07f, 0.015f),
        CandlePose.Wide => (1.04f, 0f),
        CandlePose.Left or CandlePose.Right => (0.96f, 0f),
        CandlePose.Draft => (0.86f, -0.01f),
        _ => (1f, 0f),
    };

    // Smooth noise in -1..1: a new value every stepTicks ticks, blended gently (smoothstep) between two.
    private static float Noise(long tick, int stepTicks, int seed, int channel)
    {
        var step = Math.DivRem(tick, stepTicks, out var rest);
        var f = rest / (float)stepTicks;
        f = f * f * (3f - (2f * f));
        return float.Lerp(Value(step, seed, channel), Value(step + 1, seed, channel), f);
    }

    // A fixed value in -1..1 for a step, a light and a channel: a plain integer mix, no state.
    private static float Value(long step, int seed, int channel)
    {
        unchecked
        {
            var x = ((ulong)step * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)seed << 8) ^ (uint)channel;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return ((x >> 40) / (float)(1 << 23)) - 1f;
        }
    }
}
