using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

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

    // The slowest it ever runs away: chilled. It takes longer than the patience, but it gets farther away all the time.
    [Fact]
    public void A_flight_that_gets_farther_away_is_never_given_up()
    {
        var step = Balance.Default.CrossbowSkeleton.EvadeSpeed / SimulationClock.TicksPerSecond / 3f;
        var memory = new EscapeMemory();
        for (var tick = 0; tick < 3 * EscapeMemory.Patience; tick++)
        {
            memory.Run(new Vector3(0f, 0f, 1f + (tick * step)), [Vector3.Zero]);
            memory.Head(Vector3.UnitZ);

            Assert.False(memory.IsHopeless, $"Given up in tick {tick} although it gets away.");
        }
    }

    // A player who walked off and stands still again is one to give up before as well - not only the first one.
    [Fact]
    public void Once_a_player_has_moved_it_tries_again_and_gives_up_again_where_he_stands_now()
    {
        var player = new Player(LevelParser.Parse("P....\n....."), new Random(0));
        var memory = new EscapeMemory();
        for (var place = 0; place < 3; place++)
        {
            player.PlaceAt(new Vector3(1f + (place * 1.5f * EscapeMemory.SamePlace), 0f, 1f));
            for (var tick = 0; tick <= EscapeMemory.Patience; tick++)
            {
                memory.Watch([player]);
                Assert.False(memory.IsHopeless, $"Place {place}: given up in tick {tick} already.");
                memory.Run(player.Position + new Vector3(tick % 2 * 0.05f, 0f, 3f), [player.Position]);
            }

            Assert.True(memory.IsHopeless, $"Place {place}: it never gave up.");
        }
    }
}
