using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Issue #1804: once every column of his hall has broken, the ceiling gives way - every
/// <see cref="GormBalance.RockfallInterval"/> seconds <see cref="GormBalance.RockfallStones"/> stones come loose near a
/// living player in his hall, until he dies: in either phase, whatever he is doing, also while he roars. They are the
/// stones of phase 2 (the same warning, radius, damage and events), only shaken loose by a clock instead of the hammer.
/// </summary>
public sealed partial class Gorm
{
    // Its own generator (online co-op rule 3), so the rockfall moves neither his choice of attack nor anything else that
    // draws from the world's.
    private readonly Random _rockfallRandom;
    private readonly int _rockfallTicks;

    // Ticks until the next stones; 0 while none has fallen yet, so the first ones follow right on the last column.
    private int _rockfallWait;

    private void RunRockfall(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        if (_rockfallTicks == 0 || !IsHallBare(level) || (_rockfallWait > 0 && --_rockfallWait > 0))
        {
            return;
        }

        // Online co-op: only for a living player in his hall - one of them may still be outside it.
        var inReach = players.Where(player => !player.IsDead && IsInHisHall(player.Position.X, player.Position.Z)).ToList();
        if (inReach.Count == 0)
        {
            return;
        }

        // Online co-op rule 1: not always the same one of THE players.
        LoosenStones(level, inReach[_rockfallRandom.Next(inReach.Count)], _gorm.RockfallStones, _rockfallRandom, events);
        _rockfallWait = _rockfallTicks;
    }

    // True once columns of his hall have broken and none of them stands any more - a hall that never had one is not bare.
    private bool IsHallBare(Level level) =>
        _wear is not null && _wear.Broken.Any(IsInHisHall) && !StandingColumns(level).Any(IsInHisHall);

    private bool IsInHisHall(Column column) => IsInHisHall(column.X, column.Z);

    // Without an arena (a hand-made level) everything counts as his hall.
    private bool IsInHisHall(float x, float z) => _arena?.Contains(Level.ToGrid(x, z)) ?? true;
}
