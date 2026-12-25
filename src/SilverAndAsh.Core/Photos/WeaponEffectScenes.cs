using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The pictures of weapon effects in names and on cards (issue #1580): every effect on a card of its own, all of them
/// side by side on the equipment page, a find just taken, a real room - and the other look of the mark to compare.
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

    public static IEnumerable<PhotoScene> All() =>
    [
        .. Cards().Select(card => new PhotoScene(
            $"effect-card-{card.Name}",
            $"{card.Weapon} with {card.Effect} lying in the showroom: the effect in the prompt and on its card with chance and summary (issue #1580).",
            studio => new PhotoSetup(Lying(studio, card.Weapon, card.Effect)))),
        new("effect-card-ink", "Like effect-card-stun with the other look of the mark: coloured letters instead of a stripe (issue #1580).",
            studio => new PhotoSetup(Lying(studio, WeaponKind.Rifle, StatusKind.Stun)) { MarkStyle = EffectMarkStyle.Ink }),
        new("effect-inventory", "The equipment page with a weapon of every effect and the pointer on the hunting axe in the bag (issue #1580).",
            studio => Inventory(studio, EffectMarkStyle.Stripe)),
        new("effect-inventory-ink", "Like effect-inventory with coloured letters instead of stripes (issue #1580).",
            studio => Inventory(studio, EffectMarkStyle.Ink)),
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

    private static PhotoSetup Inventory(PhotoStudio studio, EffectMarkStyle style)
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
            MarkStyle = style,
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
