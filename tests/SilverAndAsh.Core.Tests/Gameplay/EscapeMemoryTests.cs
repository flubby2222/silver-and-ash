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

    // To and fro without getting farther away. A bend is no turn back, however often it takes one.
    [Fact]
    public void The_last_turn_back_it_may_take_ends_the_flight_and_a_bend_does_not()
    {
        var memory = new EscapeMemory();
        var way = Vector3.UnitZ;
        memory.Run(new Vector3(0f, 0f, 3f), [Vector3.Zero]);
        memory.Head(way);
        for (var bend = 0; bend < 10; bend++)
        {
            memory.Head(Vector3.Transform(way, Matrix4x4.CreateRotationY(70f * MathF.PI / 180f)));
        }

        for (var turn = 0; turn < EscapeMemory.MostTurns; turn++)
        {
            Assert.False(memory.IsHopeless, $"Given up after {turn} turns already.");
            way = -way;
            memory.Head(way);
        }

        Assert.True(memory.IsHopeless);
    }

    // Once it has got farther away, turns and patience begin anew - and from there it gives up again if it gets no farther.
    [Fact]
    public void Getting_farther_away_counts_from_there_on()
    {
        var memory = new EscapeMemory();
        RunOnTheSpot(memory, 3f, EscapeMemory.Patience, Vector3.Zero);
        for (var turn = 0; turn < EscapeMemory.MostTurns; turn++)
        {
            memory.Head(turn % 2 == 0 ? Vector3.UnitZ : -Vector3.UnitZ);
        }

        RunOnTheSpot(memory, 3.5f, EscapeMemory.Patience, Vector3.Zero);
        memory.Head(-Vector3.UnitZ);
        Assert.False(memory.IsHopeless);
        memory.Run(new Vector3(0f, 0f, 3.5f), [Vector3.Zero]);
        Assert.True(memory.IsHopeless);
    }

    // Out of sight close to only one of the two counts as well. Really away it starts anew.
    [Fact]
    public void Hiding_close_by_ends_the_flight_and_getting_away_does_not()
    {
        const float FarEnough = 7f;
        var threats = new[] { Vector3.Zero, new Vector3(0f, 0f, 20f) };
        var close = new Vector3(0f, 0f, FarEnough - 1f);
        var memory = new EscapeMemory();
        Hide(close);
        Hide(new Vector3(FarEnough + 1f, 0f, 10f));
        for (var hiding = 0; hiding < EscapeMemory.MostHidings; hiding++)
        {
            Assert.False(memory.IsHopeless, $"Given up after hiding {hiding} times.");
            Hide(close);
        }

        Assert.True(memory.IsHopeless);

        void Hide(Vector3 at)
        {
            memory.Run(at, threats);
            memory.Stop(at, FarEnough);
        }
    }

    // Online co-op: it is given up while both stand where they stood; one who moves or dies is enough to try again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void With_two_players_one_who_is_somewhere_else_opens_it_again(bool dies)
    {
        var level = LevelParser.Parse("P.........\n..........");
        var players = new[] { new Player(level, new Random(0)), new Player(level, new Random(1)) };
        players[0].PlaceAt(new Vector3(1f, 0f, 1f));
        players[1].PlaceAt(new Vector3(9f, 0f, 1f));
        var memory = new EscapeMemory();
        for (var tick = 0; tick <= EscapeMemory.Patience; tick++)
        {
            memory.Watch(players);
            memory.Run(new Vector3(5f + (tick % 2 * 0.05f), 0f, 1f), [players[0].Position, players[1].Position]);
        }

        memory.Watch(players);
        Assert.True(memory.IsHopeless);
        if (dies)
        {
            players[1].TakeDamage(100_000, []);
        }
        else
        {
            players[1].PlaceAt(new Vector3(9f, 0f, 1f + (1.1f * EscapeMemory.SamePlace)));
        }

        memory.Watch(players);
        Assert.False(memory.IsHopeless);
    }

    // Round the nearer one it gets farther away from the other: that is no getting away.
    [Fact]
    public void Only_the_distance_to_the_nearest_player_counts()
    {
        var memory = new EscapeMemory();
        for (var tick = 0; tick <= EscapeMemory.Patience; tick++)
        {
            Assert.False(memory.IsHopeless, $"Given up in tick {tick} already.");
            var angle = MathF.PI / 2f * tick / EscapeMemory.Patience;
            memory.Run(new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * 3f, [Vector3.Zero, new Vector3(0f, 0f, 10f)]);
        }

        Assert.True(memory.IsHopeless);
    }

    [Fact]
    public void A_second_player_who_joins_in_makes_it_a_new_flight()
    {
        var memory = new EscapeMemory();
        RunOnTheSpot(memory, 3f, EscapeMemory.Patience, Vector3.Zero);
        RunOnTheSpot(memory, 3f, EscapeMemory.Patience, Vector3.Zero, new Vector3(0f, 0f, 6.5f));
        Assert.False(memory.IsHopeless);
    }

    // Its first tick makes the start, so after `ticks` ticks one is missing to its patience.
    private static void RunOnTheSpot(EscapeMemory memory, float at, int ticks, params Vector3[] threats)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Assert.False(memory.IsHopeless, $"Given up in tick {tick} already.");
            memory.Run(new Vector3(tick % 2 * 0.05f, 0f, at), threats);
        }
    }
}
