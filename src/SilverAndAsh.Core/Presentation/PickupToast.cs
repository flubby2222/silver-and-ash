using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The text of the pickup toast above the bottom left of the HUD (issue #369; at the right while a menu page is open,
/// issue #1261), e.g. "Picked up Hunter's Eye": for equipment, consumables and keys a player takes. Silver has none - its number in the HUD changes anyway.
/// </summary>
public static class PickupToast
{
    /// <summary>
    /// The toast text for <paramref name="gameEvent"/> if it is something player <paramref name="playerId"/> took,
    /// else null.
    /// </summary>
    public static string? TextFor(GameEvent gameEvent, int playerId) => gameEvent switch
    {
        EquipmentTaken taken when taken.PlayerId == playerId => Picked(taken.Label),
        PickupTaken taken when taken.PlayerId == playerId => Picked(NameOf(taken.Kind)),
        KeyTaken taken when taken.PlayerId == playerId => Picked("a Key"),
        _ => null,
    };

    /// <summary>The status effect of the weapon <see cref="TextFor"/> names, or null: its name is marked in the toast (issue #1580).</summary>
    public static StatusKind? EffectFor(GameEvent gameEvent, int playerId) =>
        gameEvent is EquipmentTaken taken && taken.PlayerId == playerId ? taken.Effect : null;

    /// <summary>Every text the toast can show - for the test that each fits its frame.</summary>
    public static IEnumerable<string> AllTexts() =>
        Equipment.All.Select(piece => Picked(piece.Name))
            .Concat(EffectLabels().Select(Picked))
            .Concat(Enum.GetValues<ConsumableKind>().Select(kind => Picked(NameOf(kind))))
            .Append(Picked("a Key"));

    /// <summary>The name of a consumable as the toast shows it.</summary>
    public static string NameOf(ConsumableKind kind) => kind switch
    {
        ConsumableKind.BloodVial => "Blood Vial",
        ConsumableKind.ConsecratedAmmo => "Consecrated Ammo",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown consumable."),
    };

    /// <summary>
    /// The name of every weapon with every effect it could carry ("Club - Marked", issue #505) - the starting weapons
    /// too, though they never carry one, so the list does not depend on what a run starts with.
    /// </summary>
    public static IEnumerable<string> EffectLabels() =>
        Equipment.All.Where(piece => piece.IsWeapon)
            .SelectMany(piece => WeaponEffects.Choosable.Select(effect => WeaponEffects.Label(piece.Name, effect)));

    private static string Picked(string name) => $"Picked up {name}";
}
