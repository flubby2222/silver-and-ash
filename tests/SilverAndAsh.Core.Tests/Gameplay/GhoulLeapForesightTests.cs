using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.GhoulLeapTests;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// What a stronger ghoul reckons with before it announces a leap (issue #1581): where its target, the others and itself will be at the take-off.
/// Every hall here has just room for the leap that really follows, and none for one reckoned wrongly. The world runs tick by tick.
/// </summary>
public class GhoulLeapForesightTests
{
    private const int PlayerCell = 8;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly GhoulLeapBalance Values = Leaping.GhoulLeap;

    // It announces only from near by: then the way of the player until the take-off is most of the distance.
    private static readonly Balance FromNearBy = Leaping with { GhoulLeap = Values with { MaxDistance = 5f } };

    // The player looks at the ghoul, which comes from +Z: their right is -X.
    private static readonly Vector2 ToMinusX = new(1f, 0f);
    private static readonly Vector2 ToPlusX = new(-1f, 0f);

    /// <summary>The first ghoul comes from <paramref name="row"/>; the second one from <paramref name="other"/> has just leapt, so that it only walks.</summary>
    private static (GameWorld World, Ghoul Ghoul) WithAnother(Balance balance, int row, (int X, int Z) other)
    {
        var world = new GameWorld(Arena().World.Level.WithEnemies([(PlayerCell, row), other], [], null, []), 1, balance);
        var leapt = world.Ghouls[1].Leap!;
        leapt.Announce(GhoulLeapMotion.Near, 0f);
        leapt.End();
        return (world, world.Ghouls[0]);
    }

    // What becomes of its leaps in the next seconds while the player moves on evenly.
    private static (int Announced, int Leapt, int BrokenOff) Leaps(GameWorld world, Ghoul ghoul, Vector2 move)
    {
        var (announced, leapt, brokenOff) = (0, 0, 0);
        for (var tick = 0; tick < 5 * Second / 2; tick++)
        {
            var events = Tick(world, ghoul, move);
            announced += events.OfType<GhoulLeapAnnounced>().Count(e => e.GhoulId == ghoul.Id);
            leapt += events.OfType<GhoulLeapt>().Count(e => e.GhoulId == ghoul.Id);
            brokenOff += events.OfType<GhoulLeapBrokenOff>().Count(e => e.GhoulId == ghoul.Id);
        }

        return (announced, leapt, brokenOff);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public void At_a_player_who_comes_slowly_it_leaps_for_they_are_still_far_enough_away_at_the_take_off(int row)
    {
        var (world, ghoul) = Arena(FromNearBy, row: row);
        Assert.Equal((1, 1, 0), Leaps(world, ghoul, new Vector2(0f, 0.3f)));
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    public void A_pillar_beside_its_way_does_not_keep_it_from_leaping_at_a_player_who_runs_past_it(int row)
    {
        // Until the take-off it comes round only to where the player is half way: the pillar stands where it would be if it turned farther.
        var (world, ghoul) = Arena(FromNearBy, row: row, cell: (x, z) => (x, z) == (PlayerCell + 2, row - 1) ? '#' : '.');
        Assert.Equal((1, 1, 0), Leaps(world, ghoul, ToPlusX));
    }

    [Theory]
    [InlineData(11, 11, 10)]
    [InlineData(11, 11, 11)]
    [InlineData(12, 11, 13)]
    public void Another_one_to_whom_the_player_runs_is_not_in_its_way(int row, int x, int z)
    {
        // The other one comes to meet the player on their side. If the player ran the other way, it would cross the leap.
        var (world, ghoul) = WithAnother(FromNearBy, row, (x, z));
        Assert.Equal((1, 1, 0), Leaps(world, ghoul, ToPlusX));
    }

    [Theory]
    [InlineData(9, 10)]
    [InlineData(9, 11)]
    public void Another_one_who_runs_after_the_player_across_its_way_keeps_it_from_announcing(int x, int z)
    {
        var (world, ghoul) = WithAnother(FromNearBy, 11, (x, z));
        Assert.Equal((0, 0, 0), Leaps(world, ghoul, ToMinusX));
    }

    [Fact]
    public void Another_one_who_will_not_have_come_so_far_by_the_take_off_does_not_keep_it_from_leaping()
    {
        // It comes from behind the player. With twice the way it would be where the leap runs out.
        var (world, ghoul) = WithAnother(Leaping, 12, (PlayerCell, 4));
        Assert.Equal((1, 1, 0), Leaps(world, ghoul, Vector2.Zero));
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public void A_wall_that_only_its_longest_flight_would_reach_does_not_keep_it_from_leaping(int row)
    {
        var (world, ghoul) = Arena(row: row, cell: (_, z) => z <= 5 ? '#' : '.');
        Assert.Equal((1, 1, 0), Leaps(world, ghoul, Vector2.Zero));
    }

    [Fact]
    public void At_a_player_who_dodges_so_that_they_would_meet_half_way_it_announces_nothing()
    {
        // It announces only from very near, so the dodge begins before it could. The dodge goes on for longer than it needs to get past there.
        var balance = Leaping with { GhoulLeap = Values with { MaxDistance = 4.3f } };
        var tested = 0;
        for (var from = 4.4f; from < 7f; from += 0.05f)
        {
            var (world, ghoul) = Arena(balance, row: 13);
            RunTo(world, ghoul, () => FlatDistance(ghoul.Position, world.Player.Position) <= from);
            for (var tick = 0; tick == 0 || world.Player.IsDodging; tick++)
            {
                var hand = ghoul.Leap!.WouldBeMirrored;
                PhotoStudio.Face(world.Player, ghoul.Position);
                world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f), Dash = true });
                Assert.DoesNotContain(world.Events, e => e is GhoulLeapAnnounced);

                // Its hand came down in this tick with the player at the right distance: if it reckoned otherwise, it would have announced a leap.
                var distance = FlatDistance(ghoul.Position, world.Player.Position);
                tested += world.Player.IsDodging && hand != ghoul.Leap.WouldBeMirrored && distance >= Values.MinDistance && distance <= balance.GhoulLeap.MaxDistance ? 1 : 0;
            }
        }

        Assert.True(tested > 0, "It could never have announced a leap: nothing was tested.");
    }

    [Fact]
    public void Without_room_for_the_whole_flight_it_flies_as_far_as_there_is_room()
    {
        // The player runs away to the wall while it announces the leap. Were it to fly only a little farther, it would not get to a stand before the wall.
        var (world, ghoul) = Arena(cell: (_, z) => z <= 5 ? '#' : '.', row: 11);
        ToTick(world, ghoul, 1);
        RunTo(world, ghoul, () => ghoul.Leap!.Phase == GhoulLeapPhase.Flying, new Vector2(0f, -1f));
        Assert.True(ghoul.Leap!.FallsShort);
        var flight = ghoul.Leap.FlightSpeed * (GhoulLeapMotion.LandsAt - GhoulLeapMotion.TakesOffAt) * SimulationClock.SecondsPerTick;
        bool HasRoom(float length)
        {
            const float ToTurn = 1f;
            var end = ghoul.Position + (ghoul.Facing * (length + GhoulLeap.RunOut(GhoulLeap.SpeedFor(length), Leaping.Ghoul.Speed) + ToTurn));
            return LeapRoom.IsFree(world.Level, ghoul.Body, ghoul.Position, end, GhoulLeapMotion.Rise.Max(), []);
        }

        Assert.True(HasRoom(flight), $"{flight} m");
        Assert.False(HasRoom(flight + 0.25f), $"It flies {flight} m, but there was room for more.");
        Assert.True(flight > Values.MinFlight + 0.25f, "Only its shortest flight had room: nothing was tested.");
    }

    [Theory]
    [InlineData(20)]
    [InlineData(GhoulLeapMotion.TakesOffAt + 14)]
    [InlineData(GhoulLeapMotion.LandsAt + 5)]
    [InlineData(GhoulLeapMotion.EndsAt + 3)]
    public void A_leap_that_broke_off_is_over_it_staggers_as_ever_and_leaps_again(int tick)
    {
        var (world, ghoul) = Arena(Leaping with { GhoulLeap = Values with { Cooldown = 3f } });
        ToTick(world, ghoul, tick);
        Assert.True(world.ApplyStatus(ghoul, StatusKind.Stun, world.Player));
        Tick(world, ghoul);
        Assert.NotEqual(GhoulState.Leaping, ghoul.State);
        Assert.Equal(GhoulLeapPhase.None, ghoul.Leap!.Phase);
        RunTo(world, ghoul, () => !Stun.Holds(ghoul.Status) && !ghoul.Leap.IsFalling);

        // A stagger on the floor waits for no landing.
        ghoul.Stagger.Start(Reeling, 0);
        Assert.False(((IEnemy)ghoul).StaggerWaits);
        for (var i = 0; i < SimulationClock.SecondsToTicks(Reeling.Seconds); i++)
        {
            Assert.True(ghoul.Stagger.IsActive);
            Tick(world, ghoul);
        }

        Assert.False(ghoul.Stagger.IsActive);

        // The player gets away from it: then it can leap once more, to the end.
        world.Player.PlaceAt(ghoul.Position.Z > 17f ? ghoul.Position - new Vector3(0f, 0f, 8f) : ghoul.Position + new Vector3(0f, 0f, 8f));
        var events = RunTo(world, ghoul, () => world.Events.Any(e => e is GhoulLeapLanded));
        Assert.Single(events.OfType<GhoulLeapAnnounced>());
    }
}
