using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The crossbow skeletons (issue #334) and the props (issue #1443) stand in the same rooms: no skeleton shares its place
/// with a prop, a crypt warden or another enemy, none is shut in by props, and each finds a place to shoot from past them.
/// </summary>
public class CrossbowSkeletonPropTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // Every place of a small prop taken: the fullest arrangement.
    private static readonly Balance Full = Balance.Default with { Props = Balance.Default.Props with { SmallChance = 1f } };

    private static readonly Lazy<List<GeneratedLevel>> Levels = new(() =>
    {
        var zero = new LevelZero(Templates);
        return Enumerable.Range(0, 150).Select(seed => zero.Build(seed, Full)).ToList();
    });

    private static readonly Lazy<List<(GeneratedLevel Generated, PlacedRoom Room, Vector3 Position)>> Skeletons = new(() =>
        (from generated in Levels.Value
         from position in generated.Level.SkeletonPositions
         select (generated, generated.Rooms.Single(room => room.FloorCells.Contains(Cell(position))), position)).ToList());

    public static TheoryData<string> Furnished() => [.. Templates.Where(template => template.PropSlots.Count > 0).Select(template => template.Name)];

    [Fact]
    public void Skeleton_warden_and_prop_never_share_a_place()
    {
        var together = 0;
        Assert.All(Levels.Value, generated =>
        {
            var level = generated.Level;
            var enemies = level.SkeletonPositions.Concat(level.WardenPositions).Concat(level.GhoulPositions).Concat(level.BatPositions)
                .Concat(level.BossPositions).Select(Cell).ToList();
            var places = generated.Rooms.SelectMany(room => room.PropSlots ?? []).Select(slot => (slot.X, slot.Z)).ToHashSet();

            Assert.Equal(enemies.Count, enemies.Distinct().Count());
            Assert.All(level.SkeletonPositions, position => Assert.DoesNotContain(Cell(position), places));
            together += generated.Rooms.Count(room => room.PropSlots is { Count: > 0 }
                && level.SkeletonPositions.Any(at => room.FloorCells.Contains(Cell(at)))
                && level.WardenPositions.Any(at => room.FloorCells.Contains(Cell(at))));
        });

        Assert.True(together >= 10, $"Only {together} rooms hold a skeleton, a warden and props - the test would prove too little.");
    }

    [Fact]
    public void No_skeleton_starts_in_a_prop()
    {
        Assert.All(Skeletons.Value, skeleton => Assert.True(
            RoomWalk.StandsFree(skeleton.Generated.Level.Props, skeleton.Position, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height),
            $"Seed {skeleton.Generated.Seed}: the skeleton at {skeleton.Position} stands in a prop."));

        var besideProps = Skeletons.Value.Count(skeleton => skeleton.Room.PropSlots is { Count: > 0 });
        Assert.True(besideProps >= 100, $"Only {besideProps} skeletons share their room with props - the test would prove too little.");
    }

    [Fact]
    public void Every_skeleton_gets_from_its_place_to_every_door_of_its_room()
    {
        Assert.All(Skeletons.Value.Where(skeleton => skeleton.Room.PropSlots is { Count: > 0 }), skeleton => Assert.True(
            RoomWalk.ReachesEveryDoor(
                skeleton.Generated, skeleton.Generated.Level.Props, skeleton.Room, skeleton.Position,
                BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height),
            $"Seed {skeleton.Generated.Seed}: props shut in the skeleton at {skeleton.Position}."));
    }

    // From the two floor cells farthest from the doorway, where the player stands. Its bolt flies above nearly every prop,
    // so this is about the way there. Where it never hits without the props either, they are not to blame - in no combat
    // room, the only rooms it stands in.
    [Theory]
    [MemberData(nameof(Furnished))]
    public void It_hits_the_player_in_the_doorway_past_the_props(string name)
    {
        var template = Templates.Single(each => each.Name == name);
        foreach (var turned in new[] { template, template.Rotated(1), template.Mirrored() })
        {
            var preview = new RoomPreview(turned, withEnemies: false);
            var level = preview.Build(seed: 1, Full).Level;
            Assert.NotEmpty(level.Props);
            var slots = turned.PropSlots.Select(slot => (slot.X + 1, slot.Z + 1)).ToHashSet();
            var starts = (from x in Enumerable.Range(0, level.Width)
                          from z in Enumerable.Range(0, level.Depth)
                          where !level[x, z].IsSolid && !slots.Contains((x, z))
                          let away = Math.Abs(x - preview.Entrance.X) + Math.Abs(z - preview.Entrance.Z)
                          orderby away descending, x, z
                          select (X: x, Z: z)).Take(2).ToList();

            var able = starts.Where(start => Hits(level.WithProps([]), start)).ToList();
            Assert.True(turned.Kind != RoomKind.Combat || able.Count == starts.Count, $"it never hits in the empty {turned.Name}");
            Assert.All(able, start => Assert.True(Hits(level, start), $"the skeleton from {start} never hits in {turned.Name}"));
        }
    }

    // One skeleton on the start cell, woken by a hit; true once it has hit the player.
    private static bool Hits(Level level, (int X, int Z) start)
    {
        var world = new GameWorld(level.WithEnemies([], [], null, null, [start]), seed: 1, Tough);
        Assert.Single(world.CrossbowSkeletons).TakeDamage(1, []);
        var health = world.Player.Health;
        return RunUntil(world, PlayerInput.None, 60 * SimulationClock.TicksPerSecond, w => w.Player.Health < health);
    }

    private static (int X, int Z) Cell(Vector3 position) => Level.ToGrid(position.X, position.Z);
}
