using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How one effect of a weapon shows (issue #1580): <paramref name="Colour"/> is the colour of its name and the main tone of
/// its effect on the weapon picture (<see cref="WeaponEffectPicture"/>); <paramref name="Light"/>, <paramref name="Shade"/>
/// and <paramref name="Deep"/> are the other steps of the same hue, for that effect only. The line says what the effect does,
/// worked out from the balancing values, so a changed value changes the card.
/// </summary>
public sealed record WeaponEffectLook(
    StatusKind Kind, HudColor Colour, HudColor Light, HudColor Shade, HudColor Deep, Func<StatusEffectsBalance, string> Summary)
{
    /// <summary>The four steps from the lightest to the darkest, in the order a picture of the effect counts them (0 to 3).</summary>
    public HudColor Step(int step) => step switch
    {
        0 => Light,
        1 => Colour,
        2 => Shade,
        _ => Deep,
    };
}

/// <summary>
/// The one table of the colours of the effects a weapon can carry (<see cref="WeaponEffects.Choosable"/>, issue #1580):
/// the name of a weapon wherever it stands (card, prompt, toast, inventory, values) and the effect on its weapon picture
/// take their colour from here. It starts from the colour the effect has on an enemy (<see cref="StatusLooks"/>); where
/// that one cannot be read as coloured lettering (bone-white and silver-grey are the colours of the normal texts, frost
/// that of Rare, violet that of Epic) the step here is a clearer one. The colours on the enemy stay as they are.
/// Every colour keeps its distance from the tier colours, the normal texts and the other effects (a test holds it). The
/// name of an effect always stands with its colour, so no one has to tell the colours apart.
/// </summary>
public static class WeaponEffectLooks
{
    /// <summary>One entry per effect; a new effect is one more entry (and its picture in <see cref="WeaponEffectPicture"/>).</summary>
    public static IReadOnlyList<WeaponEffectLook> All { get; } =
    [
        // Coral instead of the bone-white of the ring on an enemy, which is the colour of every plain text.
        new(StatusKind.Marked, new(255, 146, 132), new(255, 214, 200), new(198, 90, 90), new(122, 48, 60), values =>
            Text($"Enemy takes {Percent(values.Marked.Bonus)} more damage for {values.Marked.Seconds:0.#} s.")),
        // The white gold of the flames on an enemy, a clearer yellow so it is not read as the plain or the gold texts.
        new(StatusKind.CleansingFlame, new(255, 232, 92), new(255, 251, 204), new(232, 148, 44), new(160, 78, 30), values =>
            Text($"Burns for {values.CleansingFlame.DamagePerSecond:0.#} damage a second, {values.CleansingFlame.Seconds:0.#} s.")),
        // The cold blue of the frost on an enemy, saturated so it is not the light blue lettering of Rare.
        new(StatusKind.GraveChill, new(96, 228, 244), new(214, 251, 255), new(62, 158, 196), new(42, 96, 140), values =>
            Text($"Slows by {Percent(values.GraveChill.Slow)} for {values.GraveChill.Seconds:0.#} s.")),
        // Green-yellow instead of the silver-grey of the sparks on an enemy, which is the colour of the quiet texts.
        new(StatusKind.Stun, new(160, 232, 84), new(232, 255, 190), new(104, 170, 52), new(62, 104, 36), values =>
            Text($"Stuns for {values.Stun.Seconds:0.#} s. Gorm only slows.")),
        // Rose instead of the violet on an enemy: every violet is read as Epic.
        new(StatusKind.Leech, new(240, 122, 180), new(255, 200, 226), new(176, 66, 130), new(106, 34, 84), values =>
            Text($"Heals {Percent(values.Leech.Share)} of the damage dealt.")),
    ];

    /// <summary>The look of <paramref name="kind"/>; a kind without one is an error of the table.</summary>
    public static WeaponEffectLook Of(StatusKind kind) =>
        All.FirstOrDefault(look => look.Kind == kind)
        ?? throw new ArgumentOutOfRangeException(nameof(kind), kind, "This effect has no look.");

    /// <summary>
    /// "15% per hit" for <paramref name="chance"/> 0.15; a weapon that fires several pellets rolls for each of them
    /// ("per pellet", issue #887).
    /// </summary>
    public static string ChanceText(float chance, int pellets) =>
        $"{Percent(chance)} per {(pellets > 1 ? "pellet" : "hit")}";

    private static string Percent(float share) => Text($"{share * 100f:0.#}%");

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
