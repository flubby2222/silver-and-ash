using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Where no called ghoul rises although the ring goes over it, which places it takes instead, and how it comes out.</summary>
public partial class CryptWardenSummonTests
{
    /// <summary>
    /// A call in a hall that <paramref name="place"/> arranges right before the tick in which the ghouls rise: whoever walks
    /// has not walked off by then.
    /// </summary>
    private static (GameWorld World, List<Ghoul> Ghouls) CallAmong(int seed, Action<GameWorld> place, Func<Level, Level>? furnish = null, bool blindAlley = false)
    {
        var world = Hall(OnlyCalls, seed, blindAlley: blindAlley, furnish: furnish);

        // Among others it may come out where it does not see the player: out in the open it does.
        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => world.CryptWardens[0].Emergence.IsPresent));
        world.CryptWardens[0].PlaceAt(world.Player.Position + new Vector3(0f, 0f, 5f));
        UntilAnnounced(world);
        RunTicks(world, PlayerInput.None, Ticks(Values.SummonWindUpTime) - 1);
        place(world);
        return (world, UntilCalled(world, 1));
    }

    private static bool IsFreeFloor(GameWorld world, Vector3 place) =>
        !CharacterCollision.Overlaps(world.Level, place, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height);

    [Fact]
    public void Nobody_rises_in_a_living_enemy_or_below_a_bat()
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghouls) = CallAmong(
                seed,
                world =>
                {
                    world.CryptWardens[0].PlaceAt(Open);
                    world.Player.PlaceAt(Open + new Vector3(0f, 0f, -9f));
                    world.Ghouls[0].PlaceAt(Open + new Vector3(2.9f, 0f, 0f));
                    world.Ghouls[1].PlaceAt(Open + new Vector3(-1.6f, 0f, 2.4f));
                    world.Bats[0].PlaceAt(new Vector3(Open.X - 1.6f, world.Bats[0].Position.Y, Open.Z - 2.4f));
                },
                level => level.WithEnemies([(2, 5), (8, 5)], [(2, 8)], null, [(Width / 2, 3)]));

            Assert.Equal(3, ghouls.Count);
            Assert.All(world.Enemies, enemy => Assert.False(enemy.IsDead));
            AssertRule(world, ghouls); // clear of each other: all bodies, the bat too
        }
    }

    [Fact]
    public void Nobody_rises_in_or_against_the_well()
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghouls) = CallAt(OnACell, OnACell + new Vector3(0f, 0f, -9f), seed, well: new WellPlan(6, 8, 0));

            // The well is no part of the level's stone: nothing but its own rule keeps them out of it.
            var well = world.Well!;
            Assert.True(IsFreeFloor(world, well.Position));
            Assert.InRange(FlatDistance(well.Position, OnACell), Values.SummonRingMin, Values.SummonRingMax);
            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            Assert.All(ghouls, ghoul => Assert.True(
                FlatDistance(ghoul.Position, well.Position) > BodySizes.Ghoul.Radius + well.Radius + 0.2f, $"seed {seed}: at the well."));
        }
    }

    [Fact]
    public void Behind_a_barrier_too_low_to_hide_the_warden_but_not_a_ghoul_nobody_rises()
    {
        // 1.2 m high and nearly as wide as the hall, right behind the warden. It is a ghoul's height that counts, not the warden's.
        const float at = 1.4f;
        var barrier = new Prop(PropLibrary.Table with { Body = PropBody.Box(17f, 0.3f, 1.2f) }, Open.X, Open.Z + at);
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -9f), seed, furnish: level => level.WithProps([barrier]));

            Assert.True(IsFreeFloor(world, Open + new Vector3(0f, 0f, 3f)));
            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            Assert.All(ghouls, ghoul => Assert.True(ghoul.Position.Z < Open.Z + at, $"seed {seed}: one rose behind the barrier."));
        }
    }

    // Down the blind alley with the player on the warden's one side only the ring on its other side is left, about a metre
    // wide. A ghoul standing there so many metres from the warden takes its part of it: the next one rises beside it, in the
    // rings that are left. Near the edge of the alley the outer rings may be in the wall: then an inner one of `also`.
    [Theory]
    [InlineData(2.1f, 3.5f)]          // the inner half is taken: outwards, and no further than needed
    [InlineData(2.6f, 4f)]            // all but the outermost ring
    [InlineData(3.4f, 2f)]            // all but the innermost
    [InlineData(3.9f, 2.5f, 2f)]      // the outer half
    public void Where_the_middle_of_the_ring_is_taken_they_rise_further_out_or_further_in(float taken, float first, float also = 0f)
    {
        var found = new List<float>();
        for (var seed = 1; seed <= 24; seed++)
        {
            var warden = new Vector3(11f, 0f, 22f);
            var (world, ghouls) = CallAmong(
                seed,
                world =>
                {
                    world.CryptWardens[0].PlaceAt(warden);
                    world.Player.PlaceAt(warden - new Vector3(0f, 0f, 3f));
                    world.Ghouls[0].PlaceAt(warden + new Vector3(0f, 0f, taken));
                },
                level => level.WithEnemies([(2, 5)], [], null, [(Width / 2, 3)]),
                blindAlley: true);

            AssertRule(world, ghouls);
            found.Add(FlatDistance(Assert.Single(ghouls).Position, warden));
        }

        Assert.All(found, distance => Assert.True(MathF.Abs(distance - first) < 0.01f || MathF.Abs(distance - also) < 0.01f, $"One rose {distance:0.00} m away."));
        Assert.Contains(found, distance => MathF.Abs(distance - first) < 0.01f);
    }

    [Fact]
    public void They_come_up_out_of_the_floor_and_cannot_act_or_be_hit_until_they_are_out()
    {
        var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -3f));
        var places = ghouls.Select(ghoul => ghoul.Position).ToList();
        var emerge = Ticks(Balance.Default.Difficulty.EmergeTime);

        // The whole body is in the floor when it begins.
        Assert.All(ghouls, ghoul => Assert.InRange(ghoul.Emergence.Offset.Y, -BodySizes.Ghoul.Height, -BodySizes.Ghoul.Height * (1f - (2f / emerge))));
        var last = ghouls.Select(ghoul => ghoul.Emergence.Offset.Y).ToList();
        for (var tick = 0; !ghouls[0].Emergence.IsPresent; tick++)
        {
            Assert.True(tick <= emerge, "They never come out.");
            Assert.All(ghouls, ghoul => Assert.False(ghoul.IsHittable));
            Assert.Equal(places, ghouls.Select(ghoul => ghoul.Position));
            world.Tick(PlayerInput.None);
            var now = ghouls.Select(ghoul => ghoul.Emergence.Offset.Y).ToList();
            Assert.All(now.Zip(last), pair => Assert.True(pair.First > pair.Second, "One stopped rising."));
            last = now;
        }

        Assert.All(ghouls, ghoul => Assert.True(ghoul.IsHittable));
        Assert.All(last, height => Assert.Equal(0f, height));
    }
}
