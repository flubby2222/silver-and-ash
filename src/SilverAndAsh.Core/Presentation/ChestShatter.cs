using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Where one fragment of the shell is and how it is turned, at a moment after the burst.</summary>
/// <param name="Offset">How far the fragment has moved from its place on the piece, in metres in the world (zero at the burst).</param>
/// <param name="Spin">How far it has turned about its own middle, in radians (zero at the burst).</param>
/// <param name="Visible">0 to 1: 1 until the dissolving starts, then falling to 0 (the picture takes it away in a dot pattern).</param>
public readonly record struct ShardPose(Vector3 Offset, float Spin, float Visible);

/// <summary>
/// The first find of a piece (issue #1312, probe of issue #1309, round 2, variant A "große Splitter"): the piece rises black, cracks
/// light up in the 18 ticks before the burst, at the burst the black shell breaks into nine fragments (<see cref="ShellSplit"/>: the
/// triangles of the model, grouped by where they lie), three ticks of flash, then the piece shows in its tier colour. A fragment
/// starts where it lay on the piece, flies away from the middle of the piece to all sides and up, and only after a short while
/// starts to fall; it lives 60 ticks and dissolves at the end. Every function is pure: the same arguments give the same result.
/// </summary>
public static class ChestShatter
{
    /// <summary>How many fragments the shell breaks into.</summary>
    public const int ShardCount = 9;

    /// <summary>How long the cracks show before the burst (0.30 s of the probe).</summary>
    public const int CrackTicks = 18;

    /// <summary>How long the flash at the burst lasts (three frames of the probe).</summary>
    public const int FlashTicks = 3;

    /// <summary>How long a fragment lives (1.0 s of the probe).</summary>
    public const int ShardLife = 60;

    /// <summary>How many of the last ticks of its life a fragment dissolves in.</summary>
    public const int DissolveTicks = 12;

    /// <summary>The speed a fragment flies away with, in metres per second (95 px/s of the probe at game size, a little more here).</summary>
    public const float Speed = 0.8f;

    /// <summary>The fall of a fragment in metres per second squared, once it falls.</summary>
    public const float Gravity = 1.0f;

    /// <summary>How long a fragment only flies away before it starts to fall, in seconds.</summary>
    public const float FallDelay = 0.3f;

    /// <summary>The fastest turn of a fragment in radians per second.</summary>
    public const float MaxSpin = 2.6f;

    private const float TicksPerSecond = 60f;

    /// <summary>The tick of the reveal the filter of a piece of <paramref name="tier"/> bursts at.</summary>
    public static int BurstTick(ItemTier tier) => ChestRevealTiming.BurstTick(tier);

    /// <summary>How far the cracks have come at <paramref name="elapsed"/> ticks of the reveal: 0 before they show, 1 at the burst.</summary>
    public static float CrackAmount(ItemTier tier, int elapsed) =>
        Math.Clamp((elapsed - (BurstTick(tier) - CrackTicks)) / (float)CrackTicks, 0f, 1f);

    /// <summary>True while the flash of the burst shows, <paramref name="age"/> ticks after it.</summary>
    public static bool IsFlashing(int age) => age >= 0 && age < FlashTicks;

    /// <summary>True while fragments of an unlock <paramref name="age"/> ticks old are still to draw.</summary>
    public static bool IsAlive(int age) => age >= 0 && age < ShardLife;

    /// <summary>
    /// Fragment <paramref name="index"/> (0 to 8) of the chest <paramref name="seed"/> at <paramref name="age"/> ticks after the burst.
    /// <paramref name="away"/> points from the middle of the piece to the middle of the fragment (in the world; zero for a fragment in the middle).
    /// </summary>
    public static ShardPose Pose(int seed, int index, float age, Vector3 away)
    {
        var seconds = Math.Max(age, 0f) / TicksPerSecond;
        var jitter = new Vector3(
            (ChestReveal.Hash(index, seed) * 2f) - 1f, ChestReveal.Hash(index + 20, seed), (ChestReveal.Hash(index + 80, seed) * 2f) - 1f);
        var direction = (away.LengthSquared() > 0f ? Vector3.Normalize(away) * 0.8f : Vector3.Zero) + (jitter * 0.4f) + new Vector3(0f, 0.3f, 0f);
        direction = Vector3.Normalize(direction);
        var speed = Speed * (0.7f + (0.6f * ChestReveal.Hash(index + 40, seed)));
        var falling = Math.Max(seconds - FallDelay, 0f);
        var offset = (direction * speed * seconds) - new Vector3(0f, 0.5f * Gravity * falling * falling, 0f);
        var spin = MaxSpin * ((ChestReveal.Hash(index + 60, seed) * 2f) - 1f) * seconds;
        var visible = Math.Clamp((ShardLife - age) / DissolveTicks, 0f, 1f);
        return new ShardPose(offset, spin, visible);
    }

    /// <summary>The axis fragment <paramref name="index"/> turns about (a unit vector).</summary>
    public static Vector3 SpinAxis(int seed, int index)
    {
        var axis = new Vector3(ChestReveal.Hash(index + 100, seed) - 0.5f, ChestReveal.Hash(index + 120, seed) - 0.5f, ChestReveal.Hash(index + 140, seed) - 0.5f);
        return axis.LengthSquared() < 0.0001f ? Vector3.UnitY : Vector3.Normalize(axis);
    }
}
