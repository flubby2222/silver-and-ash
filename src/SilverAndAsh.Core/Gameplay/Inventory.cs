namespace SilverAndAsh.Core.Gameplay;

/// <summary>Where a place of the inventory window is: the bag of weapons not in use, the ranged places or the melee hand.</summary>
public enum InventoryPlace
{
    /// <summary>One of the <see cref="Player.InventorySlotCount"/> places for weapons that are not equipped.</summary>
    Bag,

    /// <summary>One of the <see cref="Player.RangedSlotCount"/> ranged places (right mouse button).</summary>
    Ranged,

    /// <summary>The melee hand (left mouse button); there is only one, index 0.</summary>
    Melee,
}

/// <summary>
/// A click into the open inventory (G, decision record 0008): <paramref name="Place"/> and <paramref name="Index"/> name the
/// place, <paramref name="Drop"/> tells a right click (drop it) from a left click (equip it). It comes into the tick as input
/// (online co-op rule 2), see <see cref="Input.PlayerInput.InventoryClick"/>.
/// </summary>
public readonly record struct InventoryClick(InventoryPlace Place, int Index, bool Drop = false);

/// <summary>The inventory of a player (decision record 0008, issue #193).</summary>
public sealed partial class Player
{
    /// <summary>Places for weapons that are carried but not equipped (decision record 0008).</summary>
    public const int InventorySlotCount = 6;

    // A place of the bag: the kind, and for a ranged weapon the weapon itself - it keeps its magazine in the bag. A melee
    // weapon put away keeps its wait (Melee, issue #1146): nothing ticks it in the bag, so it is found unchanged.
    private readonly record struct BagEntry(WeaponKind Kind, RangedWeapon? Ranged, Cooldown? Melee = null);

    private readonly BagEntry?[] _bag = new BagEntry?[InventorySlotCount];

    private readonly List<ItemKind> _items = [];

    /// <summary>The weapons carried but not equipped: <see cref="InventorySlotCount"/> places, empty ones null.</summary>
    public IReadOnlyList<WeaponKind?> Bag => _bag.Select(entry => entry?.Kind).ToList();

    /// <summary>The ranged weapon in bag place <paramref name="index"/> with its magazine, or null (empty, or a melee weapon).</summary>
    public RangedWeapon? BagRanged(int index) => _bag[index]?.Ranged;

    /// <summary>True while a place of the <see cref="Bag"/> is free - otherwise a weapon on the floor stays lying ("Inventory full").</summary>
    public bool HasBagRoom => Array.IndexOf(_bag, null) >= 0;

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
    /// Puts <paramref name="kind"/> (a ranged one ready and full) into the first free place of the <see cref="Bag"/>.
    /// Returns false (and keeps nothing) if all places are taken - loot (#194) then leaves the weapon lying
    /// ("Inventory full"). Tests use this, too.
    /// </summary>
    internal bool Stow(WeaponKind kind) => Stow(kind, null);

    /// <summary>
    /// Puts <paramref name="kind"/> into the first free place of the <see cref="Bag"/> as it was taken from the floor:
    /// a ranged one as <paramref name="ranged"/>, with the magazine it was dropped with - or ready and full if it comes
    /// without one (from a chest). Returns false (and keeps nothing) if all places are taken.
    /// </summary>
    internal bool Stow(WeaponKind kind, RangedWeapon? ranged)
    {
        if (ranged is not null && ranged.Kind != kind)
        {
            throw new ArgumentException($"The weapon {ranged.Kind} is no {kind}.", nameof(ranged));
        }

        if (ranged is null && Weapons.Info(kind).Hand == WeaponHand.Ranged)
        {
            ranged = new RangedWeapon(kind, _balance);
        }

        var free = Array.IndexOf(_bag, null);
        if (free < 0)
        {
            return false;
        }

        _bag[free] = new BagEntry(kind, ranged);
        return true;
    }

    /// <summary>
    /// True if this player can take weapon <paramref name="kind"/> from the floor: a ranged one fits into a free ranged
    /// place or the <see cref="Bag"/>, a melee one only into the bag (the melee hand is never empty).
    /// </summary>
    public bool HasRoomFor(WeaponKind kind) =>
        HasBagRoom || (Weapons.Info(kind).Hand == WeaponHand.Ranged && Array.IndexOf(_rangedSlots, null) >= 0);

    /// <summary>
    /// Takes weapon <paramref name="kind"/> from the floor (issue #434): a ranged one goes straight into the first free
    /// ranged place - the weapon in the hand stays the same - otherwise, like a melee one, into the <see cref="Bag"/>
    /// (<see cref="Stow(WeaponKind, RangedWeapon?)"/>). <paramref name="ranged"/> is the weapon with the magazine it was
    /// dropped with, or null (ready and full). Returns false (and keeps nothing) if there is no room.
    /// </summary>
    internal bool PickUp(WeaponKind kind, RangedWeapon? ranged)
    {
        var free = Array.IndexOf(_rangedSlots, null);
        if (free < 0 || Weapons.Info(kind).Hand != WeaponHand.Ranged)
        {
            return Stow(kind, ranged);
        }

        if (ranged is not null && ranged.Kind != kind)
        {
            throw new ArgumentException($"The weapon {ranged.Kind} is no {kind}.", nameof(ranged));
        }

        _rangedSlots[free] = ranged ?? new RangedWeapon(kind, _balance);
        return true;
    }

    /// <summary>Adds <paramref name="kind"/> to the <see cref="Items"/> - an item needs no place and is always taken.</summary>
    internal void Take(ItemKind kind) => _items.Add(kind);

    /// <summary>
    /// Takes weapon <paramref name="kind"/> from the <see cref="Bag"/> into use, as a left click on it in the open
    /// inventory does (<see cref="GameWorld.Wield"/>). Returns false if the bag holds no such weapon.
    /// </summary>
    internal bool WieldFromBag(WeaponKind kind)
    {
        var index = Array.FindIndex(_bag, entry => entry?.Kind == kind);
        if (index < 0)
        {
            return false;
        }

        Click(new InventoryClick(InventoryPlace.Bag, index));
        return true;
    }

    /// <summary>
    /// Turns the pages of the menu (Tab, G, Esc - issue #348) and carries out a click while the equipment page is open.
    /// Comes first in every tick, so a click acts on the weapons before this tick's attacks. Only the player closes the
    /// menu - neither moving nor a hit does (issue #346); a dead player's menu closes and stays closed.
    /// </summary>
    private void UseInventory(Input.PlayerInput input)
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

        if (IsInventoryOpen && input.InventoryClick is { } click)
        {
            Click(click);
        }
    }

    private void Click(InventoryClick click)
    {
        switch (click.Place)
        {
            case InventoryPlace.Bag when click.Index >= 0 && click.Index < InventorySlotCount && _bag[click.Index] is { } entry:
                if (click.Drop)
                {
                    _bag[click.Index] = null;
                    _events.Add(new WeaponDropped(Id, entry.Kind, Position, entry.Ranged));
                }
                else
                {
                    EquipFromBag(click.Index, entry);
                }

                break;
            case InventoryPlace.Ranged when click.Drop && click.Index >= 0 && click.Index < RangedSlotCount:
                DropRanged(click.Index);
                break;

            // A left click on an equipped weapon, and a right click on the melee hand, do nothing: the hand is never empty.
        }
    }

    /// <summary>
    /// Left click on a weapon in the bag: a melee weapon swaps with the one in the hand; a ranged one goes into the first
    /// free ranged place, or - all taken - swaps with the one in the hand. Ranged weapons keep their magazine; the one put
    /// away stops reloading, like on a weapon switch.
    /// </summary>
    private void EquipFromBag(int index, BagEntry entry)
    {
        if (entry.Ranged is not { } weapon)
        {
            _bag[index] = new BagEntry(Melee, null, MeleeCooldown);
            EquipMelee(entry.Kind, entry.Melee);
            return;
        }

        var free = Array.IndexOf(_rangedSlots, null);
        if (free >= 0)
        {
            _bag[index] = null;
            _rangedSlots[free] = weapon;
            return;
        }

        var putAway = Ranged;
        CancelReload(putAway);
        PutAway(putAway);
        _bag[index] = new BagEntry(putAway.Kind, putAway);
        _rangedSlots[SelectedSlot] = weapon;
        _events.Add(new WeaponSwitched(Id, SelectedSlot, weapon.Kind));
    }

    /// <summary>Right click on a ranged place: drops that weapon with its magazine - never the last one (decision record 0008).</summary>
    private void DropRanged(int slot)
    {
        if (_rangedSlots[slot] is not { } weapon || _rangedSlots.Count(place => place is not null) <= 1)
        {
            return;
        }

        CancelReload(weapon);
        PutAway(weapon);
        _rangedSlots[slot] = null;
        _events.Add(new WeaponDropped(Id, weapon.Kind, Position, weapon));
        if (slot != SelectedSlot)
        {
            return;
        }

        // The weapon in the hand is gone: the first other one comes into the hand.
        SelectedSlot = Array.FindIndex(_rangedSlots, place => place is not null);
        _events.Add(new WeaponSwitched(Id, SelectedSlot, Ranged.Kind));
    }
}
