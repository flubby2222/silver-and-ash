namespace SilverAndAsh.Core.Gameplay;

// What the picture needs from him beyond his rules.
public sealed partial class Gorm
{
    /// <summary>
    /// How long the current state lasts in all (seconds, whole ticks) - for drawing. Slamming and throwing have no set
    /// length: there it is what the wind-up before lasted, and <see cref="StateProgress"/> says nothing about them.
    /// </summary>
    public float StateSeconds => _stateTicks * SimulationClock.SecondsPerTick;
}
