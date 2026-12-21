using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Where one splinter is, how it is turned and how much of it is left, at a moment after the burst.</summary>
/// <param name="Offset">From the middle of the piece, in metres (in the frame of the chest: x to the side, y up, z towards the player in front of it).</param>
/// <param name="Spin">How far it has turned about its own axis, in radians.</param>
/// <param name="Edge">The edge of the splinter in metres.</param>
/// <param name="Visible">0 to 1: 1 until the dissolving starts, then falling to 0 (the picture takes it away in a dot pattern).</param>
public readonly record struct ShardPose(Vector3 Offset, float Spin, float Edge, float Visible);

/// <summary>
/// The first find of a piece (issue #1312, probe of issue #1309, round 2, variant A "große Splitter"): the piece rises black, cracks
/// light up in the 18 ticks before the burst, at the burst the black filter breaks into nine large splinters, three ticks of flash,
/// then the piece shows in its tier colour. The splinters fly for 60 ticks and dissolve at the end. Numbers of the probe, taken at
/// 0.48 of its size (the piece there was about 0.9 m, over the chest it is about 0.4 m): 95 px/s of speed = 0.14 m/s, 300 px/s²
/// of gravity = 0.43 m/s², turning slowly (at most 2.6 rad/s). Every function is pure: the same arguments give the same result.
/// </summary>
public static class ChestShatter
{
    /// <summary>How many splinters the filter breaks into.</summary>
    public const int ShardCount = 9;

    /// <summary>How long the cracks show before the burst (0.30 s of the probe).</summary>
    public const int CrackTicks = 18;

    /// <summary>How long the flash at the burst lasts (three frames of the probe).</summary>
    public const int FlashTicks = 3;

    /// <summary>How long a splinter lives (1.0 s of the probe).</summary>
    public const int ShardLife = 60;

    /// <summary>How many of the last ticks of its life a splinter dissolves in.</summary>
    public const int DissolveTicks = 12;

    /// <summary>The speed a splinter starts with, in metres per second (95 px/s of the probe at game size).</summary>
    public const float Speed = 0.35f;

    /// <summary>The fall of a splinter in metres per second squared (300 px/s² of the probe would be 1.09; a splinter then leaves the picture of the chest before it dissolves, so 0.7).</summary>
    public const float Gravity = 0.7f;

    /// <summary>The fastest turn of a splinter in radians per second.</summary>
    public const float MaxSpin = 2.6f;

    /// <summary>How far from the middle of the piece the splinters start, in metres.</summary>
    public const float StartRadius = 0.06f;

    private const float TicksPerSecond = 60f;

    /// <summary>The tick of the reveal the filter of a piece of <paramref name="tier"/> bursts at.</summary>
    public static int BurstTick(ItemTier tier) => ChestRevealTiming.BurstTick(tier);

    /// <summary>How far the cracks have come at <paramref name="elapsed"/> ticks of the reveal: 0 before they show, 1 at the burst.</summary>
    public static float CrackAmount(ItemTier tier, int elapsed) =>
        Math.Clamp((elapsed - (BurstTick(tier) - CrackTicks)) / (float)CrackTicks, 0f, 1f);

    /// <summary>True while the flash of the burst shows, <paramref name="age"/> ticks after it.</summary>
    public static bool IsFlashing(int age) => age >= 0 && age < FlashTicks;

    /// <summary>True while splinters of an unlock <paramref name="age"/> ticks old are still to draw.</summary>
    public static bool IsAlive(int age) => age >= 0 && age < ShardLife;

    /// <summary>Splinter <paramref name="index"/> (0 to 8) of the chest <paramref name="seed"/> at <paramref name="age"/> ticks after the burst.</summary>
    public static ShardPose Pose(int seed, int index, float age)
    {
        var seconds = Math.Max(age, 0f) / TicksPerSecond;
        var angle = (MathF.Tau * index / ShardCount) + ((ChestReveal.Hash(index, seed) - 0.5f) * 0.5f);
        // Across the picture (to the side and up) with a share towards the player: the splinters fly out in front of the piece, as in the probe.
        var direction = new Vector3(MathF.Cos(angle), 0.45f * MathF.Sin(angle), 0.15f + (0.3f * ChestReveal.Hash(index + 80, seed)));
        var speed = Speed * (0.7f + (0.6f * ChestReveal.Hash(index + 20, seed)));
        var offset = (direction * (StartRadius + (speed * seconds))) + new Vector3(0f, -(0.5f * Gravity * seconds * seconds), 0f);
        var spin = MaxSpin * ((ChestReveal.Hash(index + 40, seed) * 2f) - 1f) * seconds;
        var edge = 0.07f + (0.07f * ChestReveal.Hash(index + 60, seed));
        var visible = Math.Clamp((ShardLife - age) / DissolveTicks, 0f, 1f);
        return new ShardPose(offset, spin, edge, visible);
    }
}
