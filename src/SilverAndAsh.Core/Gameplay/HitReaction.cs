using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How one figure shows a weapon hit (issues #248, #1398): a flash and a short jerk backwards, both falling to 0; a
/// critical hit flashes longer (and the views colour it blood red). It deals nothing and pushes no one;
/// the rules ask it only where the wound of a jerking crypt warden is (<see cref="WardenWound"/>). Burning
/// causes none (issue #771): the views build it only from a hit of <see cref="Gameplay.DamageKind.Strike"/>.
/// </summary>
/// <param name="Flash">1 right after a hit, falling to 0.</param>
/// <param name="Critical">True if the last hit was critical.</param>
/// <param name="Flinch">1 right after a hit, falling to 0 a little slower than a normal flash.</param>
public readonly record struct HitReaction(float Flash, bool Critical, float Flinch)
{
    public const float FlashSeconds = 0.15f;
    public const float CriticalFlashSeconds = 0.35f;
    public const float FlinchSeconds = 0.2f;

    /// <summary>How far a figure tips back at the start of the jerk (negative: away from where it looks).</summary>
    public const float FlinchPitchDegrees = -12f;

    /// <summary>How many metres a figure gives way at the start of the jerk.</summary>
    public const float FlinchBack = 0.06f;

    /// <summary>The reaction right after a hit.</summary>
    public static HitReaction Struck(bool critical) => new(1f, critical, 1f);

    /// <summary>The flinch eased: a fast jerk, a soft return.</summary>
    public float EasedFlinch => Flinch * Flinch;

    /// <summary>The reaction <paramref name="seconds"/> later.</summary>
    public HitReaction After(float seconds) => After(seconds, seconds);

    /// <summary>The reaction <paramref name="seconds"/> later, its flash <paramref name="flashSeconds"/> later (<see cref="Presentation.HitStop.FlashSecondsFor"/>).</summary>
    public HitReaction After(float seconds, float flashSeconds) => this with
    {
        Flash = MathF.Max(0f, Flash - flashSeconds / (Critical ? CriticalFlashSeconds : FlashSeconds)),
        Flinch = MathF.Max(0f, Flinch - seconds / FlinchSeconds),
    };

    /// <summary>
    /// The jerk of a whole figure in its own space (feet at the origin, looking along +Z): it tips back over its feet and
    /// gives way a little. The identity at rest; multiply it before the figure is turned and put into the world.
    /// </summary>
    public Matrix4x4 Jerk =>
        Matrix4x4.CreateRotationX(FlinchPitchDegrees * EasedFlinch * MathF.PI / 180f) *
        Matrix4x4.CreateTranslation(0f, 0f, -FlinchBack * EasedFlinch);
}
