using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>How the warden stands while it calls, what the call says about itself, and what the called ghouls do before their first blow.</summary>
public partial class CryptWardenSummonTests
{
    private static Vector3 Flat(Vector3 way) => way with { Y = 0f };

    [Fact]
    public void The_pause_counts_from_the_tick_it_wakes_in()
    {
        var world = Hall(OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonInterval = Values.SummonInterval } });
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, _ => world.CryptWardens[0].State == CryptWardenState.Advancing));

        Assert.DoesNotContain(Run(world, PlayerInput.None, Ticks(Values.SummonInterval) - 2), e => e is CryptWardenSummonWindUp);
        world.Tick(PlayerInput.None);
        Assert.Single(world.Events.OfType<CryptWardenSummonWindUp>());
    }

    [Fact]
    public void On_its_way_to_the_player_it_stops_in_the_tick_in_which_it_begins_to_call()
    {
        var world = Hall(OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { Speed = Values.Speed } });
        var warden = world.CryptWardens[0];
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, _ => warden.State == CryptWardenState.Advancing));
        warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, 10f));

        var before = Vector3.Zero;
        while (!Announces(world))
        {
            before = Flat(warden.Velocity);
            world.Tick(PlayerInput.None);
        }

        Assert.True(before.Length() > Values.Speed / 2f, "It did not walk.");
        Assert.Equal(Vector3.Zero, Flat(warden.Velocity));
        var place = warden.Position;
        RunTicks(world, PlayerInput.None, Ticks(Values.SummonWindUpTime) - 1);
        Assert.Equal(place, warden.Position);
    }

    [Fact]
    public void A_push_during_the_announcement_moves_it_and_the_call_goes_on_from_there()
    {
        var world = Hall(OnlyCalls);
        UntilAnnounced(world);
        var warden = world.CryptWardens[0];
        var place = warden.Position;
        var push = ((IEnemy)warden).Knockback!;
        Assert.True(push.Start(Vector3.UnitZ, 1f, 0.25f));
        RunTicks(world, PlayerInput.None, Ticks(0.25f) + 1);

        Assert.True(warden.Position.Z > place.Z + 0.1f, "It stands as if nailed down.");
        Assert.False(push.IsActive);
        Assert.True(Announces(world));
        Assert.Equal(3, UntilCalled(world, Ticks(Values.SummonWindUpTime)).Count);
    }

    [Fact]
    public void Where_blow_and_ring_are_due_too_the_call_comes_first_and_alone()
    {
        // The shipped warden right before the player: only the pause is shorter.
        var world = Hall(Tough with { CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000, SummonInterval = 1f } });
        var warden = world.CryptWardens[0];
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, _ => warden.State == CryptWardenState.Advancing));
        warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, 1.5f));
        UntilAnnounced(world);

        Assert.True(FlatDistance(warden.Position, world.Player.Position) <= Values.AttackReach);
        Assert.Equal(CryptWardenState.WindingUpSummon, warden.State);
        Assert.Equal(3, UntilCalled(world, Ticks(Values.SummonWindUpTime)).Count);
    }

    [Fact]
    public void Only_an_announcement_has_a_progress()
    {
        var world = Hall(OnlyCalls);
        var warden = world.CryptWardens[0];
        for (var tick = 0; !Called(world); tick++)
        {
            Assert.True(tick < 60 * Second, "It never called.");
            Assert.True(warden.IsAnnouncingSummon || warden.SummonProgress == 0f, $"{warden.State}: {warden.SummonProgress}");
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(CryptWardenState.Recovering, warden.State);
        Assert.Equal(0f, warden.SummonProgress);
    }

    [Fact]
    public void The_call_and_its_breaking_off_are_heard_where_the_warden_stands()
    {
        var world = Hall(OnlyCalls);
        UntilCalled(world).ForEach(Kill);
        var warden = world.CryptWardens[0];
        Assert.Equal(warden.Position, world.Events.OfType<CryptWardenSummoned>().Single().Place);

        UntilAnnounced(world);
        Assert.True(world.ApplyStatus(warden, StatusKind.Stun, world.Player));
        world.Tick(PlayerInput.None);
        Assert.Equal(warden.Position, world.Events.OfType<CryptWardenSummonBroken>().Single().Place);
    }

    [Fact]
    public void A_called_ghoul_is_worth_nothing_and_its_warden_its_full_experience()
    {
        var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -9f));

        Assert.All(ghouls, ghoul => Assert.True(((IEnemy)ghoul).IsSummoned));
        Assert.All(ghouls, ghoul => Assert.Equal(0, ((IEnemy)ghoul).Experience));
        Assert.False(((IEnemy)world.CryptWardens[0]).IsSummoned);
        Assert.Equal(Balance.Default.Experience.CryptWarden, ((IEnemy)world.CryptWardens[0]).Experience);
    }

    [Fact]
    public void Called_ghouls_know_where_the_player_is_without_seeing_him()
    {
        // As good as blind: a ghoul of the level would lurk for ever.
        var (world, ghouls) = CallAt(
            Open, Open + new Vector3(0f, 0f, -9f), balance: OnlyCalls with { Ghoul = OnlyCalls.Ghoul with { SightRange = 0.1f } });
        var events = Run(world, PlayerInput.None, Ticks(Balance.Default.Difficulty.EmergeTime) + 2);

        Assert.Equal(ghouls.Select(ghoul => ghoul.Id).Order(), events.OfType<GhoulNoticed>().Select(noticed => noticed.GhoulId).Order());
        Assert.All(ghouls, ghoul => Assert.Equal(GhoulState.Chasing, ghoul.State));
    }

    [Fact]
    public void A_called_ghoul_that_holds_back_stands_before_the_player_and_turns_with_him()
    {
        // Long enough to walk round it once.
        var (world, ghouls) = CallAt(
            Open, Open + new Vector3(0f, 0f, -9f), balance: OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonFirstHitDelay = 4f } });
        var ghoul = ghouls[0];
        ghouls.Skip(1).ToList().ForEach(Kill); // nobody else is in their way
        world.CryptWardens[0].PlaceAt(Open + new Vector3(0f, 0f, 9f));
        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => ghoul.Emergence.IsPresent));
        RunTicks(world, PlayerInput.None, 20);
        Assert.True(Flat(ghoul.Velocity).Length() > 0.1f, "It did not come on.");

        var place = ghoul.Position;
        for (var tick = 0; tick < 90; tick++)
        {
            var angle = MathF.Tau * tick / 90f;
            var toPlayer = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
            world.Player.PlaceAt(place + toPlayer);
            world.Tick(PlayerInput.None);

            Assert.Equal(GhoulState.Chasing, ghoul.State);
            Assert.True(Vector3.Dot(ghoul.Facing, toPlayer) > 0.99f, $"tick {tick}: it looks past him.");
            Assert.Equal(Vector3.Zero, Flat(ghoul.Velocity));
            Assert.True(FlatDistance(ghoul.Position, place) < 0.001f, $"tick {tick}: it walks.");
        }
    }

    [Theory]
    [InlineData(12, 3f)]
    [InlineData(12, 3.5f)]
    [InlineData(12, 4.5f)]
    [InlineData(14, 4f)]
    [InlineData(14, 4.5f)]
    [InlineData(14, 5f)]
    [InlineData(14, 5.5f)]
    public void Even_many_more_would_rise_clear_of_each_other(int most, float toPlayer)
    {
        // Three always have room in the ring. With so many it is the rule that keeps them apart, not the angle between them:
        // side by side in front of the player, where only the inner rings are left, two of them have no room.
        var many = OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonMax = most } };
        for (var seed = 1; seed <= 6; seed++)
        {
            var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -toPlayer), seed, many);
            Assert.InRange(ghouls.Count, 4, most);
            AssertRule(world, ghouls);
            var gaps = ghouls.SelectMany(one => ghouls.Where(other => other != one).Select(other => FlatDistance(one.Position, other.Position)));
            Assert.True(gaps.Min() >= (2f * BodySizes.Ghoul.Radius) + 0.499f, $"seed {seed}: only {gaps.Min():0.00} m from one to the next.");
        }
    }
}
