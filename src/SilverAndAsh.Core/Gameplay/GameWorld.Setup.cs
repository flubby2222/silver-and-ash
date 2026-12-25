using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The ways from outside the tick to change a player of this world (issue #483): the game, the photo tools and the bot
/// runs go through here instead of calling the mutators of <see cref="Gameplay.Player"/>. Each one uses the rule the game
/// itself uses - giving is taking from the floor, wielding is a left click in the inventory - so a set-up start never
/// knows a shortcut the game does not.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// Gives <paramref name="piece"/> to <paramref name="receiver"/> as if it was taken from the floor with F
    /// (<see cref="EquipmentDrop"/>): an item is always taken; a ranged weapon goes ready and full into the first free
    /// ranged place, otherwise - like a melee one - into the bag. Without room it swaps with the one in the hand, which
    /// then lies at the receiver's feet (issue #1576). No event is raised: nothing was taken from the floor.
    /// </summary>
    public void Give(Player receiver, Equipment piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        var taker = Own(receiver);
        if (Receive(taker, piece, null))
        {
            return;
        }

        var told = taker.Events.Count;
        taker.SwapIntoHand(piece.Weapon!.Value, null, taker.Position);
        var left = taker.Events.Skip(told).OfType<WeaponDropped>().Single();
        _equipmentDrops.Add(new WeaponDrop(_nextEquipmentDropId++, left.Kind, left.Position, left.Ranged, left.Wait));
    }

    /// <summary>
    /// Takes weapon <paramref name="kind"/> out of the bag of <paramref name="player"/> into the hand, as a left click on
    /// it in the inventory does: a melee one swaps with the one in the hand, a ranged one goes into the first free ranged
    /// place or swaps with the one in the hand. Returns false if the bag holds no such weapon.
    /// </summary>
    public bool Wield(Player player, WeaponKind kind) => Own(player).WieldFromBag(kind);

    /// <summary>
    /// Turns the view of <paramref name="player"/> by the mouse movement in <paramref name="input"/>, scaled by
    /// <paramref name="sensitivity"/>. The game calls it every drawn frame, between the ticks, so the view follows the
    /// mouse without the delay of a tick.
    /// </summary>
    public void Look(Player player, PlayerInput input, float sensitivity = 1f) => Own(player).Look(input, sensitivity);

    /// <summary>
    /// Deals <paramref name="damage"/> to <paramref name="player"/> like a hit and returns its events (a death among
    /// them). They stay out of <see cref="Events"/>, which holds what one tick produced. For bot runs that need a dead
    /// player at once.
    /// </summary>
    public IReadOnlyList<GameEvent> Hurt(Player player, int damage)
    {
        var events = new List<GameEvent>();
        Own(player).TakeDamage(damage, events);
        return events;
    }

    // Takes a piece the way F takes it from the floor: an item always, a weapon with PickUp (ranged place first, then
    // the bag). The one rule for the floor and for Give.
    private static bool Receive(Player taker, Equipment piece, RangedWeapon? ranged, Cooldown? wait = null)
    {
        if (piece.Item is { } item)
        {
            taker.Take(item);
            return true;
        }

        return taker.PickUp(piece.Weapon!.Value, ranged, wait);
    }

    // Only a player of this world may be changed through it.
    private Player Own(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return Players.Contains(player)
            ? player
            : throw new ArgumentException("The player does not belong to this world.", nameof(player));
    }
}
