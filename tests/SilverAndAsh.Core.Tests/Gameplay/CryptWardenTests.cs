using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crypt warden (issue #335): hardly any damage from the front, one wide blow with a wind-up of fixed length,
/// a consumable at most as loot. Everything runs tick by tick with the real flow of <see cref="GameWorld"/>.
/// </summary>
public class CryptWardenTests
{
    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.WindUpTime);
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private const int PlayerRow = 4;

    // A hall 7 cells wide and 14 deep: the player in the middle column (row 4, looking along +Z), room behind it.
    // The warden stands <paramref name="cellsAhead"/> cells in front of it.
    private static GameWorld Hall(int cellsAhead = 1, Balance? balance = null) =>
        new(
            LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == PlayerRow ? "...P..." : "......."))).WithEnemies([], [], null, [(3, PlayerRow + cellsAhead)]),
            balance: balance ?? Balance.Default);

    private static int ExpectedFrontDamage(int baseDamage) => Math.Max(1, (int)MathF.Round(baseDamage * Values.FrontDamageFactor, MidpointRounding.AwayFromZero));

    [Fact]
    public void A_blade_swing_from_the_front_does_a_tenth_of_the_damage_at_least_one_point()
    {
        var world = Hall();

        world.Tick(Melee);
        world.Tick(PlayerInput.None);

        var warden = world.CryptWardens[0];
        Assert.Equal(Values.MaxHealth - ExpectedFrontDamage(Balance.Default.Blade.Damage), warden.Health);
        Assert.True(Values.MaxHealth - warden.Health < Balance.Default.Blade.Damage);
    }

    [Fact]
    public void The_front_is_an_angle_range_from_the_balance()
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Balance.Default);

        Assert.Equal(Values.FrontDamageFactor, warden.DamageFactorFrom(new Vector3(0f, 0f, 5f)));
        Assert.Equal(Values.FrontDamageFactor, warden.DamageFactorFrom(Vector3.Transform(new Vector3(0f, 0f, 5f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, Rad(Values.FrontHalfAngle - 2f)))));
        Assert.Equal(1f, warden.DamageFactorFrom(Vector3.Transform(new Vector3(0f, 0f, 5f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, Rad(Values.FrontHalfAngle + 2f)))));
        Assert.Equal(1f, warden.DamageFactorFrom(new Vector3(5f, 0f, 0f)));
        Assert.Equal(1f, warden.DamageFactorFrom(new Vector3(-5f, 0f, 0f)));
        Assert.Equal(1f, warden.DamageFactorFrom(new Vector3(0f, 0f, -5f)));
    }

    [Fact]
    public void A_hit_from_the_back_goes_through_the_damage_rules_in_full()
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Balance.Default);
        var rules = DamageRules.Standard(Balance.Default);
        var hit = new Hit(Weapon.Blade, HitZone.Body, 40);

        var front = rules.Calculate(hit with { TargetGuard = warden.DamageFactorFrom(new Vector3(0f, 0f, 3f)) });
        var back = rules.Calculate(hit with { TargetGuard = warden.DamageFactorFrom(new Vector3(0f, 0f, -3f)) });

        Assert.Equal(ExpectedFrontDamage(40), front.Amount);
        Assert.Equal(40, back.Amount);
    }

    [Fact]
    public void The_wind_up_is_always_the_same_length_and_ends_in_the_blow()
    {
        foreach (var cellsAhead in new[] { 1, 2 })
        {
            var world = Hall(cellsAhead);
            int? windUpAt = null;
            int? struckAt = null;
            for (var tick = 1; tick <= 400 && struckAt is null; tick++)
            {
                world.Tick(PlayerInput.None);
                windUpAt ??= world.Events.Any(e => e is CryptWardenWindUp) ? tick : null;
                struckAt = world.Events.Any(e => e is CryptWardenStruck) ? tick : null;
            }

            Assert.NotNull(windUpAt);
            Assert.NotNull(struckAt);
            Assert.Equal(WindUpTicks, struckAt - windUpAt);
        }
    }

    [Fact]
    public void The_blow_hits_a_player_in_reach_for_its_damage()
    {
        var world = Hall();

        var events = Run(world, PlayerInput.None, WindUpTicks + 2);

        Assert.Contains(events, e => e is CryptWardenStruck { Hit: true });
        Assert.Equal(world.Player.MaxHealth - Values.SwingDamage, world.Player.Health);
    }

    [Fact]
    public void The_blow_misses_a_player_who_stepped_out_of_its_reach()
    {
        var world = Hall();
        var back = PlayerInput.None with { Move = new Vector2(0f, -1f) };
        var events = new List<GameEvent>();
        RunUntil(world, PlayerInput.None, 5, w => w.Events.Any(e => e is CryptWardenWindUp));
        var start = world.CryptWardens[0].Position;

        // The player walks back, away along the row, while it draws back.
        for (var tick = 0; tick < WindUpTicks + 1; tick++)
        {
            world.Tick(back);
            events.AddRange(world.Events);
        }

        Assert.True(FlatDistance(start, world.Player.Position) > Values.HitReach, "Far enough - else the test proves nothing.");
        Assert.Contains(events, e => e is CryptWardenStruck { Hit: false });
        Assert.Equal(world.Player.MaxHealth, world.Player.Health);
    }

    [Fact]
    public void The_blow_misses_a_player_outside_its_arc_even_inside_its_reach()
    {
        var narrow = Balance.Default with { CryptWarden = Values with { SwingHalfAngle = 30f } };
        var world = Hall(balance: narrow);
        var sideways = PlayerInput.None with { Move = new Vector2(1f, 0f) };
        RunUntil(world, PlayerInput.None, 5, w => w.Events.Any(e => e is CryptWardenWindUp));
        var warden = world.CryptWardens[0];
        var events = new List<GameEvent>();

        // Steps sideways until it is well outside the arc, then stands still: the rest of the wind-up runs out.
        float AngleToPlayer()
        {
            var toPlayer = Vector3.Normalize((world.Player.Position - warden.Position) with { Y = 0f });
            return MathF.Acos(Math.Clamp(Vector3.Dot(toPlayer, warden.Facing), -1f, 1f)) * 180f / MathF.PI;
        }

        while (!events.Any(e => e is CryptWardenStruck) && warden.State == CryptWardenState.WindingUp)
        {
            world.Tick(AngleToPlayer() < 40f ? sideways : PlayerInput.None);
            events.AddRange(world.Events);
        }

        var angle = AngleToPlayer();
        Assert.True(angle > 30f, $"Outside the arc ({angle} degrees) - else the test proves nothing.");
        Assert.True(FlatDistance(warden.Position, world.Player.Position) < Values.HitReach, "Inside the reach - else the arc proves nothing.");
        Assert.Contains(events, e => e is CryptWardenStruck { Hit: false });
        Assert.Equal(world.Player.MaxHealth, world.Player.Health);
    }

    [Fact]
    public void It_advances_slowly_towards_a_player_it_sees()
    {
        var world = Hall(cellsAhead: 6);
        var before = world.CryptWardens[0].Position;

        RunTicks(world, PlayerInput.None, SimulationClock.TicksPerSecond);

        var walked = FlatDistance(before, world.CryptWardens[0].Position);
        Assert.InRange(walked, Values.Speed * 0.5f, Values.Speed * 1.05f);
    }

    [Fact]
    public void A_killed_warden_leaves_a_consumable_and_never_silver_or_a_key()
    {
        var always = Balance.Default with { Drops = Balance.Default.Drops with { CryptWardenChance = 1f } };
        for (var seed = 0; seed < 12; seed++)
        {
            var world = Hall(cellsAhead: 6, balance: always);
            world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

            var events = Run(world, PlayerInput.None, 3);

            Assert.Single(world.Pickups);
            Assert.Contains(events, e => e is PickupDropped);
            Assert.Empty(world.Loot);
            Assert.DoesNotContain(events, e => e is KeyDropped);
        }
    }

    [Fact]
    public void A_killed_warden_leaves_nothing_if_the_chance_is_zero()
    {
        var never = Balance.Default with { Drops = Balance.Default.Drops with { CryptWardenChance = 0f } };
        var world = Hall(cellsAhead: 6, balance: never);
        world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

        RunTicks(world, PlayerInput.None, 3);

        Assert.Empty(world.Pickups);
        Assert.Empty(world.Loot);
    }

    [Fact]
    public void A_stun_breaks_off_the_wind_up()
    {
        var world = Hall();
        RunUntil(world, PlayerInput.None, 5, w => w.Events.Any(e => e is CryptWardenWindUp));
        var warden = world.CryptWardens[0];
        Assert.True(warden.IsAnnouncingBlow);

        warden.Status.Apply(StatusKind.Stun, 180, 0);
        var events = Run(world, PlayerInput.None, WindUpTicks + 2);

        Assert.DoesNotContain(events, e => e is CryptWardenStruck);
        Assert.Equal(world.Player.MaxHealth, world.Player.Health);
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
