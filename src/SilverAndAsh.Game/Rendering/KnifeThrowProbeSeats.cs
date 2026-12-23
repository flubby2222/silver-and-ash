using System.Numerics;

namespace SilverAndAsh.Game.Rendering;

/// <summary>PROBE, not for main (issue #1452): the knives in the hand, printed by bauen.py of the probe.</summary>
internal static class KnifeThrowProbeSeats
{
    public static IReadOnlyList<Matrix4x4> Of(string variant) => variant == "b" ? B : A;

    private static readonly Matrix4x4[] A =
    [
        new(-0.24926f, -0.18876f, -0.26693f, 0.00000f, 0.28665f, -0.28759f, -0.06431f, 0.00000f, -0.15720f, -0.22511f, 0.30598f, 0.00000f, 0.10090f, 0.09210f, -0.01407f, 1.00000f),
    ];

    private static readonly Matrix4x4[] B =
    [
        new(-0.24926f, -0.18876f, -0.26693f, 0.00000f, 0.28665f, -0.28759f, -0.06431f, 0.00000f, -0.15720f, -0.22511f, 0.30598f, 0.00000f, 0.10090f, 0.09210f, -0.01407f, 1.00000f),
        new(-0.07246f, 0.39676f, -0.07963f, 0.00000f, 0.33015f, 0.01118f, -0.24472f, 0.00000f, -0.23401f, -0.10708f, -0.32060f, 0.00000f, 0.09983f, 0.05434f, 0.11813f, 1.00000f),
        new(0.10460f, 0.39527f, 0.04284f, 0.00000f, 0.35786f, -0.07430f, -0.18823f, 0.00000f, -0.17323f, 0.08519f, -0.36297f, 0.00000f, 0.08685f, 0.00124f, 0.12281f, 1.00000f),
    ];
}
