using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>PROBE (issue #1022, not for main): which variant and which pretended attacker side the run shows.</summary>
internal static class ProbeRecoil
{
    public static RecoilVariant Variant { get; } = Environment.GetEnvironmentVariable("SILVERANDASH_RECOIL") switch
    {
        "a" => RecoilVariant.A,
        "b" => RecoilVariant.B,
        _ => RecoilVariant.Today,
    };

    public static float HitFromRadians { get; } = Environment.GetEnvironmentVariable("SILVERANDASH_HITFROM") switch
    {
        "side" => MathF.PI / 2f,
        "back" => MathF.PI,
        _ => 0f,
    };
}
