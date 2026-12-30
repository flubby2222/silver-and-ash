using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What the rooms of the crypt warden cost in a fight run (issue #1567): how many were entered and cleared, how many players
/// died in one, the seconds and the damage from the sealing to the end, and what the warden called. The whole run says
/// little about it - most of its fights have no warden.
/// </summary>
internal sealed class WardenRooms : IEquatable<WardenRooms>
{
    private readonly HashSet<int> _seen = [];
    private int _entered;
    private int _cleared;
    private int _deaths;
    private long _ticks;
    private int _damage;
    private int _announced;
    private int _broken;
    private int _calls;
    private int _ghouls;
    private int _short;
    private int _damageBefore;

    // Blows of called ghouls that landed: all, and those within Soon ticks after their ghoul was out of the floor; the soonest.
    private const int Soon = 2 * SimulationClock.TicksPerSecond;
    private readonly Dictionary<int, long> _outSince = [];
    private int _hits;
    private int _soonHits;
    private long _soonest = long.MaxValue;

    /// <summary>The tick <paramref name="world"/> has just played.</summary>
    public void Add(GameWorld world)
    {
        var hurt = world.Statistics.DamageTaken - _damageBefore;
        _damageBefore = world.Statistics.DamageTaken;
        var room = world.Rooms.FirstOrDefault(room => room.IsSealed && HasWarden(world, room));
        if (room is not null)
        {
            _entered += _seen.Add(room.Index) ? 1 : 0;
            _ticks++;
            _damage += hurt;
            _deaths += world.Player.IsDead ? 1 : 0;
        }

        foreach (var ghoul in world.Ghouls.Where(ghoul => ghoul.SummonedBy is not null && ghoul.Emergence.IsPresent))
        {
            _outSince.TryAdd(ghoul.Id, world.Ticks);
        }

        foreach (var gameEvent in world.Events)
        {
            switch (gameEvent)
            {
                case RoomCleared cleared when _seen.Contains(cleared.RoomIndex):
                    _cleared++;
                    break;
                case CryptWardenSummonWindUp:
                    _announced++;
                    break;
                case CryptWardenSummonBroken:
                    _broken++;
                    break;
                case GhoulStruck { Hit: true } blow when _outSince.TryGetValue(blow.GhoulId, out var since):
                    _hits++;
                    _soonHits += world.Ticks - since <= Soon ? 1 : 0;
                    _soonest = Math.Min(_soonest, world.Ticks - since);
                    break;
                case CryptWardenSummoned call:
                    _calls++;
                    _ghouls += call.GhoulIds.Count;
                    _short += call.GhoulIds.Count < world.Balance.CryptWarden.SummonMax ? 1 : 0;
                    break;
            }
        }
    }

    /// <summary>Adds the rooms of another run.</summary>
    public void Add(WardenRooms other)
    {
        _entered += other._entered;
        _cleared += other._cleared;
        _deaths += other._deaths;
        _ticks += other._ticks;
        _damage += other._damage;
        _announced += other._announced;
        _broken += other._broken;
        _calls += other._calls;
        _ghouls += other._ghouls;
        _short += other._short;
        _hits += other._hits;
        _soonHits += other._soonHits;
        _soonest = Math.Min(_soonest, other._soonest);
    }

    /// <summary>One line; seconds and damage are averages per room entered. "Fewer" are calls that brought fewer than the most possible, also because some still lived.</summary>
    public string Text()
    {
        var rooms = Math.Max(1, _entered);
        return string.Create(CultureInfo.InvariantCulture,
            $"{_entered} entered, {_cleared} cleared, {_deaths} deaths | {_ticks / 60.0 / rooms:0.0} s and {(double)_damage / rooms:0.0} damage per room | calls: {_announced} announced, {_broken} broken off, {_calls} done with {_ghouls} ghouls ({_short} with fewer) | blows of called ghouls landed: {_hits}, {_soonHits} within {Soon / 60} s after they were out, the soonest after {(_hits == 0 ? 0 : _soonest / 60.0):0.00} s");
    }

    public bool Equals(WardenRooms? other) => other is not null && Counts == other.Counts;

    public override bool Equals(object? obj) => Equals(obj as WardenRooms);

    public override int GetHashCode() => Counts.GetHashCode();

    // Everything that is counted: two runs with the same counts are the same result. What is only kept to count with (the
    // rooms seen, when a ghoul came out) is not in it.
    private (int, int, int, long, int, int, int, int, int, int, int, int, long) Counts =>
        (_entered, _cleared, _deaths, _ticks, _damage, _announced, _broken, _calls, _ghouls, _short, _hits, _soonHits, _soonest);

    // A warden never leaves its sealed room, dead or alive.
    private static bool HasWarden(GameWorld world, RoomState room) =>
        world.CryptWardens.Any(warden => room.Cells.Contains(Play.Cell(warden.Position)));
}
