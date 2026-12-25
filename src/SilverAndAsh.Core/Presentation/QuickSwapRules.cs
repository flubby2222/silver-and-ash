namespace SilverAndAsh.Core.Presentation;

/// <summary>What a digit key of one frame means: a ranged place to draw, or a bag place to swap with - never both.</summary>
public readonly record struct DigitChoice(int? SelectSlot, int? QuickSwap);

/// <summary>
/// The quick swap (issue #1634): while Q is held the bag lies open over the weapon fields and a digit swaps at once. When
/// it is open and what a digit means needs no window or key, so it stands here; the game only reads the keys and draws.
/// The swap itself is a rule of <see cref="Gameplay.Player"/> and comes into the tick as
/// <see cref="Input.PlayerInput.QuickSwap"/>.
/// </summary>
public static class QuickSwapRules
{
    /// <summary>
    /// Whether the bag lies open for one player: the key is held, the player is alive, the world is not frozen (Esc menu,
    /// end screen) and no window (bonus choice, map or equipment page, destination choice) is open.
    /// </summary>
    public static bool IsOpen(bool held, bool isDead, bool frozen, bool boonOpen, bool menuOpen, bool travelWindowOpen) =>
        held && !isDead && !frozen && !boonOpen && !menuOpen && !travelWindowOpen;

    /// <summary>
    /// The digit pressed (0 for the key 1), or null: with the bag open it names a bag place; otherwise the first
    /// <see cref="Gameplay.Player.RangedSlotCount"/> digits name a ranged place and the rest do nothing.
    /// </summary>
    public static DigitChoice Digit(int? digit, bool open)
    {
        if (digit is not { } pressed || pressed < 0)
        {
            return default;
        }

        if (open)
        {
            return pressed < Gameplay.Player.InventorySlotCount ? new DigitChoice(null, pressed) : default;
        }

        return pressed < Gameplay.Player.RangedSlotCount ? new DigitChoice(pressed, null) : default;
    }
}
