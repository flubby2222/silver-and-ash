using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What a player sees while looking at a piece of equipment (issue #1311): its card on the left and, on the right, their
/// own stats (<see cref="CharacterSheet"/>) and boons. Both are gone as soon as they look away. It is about "a player" -
/// two players each get their own view of their own target.
/// </summary>
/// <param name="Card">The card of the piece looked at.</param>
/// <param name="Stats">The lines of <see cref="CharacterSheet.Stats"/> of this player.</param>
/// <param name="Boons">The lines of <see cref="CharacterSheet.Boons"/> of this player (may be empty).</param>
public sealed record GearFocus(GearCard Card, IReadOnlyList<SheetLine> Stats, IReadOnlyList<SheetLine> Boons)
{
    /// <summary>The view of <paramref name="player"/>, or null while they look at no piece of equipment within reach.</summary>
    public static GearFocus? Of(GameWorld world, Player player)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        if (world.InteractionTarget(player) is not IEquipmentOffer offer)
        {
            return null;
        }

        var card = GearCards.Of(world, player, offer.Piece, offer.OfferFor(player));
        return new GearFocus(card, CharacterSheet.Stats(world, player), CharacterSheet.Boons(player, world.Balance.Boons));
    }
}
