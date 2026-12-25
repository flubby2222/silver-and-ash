using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The pictures and the clips of weapon effects (issue #1580): the coloured name and the effect on the weapon picture -
/// every effect on a card of its own, all of them side by side on the equipment page, the HUD's weapon fields, a find just
/// taken and a real room.
/// </summary>
internal static class WeaponEffectScenes
{
    // Which weapon stands for which effect in the pictures; every effect once.
    private static (string Name, WeaponKind Weapon, StatusKind Effect)[] Cards() =>
    [
        ("marked", WeaponKind.Club, StatusKind.Marked),
        ("flame", WeaponKind.HuntersAxe, StatusKind.CleansingFlame),
        ("chill", WeaponKind.Whip, StatusKind.GraveChill),
        ("stun", WeaponKind.Rifle, StatusKind.Stun),
        ("leech", WeaponKind.Blunderbuss, StatusKind.Leech),
    ];

    /// <summary>
    /// The clips: every card, the equipment page and the HUD's weapon fields over two seconds - one round of every effect.
    /// The equipment page is filmed without the pointer's card, which would hide the box of the hunting axe.
    /// </summary>
    public static IEnumerable<MotionScene> Clips() => All()
        .Where(scene => scene.Name.StartsWith("effect-card-", StringComparison.Ordinal)
            || scene.Name.StartsWith("effect-inventory", StringComparison.Ordinal)
            || scene.Name.StartsWith("effect-hud", StringComparison.Ordinal))
        .Select(scene => new MotionScene(
            $"{scene.Name}-moves",
            $"Two seconds of {scene.Name}: the effects on the weapon pictures move (issue #1580).",
            studio => scene.Build(studio) with { Ticks = WeaponEffectPicture.LoopTicks, InventoryPointed = null }));

    public static IEnumerable<PhotoScene> All() =>
    [
        .. Cards().Select(card => new PhotoScene(
            $"effect-card-{card.Name}",
            $"{card.Weapon} with {card.Effect} lying in the showroom: the effect in the prompt and on its card with chance and summary (issue #1580).",
            studio => new PhotoSetup(Lying(studio, card.Weapon, card.Effect)))),
        new("effect-inventory", "The equipment page with a weapon of every effect and the pointer on the hunting axe in the bag (issue #1580).",
            Inventory),
        new("effect-hud", "The HUD's four weapon fields: Marked in the hand, Stun, Flame and Chill on the ranged places (issue #1580).",
            studio => InHands(
                studio,
                (WeaponKind.Club, StatusKind.Marked), (WeaponKind.Rifle, StatusKind.Stun),
                (WeaponKind.Blunderbuss, StatusKind.CleansingFlame), (WeaponKind.StakeCrossbow, StatusKind.GraveChill))),
        new("effect-hud-2", "The HUD's weapon fields: Leech in the hand, Marked and Chill, and a pistol without an effect (issue #1580).",
            studio => InHands(
                studio,
                (WeaponKind.HuntersAxe, StatusKind.Leech), (WeaponKind.Pistol, null),
                (WeaponKind.Rifle, StatusKind.Marked), (WeaponKind.Blunderbuss, StatusKind.GraveChill))),
        new("effect-taken", "The rifle with Stun just taken with F: the toast and the card after taking it (issue #1580).",
            studio => new PhotoSetup(Lying(studio, WeaponKind.Rifle, StatusKind.Stun))
            {
                Ticks = 45,
                Input = tick => PlayerInput.None with { Interact = tick == 0 },
            }),
        new("effect-room", "The start room of level 0: the hunting axe with Flame in hand, the club with Marked it was swapped for at the feet, with prompt, card and stats (issue #1580).",
            studio => new PhotoSetup(InTheStartRoom(studio)) { Ticks = 220 }),
    ];

    private static GameWorld Lying(PhotoStudio studio, WeaponKind weapon, StatusKind effect)
    {
        var world = PhotoScenes.BeforeEquipment(studio, piece => piece is WeaponPiece shown && shown.Weapon == weapon);
        world.WeaponEffects.Give(weapon, effect);
        return world;
    }

    // One weapon in the hand and one on each ranged place, each with its effect (none for a starting weapon).
    private static PhotoSetup InHands(
        PhotoStudio studio, (WeaponKind Kind, StatusKind? Effect) melee, params (WeaponKind Kind, StatusKind? Effect)[] ranged)
    {
        var world = studio.StartRun();
        foreach (var (weapon, effect) in ranged.Prepend(melee))
        {
            if (effect is { } carried)
            {
                world.WeaponEffects.Give(weapon, carried);
            }
        }

        world.Player.EquipMelee(melee.Kind);
        for (var slot = 0; slot < ranged.Length; slot++)
        {
            world.Player.Equip(slot, ranged[slot].Kind);
        }

        return new PhotoSetup(world);
    }

    private static PhotoSetup Inventory(PhotoStudio studio)
    {
        var world = studio.StartRun();
        foreach (var (_, weapon, effect) in Cards())
        {
            world.WeaponEffects.Give(weapon, effect);
        }

        world.Player.EquipMelee(WeaponKind.Club);
        world.Player.Equip(1, WeaponKind.Rifle);
        world.Player.Equip(2, WeaponKind.Blunderbuss);
        // The card covers the places right of the one pointed at: the whip stands left of it, so every effect stays in view.
        world.Player.Stow(WeaponKind.Whip);
        world.Player.Stow(WeaponKind.HuntersAxe);
        return new PhotoSetup(world)
        {
            InventoryPointed = new InventoryClick(InventoryPlace.Bag, 1),
            Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
        };
    }

    // Every place is taken, so giving one more weapon swaps the club in the hand onto the floor, as F would (issue #1576).
    private static GameWorld InTheStartRoom(PhotoStudio studio)
    {
        var world = studio.StartRun();
        var player = world.Player;
        world.WeaponEffects.Give(WeaponKind.Club, StatusKind.Marked);
        player.EquipMelee(WeaponKind.Club);
        player.Equip(1, WeaponKind.Rifle);
        player.Equip(2, WeaponKind.Blunderbuss);
        while (player.HasRoomFor(WeaponKind.HuntersAxe))
        {
            player.Stow(WeaponKind.Rifle);
        }

        world.WeaponEffects.Give(WeaponKind.HuntersAxe, StatusKind.CleansingFlame);
        world.Give(player, Equipment.Of(WeaponKind.HuntersAxe));
        var lying = player.Position;
        var back = new Vector3(0f, 0f, -1.3f);   // the run starts looking south
        player.PlaceAt(lying - back);
        PhotoStudio.Face(player, lying + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        return world;
    }
}
