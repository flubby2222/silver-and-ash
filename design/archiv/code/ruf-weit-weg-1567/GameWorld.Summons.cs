using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The ghouls a crypt warden calls (issue #1567): whether and where they rise. They belong to the warden's room - it is
/// cleared only once they are dead, too, also when the warden fell first - but give neither experience nor loot
/// (<see cref="IEnemy.IsSummoned"/>), so it never pays to let the warden live.
/// </summary>
public sealed partial class GameWorld : IGhoulCaller
{
    // A stream of its own: a call moves no other roll of the run.
    private readonly Random _summonRandom;

    bool IGhoulCaller.CanCall(CryptWarden warden) =>
        MissingGhoulsOf(warden) > 0 && ArenaOf(warden) is { } room && PlacesToRise(room).Any();

    // Fewer than are missing if the room has no more places. Two wardens in one room count their own ghouls each; the second
    // one finds the cells of the first one's taken.
    IReadOnlyList<int> IGhoulCaller.Call(CryptWarden warden)
    {
        if (ArenaOf(warden) is not { } room)
        {
            return [];
        }

        // In a fixed order, so the same roll gives the same cell.
        var places = PlacesToRise(room).OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();
        var taken = TakenCells();
        var called = new List<int>();
        for (var missing = MissingGhoulsOf(warden); missing > 0 && places.Count > 0; missing--)
        {
            var spaced = places
                .Where(cell => taken.All(other => Vector2.Distance(Middle(cell), Middle(other)) >= Balance.Difficulty.Spacing))
                .ToList();
            var pool = spaced.Count > 0 ? spaced : places;
            var cell = pool[_summonRandom.Next(pool.Count)];
            places.Remove(cell);
            taken.Add(cell);
            called.Add(RaiseGhoul(warden, room, Level.CellCenter(cell.X, cell.Z)));
        }

        return called;
    }

    private int RaiseGhoul(CryptWarden warden, RoomState room, Vector3 place)
    {
        var id = Targets.Max(target => target.Id) + 1;
        var nearest = Players.MinBy(player => Vector3.DistanceSquared(player.Position, place))!;
        var ghoul = Ghoul.Called(id, place, EnemySteering.FacingTowards(place, nearest.Position, Vector3.UnitZ), Balance, warden.Id);
        ((IEnemy)ghoul).HideAt(Level, place);
        ((IEnemy)ghoul).Emerge(SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime));
        _ghouls.Add(ghoul);
        room.Enemies.Add(ghoul);
        return id;
    }

    private int MissingGhoulsOf(CryptWarden warden) =>
        Balance.CryptWarden.SummonMax - _ghouls.Count(ghoul => !ghoul.IsDead && ghoul.SummonedBy == warden.Id);

    // Only in its own room and only while that is sealed: anywhere else its ghouls could walk off, and no room would wait for them.
    private RoomState? ArenaOf(CryptWarden warden) =>
        _rooms.FirstOrDefault(room => room.IsSealed && room.Enemies.Contains(warden));

    // The free floor of the room, so far from every player that none can be nearer than difficulty.playerDistance when a ghoul
    // is out (ReachWhileEmerging, as for a wave). Unlike a wave there is no second best: a warden without a place calls fewer.
    // The doors do not count: they are shut, nobody comes in. Lazy: CanCall asks for one, every tick while a call is due.
    private IEnumerable<(int X, int Z)> PlacesToRise(RoomState room)
    {
        var distance = Balance.Difficulty.PlayerDistance + ReachWhileEmerging();
        var players = Players.Select(player => new Vector2(player.Position.X, player.Position.Z)).ToList();
        var taken = TakenCells();
        return room.Cells
            .Where(cell => !taken.Contains(cell) && players.All(player => Vector2.Distance(Middle(cell), player) >= distance))
            .Where(cell => !CharacterCollision.Overlaps(
                Level, Level.CellCenter(cell.X, cell.Z), BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height));
    }

    // Where a living enemy or something solid of the world stands (columns and props belong to the level: PlacesToRise asks it).
    private HashSet<(int X, int Z)> TakenCells() =>
        Enemies.Where(enemy => !enemy.IsDead).Select(CellOf)
            .Concat(_teleporters.Select(teleporter => (teleporter.Plan.X, teleporter.Plan.Z)))
            .Concat(_chests.Select(chest => Level.ToGrid(chest.Position.X, chest.Position.Z)))
            .Concat(Well is null ? [] : [(Well.Plan.X, Well.Plan.Z)])
            .ToHashSet();
}
