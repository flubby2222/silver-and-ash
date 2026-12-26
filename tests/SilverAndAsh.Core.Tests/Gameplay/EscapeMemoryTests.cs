using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>When the crossbow skeleton gives a flight up that leads nowhere (issue #334), tick by tick.</summary>
public class EscapeMemoryTests
{
    // Pressed against a prop it slides by some millimetres each tick, as in seed 20, room 19: that is running on the spot
    // and ends. Held fast (it does not move at all) it goes on trying: the bot mode "stuck" must see that fault.
    [Theory]
    [InlineData(0.002f, true)]
    [InlineData(0f, false)]
    public void Running_on_the_spot_is_given_up_and_being_held_fast_is_not(float slides, bool givenUp)
    {
        var memory = new EscapeMemory();
        for (var tick = 0; tick <= EscapeMemory.Patience; tick++)
        {
            Assert.False(memory.IsHopeless, $"Given up in tick {tick} already.");
            memory.Run(new Vector3(tick % 2 * slides, 0f, 5f), [Vector3.Zero]);
        }

        Assert.Equal(givenUp, memory.IsHopeless);
    }
}
