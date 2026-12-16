using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Gaps that mutation testing of Player.cs found (issue #1163): the argument checks, the world's hands on the player
/// (hold, place, teleport) and the places that events carry. Each test names the mutant it was written to kill.
/// </summary>
public class PlayerMutationGapTests
{
    private static Player NewPlayer(Balance? balance = null) => new(LevelParser.Parse("P"), new Random(0), balance: balance);

    private static string Corridor() => string.Join('\n', Enumerable.Repeat(".", 120).Prepend("P"));

    // --- construction ---

    [Fact]
    public void A_player_needs_a_level()
    {
        Assert.Throws<ArgumentNullException>(() => new Player(null!, new Random(0)));
    }

    [Fact]
    public void A_player_needs_a_random_generator()
    {
        Assert.Throws<ArgumentNullException>(() => new Player(LevelParser.Parse("P"), null!));
    }

    [Fact]
    public void Bodies_the_world_gives_stop_the_player_and_without_them_nothing_does()
    {
        var level = LevelParser.Parse(Corridor());
        var forward = new Player(level, new Random(0)).View.FlatForward;
        var start = level.PlayerStartPosition;
        var blocker = new CylinderBody(start + (forward * 3f), 0.5f, 2f);

        var blocked = new Player(level, new Random(0), () => [blocker]);
        var free = new Player(level, new Random(0));
        RunTicks(blocked, Forward, 120);
        RunTicks(free, Forward, 120);

        Assert.True(FlatDistance(start, blocked.Position) < 3f);
        Assert.True(FlatDistance(start, free.Position) > 3f);
    }

    // --- the world's hands on the player ---

    [Fact]
    public void Placing_a_player_puts_the_picture_there_too_and_stops_them()
    {
        var player = RunningPlayer();
        var feet = player.Position + new Vector3(0f, 0f, 5f);

        player.PlaceAt(feet);

        Assert.Equal(feet, player.Position);
        Assert.Equal(feet, player.PreviousPosition);
        Assert.Equal(Vector3.Zero, player.Velocity);
    }

    [Fact]
    public void A_teleport_ends_a_dodge_and_puts_the_picture_there_too()
    {
        var player = RunningPlayer();
        player.Tick(ForwardDash);
        Assert.True(player.IsDodging);
        var feet = player.Position + new Vector3(0f, 0f, 3f);

        player.TeleportTo(feet);

        Assert.False(player.IsDodging);
        Assert.Equal(feet, player.Position);
        Assert.Equal(feet, player.PreviousPosition);
        Assert.Equal(Vector3.Zero, player.Velocity);
    }

    [Theory]
    [InlineData(-0.5f, 0f)]
    [InlineData(-0.5f, 0.4f)]
    [InlineData(0.5f, 0.4f)]
    [InlineData(0.5f, -0.3f)]
    public void Holding_takes_only_the_speed_against_the_push(float alongX, float alongZ)
    {
        var player = RunningPlayer();
        var velocity = player.Velocity;
        var feet = player.Position + new Vector3(alongX, 0f, alongZ);
        var push = new Vector3(feet.X - player.Position.X, 0f, feet.Z - player.Position.Z);
        var against = Vector3.Dot(velocity, push);
        var expected = against < 0f ? velocity - (push * (against / push.LengthSquared())) : velocity;

        player.HoldAt(feet);

        Assert.Equal(feet.X, player.Position.X);
        Assert.Equal(feet.Z, player.Position.Z);
        Assert.Equal(expected.X, player.Velocity.X, 1e-4f);
        Assert.Equal(expected.Y, player.Velocity.Y, 1e-4f);
        Assert.Equal(expected.Z, player.Velocity.Z, 1e-4f);
    }

    [Fact]
    public void Holding_in_place_leaves_the_speed_alone()
    {
        var player = RunningPlayer();
        var velocity = player.Velocity;

        player.HoldAt(player.Position);

        Assert.Equal(velocity, player.Velocity);
    }

    [Fact]
    public void A_push_that_goes_with_the_speed_does_not_slow_the_player()
    {
        var player = RunningPlayer();
        var velocity = player.Velocity;
        var along = Vector3.Normalize(new Vector3(velocity.X, 0f, velocity.Z));

        player.HoldAt(player.Position + (along * 0.5f));

        Assert.Equal(velocity, player.Velocity);
    }

    // --- looking ---

    [Fact]
    public void The_sensitivity_of_the_settings_turns_the_view_faster()
    {
        var slow = NewPlayer();
        var fast = NewPlayer();
        var input = PlayerInput.None with { Look = new Vector2(10f, 0f) };

        slow.Look(input, 1f);
        fast.Look(input, 2f);

        Assert.Equal(2f * slow.View.YawRadians, fast.View.YawRadians, 1e-5f);
    }

    // --- silver and keys ---

    [Fact]
    public void Silver_and_keys_add_up()
    {
        var player = NewPlayer();

        player.AddSilver(7);
        player.AddKeys(3);

        Assert.Equal(7, player.Silver);
        Assert.Equal(3, player.Keys);
    }

    [Fact]
    public void Using_a_key_uses_up_exactly_one()
    {
        var player = NewPlayer();
        player.AddKeys(2);

        player.UseKey();

        Assert.Equal(1, player.Keys);
    }

    [Fact]
    public void Using_the_last_key_leaves_none_and_using_one_more_is_refused()
    {
        var player = NewPlayer();
        player.AddKeys(1);
        player.UseKey();

        var refusal = Assert.Throws<InvalidOperationException>(player.UseKey);

        Assert.Equal(0, player.Keys);
        Assert.Equal("The player has no key to use.", refusal.Message);
    }

    [Fact]
    public void Consecrated_time_must_not_be_negative()
    {
        var player = NewPlayer();

        Assert.Throws<ArgumentOutOfRangeException>(() => player.Consecrate(-1f));
        Assert.False(player.IsConsecrated);
    }

    [Fact]
    public void Consecrated_time_must_not_be_negative_for_the_dead_either()
    {
        var player = DeadPlayer();

        Assert.Throws<ArgumentOutOfRangeException>(() => player.Consecrate(-1f));
    }

    // --- weapons ---

    [Fact]
    public void A_ranged_weapon_is_no_melee_weapon()
    {
        var refusal = Assert.Throws<ArgumentException>(() => NewPlayer().EquipMelee(WeaponKind.Pistol));

        Assert.Equal("kind", refusal.ParamName);
        Assert.StartsWith("Pistol is no melee weapon.", refusal.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(Player.RangedSlotCount)]
    public void A_ranged_place_outside_the_slots_is_refused(int slot)
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => NewPlayer().Equip(slot, WeaponKind.Pistol));

        Assert.Equal("slot", refusal.ParamName);
    }

    // --- the checks of the arguments ---

    private static Player DeadPlayer()
    {
        var player = NewPlayer();
        player.TakeDamage(player.MaxHealth, []);
        Assert.True(player.IsDead);
        return player;
    }

    [Fact]
    public void Experience_must_not_be_negative_and_needs_somewhere_to_report()
    {
        var player = NewPlayer();

        Assert.Throws<ArgumentOutOfRangeException>(() => player.AddExperience(-1, []));
        Assert.Throws<ArgumentNullException>(() => player.AddExperience(1, null!));
    }

    [Fact]
    public void Choosing_a_boon_needs_somewhere_to_report()
    {
        Assert.Throws<ArgumentNullException>(() => NewPlayer().Choose(Boon.Health, null!));
    }

    [Fact]
    public void Healing_must_not_be_negative_and_needs_somewhere_to_report()
    {
        var player = NewPlayer();

        Assert.Throws<ArgumentOutOfRangeException>(() => player.Heal(-1, []));
        Assert.Throws<ArgumentNullException>(() => player.Heal(1, null!));
    }

    [Fact]
    public void Leech_healing_of_the_dead_still_needs_somewhere_to_report()
    {
        var player = DeadPlayer();

        Assert.Throws<ArgumentNullException>(() => player.HealByLeech(10, new LeechBalance(), null!));
    }

    [Fact]
    public void Damage_must_not_be_negative_and_needs_somewhere_to_report()
    {
        var player = NewPlayer();

        Assert.Throws<ArgumentOutOfRangeException>(() => player.TakeDamage(-1, []));
        Assert.Throws<ArgumentNullException>(() => player.TakeDamage(1, null!));
        Assert.Equal(player.MaxHealth, player.Health);
    }

    // --- where the events happen ---

    private static List<GameEvent> Collect(Player player, PlayerInput input, int ticks)
    {
        var events = new List<GameEvent>();
        for (var i = 0; i < ticks; i++)
        {
            player.Tick(input);
            events.AddRange(player.Events);
        }

        return events;
    }

    [Fact]
    public void A_reload_tells_where_it_starts_and_where_it_finishes()
    {
        var player = NewPlayer();
        var ticks = SimulationClock.SecondsToTicks(Balance.Default.Pistol.ReloadTime) + 5;

        player.Tick(PlayerInput.None with { Shoot = true });
        var events = Collect(player, PlayerInput.None with { Reload = true }, 1);
        events.AddRange(Collect(player, PlayerInput.None, ticks));

        Assert.Equal(player.Position, Assert.Single(events.OfType<ReloadStarted>()).Place);
        Assert.Equal(player.Position, Assert.Single(events.OfType<ReloadFinished>()).Place);
    }

    [Fact]
    public void A_reload_put_away_tells_where_it_was_broken_off()
    {
        var player = NewPlayer();
        player.Equip(1, WeaponKind.Pistol);
        player.Tick(PlayerInput.None with { Shoot = true });
        player.Tick(PlayerInput.None with { Reload = true });

        var events = Collect(player, PlayerInput.None with { SelectSlot = 1 }, 1);

        Assert.Equal(player.Position, Assert.Single(events.OfType<ReloadCancelled>()).Place);
    }

    [Fact]
    public void A_shot_tells_where_the_eyes_were()
    {
        var player = NewPlayer();

        var events = Collect(player, PlayerInput.None with { Shoot = true }, 1);

        Assert.Equal(player.EyePosition, Assert.Single(events.OfType<ShotFired>()).Place);
    }

    [Fact]
    public void A_blade_charge_and_swing_tell_where_the_eyes_were()
    {
        var player = NewPlayer();

        var started = Collect(player, PlayerInput.None with { Melee = true }, 1);
        var swung = Collect(player, PlayerInput.None, 1);

        Assert.Equal(player.EyePosition, Assert.Single(started.OfType<MeleeChargeStarted>()).Place);
        Assert.Equal(player.EyePosition, Assert.Single(swung.OfType<MeleeSwung>()).Place);
    }

    [Fact]
    public void A_stalled_charge_tells_where_it_happens()
    {
        var player = RunningPlayer();
        Assert.True(player.Stamina.TryPayPart(player.Stamina.Amount));
        var melee = PlayerInput.None with { Melee = true };

        var events = Collect(player, melee, SimulationClock.SecondsToTicks(Balance.Default.Blade.ChargeTime) + 1);

        var stalled = Assert.Single(events.OfType<MeleeChargeStalled>());
        Assert.NotNull(stalled.Place);
    }

    [Fact]
    public void A_jump_a_dash_a_dodge_and_a_landing_tell_where_they_happen()
    {
        var player = RunningPlayer();

        var dodge = Collect(player, ForwardDash, 1);
        var events = new List<GameEvent>();
        RunUntilLanded(player);
        events.AddRange(Collect(player, ForwardJump, 1));
        events.AddRange(Collect(player, Forward, 12));
        events.AddRange(Collect(player, ForwardDash, 1));
        for (var i = 0; i < 400 && !events.OfType<PlayerLanded>().Any(); i++)
        {
            events.AddRange(Collect(player, Forward, 1));
        }

        Assert.NotNull(Assert.Single(dodge.OfType<PlayerDodged>()).Place);
        Assert.NotNull(events.OfType<PlayerJumped>().First().Place);
        Assert.NotNull(Assert.Single(events.OfType<PlayerDashed>()).Place);
        Assert.NotNull(events.OfType<PlayerLanded>().First().Place);
    }
}
