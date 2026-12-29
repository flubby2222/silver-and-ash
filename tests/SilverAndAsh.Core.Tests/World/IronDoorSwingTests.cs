using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1574: an iron door opens to one side only, into the straight niche at the back of its frame, and that niche
/// looks at the treasure room. Checked with the leaf of the model file in the levels the game builds
/// (<see cref="LevelZero"/>): the right way round, and nothing standing where the leaf swings.
/// </summary>
public class IronDoorSwingTests
{
    private const int ManySeeds = 200;
    private const int SwingSteps = 20;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Zero = new(Templates);

    private static readonly Lazy<GeneratedLevel[]> ManyLevels =
        new(() => Enumerable.Range(0, ManySeeds).Select(seed => Zero.Build(seed, Balance.Default)).ToArray());

    private static readonly Lazy<(Rig Rig, Vector3[] Corners)> Leaf = new(() =>
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{DoorPose.FileName(DoorKind.Iron)}"));
        var file = GlbScene.Read(bytes);
        var rig = new Rig(DoorPose.Parts(DoorKind.Iron), DoorPose.Parts(DoorKind.Iron).Select(part => file.Single(p => p.Name == part.Name).Pivot).ToArray());
        return (rig, GlbVertices.Read(bytes)[DoorPose.Leaf].ToArray());
    });

    private static IEnumerable<(GeneratedLevel Level, LevelDoor Door)> IronDoors() => ManyLevels.Value
        .SelectMany(level => level.Doors.Where(door => DoorPose.OpensOneWay(door.Kind)).Select(door => (level, door)));

    // The corners of the leaf in the world, as DoorView stands the door, for a player who opened it from either side.
    private static List<Vector3> LeafAt(Level level, LevelDoor door, float fraction, bool openedFromLowSide)
    {
        var (rig, corners) = Leaf.Value;
        var turns = new Matrix4x4[rig.Count];
        var frames = new Matrix4x4[rig.Count];
        DoorPose.Turns(door.Kind, fraction, DoorPose.SwingsTowardsPlusZ(door.Kind, openedFromLowSide), turns);
        var place = Matrix4x4.CreateRotationY(DoorPose.Yaw(door.Kind, door.Side)) * Matrix4x4.CreateTranslation(level.CellCenter(door.X, door.Z));
        rig.Pose(turns, place, frames);
        return corners.Select(corner => Vector3.Transform(corner, frames[0])).ToList();
    }

    private static (int X, int Z) Step(RoomSide side) => side switch
    {
        RoomSide.North => (0, -1),
        RoomSide.South => (0, 1),
        RoomSide.West => (-1, 0),
        _ => (1, 0),
    };

    [Fact]
    public void In_every_level_the_niche_of_an_iron_door_looks_at_the_treasure_room_and_its_leaf_opens_into_it()
    {
        var sides = new HashSet<RoomSide>();
        var doors = 0;
        foreach (var (level, door) in IronDoors())
        {
            var where = $"Seed {level.Seed}, door ({door.X}, {door.Z}) in the {door.Side} wall";
            var niche = Vector3.Transform(-Vector3.UnitZ, Matrix4x4.CreateRotationY(DoorPose.Yaw(door.Kind, door.Side)));
            var (x, z) = (door.X + (int)MathF.Round(niche.X), door.Z + (int)MathF.Round(niche.Z));
            var room = Assert.Single(level.Rooms, room => room.FloorCells.Contains((x, z)));
            Assert.True(room.Kind == RoomKind.Treasure, $"{where}: the niche looks at a {room.Kind} room.");

            // Whoever opens it, from the corridor or from inside: the leaf ends on the treasure room's side of the wall.
            foreach (var openedFromLowSide in new[] { true, false })
            {
                var open = LeafAt(level.Level, door, 1f, openedFromLowSide);
                var middle = open.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / open.Count;
                var into = Vector3.Dot(middle - level.Level.CellCenter(door.X, door.Z), niche);
                Assert.True(into > 0.5f, $"{where}: the open leaf stands {into} m on the treasure room's side.");
            }

            sides.Add(door.Side);
            doors++;
        }

        Assert.Equal(ManySeeds * Balance.Default.Layout.TreasureRooms, doors);
        Assert.Equal(4, sides.Count);
    }

    [Fact]
    public void In_every_level_nothing_stands_where_the_leaf_of_an_iron_door_swings()
    {
        var solids = 0;
        var nearest = float.MaxValue;
        foreach (var (generated, door) in IronDoors())
        {
            var world = new GameWorld(generated.Level, generated.Seed, Balance.Default, generated.Doors, generated.Rooms, generated.Chests, generated.Well, generated.Teleporters);
            var circles = world.Chests.Select(chest => (Name: "a chest", chest.Position, Radius: new Vector2(Chest.Width / 2f, Chest.Depth / 2f).Length()))
                .Concat(generated.Level.Columns.Select(column => (Name: "a column", Position: new Vector3(column.X, 0f, column.Z), Radius: Column.Radius)))
                .Concat(world.Teleporters.Select(teleporter => (Name: "a teleporter", teleporter.Position, Radius: Balance.Default.Teleporters.Radius)))
                .Concat(world.Well is { } well ? [(Name: "the well", well.Position, well.Radius)] : [])
                .ToList();
            solids += circles.Count;
            for (var step = 0; step <= SwingSteps; step++)
            {
                foreach (var corner in LeafAt(generated.Level, door, step / (float)SwingSteps, openedFromLowSide: true))
                {
                    // Over the floor of the doorway and of the room behind it, never in a wall ...
                    var (x, z) = Level.ToGrid(corner.X, corner.Z);
                    Assert.True(
                        (x, z) == (door.X, door.Z) || !generated.Level[x, z].IsSolid,
                        $"Seed {generated.Seed}: the leaf of the door ({door.X}, {door.Z}) swings into the wall ({x}, {z}).");

                    // ... and clear of everything that stands there.
                    foreach (var (name, position, radius) in circles)
                    {
                        var gap = Vector2.Distance(new Vector2(corner.X, corner.Z), new Vector2(position.X, position.Z)) - radius;
                        nearest = MathF.Min(nearest, gap);
                        Assert.True(gap > 0f, $"Seed {generated.Seed}: the leaf of the door ({door.X}, {door.Z}) swings through {name} at {position}.");
                    }
                }
            }
        }

        // The seeds really have something to run into, and none of it comes close.
        Assert.True(solids > 1000, $"Only {solids} things stand in the levels.");
        Assert.InRange(nearest, 0.1f, 10f);
    }

    [Theory]
    [InlineData(RoomSide.North)]
    [InlineData(RoomSide.South)]
    [InlineData(RoomSide.West)]
    [InlineData(RoomSide.East)]
    public void An_iron_door_shows_its_back_to_the_room_behind_it_and_every_other_door_stands_as_before(RoomSide side)
    {
        var (x, z) = Step(side);
        foreach (var kind in Enum.GetValues<DoorKind>())
        {
            var back = Vector3.Transform(-Vector3.UnitZ, Matrix4x4.CreateRotationY(DoorPose.Yaw(kind, side)));
            if (kind is DoorKind.Iron or DoorKind.Locked)
            {
                Assert.True(DoorPose.OpensOneWay(kind));
                Assert.Equal(new Vector3(x, 0f, z), new Vector3(MathF.Round(back.X, 4), 0f, MathF.Round(back.Z, 4)));
                Assert.False(DoorPose.SwingsTowardsPlusZ(kind, openedFromLowSide: true));
            }
            else
            {
                Assert.False(DoorPose.OpensOneWay(kind));
                Assert.Equal(DoorPose.Yaw(side), DoorPose.Yaw(kind, side));
                Assert.True(DoorPose.SwingsTowardsPlusZ(kind, openedFromLowSide: true));
            }

            Assert.False(DoorPose.SwingsTowardsPlusZ(kind, openedFromLowSide: false));
        }
    }

    [Fact]
    public void Each_face_of_an_iron_door_s_frame_shows_the_walls_of_the_room_it_looks_at()
    {
        var turnedAround = 0;
        foreach (var (level, door) in IronDoors())
        {
            var surfaces = SurfaceVariants.For(level);
            var (front, back) = DoorFrameLook.Variants(surfaces, door.Kind, door.X, door.Z, door.Side);
            var (x, z) = Step(door.Side);
            Assert.Equal(surfaces.At(door.X + x, door.Z + z, SurfaceKind.Wall), back);
            Assert.Equal(surfaces.At(door.X - x, door.Z - z, SurfaceKind.Wall), front);
            turnedAround += front != back && door.Side is RoomSide.South or RoomSide.East ? 1 : 0;
        }

        Assert.True(turnedAround > 0, "No turned iron door between two different walls.");
    }

    [Fact]
    public void Opened_from_inside_the_treasure_room_the_leaf_comes_towards_the_player()
    {
        // The regular way: the player stands behind the door of the hall and presses F.
        var world = new PhotoStudio(Templates, Balance.Default).DoorHall(DoorKind.Iron, fromBehind: true);
        var door = world.Doors[0];
        var middle = (door.BoxMin + door.BoxMax) / 2f;
        world.Player.PlaceAt(new Vector3(middle.X, 0f, door.BoxMax.Z + 1f));
        world.Tick(PlayerInput.None with { Interact = true });

        Assert.True(door.IsOpen);
        Assert.False(door.OpenedFromLowSide);
        var plan = new LevelDoor(door.X, door.Z, 0, 1, door.Side, door.Kind);
        Assert.True(LeafAt(world.Level, plan, 1f, door.OpenedFromLowSide).Max(corner => corner.Z) > door.BoxMax.Z);
    }
}
