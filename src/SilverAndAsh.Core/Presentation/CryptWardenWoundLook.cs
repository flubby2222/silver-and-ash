using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The open wound in the back of the crypt warden (issue #1802, version d, accepted 2026-12-30): a broken stake in it and an
/// ember in its depth, which show a player where he is weak. An add-on to the model of the figure
/// (assets/models/warden_wound.glb, made by tools/models/warden_r7.py), drawn with the frame of the torso.
/// Only the look: where a hit counts is <see cref="CryptWarden.WoundMiddle"/>'s business.
/// </summary>
public static class CryptWardenWoundLook
{
    /// <summary>The file of the add-on; its picture is inside.</summary>
    public const string FileName = "warden_wound.glb";

    /// <summary>The torn edge, the ribs and the stake: lit like the figure.</summary>
    public const string Mark = "mark";

    /// <summary>The ember in the depth: shines by itself.</summary>
    public const string Core = "core";

    /// <summary>One breath of the ember takes so long: slower than a heart, so it reads as smouldering and not as an alarm.</summary>
    public const float PulseSeconds = 3.2f;

    /// <summary>So much of its light the ember loses at the bottom of a breath.</summary>
    public const float PulseDepth = 0.25f;

    /// <summary>The ember is out so many ticks after the warden's death.</summary>
    public const float FadeTicks = 40f;

    /// <summary>What is left of its colours when it is out: the dark hole.</summary>
    public const float Ash = 0.12f;

    /// <summary>The parts of the add-on, in the order they are drawn.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } = [new(Mark, null), new(Core, null)];

    /// <summary>
    /// The light of the ember of warden <paramref name="wardenId"/>, 1 (as painted) down to <see cref="Ash"/>, at
    /// <paramref name="seconds"/> of the picture; two wardens breathe apart. <paramref name="sinceDeath"/>: the ticks since
    /// his death in the picture, null while he stands.
    /// </summary>
    public static float Light(float seconds, int wardenId, float? sinceDeath)
    {
        var breath = MathF.Tau * ((seconds / PulseSeconds) + (wardenId * 0.37f % 1f));
        var light = 1f - (PulseDepth * (0.5f - (0.5f * MathF.Cos(breath))));
        if (sinceDeath is not { } ticks)
        {
            return light;
        }

        var left = 1f - Math.Clamp(ticks / FadeTicks, 0f, 1f);
        return Ash + ((light - Ash) * left * left);
    }
}
