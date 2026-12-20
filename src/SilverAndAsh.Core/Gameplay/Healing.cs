namespace SilverAndAsh.Core.Gameplay;

/// <summary>How much healing an enemy really takes (issue #1332: the crypt warden's ring) - a pure rule, the same for every kind.</summary>
internal static class Healing
{
    /// <summary>What an enemy with <paramref name="health"/> of <paramref name="maxHealth"/> gets of <paramref name="amount"/>: nothing if it is dead, never above its maximum.</summary>
    public static int Amount(int health, int maxHealth, int amount) =>
        health <= 0 ? 0 : Math.Clamp(amount, 0, Math.Max(0, maxHealth - health));
}
