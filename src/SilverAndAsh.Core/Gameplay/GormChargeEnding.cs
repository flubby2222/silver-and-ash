namespace SilverAndAsh.Core.Gameplay;

/// <summary>How a run of Gorm's charge ended (issue #1241): only for drawing his rest after it.</summary>
public enum GormChargeEnding
{
    /// <summary>He ran into a player: the blow, then he stands winded.</summary>
    Hit,

    /// <summary>He ran into a wall or other obstacle he could not break.</summary>
    Crashed,

    /// <summary>He ran the whole length of the charge and found nothing.</summary>
    RanOut,
}
