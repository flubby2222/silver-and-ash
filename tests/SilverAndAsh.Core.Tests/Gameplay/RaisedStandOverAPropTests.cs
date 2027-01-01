using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.RaisedStandPlay;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1780: whoever jumps from the floor onto or over a prop gets away as often as before the rule. A jump past its edge
/// lifts the feet onto the prop while the player flies on upwards - that is no standing.
/// </summary>
public class RaisedStandOverAPropTests
{
    /// <summary>Nobody dies, and the ghoul strikes in its own rhythm.</summary>
    private static readonly Balance Steady = Tough with { AttackTurns = Tough.AttackTurns with { BehindDelay = 0f } };

    /// <summary>Gorm stands and uses hammer and chain swing in turn.</summary>
    private static readonly Balance Hammering = Tough with
    {
        Gorm = Tough.Gorm with { NearRange = 30f, FarRange = 31f, StopDistance = 30f, SwingReach = 0.1f },
    };

    /// <summary>The warden stands and only sends out its ring.</summary>
    private static readonly Balance Ringing = Tough with
    {
        CryptWarden = Tough.CryptWarden with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f, SummonMax = 0 },
    };

    public static TheoryData<string> Props => new(PropLibrary.Bucket.Name, PropLibrary.Barrel.Name, PropLibrary.Chair.Name);

    private static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // ---- The three attacks ------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Props))]
    public void Jumping_onto_or_over_a_prop_dodges_a_ghoul_as_before(string name) => AssertDodgesAsBefore(
        Kind(name), Steady, level => level.WithEnemies([(5, 4)], []),
        world => world.Events.Any(e => e is GhoulStruck), world => world.Events.Any(e => e is GhoulStruck { Hit: true }));

    [Theory]
    [MemberData(nameof(Props))]
    public void Jumping_onto_or_over_a_prop_dodges_the_shock_wave_as_before(string name) => AssertDodgesAsBefore(
        Kind(name), Hammering, level => level.WithEnemies([], [], [(4, 7)]),
        world => world.Events.Any(e => e is ShockwaveHit), world => world.Events.Any(e => e is ShockwaveHit));

    [Theory]
    [MemberData(nameof(Props))]
    public void Jumping_onto_or_over_a_prop_dodges_the_light_ring_as_before(string name) => AssertDodgesAsBefore(
        Kind(name), Ringing, level => level.WithEnemies([], [], [], [(4, 5)]),
        world => world.Events.Any(e => e is CryptWardenRingReleased), world => world.Events.Any(e => e is CryptWardenRingReleased { PlayersHit: > 0 }));

    // ---- The surface a player remembers -----------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Props))]
    public void A_prop_brushed_on_the_way_up_counts_only_once_the_player_lands_on_it(string name)
    {
        var (world, prop) = (World(Kind(name), 0.05f, Steady, level => level), Before(Kind(name), 0.05f));
        var (brushed, landed, surface) = (0, false, 0f);
        for (var tick = 0; tick < Second; tick++)
        {
            // Slower towards the middle, so the player comes down on the prop and not behind it.
            var way = Math.Clamp((prop.Centre.Y - world.Player.Position.Z) * 2.2f, -1f, 1f);
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, way), Jump = tick == 0 });
            var (player, rising) = (world.Player, world.Player.Velocity.Y > 0f);
            brushed += rising && player.IsGrounded ? 1 : 0;
            surface = !rising && player.IsGrounded ? player.Position.Y : surface;
            landed |= StandsOn(player, prop) && !rising;
            Assert.Equal(surface, player.LastStoodAt);
        }

        Assert.True(brushed > 0, "The feet never met the edge on the way up - the test proves nothing.");
        Assert.True(landed, "The player never came to stand on the prop.");
    }

    [Fact]
    public void A_dash_up_past_the_edge_of_a_prop_is_no_standing_either()
    {
        // Shortly after the take-off the dash goes up and forward, steep and flat, from near the chair and from farther away;
        // the chair is of stone here, as a wooden one may break under a dash.
        var stone = PropLibrary.Chair with { Breaks = false };
        var brushed = 0;
        foreach (var (degreesUp, gap, dashAt) in
            from degreesUp in new[] { 10f, 20f, 40f }
            from gap in Enumerable.Range(1, 12)
            from dashAt in new[] { 2, 5, 8 }
            select (degreesUp, gap * 0.1f, dashAt))
        {
            var (world, chair) = (World(stone, gap, Steady, level => level), Before(stone, gap));
            world.Player.View.ApplyMouse(new Vector2(0f, -degreesUp * MathF.PI / 180f), 1f);
            var (stood, surface) = (false, 0f);
            for (var tick = 0; tick < 2 * Second; tick++)
            {
                world.Tick(PlayerInput.None with { Move = new Vector2(0f, tick < 20 ? 1f : 0f), Jump = tick == 0, Dash = tick == dashAt });
                var (player, rising) = (world.Player, world.Player.Velocity.Y > 0f);
                stood |= player.IsGrounded && !rising;
                surface = player.IsGrounded && !rising ? player.Position.Y : surface;
                brushed += player.IsDashing && rising && !stood && StandsOn(player, chair) ? 1 : 0;
                Assert.Equal(surface, player.LastStoodAt);
            }

            Assert.True(stood && world.Player.IsGrounded, "The player must have come down in the end.");
        }

        Assert.True(brushed > 0, "No dash met the edge of the chair on the way up - the test proves nothing.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void On_stairs_every_step_under_the_feet_counts_walking_and_dodging(bool dodges)
    {
        // Steps of 0.25 m like in the rooms: going up, the player never rises by a speed of their own - each step is stood on.
        var hall = Hall();
        var start = hall.PlayerStartPosition;
        var steps = Enumerable.Range(0, 6).Select(i => new Prop(
            new PropKind("step", "none", PropBody.Box(2f, 0.3125f, (i + 1) * 0.25f), PropAlignment.Free, PropMaterial.Stone),
            start.X,
            start.Z + 1f + (i * 0.3125f)));
        var world = new GameWorld(hall.WithProps([.. steps]), balance: Steady);
        var highest = 0f;
        for (var tick = 0; tick < Second; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f), Dash = dodges && tick == 0 });
            if (world.Player.IsGrounded)
            {
                Assert.Equal(world.Player.Position.Y, world.Player.LastStoodAt);
                highest = MathF.Max(highest, world.Player.LastStoodAt);
            }
        }

        Assert.Equal(1.5f, highest, 3);
    }

    // ---- Setting up -------------------------------------------------------------------------------------------------

    // Every jump - far from the prop and near it, from a stand and a run, onto it and over it - with the rule and without it.
    // Until the player stands again, both must be hit or missed alike.
    private static void AssertDodgesAsBefore(
        PropKind kind, Balance balance, Func<Level, Level> enemies, Func<GameWorld, bool> lands, Func<GameWorld, bool> hits)
    {
        var brushedAndMissed = 0;
        foreach (var gap in new[] { 0.3f, 0.6f, 0.9f })
        {
            var prop = Before(kind, gap);
            var landsAt = TickOf(World(kind, gap, balance, enemies), lands);
            foreach (var (over, runUp) in new[] { (true, 0), (true, 12), (false, 0), (false, 12) })
            {
                for (var lead = 0; lead <= Math.Min(44, landsAt - runUp); lead += 2)
                {
                    RaisedStandFlight Fly(float reach) => RaisedStandFlight.Play(
                        World(kind, gap, balance with { RaisedStand = new RaisedStandBalance { Reach = reach } }, enemies), prop, landsAt, lead, runUp, over, hits);

                    var (with, without) = (Fly(balance.RaisedStand.Reach), Fly(0f));

                    Assert.True(
                        with.Hit == without.Hit || with.Stood,
                        $"{kind.Name}, {gap} m away, take-off {lead} ticks before, run-up {runUp}, over it {over}: hit {with.Hit}, before {without.Hit}.");
                    brushedAndMissed += with is { Grazed: true, Hit: false, Stood: false } ? 1 : 0;
                }
            }
        }

        Assert.True(brushedAndMissed > 0, "No jump that met the edge on the way up got away in the air - the test proves nothing.");
    }

    // The prop stands so many metres before the front of the player at the start.
    private static Prop Before(PropKind kind, float gap)
    {
        var start = Hall().PlayerStartPosition;
        return new Prop(kind, start.X, start.Z + new Prop(kind, 0f, 0f).Ground.Max.Y + BodySizes.Player.Radius + gap);
    }

    private static GameWorld World(PropKind kind, float gap, Balance balance, Func<Level, Level> enemies)
    {
        var world = new GameWorld(enemies(Hall().WithProps([Before(kind, gap)])), 1, balance);
        foreach (var ghoul in world.Ghouls)
        {
            ghoul.TakeDamage(1, []);
        }

        return world;
    }
}
