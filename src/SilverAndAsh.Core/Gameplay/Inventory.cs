using System.Numerics;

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
/// A left click into the open inventory (G, decision record 0008): <paramref name="Place"/> and <paramref name="Index"/> name
/// the place; it equips what lies there - a weapon is only ever swapped, never thrown away (issue #1576). It comes into the
/// tick as input (online co-op rule 2), see <see cref="Input.PlayerInput.InventoryClick"/>.
/// </summary>
public readonly record struct InventoryClick(InventoryPlace Place, int Index);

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

    /// <summary>True while a place of the <see cref="Bag"/> is free - otherwise a melee weapon from the floor swaps with the one in the hand.</summary>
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

    /// <summary>
    /// Puts <paramref name="kind"/> (a ranged one ready and full) into the first free place of the <see cref="Bag"/>.
    /// Returns false (and keeps nothing) if all places are taken. Tests use this, too.
    /// </summary>
    internal bool Stow(WeaponKind kind) => Stow(kind, null);

    /// <summary>
    /// Puts <paramref name="kind"/> into the first free place of the <see cref="Bag"/> as it was taken from the floor:
    /// a ranged one as <paramref name="ranged"/>, with the magazine it was dropped with - or ready and full if it comes
    /// without one (from a chest). A melee one keeps the <paramref name="wait"/> it was left with. Returns false (and keeps
    /// nothing) if all places are taken.
    /// </summary>
    internal bool Stow(WeaponKind kind, RangedWeapon? ranged, Cooldown? wait = null)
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

        _bag[free] = new BagEntry(kind, ranged, wait);
        return true;
    }

    /// <summary>
    /// True if this player can take weapon <paramref name="kind"/> from the floor: a ranged one fits into a free ranged
    /// place or the <see cref="Bag"/>, a melee one only into the bag (the melee hand is never empty). Without room, F swaps
    /// it with the one in the hand (<see cref="SwapIntoHand"/>, issue #1576).
    /// </summary>
    public bool HasRoomFor(WeaponKind kind) =>
        HasBagRoom || (Weapons.Info(kind).Hand == WeaponHand.Ranged && Array.IndexOf(_rangedSlots, null) >= 0);

    /// <summary>
    /// Takes weapon <paramref name="kind"/> from the floor (issue #434): a ranged one goes straight into the first free
    /// ranged place - the weapon in the hand stays the same - otherwise, like a melee one, into the <see cref="Bag"/>
    /// (<see cref="Stow(WeaponKind, RangedWeapon?, Cooldown?)"/>). <paramref name="ranged"/> is the weapon with the magazine
    /// it was dropped with, or null (ready and full); <paramref name="wait"/> is what a melee one had left of its wait, or
    /// null (ready). Returns false (and keeps nothing) if there is no room.
    /// </summary>
    internal bool PickUp(WeaponKind kind, RangedWeapon? ranged, Cooldown? wait = null)
    {
        var free = Array.IndexOf(_rangedSlots, null);
        if (free < 0 || Weapons.Info(kind).Hand != WeaponHand.Ranged)
        {
            return Stow(kind, ranged, wait);
        }

        if (ranged is not null && ranged.Kind != kind)
        {
            throw new ArgumentException($"The weapon {ranged.Kind} is no {kind}.", nameof(ranged));
        }

        _rangedSlots[free] = ranged ?? new RangedWeapon(kind, _balance);
        return true;
    }

    /// <summary>
    /// F on weapon <paramref name="kind"/> while there is no room for it (issue #1576): it goes into the hand and the one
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

        if (input.QuickSwap is { } place)
        {
            QuickSwap(place);
        }
    }

    // Only the bag has something to click: a weapon in the hand is there already, and the hand is never empty.
    private void Click(InventoryClick click)
    {
        if (click.Place == InventoryPlace.Bag && click.Index >= 0 && click.Index < InventorySlotCount && _bag[click.Index] is { } entry)
        {
            EquipFromBag(click.Index, entry);
        }
    }

    /// <summary>
    /// A digit of the quick swap (issue #1634, Q held): the weapon in bag place <paramref name="index"/> goes straight
    /// into the hand and the one from there into that place - melee for melee, ranged for the ranged one in the hand, also
    /// while a ranged place is free. An empty or unknown place does nothing. The swap itself is the one of the inventory
    /// (<see cref="SwapMeleeWithBag"/>, <see cref="SwapRangedWithBag"/>), so magazine, waits and combo follow its rules.
    /// </summary>
    private void QuickSwap(int index)
    {
        if (index < 0 || index >= InventorySlotCount || _bag[index] is not { } entry)
        {
            return;
        }

        if (entry.Ranged is { } weapon)
        {
            SwapRangedWithBag(index, weapon);
        }
        else
        {
            SwapMeleeWithBag(index, entry);
        }
    }

    /// <summary>
    /// The place a left click on a weapon <paramref name="kind"/> of the bag puts it: the melee hand, the first free
    /// ranged place, or - all taken - the ranged place in the hand. The inventory compares with it (issue #1632).
    /// </summary>
    internal InventoryClick EquipTarget(WeaponKind kind)
    {
        if (Weapons.Info(kind).Hand == WeaponHand.Melee)
        {
            return new InventoryClick(InventoryPlace.Melee, 0);
        }

        var free = Array.IndexOf(_rangedSlots, null);
        return new InventoryClick(InventoryPlace.Ranged, free >= 0 ? free : SelectedSlot);
    }

    /// <summary>
    /// Left click on a weapon in the bag: a melee weapon swaps with the one in the hand; a ranged one goes into the first
    /// free ranged place, or - all taken - swaps with the one in the hand.
    /// </summary>
    private void EquipFromBag(int index, BagEntry entry)
    {
        if (entry.Ranged is not { } weapon)
        {
            SwapMeleeWithBag(index, entry);
            return;
        }

        var target = EquipTarget(entry.Kind);
        if (_rangedSlots[target.Index] is null)
        {
            _bag[index] = null;
            _rangedSlots[target.Index] = weapon;
            return;
        }

        SwapRangedWithBag(index, weapon);
    }

    // The melee weapon of bag place `index` and the one in the hand change places, each with its own wait.
    private void SwapMeleeWithBag(int index, BagEntry entry)
    {
        _bag[index] = new BagEntry(Melee, null, MeleeCooldown);
        EquipMelee(entry.Kind, entry.Melee);
    }

    // The ranged weapon of bag place `index` and the one in the hand change places. Both keep their magazine; the one put
    // away stops reloading, like on a weapon switch.
    private void SwapRangedWithBag(int index, RangedWeapon weapon)
    {
        var putAway = Ranged;
        CancelReload(putAway);
        PutAway(putAway);
        _bag[index] = new BagEntry(putAway.Kind, putAway);
        _rangedSlots[SelectedSlot] = weapon;
        _events.Add(new WeaponSwitched(Id, SelectedSlot, weapon.Kind));
    }
}
