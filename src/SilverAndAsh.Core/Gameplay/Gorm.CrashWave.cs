using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

// Issue #1253: when the charge ends on a wall or other obstacle (not on a player, not by running out) his body strikes
// it and a small shock wave runs out of him - the hammer's wave in miniature: same speed, same damage, same height it
// passes under, but it dies at ChargeCrashRadius. A column that stands in the way covers the player behind it. His
// rest after the crash does not wait for it: the wave runs on while he stands winded.
public sealed partial class Gorm
{
    private readonly HashSet<int> _reachedByCrashWave = [];

    /// <summary>Where the crash wave started and how far it has run (metres) - null while there is none. For drawing.</summary>
    public (Vector3 Origin, float Radius)? CrashWave { get; private set; }

    // The crash: the wave starts at his feet.
    private void StartCrashWave()
    {
        CrashWave = (Position, 0f);
        _reachedByCrashWave.Clear();
    }

    // One tick of the crash wave: it runs outwards; every living player it reaches who is not high enough in the air
    // and not covered by a column is hit once.
    private void RunCrashWave(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        if (CrashWave is not var (origin, travelled))
        {
            return;
        }

        var radius = MathF.Min(_gorm.ChargeCrashRadius, travelled + (_gorm.ShockwaveSpeed * SimulationClock.SecondsPerTick));
        foreach (var player in players.Where(player => !player.IsDead && !_reachedByCrashWave.Contains(player.Id)))
        {
            if (EnemySteering.FlatDistance(origin, player.Position) > radius)
            {
                continue;
            }

            _reachedByCrashWave.Add(player.Id);
            var aboveFloor = player.Position.Y - level.CellAt(player.Position).FloorHeight;
            if (aboveFloor < _gorm.ShockwaveHeight && !IsCovered(level, origin, player.Position))
            {
                player.TakeDamage(_gorm.HammerDamage, events);
                events.Add(new ShockwaveHit(player.Id));
            }
        }

        CrashWave = radius < _gorm.ChargeCrashRadius ? (origin, radius) : null;
    }
}
