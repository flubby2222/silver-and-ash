namespace SilverAndAsh.Core.World;

/// <summary>
/// The four tiers of chests (decision record 0006) - from the plain wooden chest up to the red one. Higher tiers are
/// locked more often and hold more. Items and weapons have five tiers since issue #1305 (<see cref="Gameplay.ItemTier"/>);
/// each chest gives at least one of them (<see cref="ChestTierNames.LootTier"/>) - no chest has Legendary as its own.
/// </summary>
public enum ChestTier
{
    /// <summary>Beggar's Chest: wood. Item tier Common.</summary>
    Beggar,

    /// <summary>Guard's Chest: metal. Item tier Rare.</summary>
    Guard,

    /// <summary>King's Chest: gold. Item tier Epic.</summary>
    King,

    /// <summary>Vampire's Chest: red, always locked. Item tier Vampiric.</summary>
    Vampire,
}

/// <summary>Names of the chest tiers as shown in the game.</summary>
public static class ChestTierNames
{
    /// <summary>"Beggar's Chest", "Guard's Chest", "King's Chest" or "Vampire's Chest".</summary>
    public static string ChestName(this ChestTier tier) => tier switch
    {
        ChestTier.Beggar => "Beggar's Chest",
        ChestTier.Guard => "Guard's Chest",
        ChestTier.King => "King's Chest",
        ChestTier.Vampire => "Vampire's Chest",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown chest tier."),
    };

    /// <summary>The item tier a chest of <paramref name="tier"/> gives at least: Beggar Common, Guard Rare, King Epic, Vampire Vampiric.</summary>
    public static Gameplay.ItemTier LootTier(this ChestTier tier) => tier switch
    {
        ChestTier.Beggar => Gameplay.ItemTier.Common,
        ChestTier.Guard => Gameplay.ItemTier.Rare,
        ChestTier.King => Gameplay.ItemTier.Epic,
        ChestTier.Vampire => Gameplay.ItemTier.Vampiric,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown chest tier."),
    };
}
