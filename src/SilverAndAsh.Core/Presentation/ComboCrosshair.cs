using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The arc beside the crosshair: left of the dot for <see cref="WeaponHand.Melee"/>, right of it for
/// <see cref="WeaponHand.Ranged"/>. <paramref name="Left"/> is the share of the time that is left (1 to 0),
/// <paramref name="Tier"/> that of the combo (0 to 3), <paramref name="Age"/> the ticks since the latest hit counted and
/// <paramref name="Flash"/> how much of the flash of a new tier is left (1 to 0, 0 = none).
/// </summary>
public readonly record struct ComboMark(WeaponHand Hand, float Left, int Tier, int Age, float Flash);

/// <summary>
/// What the crosshair of one player shows of their combo (issue #1017): an arc on the side of the hand whose hit counts
/// next. It draws in as the time runs out, stands while a charge holds the time, gets stronger with every tier and flashes
/// when a new one is reached. Hand, time and tier are read from <see cref="Player.Combo"/>, the moments from
/// <see cref="ComboCounted"/> and <see cref="ComboTierReached"/>; counted in ticks, so it stands still with the world. The
/// game only draws it.
/// </summary>
/// <param name="playerId">The player whose screen this is; the events of other players are ignored.</param>
public sealed class ComboCrosshair(int playerId)
{
    /// <summary>How long the flash of a new tier lasts.</summary>
    public const int FlashTicks = 15;

    private int _age;
    private int _flashTicksLeft;

    /// <summary>Takes up <paramref name="gameEvent"/> if it is about this player's combo.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case ComboCounted counted when counted.PlayerId == playerId:
                _age = 0;
                break;
            case ComboTierReached reached when reached.PlayerId == playerId:
                _flashTicksLeft = FlashTicks;
                break;
            case ComboTierLost lost when lost.PlayerId == playerId:
            case ComboEnded ended when ended.PlayerId == playerId:
                _flashTicksLeft = 0;
                break;
        }
    }

    /// <summary>One simulation tick goes by.</summary>
    public void Tick()
    {
        _age++;
        _flashTicksLeft = Math.Max(0, _flashTicksLeft - 1);
    }

    /// <summary>The arc to draw now, or null while no combo of this player runs.</summary>
    public ComboMark? Mark(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.Players.FirstOrDefault(player => player.Id == playerId) is not { IsDead: false } player
            || player.Combo is not { NextHand: { } next, FullTicks: > 0 } combo)
        {
            return null;
        }

        return new ComboMark(next, (float)combo.TicksLeft / combo.FullTicks, combo.Tier, _age, (float)_flashTicksLeft / FlashTicks);
    }
}
