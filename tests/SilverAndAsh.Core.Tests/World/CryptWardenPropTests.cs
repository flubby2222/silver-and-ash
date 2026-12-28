using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The crypt wardens (issue #1518: in every level) and the props (issue #1443) stand in the same rooms: no warden starts
/// in a prop, and none starts behind props that leave its wide body no way to the doors of its room.
/// </summary>
public class CryptWardenPropTests
{
    // The body is tried at points this far apart: a way of 1.2 m leaves a body 1 m wide only 0.2 m to spare.
    private const float Step = 0.1f;

    private static readonly int StepsPerCell = (int)MathF.Round(Level.CellSize / Step);

    // Every place of a small prop taken: the fullest arrangement.
    private static readonly Balance Full = Balance.Default with { Props = Balance.Default.Props with { SmallChance = 1f } };

    private static readonly Lazy<List<(GeneratedLevel Generated, PlacedRoom Room, Vector3 Position)>> Wardens = new(() =>
    {
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        return (from seed in Enumerable.Range(0, 400)
                let generated = zero.Build(seed, Full)
                from position in generated.Level.WardenPositions
                let cell = Level.ToGrid(position.X, position.Z)
                select (generated, generated.Rooms.Single(room => room.FloorCells.Contains(cell)), position)).ToList();
    });

    [Fact]
    public void No_warden_starts_in_a_prop()
    {
        Assert.All(Wardens.Value, warden => Assert.True(
            StandsFree(warden.Generated.Level.Props, warden.Position), $"Seed {warden.Generated.Seed}: the warden at {warden.Position} stands in a prop."));

        var besideProps = Wardens.Value.Count(warden => warden.Room.PropSlots is { Count: > 0 });
        Assert.True(besideProps >= 100, $"Only {besideProps} wardens share their room with props - the test would prove too little.");
    }

    [Fact]
    public void Every_warden_gets_from_its_place_to_every_door_of_its_room()
    {
        Assert.All(Wardens.Value, warden => Assert.True(
            ReachesEveryDoor(warden.Generated, warden.Generated.Level.Props, warden.Room, warden.Position),
            $"Seed {warden.Generated.Seed}: props shut in the warden at {warden.Position}."));
    }

    // The counter-check of the test above: a warden that is shut in is found.
    [Fact]
    public void A_warden_with_barrels_all_round_it_gets_to_no_door()
    {
        var (generated, room, position) = Wardens.Value.First(warden => Around(warden.Position, Level.CellSize)
            .All(point => !warden.Generated.Level.CellAt(point).IsSolid));
        var barrels = Around(position, 0.95f).Select(point => new Prop(PropLibrary.Barrel, point.X, point.Z, point.Y)).ToList();

        Assert.True(StandsFree(barrels, position));
        Assert.False(ReachesEveryDoor(generated, barrels, room, position));
    }

    private static IEnumerable<Vector3> Around(Vector3 middle, float away) =>
        from x in new[] { -away, 0f, away }
        from z in new[] { -away, 0f, away }
        where x != 0f || z != 0f
        select middle + new Vector3(x, 0f, z);

    private static bool StandsFree(IEnumerable<Prop> props, Vector3 position) => !props.Any(prop =>
        prop.Overlaps(position, BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, BodySizes.Player.StepHeight));

    // Fills the room and its doors with the warden's body from its place on, point by point. Next to walls the body
    // counts as a square, which only makes the ways narrower.
    private static bool ReachesEveryDoor(GeneratedLevel generated, IReadOnlyList<Prop> props, PlacedRoom room, Vector3 start)
    {
        var doors = generated.Doors.Where(door => door.Joins(room.Index)).SelectMany(door => door.Cells).ToList();
        var open = room.FloorCells.Concat(doors).ToHashSet();
        var near = props.Where(prop => open.Contains(Level.ToGrid(prop.Centre.X, prop.Centre.Y))).ToList();
        var seen = new HashSet<(int X, int Z)>();
        var next = new Queue<(int X, int Z)>();
        Visit(((int)MathF.Round(start.X / Step), (int)MathF.Round(start.Z / Step)));
        while (next.TryDequeue(out var point))
        {
            Visit((point.X + 1, point.Z));
            Visit((point.X - 1, point.Z));
            Visit((point.X, point.Z + 1));
            Visit((point.X, point.Z - 1));
        }

        return doors.All(door => seen.Contains(((door.X * StepsPerCell) + (StepsPerCell / 2), (door.Z * StepsPerCell) + (StepsPerCell / 2))));

        void Visit((int X, int Z) point)
        {
            if (!seen.Contains(point) && Fits(new Vector3(point.X * Step, start.Y, point.Z * Step)))
            {
                seen.Add(point);
                next.Enqueue(point);
            }
        }

        bool Fits(Vector3 at)
        {
            const float Radius = BodySizes.CryptWarden.Radius - 0.01f;
            return open.Contains(Level.ToGrid(at.X - Radius, at.Z - Radius)) && open.Contains(Level.ToGrid(at.X + Radius, at.Z - Radius))
                && open.Contains(Level.ToGrid(at.X - Radius, at.Z + Radius)) && open.Contains(Level.ToGrid(at.X + Radius, at.Z + Radius))
                && StandsFree(near, at);
        }
    }
}
