using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Showroom;

/// <summary>How the showroom's hunter speeds up and slows down on its walks (issue #1135, mutation testing of #1374).</summary>
public class ShowroomHunterWalkTests
{
    private static readonly ExhibitHunter Hunter = new(new Vector3(4f, 0f, 7f), Vector3.Normalize(new Vector3(1f, 0f, 1f)));
    private static readonly PlayerBalance Player = Balance.Default.Player;

    [Fact]
    public void It_slows_down_at_the_end_of_a_walk_as_it_sped_up_at_the_start()
    {
        var length = ShowroomHunterCycle.Length(Player);
        var walk = (length - ShowroomHunterCycle.StandTicks - (3 * ShowroomHunterCycle.TurnTicks) - (2 * ShowroomHunterCycle.PauseTicks)) / 2;
        var from = ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks;
        var steps = Enumerable.Range(1, walk)
            .Select(k => Vector3.Distance(
                ShowroomHunterCycle.Pose(from + k, Hunter, Player).Position,
                ShowroomHunterCycle.Pose(from + k - 1, Hunter, Player).Position))
            .ToArray();
        var ramp = (int)Math.Round(Player.AccelerationTime * 60f);

        // Speeding up for the player's acceleration time, then the top speed, then slowing down the same way.
        Assert.True(ramp >= 2, $"the ramp is {ramp} ticks");
        for (var k = 0; k < walk; k++)
        {
            Assert.Equal(steps[k], steps[walk - 1 - k], 1e-4f);
        }

        for (var k = 1; k < ramp; k++)
        {
            Assert.True(steps[k] > steps[k - 1], $"tick {k + 1} of the walk: {steps[k]:F5} m after {steps[k - 1]:F5} m");
        }

        Assert.Equal(Player.MaxSpeed / 60f, steps.Max(), 1e-4f);
        Assert.True(steps[^1] < steps.Max() / 4, $"the last tick of the walk covers {steps[^1]:F5} m");
        Assert.Equal(ShowroomHunterCycle.WalkMetres, steps.Sum(), 1e-3f);
    }
}
