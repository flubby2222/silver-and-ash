using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #884: <c>--give rifle:stun</c> hands out a weapon with its status effect, so it does not have to be found with
/// luck first. The tests read the option the way the game does (<see cref="LaunchOptions.Parse"/>, then
/// <see cref="GiveOptions.GiveTo"/>) and fire the weapon tick by tick.
/// </summary>
public class GiveWithEffectTests
{
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    // From 16 m away, as in the other tests of weapon effects: the ray runs almost flat over the ghoul.
    private const string LongCorridor = "P\n.\n.\n.\n.\n.\n.\n.\nG";

    /// <summary>A hit always sets the effect off; the ghoul stands still and survives every shot.</summary>
    private static Balance Always() => Balance.Default with
    {
        StatusEffects = Balance.Default.StatusEffects with
        {
            WeaponHitChance = new WeaponHitChanceBalance { Worn = 1f, Forged = 1f, Royal = 1f, Vampiric = 1f },
        },
        Ghoul = Balance.Default.Ghoul with { Speed = 0f, MaxHealth = 100_000 },
    };

    /// <summary>The weapons a run does not start with: those that can carry an effect.</summary>
    public static TheoryData<WeaponKind> Carriers() =>
        new(Enum.GetValues<WeaponKind>().Where(kind => kind is not (WeaponKind.SilverBlade or WeaponKind.Pistol)));

    /// <summary>Every effect a found weapon can carry, but Leech (it heals the shooter and sits on no enemy).</summary>
    public static TheoryData<StatusKind> EffectsOnTheEnemy() =>
        new(WeaponEffects.Choosable.Where(effect => !WeaponEffects.ActsOnTheAttacker(effect)));

    private static GameWorld Given(string value, string map = "P\n.", Balance? balance = null, int seed = 1) =>
        Given([value], map, balance, seed);

    private static GameWorld Given(string first, string second) => Given([first, second], "P\n.", null, 1);

    private static GameWorld Given(string[] values, string map, Balance? balance, int seed)
    {
        var options = LaunchOptions.Parse(values.SelectMany(value => new[] { "--give", value }).ToList());
        return GiveOptions.GiveTo(new GameWorld(LevelParser.Parse(map), seed, balance ?? Balance.Default), options.Give!, options.GiveEffects);
    }

    [Theory]
    [MemberData(nameof(Carriers))]
    public void Every_weapon_that_can_carry_an_effect_is_given_with_every_effect_in_any_case(WeaponKind weapon)
    {
        foreach (var effect in WeaponEffects.Choosable)
        {
            foreach (var text in new[] { $"{weapon}:{effect}", $"{weapon}:{effect}".ToLowerInvariant(), $"{weapon}:{effect}".ToUpperInvariant() })
            {
                var world = Given(text);

                Assert.Equal(effect, world.WeaponEffects.Of(weapon));
            }
        }
    }

    [Fact]
    public void The_short_names_the_game_shows_work_too()
    {
        Assert.Equal(StatusKind.CleansingFlame, Given("rifle:flame").WeaponEffects.Of(WeaponKind.Rifle));
        Assert.Equal(StatusKind.GraveChill, Given("rifle:Chill").WeaponEffects.Of(WeaponKind.Rifle));
    }

    [Fact]
    public void A_given_weapon_with_an_effect_is_in_the_hands_like_one_without()
    {
        var world = Given("rifle:stun");

        Assert.Contains(world.Player.RangedSlots, slot => slot?.Kind == WeaponKind.Rifle);
        Assert.Equal(StatusKind.Stun, world.WeaponEffects.Of(WeaponKind.Rifle));
        Assert.Null(world.WeaponEffects.Of(WeaponKind.Club));
    }

    [Fact]
    public void Without_an_effect_the_option_reads_and_works_as_before()
    {
        var options = LaunchOptions.Parse(["--give", "rifle", "--give", "leech"]);

        Assert.Equal([Equipment.Of(WeaponKind.Rifle), Equipment.Of(ItemKind.Leech)], options.Give);
        Assert.Null(options.GiveEffects);
        Assert.Null(Given("rifle").WeaponEffects.Of(WeaponKind.Rifle));
    }

    [Fact]
    public void Several_weapons_each_carry_their_own_effect_and_the_last_one_for_a_weapon_wins()
    {
        var options = LaunchOptions.Parse(["--give", "rifle:stun", "--give", "club:leech", "--give", "rifle:marked"]);
        var world = GiveOptions.GiveTo(new GameWorld(LevelParser.Parse("P\n.")), options.Give!, options.GiveEffects);

        Assert.Equal(StatusKind.Marked, world.WeaponEffects.Of(WeaponKind.Rifle));
        Assert.Equal(StatusKind.Leech, world.WeaponEffects.Of(WeaponKind.Club));
    }

    [Fact]
    public void A_given_weapon_found_again_shifts_no_later_find_whatever_effect_it_was_given_with()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var plain = Given("club", seed: seed);
            var withEffect = Given("club:stun", seed: seed);
            var order = Enum.GetValues<WeaponKind>().Where(plain.WeaponEffects.CanCarry).ToList();

            // The club lies in a chest again (as the game rolls it: club first), then every other weapon is found.
            _ = plain.WeaponEffects.RollFind(WeaponKind.Club);
            var kept = withEffect.WeaponEffects.RollFind(WeaponKind.Club);
            var later = order.Where(kind => kind != WeaponKind.Club).ToList();

            Assert.Equal(StatusKind.Stun, kept);
            Assert.Equal(later.Select(plain.WeaponEffects.RollFind), later.Select(withEffect.WeaponEffects.RollFind));
        }
    }

    [Fact]
    public void A_weapon_given_twice_has_the_last_effect_or_none_when_the_last_has_none()
    {
        Assert.Equal(StatusKind.Marked, Given("rifle:stun", "rifle:marked").WeaponEffects.Of(WeaponKind.Rifle));
        Assert.Null(Given("rifle:stun", "rifle").WeaponEffects.Of(WeaponKind.Rifle));
        Assert.Equal(StatusKind.Stun, Given("rifle", "rifle:stun").WeaponEffects.Of(WeaponKind.Rifle));
    }

    [Theory]
    [InlineData("rifle:stunned", "stunned")]
    [InlineData("rifle:", "")]
    [InlineData("rifle:stun:marked", "stun:marked")]
    public void An_unknown_effect_is_rejected_with_the_known_ones(string value, string effect)
    {
        var error = Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(["--give", value]));

        Assert.Equal($"Unknown effect '{effect}' in '--give {value}'. Known: {GiveOptions.KnownEffects}.", error.Message);
        Assert.Equal("marked, cleansingflame, flame, gravechill, chill, stun, leech", GiveOptions.KnownEffects);
    }

    [Theory]
    [InlineData("leech:stun", "leech")]
    [InlineData("ashenheart:marked", "ashenheart")]
    [InlineData("pistol:stun", "pistol")]
    [InlineData("silverblade:marked", "silverblade")]
    public void An_effect_on_an_item_or_a_starting_weapon_is_rejected_with_the_weapons_that_can_carry_one(string value, string name)
    {
        var error = Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(["--give", value]));

        Assert.Equal($"'{name}' cannot carry an effect in '--give {value}'. Weapons that can: {GiveOptions.KnownCarriers}.", error.Message);
        Assert.Equal("club, rifle, blunderbuss, huntersaxe, whip, stakecrossbow, throwingknives", GiveOptions.KnownCarriers);
    }

    [Fact]
    public void An_unknown_weapon_before_the_colon_is_rejected_as_before()
    {
        var error = Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(["--give", "sword:stun"]));

        Assert.Equal($"Unknown weapon 'sword'. Known: {GiveOptions.Known}.", error.Message);
    }

    [Fact]
    public void The_world_refuses_an_effect_on_a_starting_weapon_too()
    {
        var world = new GameWorld(LevelParser.Parse("P\n."));

        Assert.Throws<ArgumentException>(() => world.WeaponEffects.Give(WeaponKind.Pistol, StatusKind.Stun));
    }

    [Theory]
    [MemberData(nameof(EffectsOnTheEnemy))]
    public void A_hit_of_a_given_rifle_sets_its_effect_off_on_the_ghoul(StatusKind effect)
    {
        var world = Given($"rifle:{effect}", LongCorridor, Always());
        Draw(world, WeaponKind.Rifle);
        var ghoul = world.Ghouls[0];

        ShootAtTheBody(world);

        Assert.Equal([new StatusApplied(ghoul.Id, effect, world.Player.Id)], world.Events.OfType<StatusApplied>());
    }

    [Fact]
    public void A_stun_of_a_given_rifle_really_stops_the_ghoul()
    {
        var world = Given("rifle:stun", LongCorridor, Always());
        Draw(world, WeaponKind.Rifle);
        var ghoul = world.Ghouls[0];

        ShootAtTheBody(world);

        Assert.True(Stun.Holds(ghoul.Status));
    }

    [Fact]
    public void A_swing_of_a_given_club_sets_its_effect_off_too()
    {
        var world = Given("club:stun", "P\nG", Always());
        var ghoul = world.Ghouls[0];
        Face(world.Player, ghoul.Position + new Vector3(0f, BodySizes.Ghoul.TorsoHeight, 0f));

        world.Tick(PlayerInput.None with { Melee = true });
        var events = world.Events.ToList();
        events.AddRange(Run(world, PlayerInput.None, SimulationClock.TicksPerSecond, () => world.Events.Any(e => e is GhoulHit)));

        Assert.Contains(events, e => e is GhoulHit);
        Assert.Equal([new StatusApplied(ghoul.Id, StatusKind.Stun, world.Player.Id)], events.OfType<StatusApplied>());
    }

    /// <summary>Takes the given <paramref name="weapon"/> into the hand with the number key and waits until the draw is over.</summary>
    private static void Draw(GameWorld world, WeaponKind weapon)
    {
        world.Tick(PlayerInput.None with { SelectSlot = world.Player.RangedSlots.ToList().FindIndex(slot => slot?.Kind == weapon) });
        Run(world, PlayerInput.None, SimulationClock.TicksPerSecond);
        Assert.Equal(weapon, world.Player.Ranged.Kind);
    }

    private static void Face(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    /// <summary>Aims at the ghoul's shoulder (straight at the torso the ray meets the head first) and fires the weapon in hand.</summary>
    private static void ShootAtTheBody(GameWorld world)
    {
        var ghoul = world.Ghouls[0];
        Face(world.Player, ghoul.Position + ghoul.Facing * BodySizes.Ghoul.TorsoForward
            + new Vector3(0f, BodySizes.Ghoul.TorsoHeight - 0.1f, 0f)
            + new Vector3(ghoul.Facing.Z, 0f, -ghoul.Facing.X) * (BodySizes.Ghoul.TorsoRadius - 0.1f));
        world.Tick(Shoot);
    }
}
