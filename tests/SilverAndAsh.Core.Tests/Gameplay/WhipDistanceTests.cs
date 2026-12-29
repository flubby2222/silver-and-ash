using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The whip's damage by distance (issue #1044): less on a target right in front, more at the end of its reach - measured
/// from the eyes to the body's surface, like the reach itself. The other melee weapons do the same everywhere.
/// </summary>
public class WhipDistanceTests
{
    private static readonly MeleeBalance Whip = Balance.Default.Whip;

    /// <summary>Ghouls that survive every blow and neither see nor walk, so they stand where they were put.</summary>
    private static readonly Balance StillGhouls =
        Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000, SightRange = 0f } };

    // A long hall (cells of 2 m); the player stands at one end looking along +Z.
    private const string Hall = ".P.\n...\n...\n...\n...\n.G.";
    private const string HallWithTwo = ".P.\n...\n...\n...\n.G.\n.G.";

    // The rule of the issue, worked out here on its own: nearDamage at the eyes, farDamage at the end of the reach.
    private static float Share(float surface) => Whip.NearDamage + (Whip.FarDamage - Whip.NearDamage) * surface / Whip.Range;

    private static int Dealt(float surface, float charge = 1f) =>
        (int)MathF.Round(Whip.Damage * charge * Share(surface), MidpointRounding.AwayFromZero);

    private static List<GameEvent> Swing(GameWorld world, int ticks = 1)
    {
        var events = Run(world, PlayerInput.None with { Melee = true }, ticks);
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }

    private static GameWorld With(WeaponKind weapon, string map, Balance? balance = null)
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, balance ?? StillGhouls);
        world.Player.EquipMelee(weapon);
        return world;
    }

    // Straight ahead, the surface of the ghoul that many metres from the eyes.
    private static void PutAhead(GameWorld world, Ghoul ghoul, float surface)
    {
        var player = world.Player;
        var forward = Vector3.Normalize(player.View.Forward with { Y = 0f });
        var drop = player.EyePosition.Y - (player.Position.Y + BodySizes.Ghoul.Height);
        var flat = MathF.Sqrt(MathF.Pow(surface + BodySizes.Ghoul.Radius, 2) - drop * drop);
        ghoul.PlaceAt((player.EyePosition + forward * flat) with { Y = player.Position.Y });
    }

    private static int Lost(Ghoul ghoul) => StillGhouls.Ghoul.MaxHealth - ghoul.Health;

    [Fact]
    public void The_whip_does_less_up_close_and_more_far_away_than_its_value()
    {
        Assert.True(Whip.NearDamage < 1f, "Up close the whip must do less.");
        Assert.True(Whip.FarDamage > 1f, "At the end of its reach the whip must do more.");
    }

    [Theory]
    [InlineData(0.6f)]
    [InlineData(3f)]
    [InlineData(5.9f)]
    public void A_whip_blow_does_the_share_of_its_distance(float surface)
    {
        var world = With(WeaponKind.Whip, Hall);
        PutAhead(world, world.Ghouls[0], surface);

        Swing(world);

        Assert.Equal(Dealt(surface), Lost(world.Ghouls[0]));
    }

    [Fact]
    public void Near_middle_and_far_really_differ()
    {
        Assert.True(Dealt(0.6f) < Dealt(3f) && Dealt(3f) < Dealt(5.9f), $"{Dealt(0.6f)}, {Dealt(3f)}, {Dealt(5.9f)}");
        Assert.True(Dealt(0.6f) < Whip.Damage);
        Assert.True(Dealt(5.9f) > Whip.Damage);
    }

    [Theory]
    [InlineData(-0.3f, 0f)]   // the body reaches to the eyes: never less than nearDamage
    [InlineData(0f, 0f)]
    [InlineData(3f, 0.5f)]
    [InlineData(6f, 1f)]
    [InlineData(6.5f, 1f)]    // nothing is hit out there; the share still never goes above farDamage
    public void The_share_rises_evenly_from_the_eyes_to_the_end_of_the_reach(float surface, float way)
    {
        const float radius = 0.4f;
        var eye = new Vector3(3f, 1.6f, -2f);
        var body = new CylinderBody(new Vector3(3f, 1f, -2f + surface + radius), radius, 1f);

        var share = MeleeStrike.DistanceFactor(eye, body, Whip);

        Assert.Equal(Whip.NearDamage + (Whip.FarDamage - Whip.NearDamage) * way, share, 0.0001f);
    }

    [Fact]
    public void The_distance_counts_up_and_down_too_and_from_the_eye_that_swung()
    {
        // A small body 4 m below the eye and 3 m ahead of it: 5 m in all, less its radius.
        var body = new CylinderBody(new Vector3(0f, 0f, 3f), 0.2f, 0.5f);
        var above = new Vector3(0f, 4.5f, 0f);

        Assert.Equal(Share(4.8f), MeleeStrike.DistanceFactor(above, body, Whip), 0.0001f);

        // Another player, nearer: their own distance counts.
        Assert.Equal(Share(0.8f), MeleeStrike.DistanceFactor(new Vector3(0f, 0.5f, 2f), body, Whip), 0.0001f);
    }

    [Fact]
    public void Two_ghouls_in_one_swing_take_different_damage()
    {
        var world = With(WeaponKind.Whip, HallWithTwo);
        var (near, far) = (world.Ghouls[0], world.Ghouls[1]);
        PutAhead(world, near, 2f);
        PutAhead(world, far, 5f);

        Swing(world);

        Assert.Equal((Dealt(2f), Dealt(5f)), (Lost(near), Lost(far)));
        Assert.NotEqual(Lost(near), Lost(far));
    }

    [Fact]
    public void The_blow_after_the_pull_does_less()
    {
        var world = With(WeaponKind.Whip, Hall);
        var ghoul = world.Ghouls[0];
        PutAhead(world, ghoul, 5f);
        Swing(world);
        var first = Lost(ghoul);
        Run(world, PlayerInput.None, SimulationClock.SecondsToTicks(Whip.Cooldown));
        var flat = FlatDistance(ghoul.Position, world.Player.Position);
        var drop = world.Player.EyePosition.Y - (ghoul.Position.Y + BodySizes.Ghoul.Height);
        var surface = MathF.Sqrt(flat * flat + drop * drop) - BodySizes.Ghoul.Radius;

        Swing(world);

        Assert.Equal(Whip.PullTo, flat, 0.01f);
        Assert.Equal(Dealt(5f), first);
        Assert.Equal(Dealt(surface), Lost(ghoul) - first);
        Assert.True(Lost(ghoul) - first < first);
    }

    [Fact]
    public void Charge_and_boons_count_on_top_of_the_distance_and_round_once()
    {
        var world = With(WeaponKind.Whip, Hall);
        PutAhead(world, world.Ghouls[0], 5f);

        Swing(world, SimulationClock.SecondsToTicks(Whip.ChargeTime) + 2);

        Assert.Equal(Dealt(5f, Whip.ChargeMaxMultiplier), Lost(world.Ghouls[0]));
        var boosted = world.DamageRules.Calculate(
            new Hit(Weapon.Whip, HitZone.Body, Whip.Damage, DamageBoons: 2) { DistanceFactor = Share(5f) });
        var expected = Whip.Damage * (1f + 2 * Balance.Default.Boons.Damage) * Share(5f);
        Assert.Equal((int)MathF.Round(expected, MidpointRounding.AwayFromZero), boosted.Amount);
        Assert.False(boosted.IsCritical);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void Every_other_melee_weapon_does_the_same_at_every_distance(WeaponKind weapon)
    {
        var values = Balance.Default.Melee(weapon);
        foreach (var surface in new[] { 0.6f, values.Range - 0.1f })
        {
            var world = With(weapon, Hall);
            PutAhead(world, world.Ghouls[0], surface);

            Swing(world);

            Assert.Equal(values.Damage, Lost(world.Ghouls[0]));
        }
    }

    [Fact]
    public void Both_shares_come_from_the_balancing_file()
    {
        var result = BalanceFile.Parse("""{ "whip": { "nearDamage": 0.5, "farDamage": 2 } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal((0.5f, 2f), (result.Balance.Whip.NearDamage, result.Balance.Whip.FarDamage));
        var bad = BalanceFile.Parse("""{ "whip": { "nearDamage": 0, "farDamage": -1 } }""");
        Assert.Equal(Balance.Default.Whip, bad.Balance.Whip);
        Assert.Contains(bad.Warnings, w => w.Contains("whip.nearDamage"));
        Assert.Contains(bad.Warnings, w => w.Contains("whip.farDamage"));
    }
}
