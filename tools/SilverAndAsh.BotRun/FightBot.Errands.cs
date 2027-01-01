using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What mode "run" (issue #1859) uses of the fight bot: an errand may take the tick while there is nothing to fight, and
/// walks and opens doors as the fight bot does. Fighting, dodging and choosing boons stay with the fight bot.
/// </summary>
internal sealed partial class FightBot
{
    /// <summary>The room the bot stands in, or the last one it stood in.</summary>
    public RoomState Room => _room;

    /// <summary>True while an enemy is in sight, or the bot stands in an arena that is not cleared yet.</summary>
    public bool IsUnderAttack => _memory.Seen.Count > 0 || (_room.IsArena && !_room.IsCleared);

    /// <summary>True while an enemy was seen somewhere the bot has not come to since.</summary>
    public bool RemembersAnEnemy => _memory.LastSeenSpot(_world.Player) is not null;

    /// <summary>
    /// The input of the next tick: <paramref name="errand"/> gives it, or null to leave the tick to the fight. Whatever is
    /// chosen, the bot gets out of the way of what is coming.
    /// </summary>
    public PlayerInput Next(Func<Player, PlayerInput?> errand)
    {
        var player = _world.Player;
        UpdateRoom();
        _memory.Look(player, _room);
        _threats.Watch(player, _memory.Seen);
        var input = Evade(player, errand(player) ?? Choose(player));
        return player.PendingBoons > 0 ? input with { ChooseBoon = player.CurrentOffer[0] } : input;
    }

    /// <summary>A step on the way to <paramref name="point"/>.</summary>
    public PlayerInput Toward(Vector3 point) => WalkTo(point);

    /// <summary>A step on the way through <paramref name="door"/> of the room the bot stands in, into <paramref name="next"/>.</summary>
    public PlayerInput Pass(Door door, RoomState next)
    {
        Forget(door, next);
        return Through(_world.Player, door, next);
    }

    // The fight bot remembers per door the cell before it and the cell behind it - found once, on its one way to Gorm. A
    // bot on errands comes back through doors: what was found from the other side is forgotten.
    private void Forget(Door door, RoomState next)
    {
        if (_entries.TryGetValue(door.Id, out var entry) && entry.Point is { } behind && !next.Cells.Contains(Play.Cell(behind)))
        {
            _entries.Remove(door.Id);
        }

        if (!door.IsOpen && (!_nearSides.TryGetValue(door.Id, out var near) || IsStale(near, next)))
        {
            _nearSides.Remove(door.Id);
            NearSide(door, behind: next);
        }
    }

    // The cell before a closed door has to be on the bot's side of it. A cell of the room behind it may be reachable the
    // long way round: walking there leads out of the room, where the way is planned anew and leads back - to and fro
    // for ever (seed 106).
    private bool IsStale(Vector3? near, RoomState next) => near is { } before
        && (next.Cells.Contains(Play.Cell(before))
            || Pathfinder.FindPath(_world.Level, Play.Cell(_world.Player.Position), Play.Cell(before)) is null);

    /// <summary>
    /// The middle of the cell before <paramref name="door"/>, on this side of it (<paramref name="next"/> is the room
    /// behind it), that can be walked to, or null.
    /// </summary>
    public Vector3? CellBefore(Door door, RoomState next)
    {
        Forget(door, next);
        return NearSide(door);
    }
}
