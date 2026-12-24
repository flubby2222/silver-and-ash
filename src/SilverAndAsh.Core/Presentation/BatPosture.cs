namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The whole figure of a bat for one moment: the angles of its parts and how far the figure is moved from where the bat
/// is (metres, in its own space: it faces the viewer).
/// </summary>
/// <param name="Angles">The turns of the parts.</param>
/// <param name="Rise">Lifted by this much.</param>
/// <param name="Forward">Leaned towards the viewer by this much (negative: drawn back).</param>
/// <param name="Side">Shaken sideways by this much.</param>
public readonly record struct BatPosture(BatAngles Angles, float Rise, float Forward, float Side)
{
    /// <summary>Everything on the straight way from <paramref name="from"/> (0) to <paramref name="to"/> (1).</summary>
    public static BatPosture Blend(BatPosture from, BatPosture to, float amount) => new(
        BatAngles.Blend(from.Angles, to.Angles, amount),
        float.Lerp(from.Rise, to.Rise, amount),
        float.Lerp(from.Forward, to.Forward, amount),
        float.Lerp(from.Side, to.Side, amount));
}
