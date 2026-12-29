namespace SilverAndAsh.Core.Gameplay;

/// <summary>How a teleporter shows itself (issue #1575), see <see cref="GameWorld.StateOf"/>.</summary>
public enum TeleporterState
{
    /// <summary>Not found yet: the silver is blind, ash lies in the bowls.</summary>
    Dormant,

    /// <summary>Unlocked: cold flames burn in the bowls.</summary>
    Active,

    /// <summary>A player stands on it and could travel: the flames stand high and a way opens in every mirror.</summary>
    InUse,
}
