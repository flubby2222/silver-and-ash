using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The colours of the prompt under the crosshair ("[F] Open", "[F] Take Rifle (Forged)", "Locked - needs a key"), in
/// one place (issue #832). The text of an offer never takes the colour of a tier: since loot shimmers in the colour of
/// its tier (issue #825, <see cref="LootShimmer"/>) the prompt lies over a glow of that very colour - red on red, blue
/// on blue. The tier shows in the shimmer and stands in the text by name.
/// </summary>
public static class InteractionPromptLook
{
    /// <summary>The ramp of the text: the bone white of the HUD's texts is its lightest step.</summary>
    public const string TextRamp = "Haut/Knochen";

    /// <summary>The ramp of the shadow: its darkest step, the shadow of the HUD's texts.</summary>
    public const string ShadowRamp = "Stein";

    /// <summary>The key in front of an offer that is possible ("[F] ").</summary>
    public static HudColor Key { get; } = new(230, 190, 90);

    /// <summary>
    /// What F would do, whatever is offered - a door, a chest or equipment of any tier: Haut/Knochen 7, the bone white of
    /// the HUD's numbers and names (<see cref="HudParts.TextMain"/>). Neutral and lighter than every tier colour.
    /// </summary>
    public static HudColor Text { get; } = new(216, 210, 192);

    /// <summary>Why F would do nothing right now ("Inventory full"): dimmer.</summary>
    public static HudColor NotPossible { get; } = new(160, 150, 150);

    /// <summary>
    /// The dark shadow below and right of the whole prompt: Stein 0, as under the HUD's texts
    /// (<see cref="HudParts.TextShadow"/>). It keeps the light text apart from a light glow behind it.
    /// </summary>
    public static HudColor Shadow { get; } = new(16, 11, 20);

    /// <summary>The colour of the text of <paramref name="offer"/>: by whether it is possible, never by its tier.</summary>
    public static HudColor TextOf(InteractionOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return offer.IsPossible ? Text : NotPossible;
    }
}
