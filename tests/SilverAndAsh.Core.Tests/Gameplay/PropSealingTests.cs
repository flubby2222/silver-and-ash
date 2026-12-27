using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1443, a finding of the review of PR #1609: a room that seals moves the enemies too near to a player - never into a
/// prop that stands there.
/// </summary>
public class PropSealingTests
{
    private const int GhoulRow = 3;
    private const int PassageEnd = 13;

    [Fact]
    public void A_room_that_seals_moves_no_enemy_into_a_prop()
    {
        // Where the ghoul comes out is what the empty room says, so the case holds, whatever distance the sealing asks for.
        var taken = CellAfterSealing([]);
        Assert.True(taken.Z > GhoulRow, $"the ghoul stays at {taken}: nothing to test");
        Assert.True(taken.Z + 1 < PassageEnd, $"no cell behind {taken}");

        Assert.Equal((taken.X, taken.Z + 1), CellAfterSealing([taken.Z]));
    }

    [Fact]
    public void A_prop_elsewhere_in_the_room_changes_nothing()
    {
        var taken = CellAfterSealing([]);

        Assert.Equal(taken, CellAfterSealing([taken.Z + 1]));
    }

    // A passage of one cell: the player's room, the door, and a combat room with a ghoul near the door and barrels in the
    // given rows. The player walks in; returns the ghoul's cell in the tick the room sealed.
    private static (int X, int Z) CellAfterSealing(int[] barrels)
    {
        var rows = Enumerable.Range(0, PassageEnd + 1).Select(z => z == 0 ? "P" : z == GhoulRow ? "G" : ".");
        var level = LevelParser.Parse(string.Join('\n', rows));
        level = level.WithProps(barrels.SelectMany(z => PropPlacement.InCell(level, PropLibrary.SetFor('b')!, 0, z)));
        var floor = Enumerable.Range(2, PassageEnd - 1).Select(z => (0, z)).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Antechamber, "antechamber", 0, 0, 1, 1, 0, [(0, 0)], [], []),
            new(1, RoomKind.Combat, "combat", 0, 2, 1, floor.Count, 1, floor, [(0, GhoulRow)], []),
        ];
        LevelDoor[] doors = [new(0, 1, 0, 1, RoomSide.South, DoorKind.Normal)];
        var world = new GameWorld(level, 1, Balance.Default, doors, rooms);
        PhotoStudio.Face(world.Player, world.Player.EyePosition + Vector3.UnitZ);
        world.Tick(PlayerInput.None with { Interact = true });

        for (var tick = 0; tick < 10 * SimulationClock.TicksPerSecond && !world.Rooms[1].IsSealed; tick++)
        {
            world.Tick(PlayerInput.None with { Move = Vector2.UnitY });
        }

        Assert.True(world.Rooms[1].IsSealed);
        var ghoul = world.Enemies.Single().Body.Position;
        return Level.ToGrid(ghoul.X, ghoul.Z);
    }
}
