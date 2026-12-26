using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The shape a status effect takes on the body of an enemy (issue #775). One more shape is one more value here and one
/// more entry in the game's table of drawings - never one more branch in the drawing of the others.
/// </summary>
public enum StatusForm
{
    /// <summary>A ring of small glowing motes circling the body (issue #506): the placeholder until a trial piece decides.</summary>
    Motes,

    /// <summary>
    /// Frost (Grave Chill, variant A of the effects trial piece #616): rime flecks on the body and a disc of rime on the
    /// floor below it; the body itself takes the cold tint of the look (<see cref="StatusLook.Tint"/>). See <see cref="FrostLook"/>.
    /// </summary>
    Frost,

    /// <summary>
    /// Sparks (Stun, variant A of the effects trial piece #616, issue #778): three plus-shaped sparks circling above the
    /// head, no tint of the body. See <see cref="StunLook"/>.
    /// </summary>
    Sparks,

    /// <summary>
    /// Flames (Cleansing Flame, "c2 - 16 kleinere" of the effects trial piece #616, issue #889): many small own flames on
    /// the upper edges of the body and a tint of glowing brass over the body. See <see cref="FlameLook"/>.
    /// </summary>
    Flame,

    /// <summary>
    /// Only an outline round the figure (Marked, version B of round 2 of the effects trial piece #616, issue #890): nothing is
    /// drawn beside the figure, the figure's own view draws the ring (<see cref="StatusOutline"/>, <see cref="MarkedLook"/>).
    /// </summary>
    Outline,

    /// <summary>
    /// Leech (version b1 of round 3 of the effects trial piece #616, issue #890): a violet tint and a dotted outline of the body
    /// and, beside it, streaks, a thread, beads and drops. See <see cref="LeechLook"/>.
    /// </summary>
    Leech,
}

/// <summary>
/// A tint over the whole body of an enemy while an effect lasts (issue #775): its surface blended toward
/// <paramref name="Colour"/> by <paramref name="Amount"/> (0..1), as a hit flash does - a hit flash wins over it.
/// </summary>
public readonly record struct StatusTint((byte R, byte G, byte B) Colour, float Amount);

/// <summary>
/// How one kind of status effect shows on an enemy (issue #506): the colour of its shimmer and of its time left, the
/// ramp of the main palette that colour is a step of, and whether it shows its time left at all (Leech acts at once and
/// shows none). Since issue #775 also the shape it takes on the body (<paramref name="Form"/>, motes unless a trial
/// piece decided another), the tint of the whole body, if any (<paramref name="Tint"/>), and since issue #890 the outline
/// round the figure, if any (<paramref name="Outline"/>).
/// </summary>
public readonly record struct StatusLook(
    StatusKind Kind, string Ramp, (byte R, byte G, byte B) Colour, bool ShowsTimer,
    StatusForm Form = StatusForm.Motes, StatusTint? Tint = null, StatusOutline? Outline = null);

/// <summary>
/// The looks of every status effect, one entry per kind (issue #506). A new kind is one more entry here - with its
/// colour and whether it shows a timer (Leech with <c>ShowsTimer: false</c>). Since issue #890 every effect shows as its trial
/// piece decided: every colour a step of the main palette, each effect a hue of its own (bone-white mark, violet leech,
/// warm flame, cold frost), never red (red on an enemy belongs to the eyes announcing a blow). A test checks the colours
/// against the palette file.
/// </summary>
public static class StatusLooks
{
    /// <summary>Every look, in the order of the kinds.</summary>
    public static IReadOnlyList<StatusLook> All { get; } =
    [
        // Marked: Haut/Knochen 7 (216, 210, 192), bone white - the stripes of the ring of version B of round 2 of the effects
        // trial piece (issue #890). A ring round the whole figure, no body of its own, see MarkedLook.
        new(StatusKind.Marked, EffectColours.Bone, MarkedLook.Bright, ShowsTimer: true, Form: StatusForm.Outline, Outline: MarkedLook.Outline),

        // Cleansing Flame: Messing/Gold 7 (238, 228, 160), white gold - the brightest warm step, well away from the gold of
        // the King's chest (Messing/Gold 5) and from red (issue #507). On the body as "c2 - 16 kleinere" of the effects trial
        // piece draws it (issue #889): many small flames on the upper edges and a glowing tint, see FlameLook.
        new(StatusKind.CleansingFlame, EffectColours.Brass, FlameLook.Core, ShowsTimer: true, Form: StatusForm.Flame, Tint: FlameLook.Tint),

        // Grave Chill: Stoff 7 (168, 181, 199), the light frost of variant A of the effects trial piece (issue #616) - the
        // coldest light step of the palette, a blue-grey well apart from the warm flame and the violet mark (issue #508).
        // On the body as variant A of that trial piece draws it (issue #775): frost and a cold tint, see FrostLook.
        new(StatusKind.GraveChill, EffectColours.Cloth, FrostLook.Rime, ShowsTimer: true, Form: StatusForm.Frost, Tint: FrostLook.Tint),

        // Stun: Eisen 6 (163, 175, 187), the silver-grey of variant A of the effects trial piece (issue #509). Close to the
        // frost of Grave Chill in colour - the effects trial piece tells them apart by shape: sparks circling over the head
        // (issue #778, see StunLook), no tint of the body.
        new(StatusKind.Stun, EffectColours.Iron, StunLook.Arms, ShowsTimer: true, Form: StatusForm.Sparks),

        // Leech (issue #510): violet, version b1 of round 3 of the effects trial piece (issue #890): Violett 6 (190, 140, 220), a
        // violet tint and a dotted ring, see LeechLook. No timer: Leech has no duration. It acts on the player at once and
        // never sits on an enemy in the game (GameWorld.ApplyStatus), so only the photo scenes and tests show this look.
        new(StatusKind.Leech, EffectColours.Violet, LeechLook.Bright, ShowsTimer: false, Form: StatusForm.Leech, Tint: LeechLook.Tint, Outline: LeechLook.Outline),
    ];

    /// <summary>The look of <paramref name="kind"/> in <paramref name="looks"/>; a kind without one is an error of the table.</summary>
    public static StatusLook Of(StatusKind kind, IReadOnlyList<StatusLook> looks)
    {
        ArgumentNullException.ThrowIfNull(looks);
        foreach (var look in looks)
        {
            if (look.Kind == kind)
            {
                return look;
            }
        }

        throw new KeyNotFoundException($"No look for the status effect {kind}.");
    }

    /// <summary>
    /// The tint over the whole body of <paramref name="ghoul"/> (issue #775): that of its first effect, in the order of
    /// the kinds, whose look has one - null without such an effect, and once it is dead or still hidden, like the rest of
    /// the status display. It ends on the tick its effect ends.
    /// </summary>
    public static StatusTint? TintOf(Ghoul ghoul) => TintOf(ghoul, All);

    /// <inheritdoc cref="TintOf(Ghoul)"/>
    public static StatusTint? TintOf(Bat bat) => TintOf(bat, All);

    /// <inheritdoc cref="TintOf(Ghoul)"/>
    public static StatusTint? TintOf(Gorm gorm) => TintOf(gorm, All);

    /// <inheritdoc cref="TintOf(Ghoul)"/>
    public static StatusTint? TintOf(CrossbowSkeleton skeleton) => TintOf(skeleton, All);

    /// <summary>
    /// The outline round the figure of <paramref name="enemy"/> (issue #890): that of its first effect, in the order of the
    /// kinds, whose look has one - null without such an effect, and once it is dead or still hidden. It ends on the tick its
    /// effect ends.
    /// </summary>
    public static StatusOutline? OutlineOf(Ghoul ghoul) => OutlineOf(ghoul, All);

    /// <inheritdoc cref="OutlineOf(Ghoul)"/>
    public static StatusOutline? OutlineOf(Bat bat) => OutlineOf(bat, All);

    /// <inheritdoc cref="OutlineOf(Ghoul)"/>
    public static StatusOutline? OutlineOf(Gorm gorm) => OutlineOf(gorm, All);

    /// <inheritdoc cref="OutlineOf(Ghoul)"/>
    public static StatusOutline? OutlineOf(CrossbowSkeleton skeleton) => OutlineOf(skeleton, All);

    /// <summary>The same with another table of looks (for tests).</summary>
    internal static StatusOutline? OutlineOf(IEnemy enemy, IReadOnlyList<StatusLook> looks)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(looks);
        if (enemy.IsDead || enemy.IsHidden)
        {
            return null;
        }

        foreach (var (kind, _) in enemy.Status.InOrder())
        {
            if (Of(kind, looks).Outline is { } outline)
            {
                return outline;
            }
        }

        return null;
    }

    /// <summary>The same with another table of looks (for tests).</summary>
    internal static StatusTint? TintOf(IEnemy enemy, IReadOnlyList<StatusLook> looks)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(looks);
        if (enemy.IsDead || enemy.IsHidden)
        {
            return null;
        }

        foreach (var (kind, _) in enemy.Status.InOrder())
        {
            if (Of(kind, looks).Tint is { } tint)
            {
                return tint;
            }
        }

        return null;
    }
}
