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
    // The ring is searched in so many directions, and in each of them at so many distances.
    private const int SummonDirections = 36;
    private const int SummonRings = 5;

    // Metres between two bodies where a ghoul rises: they do not come out shoulder to shoulder.
    private const float SummonGap = 0.5f;

    // A stream of its own: a call moves no other roll of the run.
    private readonly Random _summonRandom;

    bool IGhoulCaller.CanCall(CryptWarden warden) =>
        MissingGhoulsOf(warden) > 0 && ArenaOf(warden) is { } room && PlacesRound(warden, room, 0f, 1).Any();

    // Evenly round the warden, turned by chance. Fewer than are missing if the ring has no more places. Two wardens in one
    // room count their own ghouls each; the second one finds the places of the first one's taken.
    IReadOnlyList<int> IGhoulCaller.Call(CryptWarden warden)
    {
        var missing = MissingGhoulsOf(warden);
        if (missing <= 0 || ArenaOf(warden) is not { } room)
        {
            return [];
        }

        var places = PlacesRound(warden, room, _summonRandom.NextSingle() * MathF.Tau, missing).ToList();
        return (EvenPlaces(places, missing) ?? SpreadPlaces(places, missing, warden.Position)).Select(place => RaiseGhoul(warden, room, place)).ToList();
    }

    private int RaiseGhoul(CryptWarden warden, RoomState room, Vector3 place)
    {
        var id = Targets.Max(target => target.Id) + 1;
        var nearest = Players.MinBy(player => Vector3.DistanceSquared(player.Position, place))!;
        var ghoul = Ghoul.Called(id, place, EnemySteering.FacingTowards(place, nearest.Position, Vector3.UnitZ), Balance, warden.Id);
        ghoul.FittedWays = FittedWays;
        ((IEnemy)ghoul).TakeTurns(_turns); // as the enemies of the level (issue #1403): the three do not strike in one tick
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

    // The rule: all of them exactly as far apart in direction, each as near to the middle of the ring as it can be - in the
    // first turn of the ring in which every direction has a place. Null if there is none (a corner, a wall behind the warden).
    private static List<Vector3>? EvenPlaces(IReadOnlyList<RingPlace> places, int count)
    {
        foreach (var turn in places.GroupBy(place => place.Turn).OrderBy(turn => turn.Key))
        {
            var even = turn.GroupBy(place => place.Share).OrderBy(share => share.Key).Select(share => share.First().Position).ToList();
            if (even.Count == count && even.All(place => even.All(other => other == place || AreApart(place, other))))
            {
                return even;
            }
        }

        return null;
    }

    // The exception: on the floor the ring has left, every next one in the direction from the warden that is furthest from
    // those before it. None comes out against another one: rather fewer.
    private static List<Vector3> SpreadPlaces(IReadOnlyList<RingPlace> places, int count, Vector3 warden)
    {
        var spread = places.Take(1).Select(place => place.Position).ToList();
        while (spread.Count < count)
        {
            var left = places.Select(place => place.Position).Where(place => spread.All(other => AreApart(place, other))).ToList();
            if (left.Count == 0)
            {
                break;
            }

            spread.Add(left.MaxBy(place => spread.Min(other => AngleBetween(place - warden, other - warden))));
        }

        return spread;
    }

    // Radians, on the ground plane.
    private static float AngleBetween(Vector3 one, Vector3 other) =>
        MathF.Abs(MathF.Atan2((one.X * other.Z) - (one.Z * other.X), (one.X * other.X) + (one.Z * other.Z)));

    private static bool AreApart(Vector3 one, Vector3 other) =>
        EnemySteering.FlatDistance(one, other) >= (2f * BodySizes.Ghoul.Radius) + SummonGap;

    // Every place of the ring round the warden where a ghoul can rise, always in the same order: turn by turn of the ring,
    // in each of them share by share of the count, from the middle of the ring outwards and inwards. Lazy: CanCall asks for
    // one, every tick while a call is due.
    private IEnumerable<RingPlace> PlacesRound(CryptWarden warden, RoomState room, float start, int count)
    {
        var values = Balance.CryptWarden;
        var middle = (values.SummonRingMin + values.SummonRingMax) / 2f;
        var step = (values.SummonRingMax - values.SummonRingMin) / (SummonRings - 1);
        var taken = SolidCells();
        var bodies = BodiesInTheWay();
        var turns = Math.Max(1, SummonDirections / count);
        for (var turn = 0; turn < turns; turn++)
        {
            for (var share = 0; share < count; share++)
            {
                var angle = start + (MathF.Tau * (share + ((float)turn / turns)) / count);
                var direction = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
                for (var ring = 0; ring < SummonRings; ring++)
                {
                    // 0, 1, -1, 2, -2: the middle first.
                    var off = ring % 2 == 1 ? (ring + 1) / 2 : -ring / 2;
                    var place = warden.Position + (direction * (middle + (off * step)));
                    place.Y = Level.CellAt(place).FloorHeight;
                    if (IsFreeForACalledGhoul(warden, room, place, taken, bodies))
                    {
                        yield return new RingPlace(turn, share, place);
                    }
                }
            }
        }
    }

    // Free floor of the warden's own room, in its sight (not behind a wall or a column), clear of every body and not right in
    // front of a player. Doors do not count: they are shut, nobody comes in.
    private bool IsFreeForACalledGhoul(
        CryptWarden warden, RoomState room, Vector3 place, HashSet<(int X, int Z)> taken, IReadOnlyList<CylinderBody> bodies)
    {
        var cell = Level.ToGrid(place.X, place.Z);
        var half = new Vector3(0f, BodySizes.Ghoul.Height / 2f, 0f);
        return room.Cells.Contains(cell)
            && !taken.Contains(cell)
            && Players.All(player => EnemySteering.FlatDistance(player.Position, place) >= Balance.CryptWarden.SummonPlayerDistance)
            && bodies.All(body => EnemySteering.FlatDistance(body.Position, place) >= body.Radius + BodySizes.Ghoul.Radius + SummonGap)
            && !CharacterCollision.Overlaps(Level, place, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height)
            && LineOfSight.IsClear(Level, warden.Position + half, place + half);
    }

    // The living enemies, also those still rising and a bat overhead, the standing chests and the well. Columns and props
    // belong to the level.
    private List<CylinderBody> BodiesInTheWay() =>
        Enemies.Where(enemy => !enemy.IsDead).Select(enemy => enemy.Body)
            .Concat(StandingChests.Select(chest => chest.RoundBody))
            .Concat(WellBodies)
            .ToList();

    // Nor among the mirrors of a teleporter: a body could be shut in there (issue #1611).
    private HashSet<(int X, int Z)> SolidCells() =>
        _teleporters.Select(teleporter => (teleporter.Plan.X, teleporter.Plan.Z)).ToHashSet();

    // One place of the ring: in which turn of it, for which of the ghouls.
    private readonly record struct RingPlace(int Turn, int Share, Vector3 Position);
}
