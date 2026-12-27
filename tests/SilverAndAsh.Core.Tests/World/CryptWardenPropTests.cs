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

    private static bool StandsFree(IEnumerable<Prop> props, Vector3 position) =>
        RoomWalk.StandsFree(props, position, BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height);

    private static bool ReachesEveryDoor(GeneratedLevel generated, IReadOnlyList<Prop> props, PlacedRoom room, Vector3 start) =>
        RoomWalk.ReachesEveryDoor(generated, props, room, start, BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height);
}
