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
    private static GameWorld Hall(int cellsAhead = 1, Balance? balance = null, int seed = 0) =>
        new(
            LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == PlayerRow ? "...P..." : "......."))).WithEnemies([], [], null, [(3, PlayerRow + cellsAhead)]),
            seed,
            balance ?? Balance.Default);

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
        // A wide hit reach: the player's sidestep takes it far from the warden, and the test is about the arc, not the reach (#1331 shortened the reach).
        var narrow = Balance.Default with { CryptWarden = Values with { SwingHalfAngle = 30f, HitReach = 6f } };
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
        Assert.True(FlatDistance(warden.Position, world.Player.Position) < narrow.CryptWarden.HitReach, "Inside the reach - else the arc proves nothing.");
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
    public void A_killed_warden_always_leaves_silver_and_blood_vials_in_their_ranges()
    {
        // Issue #1304: the strong elite always drops silver and vials; the key is a chance of its own (none here).
        var noKey = Balance.Default with { Keys = Balance.Default.Keys with { CryptWardenChance = 0f } };
        var silverSeen = new HashSet<int>();
        var vialCountsSeen = new HashSet<int>();
        for (var seed = 0; seed < 200; seed++)
        {
            var world = Hall(cellsAhead: 6, balance: noKey, seed: seed);
            world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

            var events = Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks);

            var silver = Assert.Single(world.Loot, loot => loot.Kind == LootKind.Silver);
            Assert.InRange(silver.Amount, Balance.Default.Silver.CryptWardenMin, Balance.Default.Silver.CryptWardenMax);
            Assert.InRange(world.Pickups.Count, Balance.Default.Drops.CryptWardenVialsMin, Balance.Default.Drops.CryptWardenVialsMax);
            Assert.All(world.Pickups, pickup => Assert.Equal(ConsumableKind.BloodVial, pickup.Kind));
            Assert.Equal(world.Pickups.Count, events.Count(e => e is PickupDropped));
            Assert.DoesNotContain(events, e => e is KeyDropped);
            silverSeen.Add(silver.Amount);
            vialCountsSeen.Add(world.Pickups.Count);
        }

        // Over many seeds both ends of both ranges come up (a fixed amount would hide a broken draw).
        Assert.Contains(Balance.Default.Silver.CryptWardenMin, silverSeen);
        Assert.Contains(Balance.Default.Silver.CryptWardenMax, silverSeen);
        Assert.Contains(Balance.Default.Drops.CryptWardenVialsMin, vialCountsSeen);
        Assert.Contains(Balance.Default.Drops.CryptWardenVialsMax, vialCountsSeen);
    }

    [Fact]
    public void A_range_of_blood_vials_is_drawn_from_its_lower_to_its_upper_end()
    {
        // The game's two ends are the same number (issue #1518), so the draw over a span is checked with values of its own.
        var span = Balance.Default with { Drops = Balance.Default.Drops with { CryptWardenVialsMin = 2, CryptWardenVialsMax = 4 } };
        var vialCountsSeen = new HashSet<int>();
        for (var seed = 0; seed < 200; seed++)
        {
            var world = Hall(cellsAhead: 6, balance: span, seed: seed);
            world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

            Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks);

            vialCountsSeen.Add(world.Pickups.Count);
        }

        Assert.Equal([2, 3, 4], vialCountsSeen.Order());
    }

    [Fact]
    public void A_killed_warden_leaves_no_key_if_the_key_chance_is_zero()
    {
        var never = Balance.Default with { Keys = Balance.Default.Keys with { CryptWardenChance = 0f } };
        for (var seed = 0; seed < 30; seed++)
        {
            var world = Hall(cellsAhead: 6, balance: never, seed: seed);
            world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

            var events = Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks);

            Assert.DoesNotContain(events, e => e is KeyDropped);
        }
    }

    [Fact]
    public void A_killed_warden_always_leaves_a_key_if_the_key_chance_is_one()
    {
        var always = Balance.Default with { Keys = Balance.Default.Keys with { CryptWardenChance = 1f } };
        for (var seed = 0; seed < 30; seed++)
        {
            var world = Hall(cellsAhead: 6, balance: always, seed: seed);
            world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

            var events = Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks);

            Assert.Single(events.OfType<KeyDropped>());
        }
    }

    [Fact]
    public void A_killed_warden_leaves_a_key_by_its_chance_over_many_seeds()
    {
        var chance = Balance.Default.Keys.CryptWardenChance;
        var seeds = 600;
        var keys = 0;
        for (var seed = 0; seed < seeds; seed++)
        {
            var world = Hall(cellsAhead: 6, seed: seed);
            world.CryptWardens[0].TakeDamage(Values.MaxHealth, []);

            keys += Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks).Count(e => e is KeyDropped);
        }

        Assert.InRange(keys / (float)seeds, chance - 0.07f, chance + 0.07f);
    }

    // The stun of the real flow: what the world gives an enemy (not a number of its own).
    private static readonly int StunTicks = Stun.DurationTicks(Balance.Default.StatusEffects.Stun);

    private static readonly int RecoverTicks = SimulationClock.SecondsToTicks(Values.RecoverTime);

    [Fact]
    public void A_stun_breaks_off_the_wind_up_and_the_blow_starts_over_afterwards()
    {
        var world = Hall();
        RunUntil(world, PlayerInput.None, 5, w => w.Events.Any(e => e is CryptWardenWindUp));
        var warden = world.CryptWardens[0];
        Assert.True(warden.IsAnnouncingBlow);

        world.ApplyStatus(warden, StatusKind.Stun, world.Player);
        world.Tick(PlayerInput.None);
        Assert.False(warden.IsAnnouncingBlow, "The wind-up is broken off at once.");

        // Through the whole stun: no blow while it lasts.
        var during = Run(world, PlayerInput.None, StunTicks + 5, until: () => !warden.Status.Has(StatusKind.Stun));
        Assert.DoesNotContain(during, e => e is CryptWardenStruck);
        Assert.False(warden.Status.Has(StatusKind.Stun));

        // After it: a new wind-up of the full length, then the blow - not the rest of the old one.
        var windUpAt = 0;
        var struckAt = 0;
        for (var tick = 1; tick <= WindUpTicks + 10 && struckAt == 0; tick++)
        {
            world.Tick(PlayerInput.None);
            windUpAt = windUpAt == 0 && world.Events.Any(e => e is CryptWardenWindUp) ? tick : windUpAt;
            struckAt = world.Events.Any(e => e is CryptWardenStruck) ? tick : 0;
        }

        Assert.True(windUpAt > 0, "A fresh wind-up comes after the stun.");
        Assert.True(struckAt > 0);
        Assert.Equal(WindUpTicks, struckAt - windUpAt);
    }

    [Fact]
    public void After_its_blow_it_rests_for_the_recovery_time_and_then_draws_back_again()
    {
        var sturdy = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 100_000 } };
        var world = Hall(balance: sturdy);
        var windUps = new List<int>();
        var blows = new List<int>();
        for (var tick = 1; tick <= 3 * (WindUpTicks + RecoverTicks) && blows.Count < 2; tick++)
        {
            world.Tick(PlayerInput.None);
            if (world.Events.Any(e => e is CryptWardenWindUp))
            {
                windUps.Add(tick);
            }

            if (world.Events.Any(e => e is CryptWardenStruck))
            {
                blows.Add(tick);
            }
        }

        Assert.Equal(2, blows.Count);
        Assert.Equal(2, windUps.Count);
        Assert.Equal(WindUpTicks, blows[1] - windUps[1]);
        Assert.Equal(RecoverTicks + 1, windUps[1] - blows[0]);
    }

    // Where an attacker stands, measured from the warden's facing: the world turns the position into the guard (issue #335).
    private static int HealthLostToBladeFrom(float degreesFromFront)
    {
        var world = Hall();
        var warden = world.CryptWardens[0];
        world.ApplyStatus(warden, StatusKind.Stun, world.Player);   // it stays put and faces where it faced
        var distance = FlatDistance(warden.Position, world.Player.Position);
        var direction = Vector3.Transform(warden.Facing, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Rad(degreesFromFront)));
        world.Player.TeleportTo(warden.Position + (direction * distance));
        FacePlayerTowards(world.Player, -direction);

        // At his belt, not level: from behind a level look goes into the wound on his back, which is worth more (issue #1802).
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, Rad(30f) / ControlSettings.MouseSensitivity) });
        Assert.True(world.Player.View.PitchRadians < Rad(-20f), "The player looks down at him.");

        world.Tick(Melee);
        world.Tick(PlayerInput.None);
        return Values.MaxHealth - warden.Health;
    }

    private static void FacePlayerTowards(Player player, Vector3 direction)
    {
        // One pixel turns the view by a fixed angle: measure it, then turn by exactly what is missing.
        var before = player.View.YawRadians;
        player.Look(PlayerInput.None with { Look = new Vector2(1f, 0f) });
        var perPixel = player.View.YawRadians - before;
        var wanted = MathF.Atan2(direction.X, direction.Z);
        var missing = MathF.IEEERemainder(wanted - player.View.YawRadians, MathF.Tau);
        player.Look(PlayerInput.None with { Look = new Vector2(missing / perPixel, 0f) });
        Assert.True(Vector3.Dot(player.View.FlatForward, direction) > 0.999f, "The player looks at the warden.");
    }

    [Theory]
    [InlineData(90f)]
    [InlineData(-90f)]
    [InlineData(180f)]
    public void A_blade_hit_from_the_side_or_the_back_does_full_damage_in_the_world(float degreesFromFront)
    {
        Assert.Equal(Balance.Default.Blade.Damage, HealthLostToBladeFrom(degreesFromFront));
    }

    [Fact]
    public void A_blade_hit_from_the_front_in_the_same_setup_does_the_guarded_damage()
    {
        Assert.Equal(ExpectedFrontDamage(Balance.Default.Blade.Damage), HealthLostToBladeFrom(0f));
    }

    [Fact]
    public void The_cleansing_flame_burns_the_warden_from_the_front_in_full()
    {
        // A flame's pulse comes from everywhere: no front to guard against it (the player stands in front of it here).
        var tough = Balance.Default with { CryptWarden = Values with { MaxHealth = 100_000 } };
        var world = Hall(balance: tough);
        var warden = world.CryptWardens[0];
        var flame = Balance.Default.StatusEffects.CleansingFlame;
        var flameTicks = CleansingFlame.DurationTicks(flame);
        var expected = Enumerable.Range(1, flameTicks).Sum(tick => CleansingFlame.DamageOnTick(tick, flame));
        Assert.True(expected > flameTicks / CleansingFlame.PulseTicks(flame), "More than a point a pulse - else the guard would not show.");
        world.ApplyStatus(warden, StatusKind.CleansingFlame, world.Player);

        RunTicks(world, PlayerInput.None, 2 * flameTicks);

        Assert.Equal(expected, 100_000 - warden.Health);
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
