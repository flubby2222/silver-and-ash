namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The class of an enemy for the health bar over its head (issues #1279, #1315). Each kind of enemy says which class it has
/// (<c>IEnemy.Class</c>); the picture decides from it what the bar looks like and whether the setting can switch it off.
/// </summary>
public enum EnemyClass
{
    /// <summary>An ordinary enemy (ghoul, bat): a plain bar, switchable in the settings.</summary>
    Normal,

    /// <summary>An elite (the variant ghoul, the crossbow skeleton): a golden frame with a blue gem, always shown.</summary>
    Elite,

    /// <summary>A stronger elite (the crypt warden): a golden frame with an orange gem, always shown.</summary>
    ElitePlus,

    /// <summary>The boss (Gorm): his bar stands in the HUD, none over his head.</summary>
    Boss,
}
