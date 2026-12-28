using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// What a kill by the axe or the blade brings waits for the impact in the picture (issue #1558): loot, experience, level up,
/// kill messages and Gorm's fall. Played tick by tick in a real world; the rules do all of it in the tick of the swing.
/// </summary>
public class HeldRewardsTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    // Every ghoul drops silver and a consumable, so there is always something to look for.
    private static readonly Balance Rich = Balance.Default with
    {
        Ghoul = Balance.Default.Ghoul with { MaxHealth = 1 },
        Drops = Balance.Default.Drops with { GhoulChance = 1f },
        Silver = Balance.Default.Silver with { GhoulChance = 1f },
    };

    private static float ToImpact(WeaponKind weapon) => HitStop.SecondsToImpact(weapon, Balance.Default.Melee(weapon).Cooldown);

    private static int Ticks(WeaponKind weapon) => (int)(ToImpact(weapon) * SimulationClock.TicksPerSecond);

    // One tick as the game runs it: the world, then the picture of the blows.
    private static List<GameEvent> Step(GameWorld world, HeldBlows blows, WeaponKind weapon, PlayerInput input)
    {
        var events = Run(world, input, 1);
        blows.Read(world, ToImpact(weapon));
        return events;
    }

    // The press, then ticks until the swing hits; the events of that tick.
    private static List<GameEvent> Swing(GameWorld world, HeldBlows blows, WeaponKind weapon)
    {
        var events = Step(world, blows, weapon, Melee);
        for (var tick = 0; tick < 60 && !events.Any(e => e is GhoulHit or GormHit); tick++)
        {
            events = Step(world, blows, weapon, PlayerInput.None);
        }

        Assert.Contains(events, e => e is GhoulHit or GormHit);
        return events;
    }

    private static (GameWorld World, HeldBlows Blows) Before(WeaponKind weapon, Balance balance, string map = "P\nG")
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, balance);
        world.Player.EquipMelee(weapon);
        var blows = new HeldBlows(world.Player.Id);
        blows.Read(world, ToImpact(weapon));
        return (world, blows);
    }

    private static HudReadout Hud(GameWorld world, HeldBlows blows) =>
        blows.Bars(HudReadout.Of(world, world.Player), world.Gorm?.Id);

    private static void AssertNotSeen(GameWorld world, HeldBlows blows)
    {
        Assert.Empty(blows.InPicture(world.Loot));
        Assert.Empty(blows.InPicture(world.Pickups));
        Assert.Empty(blows.InPicture(world.EquipmentDrops));
    }

    private static void AssertSeen(GameWorld world, HeldBlows blows)
    {
        Assert.Equal(world.Loot, blows.InPicture(world.Loot));
        Assert.Equal(world.Pickups, blows.InPicture(world.Pickups));
        Assert.Equal(world.EquipmentDrops, blows.InPicture(world.EquipmentDrops));
    }

    private static bool IsReward(GameEvent e) =>
        e is SilverDropped or KeyDropped or PickupDropped or EquipmentDropped or ExperienceGained or LevelUp or SkillPointGained
            or MultiKill or ComboKill;

    [Theory]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.SilverBlade)]
    public void Loot_and_experience_are_seen_and_heard_with_the_impact_and_the_rules_have_them_at_the_swing(WeaponKind weapon)
    {
        var (world, blows) = Before(weapon, Rich);
        var before = Hud(world, blows);

        var swing = Swing(world, blows, weapon);
        var rewards = swing.Where(IsReward).ToList();

        // The rules: everything is there in the tick of the swing.
        Assert.Contains(swing, e => e is GhoulDied);
        Assert.Single(world.Loot);
        Assert.Single(world.Pickups);
        Assert.Contains(rewards, e => e is ExperienceGained);
        Assert.Equal(Balance.Default.Experience.Ghoul, world.Player.Experience);

        for (var tick = 0; tick < Ticks(weapon); tick++)
        {
            AssertNotSeen(world, blows);
            Assert.Equal(before.Experience, Hud(world, blows).Experience);
            Assert.DoesNotContain(blows.Shown, IsReward);
            Assert.DoesNotContain(blows.Heard, IsReward);
            Step(world, blows, weapon, PlayerInput.None);
        }

        AssertSeen(world, blows);
        Assert.NotEqual(before.Experience, Hud(world, blows).Experience);
        Assert.Equal(HudReadout.Of(world, world.Player).Experience, Hud(world, blows).Experience);
        Assert.Equal(rewards, blows.Shown.Where(IsReward));
        Assert.Equal(rewards, blows.Heard.Where(IsReward));

        Step(world, blows, weapon, PlayerInput.None);
        Assert.DoesNotContain(blows.Shown, IsReward);
        AssertSeen(world, blows);
    }

    [Fact]
    public void Another_weapon_shows_everything_at_once_as_before()
    {
        var (world, blows) = Before(WeaponKind.Whip, Rich);
        var swing = Swing(world, blows, WeaponKind.Whip);

        Assert.True(world.Ghouls[0].IsDead);
        Assert.Single(world.Loot);
        AssertSeen(world, blows);
        Assert.Equal(swing.Where(IsReward), blows.Shown.Where(IsReward));
        Assert.Equal(HudReadout.Of(world, world.Player).Experience, Hud(world, blows).Experience);
    }

    [Fact]
    public void A_level_up_and_its_signs_wait_for_the_impact()
    {
        var balance = Rich with { Experience = Balance.Default.Experience with { LevelCosts = [new(0, 10)] } };
        var (world, blows) = Before(WeaponKind.HuntersAxe, balance);
        var before = Hud(world, blows);

        var swing = Swing(world, blows, WeaponKind.HuntersAxe);

        Assert.Contains(swing, e => e is LevelUp);
        Assert.True(world.Player.Level > before.Level);
        for (var tick = 0; tick < Ticks(WeaponKind.HuntersAxe); tick++)
        {
            var hud = Hud(world, blows);
            Assert.Equal((before.Level, before.Experience, before.PendingBoons, before.SkillPoints),
                (hud.Level, hud.Experience, hud.PendingBoons, hud.SkillPoints));
            Assert.DoesNotContain(blows.Shown, e => e is LevelUp);
            Assert.DoesNotContain(blows.Heard, e => e is LevelUp);
            Step(world, blows, WeaponKind.HuntersAxe, PlayerInput.None);
        }

        var after = Hud(world, blows);
        Assert.Equal((world.Player.Level, world.Player.PendingBoons), (after.Level, after.PendingBoons));
        Assert.Contains(blows.Shown, e => e is LevelUp);
        Assert.Contains(blows.Heard, e => e is LevelUp);
    }

    [Fact]
    public void Two_kills_in_one_swing_bring_their_loot_and_their_message_together()
    {
        var balance = Rich with { HuntersAxe = Balance.Default.HuntersAxe with { Range = 20f, Angle = 180f } };
        var (world, blows) = Before(WeaponKind.HuntersAxe, balance, "P.\nGG");

        var swing = Swing(world, blows, WeaponKind.HuntersAxe);

        Assert.Equal(2, swing.Count(e => e is GhoulDied));
        Assert.Contains(swing, e => e is MultiKill);
        Assert.Equal(2, world.Loot.Count);
        for (var tick = 0; tick < Ticks(WeaponKind.HuntersAxe); tick++)
        {
            AssertNotSeen(world, blows);
            Assert.Equal(0f, Hud(world, blows).Experience);
            Assert.DoesNotContain(blows.Shown, IsReward);
            Step(world, blows, WeaponKind.HuntersAxe, PlayerInput.None);
        }

        AssertSeen(world, blows);
        Assert.Equal(swing.Where(IsReward), blows.Shown.Where(IsReward));
    }

    [Fact]
    public void Loot_taken_before_the_impact_is_never_seen_lying_and_nothing_comes_twice()
    {
        var (world, blows) = Before(WeaponKind.HuntersAxe, Rich);
        Swing(world, blows, WeaponKind.HuntersAxe);
        var place = world.Loot[0].Position;
        var silver = world.Player.Silver;

        world.Player.PlaceAt(place);
        var taken = Step(world, blows, WeaponKind.HuntersAxe, PlayerInput.None);

        // The rules take it at once, and its pickup is shown at once like any other.
        Assert.Empty(world.Loot);
        Assert.True(world.Player.Silver > silver);
        Assert.Equal(taken, blows.Shown.Where(taken.Contains));
        var delivered = new List<GameEvent>(blows.Shown);
        for (var tick = 1; tick < 20; tick++)
        {
            Assert.Empty(blows.InPicture(world.Loot));
            Step(world, blows, WeaponKind.HuntersAxe, PlayerInput.None);
            delivered.AddRange(blows.Shown);
        }

        Assert.Single(delivered.OfType<SilverDropped>());
        Assert.Single(delivered.OfType<ExperienceGained>());
    }

    [Fact]
    public void The_damage_numbers_of_the_kill_come_with_the_impact_also_the_gathered_burning()
    {
        var (world, blows) = Before(WeaponKind.HuntersAxe, Rich with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10 } });
        var numbers = new DamageNumbers();
        var ghoul = world.Ghouls[0];
        numbers.Tick(world, [new GhoulHit(ghoul.Id, 3) { Kind = DamageKind.Burn }], blows);    // gathered, not shown yet

        var swing = Swing(world, blows, WeaponKind.HuntersAxe);
        Assert.True(ghoul.IsDead);
        for (var tick = 0; tick < Ticks(WeaponKind.HuntersAxe); tick++)
        {
            numbers.Tick(world, blows.Shown, blows);
            Assert.Empty(numbers.Current);
            Step(world, blows, WeaponKind.HuntersAxe, PlayerInput.None);
        }

        numbers.Tick(world, blows.Shown, blows);
        var hit = swing.OfType<GhoulHit>().Single();
        Assert.Equal(
            [(hit.Damage, DamageNumberKind.Normal), (3, DamageNumberKind.Burn)],
            numbers.Current.Select(number => (number.Amount, number.Kind)));
    }

    // Gorm in his hall, one blow from death, the player in front of him with the weapon.
    private static (GameWorld World, HeldBlows Blows, Gorm Gorm) BeforeGorm(WeaponKind weapon)
    {
        var balance = Balance.Default with
        {
            Gorm = Balance.Default.Gorm with { MaxHealth = 1, NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
        };
        var world = GormHallWorld(balance: balance);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        world.Player.EquipMelee(weapon);
        world.Player.PlaceAt(gorm.Position + new Vector3(0f, 0f, -1.8f));
        PhotoStudio.Face(world.Player, gorm.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f));
        var blows = new HeldBlows(world.Player.Id);
        blows.Read(world, ToImpact(weapon));
        return (world, blows, gorm);
    }

    [Theory]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.SilverBlade)]
    public void Gorm_stands_with_his_bar_until_the_blow_that_killed_him_arrives(WeaponKind weapon)
    {
        var (world, blows, gorm) = BeforeGorm(weapon);
        Assert.False(blows.ShowsDead(gorm));
        var bar = Assert.NotNull(Hud(world, blows).Boss);

        var swing = Swing(world, blows, weapon);

        // The rules: dead, the fight over and his loot down, all in the tick of the swing.
        Assert.True(gorm.IsDead);
        Assert.False(world.IsBossFightOn);
        Assert.Contains(swing, e => e is GormDied);
        Assert.NotEmpty(world.Loot);
        Assert.NotEmpty(world.EquipmentDrops);
        for (var tick = 0; tick < Ticks(weapon); tick++)
        {
            Assert.False(blows.ShowsDead(gorm));
            Assert.Equal(bar, Hud(world, blows).Boss);
            AssertNotSeen(world, blows);
            Assert.All(world.EquipmentDrops, drop => Assert.True(blows.Hides(drop)));
            Assert.DoesNotContain(blows.Shown, e => e is GormDied || IsReward(e));
            Assert.DoesNotContain(blows.Heard, e => e is GormDied || IsReward(e));
            Step(world, blows, weapon, PlayerInput.None);
        }

        Assert.True(blows.ShowsDead(gorm));
        Assert.Null(Hud(world, blows).Boss);
        AssertSeen(world, blows);
        Assert.All(world.EquipmentDrops, drop => Assert.False(blows.Hides(drop)));
        Assert.Contains(blows.Shown, e => e is GormDied);
        Assert.Contains(blows.Heard, e => e is GormDied);
    }

    [Fact]
    public void Gorm_killed_by_another_weapon_falls_at_once()
    {
        var (world, blows, gorm) = BeforeGorm(WeaponKind.Club);
        Swing(world, blows, WeaponKind.Club);

        Assert.True(gorm.IsDead);
        Assert.True(blows.ShowsDead(gorm));
        Assert.Null(Hud(world, blows).Boss);
        AssertSeen(world, blows);
    }
}
