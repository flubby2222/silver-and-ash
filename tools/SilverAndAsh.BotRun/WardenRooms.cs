using System.Globalization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What the rooms of the crypt warden cost in a fight run (issue #1567): how many were entered and cleared, how many players
/// died in one, the seconds and the damage from the sealing to the end, and what the warden called. The whole run says
/// little about it - most of its fights have no warden.
/// </summary>
internal sealed class WardenRooms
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
    }

    /// <summary>One line; seconds and damage are averages per room entered. "Fewer" are calls that brought fewer than the most possible, also because some still lived.</summary>
    public string Text()
    {
        var rooms = Math.Max(1, _entered);
        return string.Create(CultureInfo.InvariantCulture,
            $"{_entered} entered, {_cleared} cleared, {_deaths} deaths | {_ticks / 60.0 / rooms:0.0} s and {(double)_damage / rooms:0.0} damage per room | calls: {_announced} announced, {_broken} broken off, {_calls} done with {_ghouls} ghouls ({_short} with fewer)");
    }

    // A warden never leaves its sealed room, dead or alive.
    private static bool HasWarden(GameWorld world, RoomState room) =>
        world.CryptWardens.Any(warden => room.Cells.Contains(Play.Cell(warden.Position)));
}
