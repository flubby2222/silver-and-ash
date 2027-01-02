using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// How enemies on the floor pass the time until their turn to attack comes (<see cref="Prowling"/>, issue #1403): round the
/// player where there is room, standing where there is none - but never swinging to and fro.
/// </summary>
public class ProwlingTests
{
    private const float Reach = 1.6f;
    private const float Speed = 1.5f;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly int SideTicks = SimulationClock.SecondsToTicks(Balance.Default.AttackTurns.WaitSideTime);

    /// <summary>The player outlasts every run.</summary>
    private static readonly Balance Lasting = Tough with { Player = Tough.Player with { MaxHealth = 100_000_000 } };

    private static readonly Level Hall = LevelParser.Parse(string.Join('\n', Enumerable.Repeat(".......", 3)) + "\n...P...\n" + string.Join('\n', Enumerable.Repeat(".......", 3)));
    private static readonly Vector3 Target = Hall.CellCenter(3, 3);
    private static readonly Vector3 Beside = Target + new Vector3(Reach - 0.2f, 0f, 0f);

    // ----- In the fight -----

    [Theory]
    [InlineData("open 3")]
    [InlineData("open 5")]
    [InlineData("open 8")]
    [InlineData("wall 4")]
    [InlineData("corner 4")]
    public void Waiting_ghouls_do_not_swing_to_and_fro(string scene)
    {
        var seen = WaitingSides.Watch(scene, Lasting, seeds: 5, seconds: 60);

        Assert.True(seen.PerSecond <= 0.5, $"{seen.PerSecond:0.00} changes of side a second for each ghoul");
        Assert.Equal(0, seen.WithinASecond);
        Assert.Equal(0, seen.OnTheSpot);
    }

    [Fact]
    public void With_room_they_go_and_in_the_crowd_they_stand()
    {
        var open = WaitingSides.Watch("open 3", Lasting, seeds: 2, seconds: 60);
        var corner = WaitingSides.Watch("corner 4", Lasting, seeds: 2, seconds: 60);

        Assert.True(open.Stood < 0.25, $"stood {open.Stood:P0} of the time in the open");
        Assert.True(corner.Stood > 0.75, $"stood {corner.Stood:P0} of the time in the corner");
    }

    // ----- One of them, step by step -----

    private static CylinderBody Neighbour(float side, float gap) => new(
        Target + Vector3.Transform(Beside - Target, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -side * ((2f * BodySizes.Ghoul.Radius) + gap) / (Reach - 0.2f))),
        BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height);

    // The way round it goes: 1 or -1; 0 while it stands.
    private static int Side(Vector3 position, Vector3 velocity)
    {
        var offset = position - Target;
        return velocity == Vector3.Zero ? 0 : MathF.Sign((offset.X * velocity.Z) - (offset.Z * velocity.X));
    }

    private static Vector3 Next(Prowling prowling, Vector3 position, Vector3 velocity, params CylinderBody[] others) =>
        prowling.Next(Hall, position, velocity, new ProwlRound(Target, Reach, Speed, SideTicks), others, id: 2);

    private static Prowling New() => new(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight);

    [Fact]
    public void Between_two_others_without_room_it_stands()
    {
        var prowling = New();
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            Assert.Equal(Vector3.Zero, Next(prowling, Beside, Vector3.Zero, Neighbour(1f, 0.05f), Neighbour(-1f, 0.05f)));
        }
    }

    [Fact]
    public void For_no_more_than_a_small_step_it_does_not_set_out()
    {
        Assert.Equal(Vector3.Zero, Next(New(), Beside, Vector3.Zero, Neighbour(1f, 0.3f), Neighbour(-1f, 0.3f)));
        Assert.NotEqual(Vector3.Zero, Next(New(), Beside, Vector3.Zero, Neighbour(1f, 1f), Neighbour(-1f, 0.3f)));
    }

    [Fact]
    public void It_turns_round_only_after_it_kept_to_its_side_for_a_while()
    {
        // It walks one way, then somebody stands in it: the other side is free, but it waits until its time is over.
        var prowling = New();
        var first = Side(Beside, Next(prowling, Beside, Vector3.Zero));
        Assert.NotEqual(0, first);

        var ticks = 0;
        int side;
        while ((side = Side(Beside, Next(prowling, Beside, Vector3.Zero, Neighbour(first, 0.05f)))) == 0)
        {
            Assert.True(++ticks < 10 * Second, "never turned round");
        }

        Assert.Equal(-first, side);
        Assert.InRange(ticks, SideTicks - 3, SideTicks);
    }

    [Fact]
    public void It_goes_on_the_way_round_it_came_in()
    {
        foreach (var across in new[] { 1f, -1f })
        {
            var velocity = new Vector3(-4f, 0f, across);
            Assert.Equal(Side(Beside, velocity), Side(Beside, Next(New(), Beside, velocity)));
        }
    }

    [Fact]
    public void One_that_gets_nowhere_stands_instead_of_treading_on_the_spot()
    {
        // Something it does not know holds it up: it never moves though it wants to.
        var prowling = New();
        var walked = Enumerable.Range(0, 10 * Second).Count(_ => Next(prowling, Beside, Vector3.Zero) != Vector3.Zero);

        Assert.InRange(walked, 1, 2 * Second);
    }

    [Fact]
    public void One_that_gets_nowhere_gives_up_after_a_quarter_second_and_tries_again_after_its_time_on_a_side()
    {
        // The other way round is taken, and something it does not know holds it up on its own.
        var prowling = New();
        var taken = Neighbour(-Side(Beside, Next(New(), Beside, Vector3.Zero)), 0.05f);
        var walks = Enumerable.Range(0, 6 * Second).Select(_ => Next(prowling, Beside, Vector3.Zero, taken) != Vector3.Zero).ToList();

        var heldUp = SimulationClock.SecondsToTicks(0.25f);
        var round = Enumerable.Repeat(true, heldUp).Concat(Enumerable.Repeat(false, SideTicks)).ToList();
        Assert.Equal(round.Concat(round), walks.Take(2 * round.Count));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void It_begins_on_the_side_it_came_by(int side)
    {
        // Its last steps were straight, or it has struck since (issue #1816): only the side it came by says which way it was going.
        var round = new ProwlRound(Target, Reach, Speed, SideTicks, side);

        Assert.Equal(side, Side(Beside, New().Next(Hall, Beside, Vector3.Zero, round, [], id: 1)));
        Assert.Equal(side, Side(Beside, New().Next(Hall, Beside, Vector3.Zero, round, [], id: 2)));
    }

    [Fact]
    public void For_a_small_step_up_to_where_something_hides_the_target_it_does_not_set_out()
    {
        Vector3 First(float before, float behind) => New().Next(
            Hall, Beside, Vector3.Zero, new ProwlRound(Target, Reach, Speed, SideTicks), [], id: 2,
            place => place.Z - Beside.Z < before && place.Z - Beside.Z > -behind);

        Assert.Equal(Vector3.Zero, First(0.3f, 0.3f));
        Assert.NotEqual(Vector3.Zero, First(1f, 1f));
    }

    [Fact]
    public void It_stops_before_a_thin_post_right_beside_it()
    {
        // Thinner than the steps it looks ahead: none of them ends behind the post, but the way of a few ticks does.
        var (prowling, place, velocity) = (New(), Beside, Vector3.Zero);
        static bool Hidden(Vector3 place) => MathF.Abs(place.Z - Beside.Z) is > 0.04f and < 0.09f;
        for (var tick = 0; tick < 10 * Second; tick++)
        {
            velocity = prowling.Next(Hall, place, velocity, new ProwlRound(Target, Reach, Speed, SideTicks), [], id: 2, each => !Hidden(each));
            place += velocity * SimulationClock.SecondsPerTick;
            Assert.False(Hidden(place), $"hidden in tick {tick}");
        }
    }

    [Theory]
    [InlineData(10f)]
    [InlineData(0.05f)]
    public void It_goes_only_where_nothing_hides_the_target(float wide)
    {
        // On its way something hides the target from 0.7 m on - a wall, or a thin post - and the other way round is taken.
        var prowling = New();
        var side = Side(Beside, Next(New(), Beside, Vector3.Zero));
        var taken = Neighbour(-side, 0.05f);
        bool Hidden(Vector3 place) => (place.Z - Beside.Z) * side is >= 0.7f && (place.Z - Beside.Z) * side < 0.7f + wide;

        var (place, velocity, farthest) = (Beside, Vector3.Zero, 0f);
        var turned = new List<int>();
        for (var tick = 0; tick < 10 * Second; tick++)
        {
            var was = velocity.Z;
            velocity = prowling.Next(Hall, place, velocity, new ProwlRound(Target, Reach, Speed, SideTicks), [taken], id: 2, each => !Hidden(each));
            place += velocity * SimulationClock.SecondsPerTick;
            Assert.False(Hidden(place), $"hidden in tick {tick}");
            farthest = MathF.Max(farthest, (place.Z - Beside.Z) * side);
            if (velocity.Z * side < 0f && was * side >= 0f)
            {
                turned.Add(tick);
            }
        }

        // It goes up to there and stands; back it goes only once its time on this side is over.
        Assert.InRange(farthest, 0.5f, 0.7f);
        Assert.All(turned, tick => Assert.True(tick >= SideTicks - 1, $"turned back in tick {tick}"));
        Assert.All(turned.Zip(turned.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 2 * SideTicks));
    }

    [Theory]
    [InlineData(-1f, true)]
    [InlineData(-0.9f, false)]
    [InlineData(0.9f, false)]
    [InlineData(1f, true)]
    public void One_on_a_ledge_a_whole_body_higher_or_lower_is_not_in_the_way(float bodiesUp, bool walks)
    {
        var up = new Vector3(0f, bodiesUp * BodySizes.Ghoul.Height, 0f);
        CylinderBody[] others = [.. new[] { 1f, -1f }.Select(side => Neighbour(side, 0.05f)).Select(each => each with { Position = each.Position + up })];

        Assert.Equal(walks, Next(New(), Beside, Vector3.Zero, others) != Vector3.Zero);
    }

    // ----- The value -----

    [Fact]
    public void The_file_sets_how_long_they_keep_to_one_side()
    {
        var set = BalanceFile.Parse("""{ "attackTurns": { "waitSideTime": 3 } }""");
        Assert.Empty(set.Warnings);
        Assert.Equal(3f, set.Balance.AttackTurns.WaitSideTime);

        var wrong = BalanceFile.Parse("""{ "attackTurns": { "waitSideTime": 31 } }""");
        Assert.Single(wrong.Warnings);
        Assert.Equal(Balance.Default.AttackTurns, wrong.Balance.AttackTurns);
    }
}
