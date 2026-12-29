using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The "[F] ..." prompt over a weapon with effects (issue #1580): the offer with every effect after its weapon's name
/// ("Take Club - Marked (Common)") and where each name of an effect starts in the text, for its mark.
/// </summary>
public sealed record EffectPrompt(InteractionOffer Offer, IReadOnlyList<(StatusKind Kind, int Start)> Effects)
{
    /// <summary>
    /// The prompt for <paramref name="target"/> as <paramref name="player"/> sees it. Anything but a weapon - and a weapon
    /// without an effect - is told as <see cref="IInteractable.OfferFor"/> tells it.
    /// </summary>
    public static EffectPrompt Of(GameWorld world, Player player, IInteractable target)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(target);
        if (target is not WeaponDrop drop)
        {
            return new EffectPrompt(target.OfferFor(player), []);
        }

        var named = new List<WeaponKind>();
        var offer = drop.OfferFor(player, kind =>
        {
            named.Add(kind);
            return WeaponEffects.Label(Weapons.Info(kind).Name, world.WeaponEffects.Of(kind));
        });
        var marks = new List<(StatusKind, int)>();
        var from = 0;
        foreach (var kind in named)
        {
            var label = WeaponEffects.Label(Weapons.Info(kind).Name, world.WeaponEffects.Of(kind));
            var at = offer.Text.IndexOf(label, from, StringComparison.Ordinal);
            from = at + label.Length;
            if (world.WeaponEffects.Of(kind) is { } effect)
            {
                marks.Add((effect, from - WeaponEffects.NameOf(effect).Length));
            }
        }

        return new EffectPrompt(offer, marks);
    }
}
