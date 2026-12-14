using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1072: a charged blow breaks a cracked wall only on a free line - not through a closed door and not through the
/// stone beside the wall, even when the wall lies within the blade's range. All with <see cref="Balance.Default"/>, tick by tick.
/// </summary>
public class CrackedWallLineOfSightTests
{
    private static readonly Balance Values = Balance.Default;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };
    private static readonly int FullCharge = SimulationClock.SecondsToTicks(Values.Blade.ChargeTime);

    private static List<(int X, int Z)> Cells(params (int X, int Z)[] cells) => [.. cells];

    // Start room in row 0; closed door A in row 1 and the cracked wall in row 2 right behind it (one doorway of two cells
    // along Z); the secret room behind. The wall's face lies 4 m from the start of row 0.
    private static GameWorld DoorBeforeWall()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Cells((1, 0), (2, 0), (3, 0)), [], []),
            new(1, RoomKind.Secret, "nook", 0, 3, 5, 2, 1, Cells((1, 3), (2, 3), (3, 3), (1, 4), (2, 4), (3, 4)), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 2, 0, 1, RoomSide.South, DoorKind.Cracked)];
        return new GameWorld(LevelParser.Parse("#.P.#\n##.##\n##.##\n#...#\n#...#"), 1, Values, doors, rooms);
    }

    // Start room (three cells wide) in row 0, the cracked wall in the middle of row 1, stone on both sides of it.
    private static GameWorld StoneBesideWall()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Cells((1, 0), (2, 0), (3, 0)), [], []),
            new(1, RoomKind.Secret, "nook", 0, 2, 5, 2, 1, Cells((1, 2), (2, 2), (3, 2), (1, 3), (2, 3), (3, 3)), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South, DoorKind.Cracked)];
        return new GameWorld(LevelParser.Parse("#.P.#\n##.##\n#...#\n#...#"), 1, Values, doors, rooms);
    }

    // Puts the player at (x, z) in row 0, looking at the point (targetX, targetZ) at eye height.
    private static void StandAndLookAt(GameWorld world, float x, float z, float targetX, float targetZ)
    {
        world.Player.PlaceAt(new Vector3(x, 0f, z));
        var direction = Vector3.Normalize(new Vector3(targetX - x, 0f, targetZ - z));
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(-(MathF.Atan2(direction.X, direction.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity, 0f),
        });
    }

    // Distance along the view to the wall's box, as the blow measures it.
    private static float DistanceToWall(GameWorld world, Door wall) =>
        Raycast.AgainstBox(world.Player.EyePosition, world.Player.View.Forward, wall.BoxMin, wall.BoxMax)
        ?? throw new InvalidOperationException("The view misses the wall.");

    private static List<GameEvent> Strike(GameWorld world)
    {
        var events = Run(world, Melee, FullCharge + 5);
        events.AddRange(Run(world, PlayerInput.None, 2 * Second));
        return events;
    }

    [Fact]
    public void A_blow_through_a_closed_door_does_not_reach_the_wall_behind_it()
    {
        var world = DoorBeforeWall();
        var wall = world.Doors[1];
        StandAndLookAt(world, 5f, 1.7f, 5f, 10f);
        Assert.True(DistanceToWall(world, wall) <= Values.Blade.Range, "The wall must lie within the blade's range for this test to mean anything.");
        Assert.False(world.Doors[0].IsOpen);

        var events = Strike(world);

        Assert.DoesNotContain(events, e => e is WallBroken or WallCrumbled);
        Assert.False(wall.IsOpen);
        Assert.False(wall.IsCrumbling);
        Assert.True(world.Level[2, 2].IsSolid);
    }

    [Fact]
    public void The_same_blow_with_the_door_open_breaks_the_wall()
    {
        var world = DoorBeforeWall();
        var wall = world.Doors[1];
        StandAndLookAt(world, 5f, 1.7f, 5f, 10f);
        Run(world, PressF, 1);
        Run(world, PlayerInput.None, 3 * Second);
        Assert.True(world.Doors[0].IsOpen);
        Assert.True(DistanceToWall(world, wall) <= Values.Blade.Range);

        var events = Strike(world);

        Assert.Contains(new WallBroken(wall.Id, world.Player.Id), events);
        Assert.True(wall.IsOpen);
    }

    [Fact]
    public void A_blow_through_the_stone_beside_the_wall_does_not_reach_it()
    {
        var world = StoneBesideWall();
        var wall = world.Doors[0];
        // Row 0 ends at z = 2; the view runs on, over the stone of column 1, into the wall's west face.
        StandAndLookAt(world, 3f, 1.7f, 5f, 3f);
        Assert.True(DistanceToWall(world, wall) <= Values.Blade.Range, "The wall must lie within the blade's range for this test to mean anything.");

        var events = Strike(world);

        Assert.DoesNotContain(events, e => e is WallBroken or WallCrumbled);
        Assert.False(wall.IsOpen);
    }

    [Fact]
    public void A_blow_straight_at_the_wall_breaks_it_from_the_same_corner_of_the_room()
    {
        var world = StoneBesideWall();
        var wall = world.Doors[0];
        StandAndLookAt(world, 5f, 1.7f, 5f, 3f);
        Assert.True(DistanceToWall(world, wall) <= Values.Blade.Range);

        var events = Strike(world);

        Assert.Contains(new WallBroken(wall.Id, world.Player.Id), events);
        Assert.True(wall.IsOpen);
    }
}
