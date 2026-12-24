using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The rooms of a generated level: waves that come out away from the players, entering and sealing an arena, clearing
/// it, and the doors that shut and push bodies out of their doorways. Moved out of GameWorld.cs unchanged (issue #1164).
/// </summary>
public sealed partial class GameWorld
{
    // A wave comes out: its enemies wake up and rise out of the floor or sink out of the ceiling. Nothing to hear yet
    // (a new kind of sound needs a listening test first) - only the event, for effects later.
    private void Release(RoomState room, IReadOnlyList<IEnemy> wave)
    {
        KeepAwayFromPlayers(room, wave);
        var emergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);
        foreach (var enemy in wave)
        {
            _asleep.Remove(enemy.Id);
            enemy.Emerge(emergeTicks);
        }

        _events.Add(new WaveEmerged(room.Index, room.WavesReleased - 1, wave.Select(enemy => enemy.Id).ToList()));
    }

    // Issue #445: nobody comes out right in front of a player. The start cells were chosen with the level, before
    // anybody stood in the room; now the players' places are known. An enemy whose start cell is nearer than
    // difficulty.playerDistance to any player comes out on the nearest free cell of the room that keeps that distance
    // to every player and keeps clear of every door (DoorClearance, issue #490: straight in difficulty.doorDistance,
    // beside the door difficulty.sideDoorDistance) - or, if there is none, on the free cell farthest from all players
    // (clear of the doors if possible). No chance involved: the same places give the same cells.
    private void KeepAwayFromPlayers(RoomState room, IReadOnlyList<IEnemy> wave) => MoveAwayFromPlayers(room, wave, requireDistance: false, reach: 0f);

    // Issue #987: the check above holds only for the tick the room seals - a player who then runs toward an enemy that is
    // still coming out (0.8 s) stood right in front of it when it came out. Two steps, every tick, for every player
    // (online co-op), without chance:
    // - GiveWayOnce: a prediction, for the look - the enemy sinks back early and comes out far away.
    // - ComeOutClear: the guarantee - it looks where the players really are in the tick it comes out, so no way of
    //   moving (walking, jumping, dash, dodge, items, whatever comes later) can be left out of a formula.
    private void KeepEmergingAwayFromPlayers()
    {
        foreach (var room in _rooms.Where(room => room.IsSealed && !room.IsCleared))
        {
            GiveWayOnce(room);
            ComeOutClear(room);
        }
    }

    // An enemy that is coming out and has a player nearer than difficulty.playerDistance sinks back where it is and comes
    // out anew on the nearest free cell that keeps the distance to every player (and clear of the doors), preferably one
    // a walking player does not reach before it is out (playerDistance plus top speed times emerge time plus one dash
    // distance). That is only a guess at how fast players are - a faster one is caught by ComeOutClear. It gives way only
    // once: a player who runs after it must not keep it down (it is not hittable while it comes out, and the next wave
    // waits for it). Where the room has no such cell it stays.
    private void GiveWayOnce(RoomState room)
    {
        var coming = room.Enemies.Where(enemy => !enemy.IsDead && !enemy.IsHidden && !enemy.IsOut && !_gaveWay.Contains(enemy.Id)).ToList();
        if (coming.Count == 0)
        {
            return;
        }

        var emergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);
        var reach = (Balance.Player.MaxSpeed * Balance.Difficulty.EmergeTime) + Balance.Player.DashDistance;
        foreach (var enemy in MoveAwayFromPlayers(room, coming, requireDistance: true, reach))
        {
            _gaveWay.Add(enemy.Id);
            enemy.Emerge(emergeTicks);
        }
    }

    // The last look, in the tick an enemy comes out (after the players moved): is a player nearer than
    // difficulty.playerDistance, it comes out in this same tick on the nearest free cell that keeps the distance to every
    // player and clear of the doors - no waiting, so it is still out by the fixed tick, and no guess at how far players
    // get. Where the room has no such cell it comes out where it is (the room must clear).
    private void ComeOutClear(RoomState room)
    {
        var last = room.Enemies.Where(enemy => !enemy.IsDead && enemy.ComesOutThisTick).ToList();
        if (last.Count == 0)
        {
            return;
        }

        foreach (var enemy in MoveAwayFromPlayers(room, last, requireDistance: true, reach: 0f))
        {
            enemy.Emerge(1);
        }
    }

    // Moves the enemies of `wave` that are nearer than difficulty.playerDistance to a player; returns those it moved.
    // With requireDistance an enemy only moves if a cell keeps the distance (and the doors): the farthest-cell fallback
    // is for the tick the room seals only. A cell farther than `reach` from every player is preferred.
    private List<IEnemy> MoveAwayFromPlayers(RoomState room, IReadOnlyList<IEnemy> wave, bool requireDistance, float reach)
    {
        var moved = new List<IEnemy>();
        var difficulty = Balance.Difficulty;
        var players = Players.Select(player => new Vector2(player.Position.X, player.Position.Z)).ToList();
        var doors = room.DoorIds.SelectMany(id => _doors[id].Cells).Select(cell => DoorClearance.Of(cell, room.Cells)).ToList();

        // Metres from a place to the nearest player, and from the middle of a cell.
        static float NearestTo(List<Vector2> places, Vector2 point) =>
            places.Count == 0 ? float.MaxValue : places.Min(place => Vector2.Distance(point, place));
        static float Nearest(List<Vector2> places, (int X, int Z) cell) => NearestTo(places, Middle(cell));

        // Enemies that stay - all others of the room, and those of the wave that are far enough - keep their cells. Where
        // it really stands counts (one pushed out of a doorway is not in the middle of its cell).
        var movers = wave.Where(enemy => NearestTo(players, new Vector2(enemy.Body.Position.X, enemy.Body.Position.Z)) < difficulty.PlayerDistance).ToList();
        if (movers.Count == 0)
        {
            return moved;
        }

        var taken = room.Enemies.Where(enemy => !enemy.IsDead && !movers.Contains(enemy)).Select(CellOf).ToHashSet();
        var cells = room.Cells.OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();

        foreach (var enemy in movers)
        {
            var start = CellOf(enemy);
            var free = cells.Where(cell => !taken.Contains(cell)).ToList();
            if (free.Count == 0)
            {
                continue;
            }

            var awayFromDoors = free.Where(cell => DoorClearance.Keeps(cell, doors, difficulty)).ToList();
            var allowed = awayFromDoors.Where(cell => Nearest(players, cell) >= difficulty.PlayerDistance).ToList();
            if (requireDistance && allowed.Count == 0)
            {
                continue;
            }

            var unreachable = allowed.Where(cell => Nearest(players, cell) >= difficulty.PlayerDistance + reach).ToList();
            var choice = allowed.Count > 0
                ? (unreachable.Count > 0 ? unreachable : allowed).MinBy(cell => Vector2.Distance(Middle(cell), Middle(start)))
                : (awayFromDoors.Count > 0 ? awayFromDoors : free).MaxBy(cell => Nearest(players, cell));
            taken.Add(choice);
            // Onto the other cell, still hidden there (a bat in that cell's ceiling).
            enemy.HideAt(Level, Level.CellCenter(choice.X, choice.Z));
            moved.Add(enemy);
        }

        return moved;
    }

    private static readonly Vector2 Half = new(Level.CellSize / 2f, Level.CellSize / 2f);

    private static Vector2 Middle((int X, int Z) cell) => (new Vector2(cell.X, cell.Z) * Level.CellSize) + Half;

    private (int X, int Z) CellOf(ITarget enemy) => Level.ToGrid(enemy.Body.Position.X, enemy.Body.Position.Z);

    // A player who stands in a room with the whole body enters it. A combat or boss room with living enemies
    // becomes an arena: grates fall at all its doors and the enemies wake up.
    private void EnterRooms(Player player)
    {
        if (RoomAt(player.Position) is not { } room)
        {
            return;
        }

        // On the map from the first step onto its floor; entered (and maybe sealed) only with the whole body inside.
        room.Discover();
        player.LastRoom = room;
        if (room.IsEntered || TouchesDoorOf(room, player))
        {
            return;
        }

        room.Enter();
        if (!room.IsArena)
        {
            return;
        }

        WakeUp(room);
        if (room.Enemies.All(enemy => enemy.IsDead))
        {
            room.Clear(Ticks);
            _events.Add(new RoomCleared(room.Index));
            CollapseWallsOf(room);
            MaybeDropKeyIn(room);
            RaiseChestsIn(room);
            RaiseStairsIfBoss(room);
            return;
        }

        // Issue #558, decision of the human: the doors shut in this tick - the grates only start to fall, but nobody gets
        // out any more. An enemy in a doorway (one that followed the player) is pushed into the arena. An open boss door
        // only starts to swing shut here and blocks from its hard stop on (issue #566, see TickDoors).
        foreach (var id in room.DoorIds)
        {
            ReportMotion(_doors[id], _doors[id].Bar(), closing: true);
            PushOutOf(_doors[id], room);
        }

        room.Seal();

        UpdateLevel();
        _events.Add(new RoomSealed(room.Index));
        if (room.ReleaseNextWave() is { } wave)
        {
            Release(room, wave);
        }

        if (room.Kind == RoomKind.Boss && _gorm is { IsDead: false })
        {
            _events.Add(new BossFightStarted());
        }
    }

    // When the last enemy of an arena is dead, its grates rise. The door the player came through is open (they walked
    // through it), but it stays shut until its grate hangs above grates.blockHeight again (issue #558); a door without
    // a grate (the boss room) is free at once. The others open with F as before. While a combat room still has a
    // hidden wave, the next one comes out instead once all that came out before are dead (today there is only one).
    private void ClearRooms()
    {
        foreach (var room in _rooms.Where(room => room.IsSealed))
        {
            var released = room.Waves.Take(room.WavesReleased).SelectMany(wave => wave);
            if (room.WavesReleased < room.WaveCount && released.All(enemy => enemy.IsDead))
            {
                Release(room, room.ReleaseNextWave()!);
                continue;
            }

            if (!room.Enemies.All(enemy => enemy.IsDead))
            {
                continue;
            }

            LiftGrates(room);
            room.Clear(Ticks);
            UpdateLevel();
            _events.Add(new RoomCleared(room.Index));
            CollapseWallsOf(room);
            MaybeDropKeyIn(room);
            RaiseChestsIn(room);
            EndBossFightIn(room);
            RaiseStairsIfBoss(room);
        }
    }

    // A sealed boss room that is cleared ends the boss fight (issue #552) - only here, where the fight was on.
    private void EndBossFightIn(RoomState room)
    {
        if (room.Kind == RoomKind.Boss)
        {
            _events.Add(new BossFightEnded());
        }
    }

    // The grates of a room rise - one event per grate that starts to move. (A door shared with a second sealed room
    // cannot occur: it shuts at once, so no player gets through to seal the other room while this one is sealed.)
    private void LiftGrates(RoomState room)
    {
        foreach (var id in room.DoorIds)
        {
            ReportMotion(_doors[id], _doors[id].Lift(), closing: false);
        }
    }

    // One event per door whose grate or boss door (issue #566) started to move.
    private void ReportMotion(Door door, bool started, bool closing)
    {
        if (started)
        {
            _events.Add(MotionStarted(door, closing) with { Place = (door.BoxMin + door.BoxMax) / 2f });
        }
    }

    private static GameEvent MotionStarted(Door door, bool closing) => door.SlamsShut
        ? new DoorSwingStarted(door.Id, closing)
        : new GrateStarted(door.Id, closing);

    // Issue #558: every door runs its own clock. A rising grate frees the way once it hangs high enough - then the
    // level changes for everybody. A boss door that reaches the hard stop of its slam (issue #566) shuts the way.
    private void TickDoors()
    {
        var changed = false;
        foreach (var door in _doors)
        {
            if (door.Tick())
            {
                changed = true;
                ShutBehind(door);
            }
        }

        if (changed)
        {
            UpdateLevel();
        }
    }

    // A door that has just begun to block (the boss door at the hard stop of its slam, issue #566) pushes everybody in
    // its doorway into the sealed room behind it - nobody is caught in it.
    private void ShutBehind(Door door)
    {
        if (door.Blocks && _rooms.FirstOrDefault(room => room.IsSealed && room.DoorIds.Contains(door.Id)) is { } arena)
        {
            PushOutOf(door, arena);
        }
    }

    // The sealed room a player stands in (by the cell under their feet), or null.
    private RoomState? SealedRoomOf(Player player) => RoomAt(player.Position) is { IsSealed: true } room ? room : null;

    // The room whose floor holds the cell under a position (height does not count), or null in no room (issue #484).
    private RoomState? RoomAt(Vector3 position) => _roomOfCell.GetValueOrDefault(Level.ToGrid(position.X, position.Z));

    // Issue #567, decision of the human: whoever is in the boss room when it seals is in - no way back until the fight
    // is won, also not in the ticks before the hard stop of the slam, while the leaves still swing and the door does
    // not block yet (it blocks only from the stop on, issue #566 - for sight, shots and enemies that stays so). A
    // player who stood in a sealed room at the start of the tick and now reaches into one of its doorways that does
    // not block yet is held back on the threshold, as by a wall - walking, jumping or dashing alike. Only a player who
    // was inside is held: one who comes from outside (later in co-op, ADR 0003) is not. Nothing moves a body as far
    // as through a whole door cell (2 m) in one tick - a dash covers well under half a metre - so touching the doorway
    // is caught before passing it. Grated doors block from the sealing tick on, so for them this never does anything.
    private void KeepInSealedRoom(Player player, RoomState? room)
    {
        if (room is null)
        {
            return;
        }

        var radius = BodySizes.Player.Radius;
        foreach (var door in room.DoorIds.Select(id => _doors[id]).Where(door => !door.Blocks && Overlaps(door, player.Position, radius)))
        {
            player.HoldAt(OnThreshold(room, door, player.Position, radius));
        }
    }

    // A door that shuts pushes every enemy in its cell into the arena - nobody is hurt or caught in it. A player who
    // seals the room is out of its doorways (a player enters a room only with the whole body out of them) and is kept
    // out of them until the fight ends (issue #567, KeepInSealedRoom). Every kind of enemy, through the one list of
    // them (issue #572).
    //
    // PROVISIONAL (decision of the lead, issue #572; the human judges it at the play test): this pulls in strangers,
    // too - an enemy from the corridor or the start room that followed a player into the doorway ends up in the arena.
    // It does not count for the arena (not in room.Enemies), so it does not hold up the clearing; but it fights in there.
    // The other way (pushed back to where it came from) would leave it waiting outside the grate.
    //
    // Issue #566: the boss door shuts only at the hard stop of its slam. A player who was inside cannot step back into its
    // doorway (issue #567); every other player there by then is pushed into the boss room the same way (co-op, #584).
    private void PushOutOf(Door door, RoomState arena)
    {
        foreach (var enemy in Enemies.Where(enemy => Overlaps(door, enemy.Body.Position, enemy.Body.Radius)))
        {
            enemy.PlaceAt(PushedInto(arena, door, enemy.Body.Position, enemy.Body.Radius));
        }

        foreach (var player in Players.Where(player => Overlaps(door, player.Position, BodySizes.Player.Radius)))
        {
            player.PlaceAt(PushedInto(arena, door, player.Position, BodySizes.Player.Radius));
        }
    }

    // Just out of the door cell along the passage, into the arena. Across the passage it stays where it was, but inside
    // the doorway's width, so it never ends up in a wall.
    private Vector3 PushedInto(RoomState arena, Door door, Vector3 at, float radius)
    {
        var threshold = OnThreshold(arena, door, at, radius);
        var across = PushedAcross(door, PassesAlongZ(door) ? at.X : at.Z, radius);
        return PassesAlongZ(door) ? threshold with { X = across } : threshold with { Z = across };
    }

    // Across the passage a pushed body stays inside the doorway's width - or, where a boss portal frames the doorway
    // (issue #598), inside its opening, clear of the buttresses beside it (BossPortal.PushedAcross).
    private float PushedAcross(Door door, float across, float radius)
    {
        var (x, z) = door.Cells[0];
        if (Level.Portals.Where(portal => portal.Frames(x, z)).Cast<BossPortal?>().FirstOrDefault() is { } portal)
        {
            return portal.PushedAcross(across, radius);
        }

        return door.PushedAcross(across, radius);
    }

    /// <summary>
    /// A shutting door pushes a body in its doorway out so far that this gap (metres) lies between the body and the
    /// door's box along the passage (as the bot checks, issue #647).
    /// </summary>
    public const float ThresholdGap = 0.01f;

    // Just out of the door cell along the passage, on the arena's side; across the passage it stays where it was - as a
    // wall stops a body, which slides along it (issue #567: past the edge of the doorway the threshold goes on as wall).
    private static Vector3 OnThreshold(RoomState arena, Door door, Vector3 at, float radius)
    {
        const float Gap = ThresholdGap;
        var towardsB = door.Side is RoomSide.South or RoomSide.East;
        var high = (door.RoomB == arena.Index) == towardsB;
        return PassesAlongZ(door)
            ? at with { Z = high ? door.BoxMax.Z + radius + Gap : door.BoxMin.Z - radius - Gap }
            : at with { X = high ? door.BoxMax.X + radius + Gap : door.BoxMin.X - radius - Gap };
    }

    // True if the passage through the door runs along Z (a door in a north or south wall).
    private static bool PassesAlongZ(Door door) => door.Side is RoomSide.North or RoomSide.South;

    // A cleared boss room lets the spiral staircase rise in its middle (decision record 0007). A room is cleared only
    // once, and there is one boss room - so it rises only once. Climbing it (F) wins the run.
    private void RaiseStairsIfBoss(RoomState room)
    {
        if (room.Kind != RoomKind.Boss)
        {
            return;
        }

        var (cellX, cellZ) = Stairs.CellIn(room.Cells);
        _stairs = StairsAt(Level.CellCenter(cellX, cellZ), Balance.Gorm.StairsRiseTime);
        UpdateLevel();
        _events.Add(new StairsRose());
    }

    // A staircase at position that reaches the ceiling of the cell it stands in (issue #1405).
    private Stairs StairsAt(Vector3 position, float riseSeconds)
    {
        var cell = Level.CellAt(position);
        return new Stairs(position, riseSeconds, cell.CeilingHeight - cell.FloorHeight);
    }

    // Wakes the enemies of a room that are there - not those still hidden in the floor or the ceiling (they wake when
    // their wave comes out).
    private void WakeUp(RoomState room)
    {
        foreach (var enemy in room.Enemies.Where(enemy => !enemy.IsHidden))
        {
            _asleep.Remove(enemy.Id);
        }
    }

    private bool TouchesDoorOf(RoomState room, Player player) =>
        room.DoorIds.Any(id => Overlaps(_doors[id], player.Position, BodySizes.Player.Radius));

    // Whether a round body of radius at a place reaches into the door's cell (seen from above).
    private static bool Overlaps(Door door, Vector3 at, float radius)
    {
        var dx = at.X - Math.Clamp(at.X, door.BoxMin.X, door.BoxMax.X);
        var dz = at.Z - Math.Clamp(at.Z, door.BoxMin.Z, door.BoxMax.Z);
        return dx * dx + dz * dz < radius * radius;
    }

    // A cleared combat room lets its chest rise from the floor.
    private void RaiseChestsIn(RoomState room)
    {
        foreach (var chest in _chests.Where(chest => chest.Plan.Room == room.Index && chest.StartRising()))
        {
            _events.Add(new ChestRose(chest.Id));
        }
    }
}
