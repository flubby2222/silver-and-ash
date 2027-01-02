using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #514, the status effect of a skill: every hit of Ash Nova sets it off, without a roll, and the rules of the
/// effects stay as they are. Real ticks with the values of <see cref="Balance.Default"/> (the enemies only stand still).
/// How a player gets the effect: <see cref="AltarEffectTests"/>.
/// </summary>
public class SkillEffectTests
{
    private const string FourAround = ".....\n.....\n..G..\n.GPG.\n..G..\n.....\n.....";
    private const string OneAhead = "P\nG\n.\n.\n.\n.";

    private static readonly AshNovaBalance Nova = Balance.Default.Skills.AshNova;
    private static readonly int StunTicks = SimulationClock.SecondsToTicks(Balance.Default.StatusEffects.Stun.Seconds);

    private static readonly Balance Still = Balance.Default with
    {
        Ghoul = Balance.Default.Ghoul with { Speed = 0f },
        GhoulLeap = Balance.Default.GhoulLeap with { Chance = 0f },
    };

    /// <summary>Every ghoul dies of one ring.</summary>
    private static readonly Balance Frail = Still with { Ghoul = Still.Ghoul with { MaxHealth = Nova.Damage } };

    private static GameWorld World(string map, StatusKind? effect, Balance? balance = null) =>
        Armed(new GameWorld(LevelParser.Parse(map), 1, balance ?? Still), effect);

    /// <summary>The player of <paramref name="world"/> learns Ash Nova and, if given, <paramref name="effect"/> - offered by hand.</summary>
    private static GameWorld Armed(GameWorld world, StatusKind? effect)
    {
        var player = world.Player;
        GivePoints(player, 2);
        player.OpenAltar([SkillKind.AshNova], []);
        world.Tick(PlayerInput.None with { ChooseSkill = SkillKind.AshNova });
        if (effect is { } wanted)
        {
            player.OpenAltar([], [wanted]);
            world.Tick(PlayerInput.None with { ChooseEffect = wanted });
        }

        Assert.Equal(((SkillKind?)SkillKind.AshNova, effect), (player.Skill, player.SkillEffect));
        return world;
    }

    private static void GivePoints(Player player, int points)
    {
        while (player.SkillPoints < points)
        {
            player.AddExperience(player.ExperienceToNextLevel, []);
        }
    }

    private static List<GameEvent> SetOff(GameWorld world)
    {
        world.Tick(PlayerInput.None with { UseSkill = true });
        var events = world.Events.ToList();
        Assert.Single(events.OfType<SkillUsed>());
        return events;
    }

    [Theory]
    [InlineData(StatusKind.Marked)]
    [InlineData(StatusKind.CleansingFlame)]
    [InlineData(StatusKind.GraveChill)]
    [InlineData(StatusKind.Stun)]
    public void Every_enemy_the_ring_hits_carries_the_effect_from_that_player(StatusKind effect)
    {
        // No roll: a weapon sets its effect off with at most one hit in four, here all four take it every time.
        var world = World(FourAround, effect);
        var health = world.Ghouls[0].Health;

        var events = SetOff(world);

        var applied = events.OfType<StatusApplied>().ToList();
        Assert.Equal(world.Ghouls.Select(ghoul => ghoul.Id).Order(), applied.Select(e => e.TargetId).Order());
        Assert.All(applied, e => Assert.Equal((effect, world.Player.Id), (e.Kind, e.SourcePlayerId)));
        Assert.All(world.Ghouls, ghoul =>
        {
            Assert.Equal(world.Player.Id, ghoul.Status.Get(effect)?.SourcePlayerId);
            Assert.Equal(health - Nova.Damage, ghoul.Health);   // the effect adds nothing to the hit that set it off
        });
    }

    [Fact]
    public void The_effect_is_that_of_the_player_who_set_the_ring_off()
    {
        // Only one player stands in a world today: the second one sets their ring off by hand.
        var world = World(FourAround, StatusKind.GraveChill);
        var second = new Player(LevelParser.Parse(FourAround), new Random(0)) { Id = world.Player.Id + 1 };
        GivePoints(second, 2);
        second.OpenAltar([SkillKind.AshNova], []);
        Assert.True(second.Learn(SkillKind.AshNova));
        second.OpenAltar([], [StatusKind.Marked]);
        Assert.True(second.ChooseEffect(StatusKind.Marked));

        world.CastAshNova(second);

        Assert.All(world.Ghouls, ghoul =>
        {
            Assert.Equal(second.Id, ghoul.Status.Get(StatusKind.Marked)?.SourcePlayerId);
            Assert.False(ghoul.Status.Has(StatusKind.GraveChill));
        });
    }

    [Fact]
    public void Without_an_effect_the_ring_only_hurts()
    {
        var world = World(FourAround, effect: null);

        var events = SetOff(world);

        Assert.Equal(4, events.OfType<TargetHitBy>().Count());
        Assert.DoesNotContain(events, e => e is StatusApplied);
    }

    [Fact]
    public void Whom_the_ring_does_not_hit_takes_no_effect()
    {
        var world = World("P\n#\nG", StatusKind.Marked);

        var events = SetOff(world);

        Assert.DoesNotContain(events, e => e is TargetHitBy or StatusApplied);
        Assert.False(world.Ghouls[0].Status.Has(StatusKind.Marked));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Leech_heals_the_player_for_every_hit_the_killing_ones_too(bool kills)
    {
        var world = World(FourAround, StatusKind.Leech, kills ? Frail : Still);
        var player = world.Player;
        player.TakeDamage(player.MaxHealth / 2, []);
        var health = player.Health;

        var events = SetOff(world);

        var worth = Leech.HealthFrom(Nova.Damage, Balance.Default.StatusEffects.Leech) * 4;
        Assert.True(worth >= 4, "Too little to tell one hit from four - the test would prove nothing.");
        Assert.Equal(Leech.Split(worth), (player.Health - health, player.LeechSaved));
        Assert.All(world.Ghouls, ghoul => Assert.Equal(kills, ghoul.IsDead));
        Assert.DoesNotContain(events, e => e is StatusApplied or PlayerHit);
    }

    [Fact]
    public void Whom_the_ring_kills_takes_no_effect()
    {
        var world = World(FourAround, StatusKind.Marked, Frail);

        var events = SetOff(world);

        Assert.All(world.Ghouls, ghoul => Assert.True(ghoul.IsDead));
        Assert.DoesNotContain(events, e => e is StatusApplied);
    }

    [Fact]
    public void A_running_stun_is_not_renewed()
    {
        var world = World(OneAhead, StatusKind.Stun);
        var ghoul = world.Ghouls[0];
        Assert.True(world.ApplyStatus(ghoul, StatusKind.Stun, world.Player));
        RunTicks(world, PlayerInput.None, StunTicks / 2);
        var left = ghoul.Status.Get(StatusKind.Stun)!.Value.TicksLeft;
        var health = ghoul.Health;

        var events = SetOff(world);

        Assert.Equal(health - Nova.Damage, ghoul.Health);
        Assert.DoesNotContain(events, e => e is StatusApplied);
        Assert.Equal(left - 1, ghoul.Status.Get(StatusKind.Stun)!.Value.TicksLeft);
    }

    [Fact]
    public void In_the_grace_after_a_stun_the_ring_hurts_and_does_not_stun()
    {
        var world = World(OneAhead, StatusKind.Stun);
        var ghoul = world.Ghouls[0];
        Assert.True(world.ApplyStatus(ghoul, StatusKind.Stun, world.Player));
        RunTicks(world, PlayerInput.None, StunTicks);
        Assert.False(ghoul.Status.Has(StatusKind.Stun));
        var health = ghoul.Health;

        var events = SetOff(world);

        Assert.Equal(health - Nova.Damage, ghoul.Health);
        Assert.DoesNotContain(events, e => e is StatusApplied);
        Assert.False(ghoul.Status.Has(StatusKind.Stun));
    }

    [Fact]
    public void The_next_ring_after_the_wait_of_the_skill_stuns_again()
    {
        var world = World(OneAhead, StatusKind.Stun, Still with { Player = Still.Player with { MaxHealth = 100_000 } });
        Assert.Single(SetOff(world).OfType<StatusApplied>());
        RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Nova.Cooldown) - 1);
        Assert.False(world.Ghouls[0].Status.Has(StatusKind.Stun));

        var events = SetOff(world);

        Assert.Single(events.OfType<TargetHitBy>());
        Assert.Single(events.OfType<StatusApplied>());
        Assert.True(world.Ghouls[0].Status.Has(StatusKind.Stun));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_roaring_gorm_takes_neither_damage_nor_effect(bool roars)
    {
        var noAttacks = Balance.Default with
        {
            Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
        };
        var world = Armed(GormHallWorld(balance: noAttacks), StatusKind.Marked);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        Assert.True(RunUntil(
            world, PlayerInput.None with { Move = new Vector2(0f, 1f) }, 6 * SimulationClock.TicksPerSecond,
            _ => FlatDistance(world.Player.Position, gorm.Position) < Nova.Radius - 0.5f));
        if (roars)
        {
            gorm.BeginPhase2([]);
        }

        var health = gorm.Health;
        var events = SetOff(world);

        Assert.Equal(roars, gorm.Deflects);
        Assert.Equal(roars ? health : health - Nova.Damage, gorm.Health);
        Assert.Equal(roars ? 0 : 1, events.OfType<StatusApplied>().Count());
        Assert.Equal(!roars, gorm.Status.Has(StatusKind.Marked));
    }

    [Fact]
    public void The_exhibits_of_the_showroom_take_no_effect()
    {
        var world = Armed(
            new GameWorld(LevelParser.Parse(OneAhead), 1, Still) { Showroom = new ShowroomExhibits(null, [], [], [], []) },
            StatusKind.Marked);

        var events = SetOff(world);

        Assert.DoesNotContain(events, e => e is StatusApplied);
        Assert.False(world.Ghouls[0].Status.Has(StatusKind.Marked));
    }
}
