using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A piece of equipment lying in the level (decision record 0008, issue #317): a weapon (<see cref="WeaponDrop"/>) or
/// an item (<see cref="ItemDrop"/>). It falls to the floor and stays there. A player takes it with F - walking over it
/// does nothing. A ranged weapon goes into a free ranged place (issue #434); without one - and a melee weapon always -
/// it swaps with the weapon in the hand (issue #1576); an item needs no place.
/// </summary>
public abstract class EquipmentDrop : IEquipmentOffer
{
    /// <summary>Half the width of the box a player has to look at to take it - a little wider than the piece itself.</summary>
    public const float BoxRadius = 0.35f;

    /// <summary>Height of that box above the floor.</summary>
    public const float BoxHeight = 0.5f;

    private Vector3 _velocity;
    private int _revealTicksLeft;
    private int _revealTotal;

    /// <summary>Creates it lying at <paramref name="position"/> (the bottom of its body; it falls from there).</summary>
    protected EquipmentDrop(int id, Vector3 position)
    {
        Id = id;
        Position = position;
        PreviousPosition = position;
    }

    public int Id { get; }

    /// <summary>What lies there: its name and tier.</summary>
    public abstract Equipment Piece { get; }

    /// <summary>Bottom centre of its body in world coordinates.</summary>
    public Vector3 Position { get; private set; }

    /// <summary>The position one tick earlier, for smooth drawing between ticks.</summary>
    public Vector3 PreviousPosition { get; private set; }

    /// <summary>
    /// True as long as it lies there, it is offered. Not while it is still being
    /// revealed above a chest (<see cref="IsRevealing"/>): only when that is over.
    /// </summary>
    public bool CanInteract => _revealTicksLeft == 0;

    /// <summary>True while a chest still reveals this piece (issue #1339); it cannot be taken until then.</summary>
    public bool IsRevealing => _revealTicksLeft > 0;

    /// <summary>True for a piece that hovers above its chest and never falls (the contents of a chest, issue #1339).</summary>
    public bool Hovers { get; private set; }

    /// <summary>The number of the chest this piece comes out of (<see cref="Hovers"/>), or -1.</summary>
    public int ChestId { get; private set; } = -1;

    /// <summary>Ticks since the reveal began; while it is not revealed (any more) the whole length of it.</summary>
    public int RevealElapsed => _revealTotal - _revealTicksLeft;

    /// <summary>Ticks the whole reveal takes; 0 for a piece that was never revealed.</summary>
    public int RevealTotal => _revealTotal;

    public Vector3 BoxMin => Position - new Vector3(BoxRadius, 0f, BoxRadius);

    public Vector3 BoxMax => Position + new Vector3(BoxRadius, BoxHeight, BoxRadius);

    /// <summary>
    /// "Take Rifle (Rare)" in the colour of its tier; for a weapon "Swap Pistol for Rifle (Rare)" when
    /// <paramref name="player"/> has no free place for it (<see cref="Player.HasRoomFor"/>). An item is always taken.
    /// </summary>
    public InteractionOffer OfferFor(Player player) => OfferFor(player, kind => Weapons.Info(kind).Name);

    /// <summary>
    /// The same offer with the weapons named by <paramref name="weaponName"/> (with their effects, issue #1580): it is
    /// asked for each weapon in the order of the text - the one in the hand first, then the one on the floor.
    /// </summary>
    public InteractionOffer OfferFor(Player player, Func<WeaponKind, string> weaponName)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(weaponName);
        if (this is not WeaponDrop weapon || player.HasRoomFor(weapon.Kind))
        {
            var taken = this is WeaponDrop drop ? weaponName(drop.Kind) : Piece.Name;
            return new InteractionOffer($"Take {taken} ({Piece.Tier})", true, Piece.Tier);
        }

        var held = Weapons.Info(weapon.Kind).Hand == WeaponHand.Melee ? player.Melee : player.Ranged.Kind;
        var given = weaponName(held);
        return new InteractionOffer($"Swap {given} for {weaponName(weapon.Kind)} ({Piece.Tier})", true, Piece.Tier, Swaps: true);
    }

    /// <summary>
    /// Makes this a piece that hovers where it lies (it does not fall) and is revealed for <paramref name="ticks"/> ticks,
    /// in which it cannot be taken: the content of chest <paramref name="chestId"/> (issue #1339,
    /// <see cref="ChestRevealTiming"/>), or with -1 a piece of Sirius' Relief on its way out of the water (issue #438,
    /// <see cref="WellThrowTiming"/>).
    /// </summary>
    public void BeginReveal(int chestId, int ticks)
    {
        ChestId = chestId;
        Hovers = true;
        _revealTotal = ticks;
        _revealTicksLeft = ticks;
    }

    /// <summary>Lays it at world height <paramref name="height"/>, at once: on top of what has come down on it (issue #1856).</summary>
    internal void LiftTo(float height)
    {
        Position = Position with { Y = height };
        PreviousPosition = Position;
        _velocity = Vector3.Zero;
    }

    /// <summary>One tick of falling (with <paramref name="gravity"/>) until it lies on the floor; a hovering piece counts down its reveal instead.</summary>
    public void Fall(World.Level level, float gravity)
    {
        ArgumentNullException.ThrowIfNull(level);
        PreviousPosition = Position;
        if (Hovers)
        {
            _revealTicksLeft = Math.Max(0, _revealTicksLeft - 1);
            return;
        }

        (Position, _velocity, _) = CharacterCollision.MoveVertically(
            level, Position, _velocity, BodySizes.Pickup.Radius, BodySizes.Pickup.Height, gravity, SimulationClock.SecondsPerTick);
    }
}

/// <summary>An item lying in the level, from a chest or Gorm (#318) or put there by the showroom.</summary>
public sealed class ItemDrop : EquipmentDrop
{
    /// <summary>Creates <paramref name="kind"/> lying at <paramref name="position"/>.</summary>
    public ItemDrop(int id, ItemKind kind, Vector3 position)
        : base(id, position)
    {
        Piece = Equipment.Of(kind);
        Kind = kind;
    }

    public ItemKind Kind { get; }

    public override Equipment Piece { get; }
}
