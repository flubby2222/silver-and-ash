using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The colour step of a part of the light wave; <see cref="CryptWardenRingWave.Colour"/> says which colour it is.</summary>
public enum RingShade
{
    /// <summary>A spark that has just left the front (Messing/Gold 7).</summary>
    SparkWhite,

    /// <summary>A spark a little older, and the top of the wall (Messing/Gold 5).</summary>
    Light,

    /// <summary>The middle of the wall (Messing/Gold 4).</summary>
    Middle,

    /// <summary>The last of a spark (Messing/Gold 3).</summary>
    Ember,

    /// <summary>The foot of the wall (Messing/Gold 2).</summary>
    Foot,
}

/// <summary>One spark of the wave: its place in world metres, its side in metres and its colour step.</summary>
public readonly record struct RingSpark(Vector3 Centre, float Size, RingShade Shade);

/// <summary>
/// The release of the crypt warden's light ring (issue #1566; accepted probe I of issue #1332 in
/// design/proben/effekt/flaechenangriff-1332/): a low wall of light runs from the warden out to the edge of the ring,
/// sparks come off its front, then it sinks away. Only the calculation, in ticks and metres; the game draws it. The rule
/// (who is hurt) does not wait for it: the damage comes in the tick the ring goes out. The same input gives the same wave.
/// </summary>
public static class CryptWardenRingWave
{
    /// <summary>Ticks the front takes from the warden to the edge of the ring.</summary>
    public const int SpreadTicks = 24;

    /// <summary>Ticks the wall takes to sink away once it is at the edge.</summary>
    public const int FadeTicks = 14;

    /// <summary>Height of the wall of light at its full size, in metres.</summary>
    public const float FullHeight = 0.3f;

    /// <summary>Thickness of the wall, in metres.</summary>
    public const float Thickness = 0.22f;

    /// <summary>Sparks that come off the front at a time.</summary>
    public const int SparksPerBurst = 6;

    private const int RiseTicks = 5;
    private const int BurstEveryTicks = 4;
    private const int SparkTicks = 24;

    /// <summary>The most sparks <see cref="Sparks"/> ever gives.</summary>
    public const int MostSparks = SparksPerBurst * (SpreadTicks / BurstEveryTicks);

    /// <summary>True while the wall stands: from the release until it has sunk away.</summary>
    public static bool IsShowing(int age) => age >= 0 && age < SpreadTicks + FadeTicks;

    /// <summary>True while anything of the wave is left, the last sparks too.</summary>
    public static bool IsActive(int age) => age >= 0 && age < SpreadTicks + SparkTicks;

    /// <summary>The outer edge of the wall <paramref name="age"/> ticks after the release, for a ring of <paramref name="ringRadius"/> metres.</summary>
    public static float Radius(int age, float ringRadius) => ringRadius * Math.Clamp((float)age / SpreadTicks, 0f, 1f);

    /// <summary>The height of the wall <paramref name="age"/> ticks after the release: it rises, holds and sinks.</summary>
    public static float Height(int age)
    {
        if (!IsShowing(age))
        {
            return 0f;
        }

        var share = age < SpreadTicks ? MathF.Min(1f, (float)age / RiseTicks) : 1f - ((float)(age - SpreadTicks) / FadeTicks);
        return FullHeight * share;
    }

    /// <summary>
    /// Writes the sparks in the air <paramref name="age"/> ticks after the release round <paramref name="centre"/> into
    /// <paramref name="into"/> (at least <see cref="MostSparks"/> long) and returns how many there are.
    /// </summary>
    public static int Sparks(int age, Vector3 centre, float ringRadius, Span<RingSpark> into)
    {
        var count = 0;
        for (var burst = 0; burst < SpreadTicks / BurstEveryTicks; burst++)
        {
            var born = burst * BurstEveryTicks;
            var old = age - born;
            if (old < 0 || old >= SparkTicks)
            {
                continue;
            }

            for (var spark = 0; spark < SparksPerBurst; spark++)
            {
                var index = (burst * SparksPerBurst) + spark;
                var angle = ((MathF.Tau * spark) / SparksPerBurst) + ((burst % 2) * MathF.PI / SparksPerBurst) + (0.06f * Jitter(index, 0));
                var seconds = old * SimulationClock.SecondsPerTick;
                var reach = Radius(born, ringRadius) + (0.6f * seconds) + (0.05f * Jitter(index, 1));
                var up = 0.1f + (1.8f * seconds) - (2.2f * seconds * seconds) + (0.04f * Jitter(index, 2));
                var place = centre + new Vector3(MathF.Cos(angle) * reach, MathF.Max(up, 0.03f), MathF.Sin(angle) * reach);
                var shade = old < 6 ? RingShade.SparkWhite : old < 14 ? RingShade.Light : RingShade.Ember;
                into[count++] = new RingSpark(place, old < 14 ? 0.06f : 0.05f, shade);
            }
        }

        return count;
    }

    /// <summary>The colour of a step, from the game's palette (assets/palette, row Messing/Gold).</summary>
    public static (byte R, byte G, byte B) Colour(RingShade shade) => shade switch
    {
        RingShade.SparkWhite => (238, 228, 160),
        RingShade.Light => (214, 170, 64),
        RingShade.Middle => (188, 135, 45),
        RingShade.Ember => (149, 100, 39),
        _ => (111, 70, 31),
    };

    // A fixed scatter from -1 to 1 for spark `index`: no random generator, so a picture can be taken twice.
    private static float Jitter(int index, int axis) => (((index * 37) + (axis * 17)) % 21 / 10f) - 1f;
}
