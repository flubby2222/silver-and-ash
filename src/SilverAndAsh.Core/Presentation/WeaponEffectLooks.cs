using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How one effect of a weapon shows in texts (issue #1580): the colour of its name and the short line on the card
/// that says what it does. The line is worked out from the balancing values, so a changed value changes the card.
/// </summary>
public sealed record WeaponEffectLook(StatusKind Kind, HudColor Colour, Func<StatusEffectsBalance, string> Summary);

/// <summary>
/// The colour of every effect a weapon can carry (<see cref="WeaponEffects.Choosable"/>), in one table (issue #1580):
/// name of a weapon, card, inventory. They are colours of text, apart from the colours of the item tiers
/// (<see cref="TierLooks"/>, a test holds the distance) - so they are not the ones the effect has on an enemy
/// (<see cref="StatusLooks"/>): Leech is violet there, the colour of Epic, and Stun a silver-grey no eye tells from the
/// frost of Grave Chill in a word of seven pixels. Provisional until the client has looked at them. The name of the
/// effect always stands with its colour, so no one has to tell the colours apart.
/// </summary>
public static class WeaponEffectLooks
{
    /// <summary>The dark ink of a name on its coloured stripe.</summary>
    public static HudColor Ink { get; } = new(20, 14, 24);

    /// <summary>One entry per effect; a new effect is one more entry.</summary>
    public static IReadOnlyList<WeaponEffectLook> All { get; } =
    [
        new(StatusKind.Marked, new(232, 226, 208), values =>
            Text($"Enemy takes {Percent(values.Marked.Bonus)} more damage for {values.Marked.Seconds:0.#} s.")),
        new(StatusKind.CleansingFlame, new(246, 210, 64), values =>
            Text($"Burns for {values.CleansingFlame.DamagePerSecond:0.#} damage a second, {values.CleansingFlame.Seconds:0.#} s.")),
        new(StatusKind.GraveChill, new(112, 214, 236), values =>
            Text($"Slows by {Percent(values.GraveChill.Slow)} for {values.GraveChill.Seconds:0.#} s.")),
        new(StatusKind.Stun, new(180, 224, 72), values =>
            Text($"Stuns for {values.Stun.Seconds:0.#} s. Gorm only slows.")),
        new(StatusKind.Leech, new(240, 122, 180), values =>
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
