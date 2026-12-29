using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The pictures of the weapons as turning models (issue #838, <see cref="WeaponPicture"/>): the HUD's fields and the
/// boxes of the equipment page, as photos and as clips over one full turn. Between them the scenes show every weapon.
/// </summary>
internal static class WeaponPictureScenes
{
    // Ticks before a photo: the models have turned a little, each field at its own angle.
    private const int Turned = 40;

    // One full turn of a picture.
    private static readonly int TurnTicks = SimulationClock.SecondsToTicks(LootShimmer.TurnPeriod);

    public static PhotoScene[] All() =>
    [
        new("weapon-pictures-hud", "The HUD's weapon fields as turning models: silver blade, pistol, stake crossbow and throwing knives, tilted, each at its own angle, lighting up in the colour of its tier - no glow on a floor, no sparks (issue #838).",
            studio => new PhotoSetup(Models(studio.StartRun())) { Ticks = Turned }),
        new("weapon-pictures-hud-melee", "Like weapon-pictures-hud, but models next to flat signs: the hunter's axe, the pistol, the rifle and the blunderbuss all turn as models (issues #838, #892).",
            studio => new PhotoSetup(AxeAndSigns(studio.StartRun())) { Ticks = Turned }),
        new("weapon-pictures-hud-long", "The HUD's weapon fields with the three guns side by side: pistol, rifle and blunderbuss as turning models at HUD size - can the three be told apart? (issue #892).",
            studio => new PhotoSetup(Guns(studio.StartRun())) { Ticks = Turned }),
        new("weapon-pictures-inventory", "The equipment page (G): the turning model in every weapon place - hunting axe, rifle, stake crossbow and throwing knives; no name reaches its tile (issues #838, #892).",
            studio => new PhotoSetup(InventoryModels(studio.StartRun())) { Ticks = Turned, Input = OpenEquipment }),
    ];

    public static MotionScene[] Clips() =>
    [
        new("weapon-pictures-hud-turn", "The HUD's weapon fields for one full turn of the models (5.2 s): silver blade, pistol, stake crossbow, throwing knives (issue #838).",
            studio => new PhotoSetup(Models(studio.StartRun())) { Ticks = TurnTicks }),
        new("weapon-pictures-inventory-turn", "The equipment page (G) for one full turn of the models (5.2 s): the four weapon places (issues #838, #892).",
            studio => new PhotoSetup(InventoryModels(studio.StartRun())) { Ticks = TurnTicks, Input = OpenEquipment }),
    ];

    private static PlayerInput OpenEquipment(int tick) => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null };

    // The four weapons with a model that fit the HUD's four fields.
    private static GameWorld Models(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.SilverBlade);
        world.Player.Equip(0, WeaponKind.Pistol);
        world.Player.Equip(1, WeaponKind.StakeCrossbow);
        world.Player.Equip(2, WeaponKind.ThrowingKnives);
        return world;
    }

    private static GameWorld Guns(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.SilverBlade);
        world.Player.Equip(0, WeaponKind.Pistol);
        world.Player.Equip(1, WeaponKind.Rifle);
        world.Player.Equip(2, WeaponKind.Blunderbuss);
        return world;
    }

    private static GameWorld AxeAndSigns(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.HuntersAxe);
        world.Player.Equip(0, WeaponKind.Pistol);
        world.Player.Equip(1, WeaponKind.Rifle);
        world.Player.Equip(2, WeaponKind.Blunderbuss);
        return world;
    }

    // Every place taken, with other models than the HUD scenes show.
    private static GameWorld InventoryModels(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.HuntersAxe);
        world.Player.Equip(0, WeaponKind.Rifle);
        world.Player.Equip(1, WeaponKind.StakeCrossbow);
        world.Player.Equip(2, WeaponKind.ThrowingKnives);
        return world;
    }
}
