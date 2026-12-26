using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>The inventory of a player (decision record 0008, issue #193).</summary>
public sealed partial class Player
{
    private readonly List<ItemKind> _items = [];

    /// <summary>
    /// The items this player has found, in the order taken (decision record 0008): passive for the whole run, no place
    /// needed. Their effects work for this player from the moment taken (<see cref="ItemEffects"/>, #195 and #196). An
    /// Ashen Heart leaves the list again when it breaks.
    /// </summary>
    public IReadOnlyList<ItemKind> Items => _items;

    /// <summary>
    /// The menu of this player: closed, the map page (Tab) or the equipment page (G), issue #348. The world goes on
    /// meanwhile; only the player closes it - neither moving nor a hit does (issue #346).
    /// </summary>
    public PlayerMenu Menu { get; private set; }

    /// <summary>True while the menu shows the equipment page (G) - the inventory of decision record 0008.</summary>
    public bool IsInventoryOpen => Menu.Page == PlayerMenuPage.Equipment;

    /// <summary>Closes the menu for the player: a journey from the map takes them away from it (issue #980).</summary>
    internal void CloseMenu() => Menu = PlayerMenu.Closed;

    /// <summary>
    /// True if this player has a free place for weapon <paramref name="kind"/> from the floor: a free ranged place for a
    /// ranged one, never for a melee one (the melee hand is never empty). Without a free place, F swaps it with the one in
    /// the hand (<see cref="SwapIntoHand"/>, issue #1576).
    /// </summary>
    public bool HasRoomFor(WeaponKind kind) =>
        Weapons.Info(kind).Hand == WeaponHand.Ranged && Array.IndexOf(_rangedSlots, null) >= 0;

    /// <summary>
    /// Takes the ranged weapon <paramref name="kind"/> from the floor into the first free ranged place (issue #434) - the
    /// weapon in the hand stays the same. <paramref name="ranged"/> is the weapon with the magazine it was laid down with,
    /// or null (ready and full). Returns false (and keeps nothing) if there is no free place (<see cref="HasRoomFor"/>).
    /// </summary>
    internal bool PickUp(WeaponKind kind, RangedWeapon? ranged)
    {
        if (!HasRoomFor(kind))
        {
            return false;
        }

        if (ranged is not null && ranged.Kind != kind)
        {
            throw new ArgumentException($"The weapon {ranged.Kind} is no {kind}.", nameof(ranged));
        }

        _rangedSlots[Array.IndexOf(_rangedSlots, null)] = ranged ?? new RangedWeapon(kind, _balance);
        return true;
    }

    /// <summary>
    /// F on weapon <paramref name="kind"/> while there is no free place for it (issue #1576): it goes into the hand and the one
    /// from there is told as <see cref="WeaponDropped"/> at <paramref name="place"/> - no weapon leaves a player in any
    /// other way. A melee weapon takes the place of the melee one, a ranged one that of the ranged one in the hand, with
    /// the magazine it brings (<paramref name="ranged"/>, or ready and full). A swap shortens no wait: the one laid down
    /// keeps its magazine and what is left of its wait (issue #1146), and the one taken up brings its own - for a melee
    /// weapon as <paramref name="wait"/>. A reload breaks off, as on a weapon switch.
    /// </summary>
    internal void SwapIntoHand(WeaponKind kind, RangedWeapon? ranged, Vector3 place, Cooldown? wait = null)
    {
        if (ranged is not null && ranged.Kind != kind)
        {
            throw new ArgumentException($"The weapon {ranged.Kind} is no {kind}.", nameof(ranged));
        }

        if (Weapons.Info(kind).Hand == WeaponHand.Melee)
        {
            _events.Add(new WeaponDropped(Id, Melee, place, Wait: MeleeCooldown));
            EquipMelee(kind, wait);
            return;
        }

        var putAway = Ranged;
        var told = _events.Count;
        CancelReload(putAway);
        // The world swaps after the player's own tick, so the combo hears of the broken-off reload here (issue #1593).
        Combo.Follow([.. _events.Skip(told)], _events);
        PutAway(putAway);
        _events.Add(new WeaponDropped(Id, putAway.Kind, place, putAway));
        _rangedSlots[SelectedSlot] = ranged ?? new RangedWeapon(kind, _balance);
        _events.Add(new WeaponSwitched(Id, SelectedSlot, kind));
    }

    /// <summary>Adds <paramref name="kind"/> to the <see cref="Items"/> - an item needs no place and is always taken.</summary>
    internal void Take(ItemKind kind) => _items.Add(kind);

    /// <summary>
    /// Turns the pages of the menu (Tab, G, Esc - issue #348). Comes first in every tick. Only the player closes the menu -
    /// neither moving nor a hit does (issue #346); a dead player's menu closes and stays closed.
    /// </summary>
    private void UseMenu(Input.PlayerInput input)
    {
        if (IsDead)
        {
            Menu = PlayerMenu.Closed;
            return;
        }

        if (input.PressMenu is { } key)
        {
            Menu = Menu.Press(key);
        }
    }
}
