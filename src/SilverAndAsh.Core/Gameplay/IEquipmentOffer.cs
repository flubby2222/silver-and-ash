namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Something a player can take that is a piece of equipment (issue #1311): a drop on the floor today, a merchant's offer
/// later. While a player looks at it the game shows its card on the left and the player's stats on the right
/// (<see cref="GearFocus"/>).
/// </summary>
public interface IEquipmentOffer : IInteractable
{
    /// <summary>The piece that is offered.</summary>
    Equipment Piece { get; }
}
