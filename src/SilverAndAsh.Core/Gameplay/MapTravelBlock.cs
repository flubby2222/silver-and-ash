namespace SilverAndAsh.Core.Gameplay;

/// <summary>Why a player cannot travel from the map right now (issue #980).</summary>
public enum MapTravelBlock
{
    /// <summary>Nothing: they may travel.</summary>
    None,

    /// <summary>The player is dead.</summary>
    Dead,

    /// <summary>No unlocked teleporter they could go to - none found yet, only the one under their feet, or all sealed.</summary>
    NoDestination,

    /// <summary>The player is in a sealed room: no way out until the fight is over.</summary>
    SealedRoom,

    /// <summary>A living enemy is after the player.</summary>
    Hunted,
}
