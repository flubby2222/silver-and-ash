using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>
/// Issue #1443: what falls asks only the props of the cells its circle touches - a level holds more than a hundred. A prop
/// must still hold a body whose middle is already in the next cell.
/// </summary>
public class PropFloorTests
{
    [Theory]
    [InlineData(9.85f)]
    [InlineData(10.05f)]
    public void A_body_comes_down_on_a_crate_from_either_side_of_the_cells_edge(float x)
    {
        var text = string.Join('\n', "#########", "#.......#", "#...P...#", "#.......#", "#.......#", "#########");

        // Its right side lies 5 cm short of the edge between two cells, at x = 10 m.
        var crate = new Prop(PropLibrary.LargeCrate, 9.95f - PropLibrary.LargeCrate.Body.HalfSize.X, 7f);
        var level = LevelParser.Parse(text).WithProps([crate]);
        var (position, velocity) = (new Vector3(x, crate.Top + 0.5f, 7f), Vector3.Zero);

        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            (position, velocity, _) = CharacterCollision.MoveVertically(
                level, position, velocity, BodySizes.Pickup.Radius + 0.1f, BodySizes.Pickup.Height, 20f, SimulationClock.SecondsPerTick);
        }

        Assert.Equal(crate.Top, position.Y);
    }
}
