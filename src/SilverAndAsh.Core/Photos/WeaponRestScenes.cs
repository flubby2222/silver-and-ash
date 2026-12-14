using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Every weapon at rest in the same bare hall (issue #1067), for <c>tools/waffenhaltung_pruefen.py</c>: the check measures
/// the weapon in the picture against <c>rest-world</c>, the same hall without hands, so each picture differs from it only
/// where a hand or a weapon is drawn. All pictures run the same number of ticks, so the hall, the dummy and the swaying of
/// the hands agree.
/// </summary>
internal static class WeaponRestScenes
{
    // The ranged weapons need a tick to be chosen and a moment to be drawn; the others stand just as long.
    private const int Settled = 30;

    private const int DummyMetres = 10;

    public static PhotoScene[] All() =>
    [
        new("rest-world", "The bare hall of the rest pictures without hands and weapons: what the pictures rest-* are measured against (issue #1067).",
            studio => new PhotoSetup(studio.Arena('D', DummyMetres)) { Ticks = Settled, ShowsOnlyTheWorld = true }),
        new("rest-blade-pistol", "The silver blade and the pistol at rest, the two weapons of a run's start, in the hall of rest-world (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), null, null)),
        new("rest-club", "The club at rest in the hall of rest-world, the pistol in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), WeaponKind.Club, null)),
        new("rest-axe", "The hunter's axe at rest in the hall of rest-world, the pistol in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), WeaponKind.HuntersAxe, null)),
        new("rest-whip", "The whip at rest in the hall of rest-world, the pistol in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), WeaponKind.Whip, null)),
        new("rest-rifle", "The rifle at rest in the hall of rest-world, the silver blade in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), null, WeaponKind.Rifle)),
        new("rest-blunderbuss", "The blunderbuss at rest in the hall of rest-world, the silver blade in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), null, WeaponKind.Blunderbuss)),
        new("rest-crossbow", "The stake crossbow at rest in the hall of rest-world, the silver blade in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), null, WeaponKind.StakeCrossbow)),
        new("rest-knives", "The throwing knives at rest in the hall of rest-world, the silver blade in the other hand (issue #1067).",
            studio => Rest(studio.Arena('D', DummyMetres), null, WeaponKind.ThrowingKnives)),

        // The sleeves without their melee weapon (issue #1077): the reference of the check for each melee weapon, so its
        // measurement depends on no other weapon's picture. The same hall, hand and pose as the weapon's own picture.
        SleeveOnly("rest-sleeve-blade", "silver blade", null),
        SleeveOnly("rest-sleeve-club", "club", WeaponKind.Club),
        SleeveOnly("rest-sleeve-axe", "hunter's axe", WeaponKind.HuntersAxe),
        SleeveOnly("rest-sleeve-whip", "whip", WeaponKind.Whip),
    ];

    // The sleeve of a melee weapon with the weapon not drawn, the pistol in the other hand (null: the silver blade of a run's start).
    private static PhotoScene SleeveOnly(string name, string weapon, WeaponKind? melee) =>
        new(name, $"The sleeve of the {weapon} at rest without the weapon, the pistol in the other hand, in the hall of rest-world (issue #1077).",
            studio => Rest(studio.Arena('D', DummyMetres), melee, null) with { HidesMeleeWeapon = true });

    // The melee weapon in the left hand and the ranged weapon in the right, chosen and left alone. Null: the one of a run's start.
    private static PhotoSetup Rest(GameWorld world, WeaponKind? melee, WeaponKind? ranged)
    {
        if (melee is { } meleeKind)
        {
            world.Player.EquipMelee(meleeKind);
        }

        var slot = 0;
        if (ranged is { } rangedKind)
        {
            slot = SlotOf(rangedKind);
            world.Player.Equip(slot, rangedKind);
        }

        return new PhotoSetup(world)
        {
            Ticks = Settled,
            Input = tick => PlayerInput.None with { SelectSlot = tick == 0 ? slot : null },
        };
    }

    // The place a weapon takes in the hand's bag: the first holds the pistol, the crossbow and the knives replace it.
    private static int SlotOf(WeaponKind kind) => kind switch
    {
        WeaponKind.Rifle => 1,
        WeaponKind.Blunderbuss => 2,
        _ => 0,
    };
}
