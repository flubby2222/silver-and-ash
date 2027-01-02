using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #513, Ash Nova: whom the ring reaches, what it does to them and who is credited - set off through
/// <see cref="GameWorld.Tick"/> with the values of <see cref="Balance.Default"/> (the enemies only stand still).
/// </summary>
public class AshNovaTests
{
    private static readonly AshNovaBalance Nova = Balance.Default.Skills.AshNova;
    private static readonly int PushTicks = SimulationClock.SecondsToTicks(Nova.KnockbackTime);
    private static readonly PlayerInput Use = PlayerInput.None with { UseSkill = true };

    private static readonly Balance Still = Balance.Default with
    {
        Ghoul = Balance.Default.Ghoul with { Speed = 0f },
        GhoulLeap = Balance.Default.GhoulLeap with { Chance = 0f },
    };

    private static Balance Variants(Balance balance) => balance with
    {
        Variants = new VariantsBalance { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
    };

    /// <summary>A world of <paramref name="map"/> (the player looks along +Z) whose player has learned Ash Nova.</summary>
    private static GameWorld World(string map, Balance? balance = null) => Learned(new GameWorld(LevelParser.Parse(map), 1, balance ?? Still));

    private static GameWorld Learned(GameWorld world)
    {
        while (world.Player.SkillPoints < 1)
        {
            world.Player.AddExperience(world.Player.ExperienceToNextLevel, []);
        }

        world.OpenAltar(world.Player);
        world.Tick(PlayerInput.None with { ChooseSkill = SkillKind.AshNova });
        Assert.Equal(SkillKind.AshNova, world.Player.Skill);
        return world;
    }

    private static List<GameEvent> SetOff(GameWorld world)
    {
        world.Tick(Use);
        var events = world.Events.ToList();
        Assert.Single(events.OfType<SkillUsed>());
        return events;
    }

    /// <summary>Puts the player so that the ghoul's surface is <paramref name="metres"/> off, flat, with their feet at <paramref name="height"/>.</summary>
    private static void StandOff(GameWorld world, Ghoul ghoul, float metres, float height = 0f) =>
        world.Player.TeleportTo(ghoul.Position with { Y = height, Z = ghoul.Position.Z - metres - ghoul.Body.Radius });

    [Theory]
    [InlineData(-0.05f, true)]
    [InlineData(0.05f, false)]
    public void The_ring_reaches_the_surface_of_a_body_within_its_radius(float beyond, bool reached)
    {
        var world = World("P\n.\n.\n.\nG\n.\n.");
        var ghoul = world.Ghouls[0];
        var health = ghoul.Health;
        StandOff(world, ghoul, Nova.Radius + beyond);

        var events = SetOff(world);

        Assert.Equal(reached ? health - Nova.Damage : health, ghoul.Health);
        Assert.Equal(reached, ghoul.Knockback!.IsActive);
        Assert.Equal(reached, events.OfType<TargetHitBy>().Any(hit => hit.TargetId == ghoul.Id));
    }

    [Fact]
    public void The_radius_counts_upwards_too()
    {
        var world = World("P\n.\n.\n.\nG\n.\n.");
        var ghoul = world.Ghouls[0];
        var health = ghoul.Health;

        // Flat well inside the radius, but so far above the crawling body that the straight way is longer than it.
        StandOff(world, ghoul, Nova.Radius - 0.2f, height: 1.5f);
        SetOff(world);

        Assert.Equal(health, ghoul.Health);
    }

    [Theory]
    [InlineData("P\n.\nG", true)]
    [InlineData("P\n#\nG", false)]
    public void Stone_between_stops_the_ring(string map, bool reached)
    {
        var world = World(map);
        var ghoul = world.Ghouls[0];
        var health = ghoul.Health;

        SetOff(world);

        Assert.Equal(reached ? health - Nova.Damage : health, ghoul.Health);
    }

    [Fact]
    public void Enemies_are_hurt_from_all_sides_and_hurled_away_from_the_player()
    {
        // Ghouls behind, beside and in front of the player, each with room to fly.
        var world = World(".....\n.....\n..G..\n.GPG.\n..G..\n.....\n.....");
        var before = world.Ghouls.Select(ghoul => ghoul.Position).ToList();
        var health = world.Ghouls[0].Health;

        var events = SetOff(world);
        RunTicks(world, PlayerInput.None, PushTicks);

        var push = Nova.Knockback * Balance.Default.Ghoul.KnockbackFactor;
        Assert.Equal(4, events.OfType<TargetHitBy>().Count(hit => hit.Weapon == Weapon.AshNova && hit.PlayerId == world.Player.Id));
        Assert.All(world.Ghouls.Select((ghoul, i) => (Ghoul: ghoul, Before: before[i])), pair =>
        {
            Assert.Equal(health - Nova.Damage, pair.Ghoul.Health);
            Assert.Equal(push, FlatDistance(pair.Ghoul.Position, pair.Before), 0.05f);
            Assert.Equal(
                FlatDistance(pair.Before, world.Player.Position) + push,
                FlatDistance(pair.Ghoul.Position, world.Player.Position), 0.05f);
        });
    }

    [Fact]
    public void A_heavy_enemy_takes_only_the_share_of_its_weight_of_the_push()
    {
        var world = World("P\nG\n.\n.\n.\n.", Variants(Still));
        var ghoul = world.Ghouls[0];
        Assert.True(ghoul.IsVariant);
        var before = ghoul.Position;

        SetOff(world);
        RunTicks(world, PlayerInput.None, PushTicks);

        var share = MathF.Min(ghoul.Knockback!.Factor, Balance.Default.Weight.HeavyKnockbackMax);
        Assert.Equal(Nova.Knockback * share, FlatDistance(ghoul.Position, before), 0.05f);
    }

    [Fact]
    public void Whom_only_a_counter_moves_is_hurt_and_stands_firm()
    {
        var level = LevelParser.Parse("P\n.\n.\n.").WithEnemies([], [], null, [(0, 1)]);
        var still = Still with { CryptWarden = Still.CryptWarden with { Speed = 0f } };
        var world = Learned(new GameWorld(level, 1, still));
        var warden = world.Enemies.OfType<CryptWarden>().Single();
        var (before, health) = (warden.Position, warden.Health);

        SetOff(world);

        Assert.True(warden.Health < health);
        Assert.False(warden.Knockback!.IsActive);
        Assert.Equal(before, warden.Position);
    }

    [Fact]
    public void Who_was_hit_by_the_same_ring_takes_no_damage_from_the_one_flying_into_them()
    {
        // The warden behind the ghoul stands firm, so the ghoul is hurled into him.
        var level = LevelParser.Parse("P\n.\n.\n.").WithEnemies([(0, 1)], [], null, [(0, 2)]);
        var still = Still with { CryptWarden = Still.CryptWarden with { Speed = 0f } };
        var world = Learned(new GameWorld(level, 1, still));
        var ghoul = world.Ghouls[0];
        var warden = world.Enemies.OfType<CryptWarden>().Single();
        var health = ghoul.Health;

        var events = SetOff(world);
        var wardenAfterTheRing = warden.Health;
        RunTicks(world, PlayerInput.None, PushTicks);

        Assert.Equal(2, events.OfType<TargetHitBy>().Count());
        Assert.True(
            FlatDistance(ghoul.Position, warden.Position) < ghoul.Body.Radius + warden.Body.Radius + 0.1f,
            "The ghoul never reached the warden - the test would prove nothing.");
        Assert.Equal(health - Nova.Damage, ghoul.Health);
        Assert.Equal(wardenAfterTheRing, warden.Health);
    }

    [Fact]
    public void The_kills_and_their_experience_go_to_the_player_who_set_it_off()
    {
        var frail = Still with { Ghoul = Still.Ghoul with { MaxHealth = Nova.Damage } };
        var world = World(".....\n.....\n..G..\n..P..\n..G..\n.....\n.....", frail);
        var player = world.Player;
        var (level, experience) = (player.Level, player.Experience);

        var events = SetOff(world);

        Assert.All(world.Ghouls, ghoul => Assert.True(ghoul.IsDead));
        var multi = Assert.Single(events.OfType<MultiKill>());
        Assert.Equal((player.Id, 2), (multi.PlayerId, multi.Kills));
        Assert.True(player.Level > level || player.Experience > experience);
        Assert.Equal(0, player.Combo.Hits);   // no hand struck
    }

    [Fact]
    public void A_counter_under_way_is_not_cut_short_by_the_push()
    {
        var waiting = Still with
        {
            Ghoul = Still.Ghoul with { MaxHealth = 1_000_000, AttackReach = 3f, WindUpTime = 5f },
            Counter = Still.Counter with { Window = 10f },
        };
        var world = World("P\nG\n.\n.\n.\n.", waiting);
        var ghoul = world.Ghouls[0];
        var before = ghoul.Position;
        PhotoStudio.Face(world.Player, ghoul.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f));
        RunTicks(world, PlayerInput.None with { Melee = true }, SimulationClock.SecondsToTicks(Balance.Default.Blade.ChargeTime) + 2);
        world.Tick(PlayerInput.None);
        Assert.Contains(world.Events, e => e is TargetHitBy);

        var events = SetOff(world);

        Assert.DoesNotContain(events, e => e is CounterLanded);   // the weapon is still on its way
        Assert.Null(ghoul.Knockback!.Hurl);
        Assert.Equal(before, ghoul.Position);
        var landed = false;
        for (var tick = 0; tick < SimulationClock.TicksPerSecond && !landed; tick++)
        {
            world.Tick(PlayerInput.None);
            landed = world.Events.Any(e => e is CounterLanded);
        }

        Assert.True(landed, "There was no counter - the test would prove nothing.");
    }
}
