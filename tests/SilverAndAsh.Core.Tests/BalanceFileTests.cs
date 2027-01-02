using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests;

public class BalanceFileTests
{
    [Fact]
    public void It_reads_the_values_of_the_file()
    {
        var result = BalanceFile.Parse("""{ "ghoul": { "speed": 6, "maxHealth": 120 }, "restartDelay": 3 }""");

        Assert.Equal(6f, result.Balance.Ghoul.Speed);
        Assert.Equal(120, result.Balance.Ghoul.MaxHealth);
        Assert.Equal(3f, result.Balance.RestartDelay);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void It_reads_the_play_round_a_column_and_refuses_a_negative_one()
    {
        // Issue #539.
        Assert.Equal(0.5f, BalanceFile.Parse("""{ "columns": { "play": 0.5 } }""").Balance.Columns.Play);

        var negative = BalanceFile.Parse("""{ "columns": { "play": -0.5 } }""");
        Assert.Equal(Balance.Default.Columns.Play, negative.Balance.Columns.Play);
        Assert.Contains(negative.Warnings, w => w.Contains("columns.play"));
    }

    [Fact]
    public void It_reads_how_many_blows_a_column_bears_and_refuses_none()
    {
        // Issue #590: a column that broke under no blow at all would give no cover - at least one.
        Assert.Equal(5, BalanceFile.Parse("""{ "columns": { "hitsToBreak": 5 } }""").Balance.Columns.HitsToBreak);

        var none = BalanceFile.Parse("""{ "columns": { "hitsToBreak": 0 } }""");
        Assert.Equal(Balance.Default.Columns.HitsToBreak, none.Balance.Columns.HitsToBreak);
        Assert.Contains(none.Warnings, w => w.Contains("columns.hitsToBreak"));
    }

    [Fact]
    public void It_reads_the_boss_rooms_column_grid_allows_none_but_refuses_a_spacing_of_nothing()
    {
        // Issue #597: no columns in the boss room is a choice; columns all on one spot are not.
        var grid = BalanceFile.Parse("""{ "columns": { "bossRoomPerSide": 3, "bossRoomSpacing": 10 } }""").Balance.Columns;
        Assert.Equal((3, 10f), (grid.BossRoomPerSide, grid.BossRoomSpacing));

        var none = BalanceFile.Parse("""{ "columns": { "bossRoomPerSide": 0 } }""");
        Assert.Equal(0, none.Balance.Columns.BossRoomPerSide);
        Assert.Empty(none.Warnings);

        var nothing = BalanceFile.Parse("""{ "columns": { "bossRoomSpacing": 0 } }""");
        Assert.Equal(Balance.Default.Columns.BossRoomSpacing, nothing.Balance.Columns.BossRoomSpacing);
        Assert.Contains(nothing.Warnings, w => w.Contains("columns.bossRoomSpacing"));
    }

    [Fact]
    public void It_reads_the_boss_rooms_rows_of_columns_allows_none_but_refuses_a_row_spacing_of_nothing()
    {
        // Issue #1285: six columns are two files of three rows; no rows is a choice, rows all on one spot are not.
        var rows = BalanceFile.Parse("""{ "columns": { "bossRoomRows": 4, "bossRoomRowSpacing": 6 } }""").Balance.Columns;
        Assert.Equal((4, 6f), (rows.BossRoomRows, rows.BossRoomRowSpacing));

        var none = BalanceFile.Parse("""{ "columns": { "bossRoomRows": 0 } }""");
        Assert.Equal(0, none.Balance.Columns.BossRoomRows);
        Assert.Empty(none.Warnings);

        var nothing = BalanceFile.Parse("""{ "columns": { "bossRoomRowSpacing": 0 } }""");
        Assert.Equal(Balance.Default.Columns.BossRoomRowSpacing, nothing.Balance.Columns.BossRoomRowSpacing);
        Assert.Contains(nothing.Warnings, w => w.Contains("columns.bossRoomRowSpacing"));
    }

    [Fact]
    public void Missing_values_keep_their_standard_values()
    {
        var result = BalanceFile.Parse("""{ "ghoul": { "speed": 6 } }""");

        Assert.Equal(Balance.Default.Ghoul.AttackDamage, result.Balance.Ghoul.AttackDamage);
        Assert.Equal(Balance.Default.Player, result.Balance.Player);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void An_empty_file_gives_the_standard_values()
    {
        var result = BalanceFile.Parse("{}");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_misspelled_name_is_reported_and_ignored()
    {
        var result = BalanceFile.Parse("""{ "ghoul": { "sped": 6 }, "ghouls": { } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("ghoul.sped"));
        Assert.Contains(result.Warnings, w => w.Contains("ghouls"));
    }

    [Fact]
    public void Derived_values_cannot_be_set()
    {
        // Gravity comes from jump height and duration - writing it in the file is a mistake worth a warning.
        var result = BalanceFile.Parse("""{ "player": { "gravity": 9.81 } }""");

        Assert.Equal(Balance.Default.Player.Gravity, result.Balance.Player.Gravity);
        Assert.Contains(result.Warnings, w => w.Contains("player.gravity"));
    }

    [Theory]
    [InlineData("{ \"ghoul\": ")]
    [InlineData("{ \"ghoul\": { \"maxHealth\": \"a lot\" } }")]
    [InlineData("{ \"ghoul\": { \"maxHealth\": 12.5 } }")]
    [InlineData("[1, 2, 3]")]
    public void A_broken_file_gives_the_standard_values_and_a_warning(string json)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void It_reads_the_victory_delay_and_refuses_a_negative_one()
    {
        // Issue #869.
        Assert.Equal(3f, BalanceFile.Parse("""{ "victoryDelay": 3 }""").Balance.VictoryDelay);

        var negative = BalanceFile.Parse("""{ "victoryDelay": -1 }""");
        Assert.Equal(Balance.Default.VictoryDelay, negative.Balance.VictoryDelay);
        Assert.Contains(negative.Warnings, w => w.Contains("victoryDelay"));

        var missing = BalanceFile.Parse("{ }");
        Assert.Equal(Balance.Default.VictoryDelay, missing.Balance.VictoryDelay);
    }

    [Fact]
    public void A_negative_value_falls_back_to_its_standard_the_others_stay()
    {
        var result = BalanceFile.Parse("""{ "ghoul": { "speed": -1, "maxHealth": 120 } }""");

        Assert.Equal(Balance.Default.Ghoul.Speed, result.Balance.Ghoul.Speed);
        Assert.Equal(120, result.Balance.Ghoul.MaxHealth);
        Assert.Contains(result.Warnings, w => w.Contains("ghoul.speed"));
    }

    [Fact]
    public void Zero_is_fine_where_it_makes_sense()
    {
        var result = BalanceFile.Parse("""{ "player": { "airControl": 0, "perfectJumpSpeedBonus": 0 }, "blade": { "coneStartBehind": 0 }, "drops": { "ghoulChance": 0 } }""");

        Assert.Equal(0f, result.Balance.Drops.GhoulChance);
        Assert.Equal(0f, result.Balance.Player.AirControl);
        Assert.Equal(0f, result.Balance.Player.PerfectJumpSpeedBonus);
        Assert.Equal(0f, result.Balance.Blade.ConeStartBehind);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void The_attack_buffer_may_be_switched_off_with_zero_but_never_be_negative()
    {
        // Issue #1024: "0 = off" is promised in balance.json, so a 0 from the file is accepted and gives a window of no ticks.
        var off = BalanceFile.Parse("""{ "player": { "attackBufferWindow": 0 } }""");
        Assert.Equal(0f, off.Balance.Player.AttackBufferWindow);
        Assert.Empty(off.Warnings);
        Assert.Equal(0, new InputBuffer(off.Balance.Player.AttackBufferWindow).WindowTicks);

        var negative = BalanceFile.Parse("""{ "player": { "attackBufferWindow": -0.1 } }""");
        Assert.Equal(Balance.Default.Player.AttackBufferWindow, negative.Balance.Player.AttackBufferWindow);
        Assert.Contains(negative.Warnings, w => w.Contains("player.attackBufferWindow"));
    }

    [Fact]
    public void Ash_Nova_may_do_no_damage_or_no_push_with_zero_from_the_file()
    {
        // Issue #513: "0 = not at all" is promised in balance.json for the push; without damage the ring only pushes.
        var off = BalanceFile.Parse("""{ "skills": { "ashNova": { "damage": 0, "knockback": 0 } } }""");

        Assert.Empty(off.Warnings);
        Assert.Equal((0, 0f), (off.Balance.Skills.AshNova.Damage, off.Balance.Skills.AshNova.Knockback));
    }

    [Fact]
    public void The_ranged_put_away_buffer_may_be_switched_off_with_zero_but_never_be_negative()
    {
        // Issue #1146: "0 = off" is promised in balance.json.
        var off = BalanceFile.Parse("""{ "player": { "rangedPutAwayBuffer": 0 } }""");
        Assert.Equal(0f, off.Balance.Player.RangedPutAwayBuffer);
        Assert.Empty(off.Warnings);

        var negative = BalanceFile.Parse("""{ "player": { "rangedPutAwayBuffer": -0.1 } }""");
        Assert.Equal(Balance.Default.Player.RangedPutAwayBuffer, negative.Balance.Player.RangedPutAwayBuffer);
        Assert.Contains(negative.Warnings, w => w.Contains("player.rangedPutAwayBuffer"));
    }

    [Fact]
    public void A_knockback_factor_of_zero_lets_an_enemy_stand_firm_and_reaches_the_enemy()
    {
        // Issue #1023: "0 = stands firm" is promised in balance.json, so a 0 from the file is accepted - for every kind.
        var firm = BalanceFile.Parse("""
            { "ghoul": { "knockbackFactor": 0 }, "bat": { "knockbackFactor": 0 }, "variants": { "ghoul": { "knockbackFactor": 0 } } }
            """);

        Assert.Empty(firm.Warnings);
        Assert.Equal(0f, firm.Balance.Ghoul.KnockbackFactor);
        Assert.Equal(0f, firm.Balance.Bat.KnockbackFactor);
        Assert.Equal(0f, firm.Balance.Variants.Ghoul.KnockbackFactor);
        Assert.Equal(0f, new Ghoul(1, Vector3.Zero, balance: firm.Balance).Knockback.Factor);
        Assert.Equal(0f, new Bat(1, Vector3.Zero, new Random(0), firm.Balance).Knockback.Factor);
    }

    [Theory]
    [InlineData("""{ "ghoul": { "knockbackFactor": -1 } }""", "ghoul.knockbackFactor")]
    [InlineData("""{ "bat": { "knockbackFactor": -0.5 } }""", "bat.knockbackFactor")]
    [InlineData("""{ "variants": { "ghoul": { "knockbackFactor": -0.1 } } }""", "variants.ghoul.knockbackFactor")]
    public void A_negative_knockback_factor_falls_back_to_the_standard_with_a_warning(string json, string name)
    {
        var loaded = BalanceFile.Parse(json);

        Assert.Contains(loaded.Warnings, w => w.Contains(name));
        Assert.Equal(Balance.Default.Ghoul.KnockbackFactor, loaded.Balance.Ghoul.KnockbackFactor);
        Assert.Equal(Balance.Default.Bat.KnockbackFactor, loaded.Balance.Bat.KnockbackFactor);
        Assert.Equal(Balance.Default.Variants.Ghoul.KnockbackFactor, loaded.Balance.Variants.Ghoul.KnockbackFactor);
    }

    [Fact]
    public void The_knockback_factors_of_the_file_are_the_standard_ones()
    {
        var file = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Equal(Balance.Default.Ghoul.KnockbackFactor, file.Balance.Ghoul.KnockbackFactor);
        Assert.Equal(Balance.Default.Bat.KnockbackFactor, file.Balance.Bat.KnockbackFactor);
        Assert.Equal(Balance.Default.Variants.Ghoul.KnockbackFactor, file.Balance.Variants.Ghoul.KnockbackFactor);
        Assert.Equal(Balance.Default.Club.Knockback, file.Balance.Club.Knockback);
    }

    [Fact]
    public void Silver_may_be_collected_at_once_with_a_delay_of_zero_but_the_delay_is_never_negative()
    {
        // Issue #1041: "collectDelay 0 = at once" is promised in balance.json, so a 0 from the file is accepted.
        var now = BalanceFile.Parse("""{ "silver": { "collectDelay": 0 } }""");
        Assert.Equal(0f, now.Balance.Silver.CollectDelay);
        Assert.Empty(now.Warnings);

        var negative = BalanceFile.Parse("""{ "silver": { "collectDelay": -0.5 } }""");
        Assert.Equal(Balance.Default.Silver.CollectDelay, negative.Balance.Silver.CollectDelay);
        Assert.Contains(negative.Warnings, w => w.Contains("silver.collectDelay"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    public void Silver_never_flies_at_a_speed_of_zero_or_less(string speed)
    {
        var result = BalanceFile.Parse("{ \"silver\": { \"flySpeed\": " + speed + " } }");

        Assert.Equal(Balance.Default.Silver.FlySpeed, result.Balance.Silver.FlySpeed);
        Assert.Contains(result.Warnings, w => w.Contains("silver.flySpeed"));
    }

    [Fact]
    public void The_well_may_never_be_lucky_and_its_water_may_be_silent()
    {
        // Issue #438: well.luckChance is now well.hitChance.
        var result = BalanceFile.Parse("""{ "well": { "hitChance": 0, "waterVolume": 0, "waterRange": 5 } }""");

        Assert.Equal(0f, result.Balance.Well.HitChance);
        Assert.Equal(0f, result.Balance.Well.WaterVolume);
        Assert.Equal(5f, result.Balance.Well.WaterRange);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Weapons_may_carry_no_status_effect_and_never_trigger_one()
    {
        var result = BalanceFile.Parse("""
            { "statusEffects": { "weaponShare": 0,
              "weaponHitChance": { "common": 0, "rare": 0, "epic": 0, "legendary": 0, "vampiric": 0 } } }
            """);

        var effects = result.Balance.StatusEffects;
        Assert.Equal(0f, effects.WeaponShare);
        Assert.Equal(0f, effects.WeaponHitChance.Common);
        Assert.Equal(0f, effects.WeaponHitChance.Rare);
        Assert.Equal(0f, effects.WeaponHitChance.Epic);
        Assert.Equal(0f, effects.WeaponHitChance.Legendary);
        Assert.Equal(0f, effects.WeaponHitChance.Vampiric);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_balancing_file_with_the_tier_names_before_issue_1305_warns_and_keeps_the_standard_for_them()
    {
        // The tiers were renamed (worn, forged, royal became common, rare, epic): an old file is still read, its old
        // names are unknown and named in a warning, the tiers keep their standard - nothing is read wrongly.
        var result = BalanceFile.Parse("""
            { "statusEffects": { "weaponHitChance": { "worn": 0, "forged": 0, "royal": 0, "vampiric": 0 } } }
            """);

        var chances = result.Balance.StatusEffects.WeaponHitChance;
        Assert.Equal(Balance.Default.StatusEffects.WeaponHitChance with { Vampiric = 0f }, chances);
        foreach (var old in new[] { "worn", "forged", "royal" })
        {
            Assert.Contains(result.Warnings, w => w.Contains($"statusEffects.weaponHitChance.{old}") && w.Contains("Unknown name"));
        }

        Assert.Equal(3, result.Warnings.Count);
    }

    [Fact]
    public void Gorm_s_charge_may_hit_with_his_body_alone()
    {
        // Issue #1250: a club reach of 0 takes the club out of the hit; the default is a real reach.
        var result = BalanceFile.Parse("""{ "gorm": { "chargeClubReach": 0 } }""");

        Assert.Equal(0f, result.Balance.Gorm.ChargeClubReach);
        Assert.Empty(result.Warnings);
        Assert.True(Balance.Default.Gorm.ChargeClubReach > 0f);
    }

    [Fact]
    public void Gorm_s_charge_may_run_straight_at_any_distance_without_damage_knock_or_waiting()
    {
        // Issue #1231: 0 turns him not at all, lets him charge from any distance, hurts and knocks nobody, waits no time.
        var result = BalanceFile.Parse(
            """{ "gorm": { "chargeTurnRate": 0, "chargeMinDistance": 0, "chargeDamage": 0, "chargeKnockback": 0, "chargeCooldown": 0 } }""");

        var gorm = result.Balance.Gorm;
        Assert.Equal(0f, gorm.ChargeTurnRate);
        Assert.Equal(0f, gorm.ChargeMinDistance);
        Assert.Equal(0, gorm.ChargeDamage);
        Assert.Equal(0f, gorm.ChargeKnockback);
        Assert.Equal(0f, gorm.ChargeCooldown);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Gorm_s_later_charges_may_come_without_a_warning_and_the_file_sets_it()
    {
        // Issue #1239: 0 = no warning before a later charge (the default); the file value is read, not ignored.
        var none = BalanceFile.Parse("""{ "gorm": { "chargeRepeatWindUp": 0 } }""");
        var some = BalanceFile.Parse("""{ "gorm": { "chargeRepeatWindUp": 0.4 } }""");

        Assert.Equal(0f, none.Balance.Gorm.ChargeRepeatWindUp);
        Assert.Empty(none.Warnings);
        Assert.Equal(0.4f, some.Balance.Gorm.ChargeRepeatWindUp, 0.0001f);
    }

    [Fact]
    public void Gorm_s_charge_may_turn_a_full_circle_a_second_and_run_half_a_metre_a_tick()
    {
        // Issue #1231: the limits themselves are allowed.
        var result = BalanceFile.Parse("""{ "gorm": { "chargeTurnRate": 360, "chargeSpeed": 30 } }""");

        Assert.Equal(360f, result.Balance.Gorm.ChargeTurnRate);
        Assert.Equal(30f, result.Balance.Gorm.ChargeSpeed);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_ranged_weapon_may_pierce_nothing_and_shoot_straight()
    {
        var result = BalanceFile.Parse("""{ "pistol": { "pierce": 0, "spread": 0 }, "rifle": { "pierce": 0 }, "blunderbuss": { "pierce": 0, "spread": 0 } }""");

        Assert.Equal(0, result.Balance.Pistol.Pierce);
        Assert.Equal(0, result.Balance.Rifle.Pierce);
        Assert.Equal(0f, result.Balance.Blunderbuss.Spread);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("rifle", "magazineSize")]
    [InlineData("rifle", "reloadTime")]
    [InlineData("blunderbuss", "pellets")]
    [InlineData("blunderbuss", "range")]
    [InlineData("stakeCrossbow", "cooldown")]
    [InlineData("player", "critDamage")]
    [InlineData("stakeCrossbow", "pellets")]
    [InlineData("blade", "cooldown")]
    [InlineData("player", "maxHealth")]
    [InlineData("player", "maxSpeed")]
    [InlineData("player", "jumpDuration")]
    [InlineData("bat", "spitInterval")]
    [InlineData("player", "staminaJumps")]
    [InlineData("pistol", "magazineSize")]
    [InlineData("pistol", "reloadTime")]
    [InlineData("hearing", "range")]
    [InlineData("hearing", "nearDistance")]
    [InlineData("hearing", "rolloff")]
    [InlineData("hearing", "maxPan")]
    [InlineData("well", "waterRange")]
    [InlineData("skills", "levelsPerPoint")]
    [InlineData("skills", "offered")]
    [InlineData("gorm", "chargeWindUp")]
    [InlineData("gorm", "chargeSpeed")]
    [InlineData("gorm", "chargeRange")]
    [InlineData("gorm", "chargeRunLength")]
    [InlineData("gorm", "chargeKnockbackTime")]
    [InlineData("gorm", "chargeRecoverTime")]
    public void Zero_is_refused_where_it_would_break_the_game(string section, string name)
    {
        var result = BalanceFile.Parse($$"""{ "{{section}}": { "{{name}}": 0 } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains($"{section}.{name}"));
    }

    [Theory]
    [InlineData("""{ "player": { "airControl": 1.5 } }""", "player.airControl")]
    [InlineData("""{ "player": { "exhaustedJumpSpeedPenalty": 1 } }""", "player.exhaustedJumpSpeedPenalty")]
    [InlineData("""{ "blade": { "angle": 200 } }""", "blade.angle")]
    [InlineData("""{ "blunderbuss": { "spread": 120 } }""", "blunderbuss.spread")]
    [InlineData("""{ "club": { "angle": 200 } }""", "club.angle")]
    [InlineData("""{ "ghoul": { "attackHalfAngle": 200 } }""", "ghoul.attackHalfAngle")]
    [InlineData("""{ "drops": { "ghoulChance": 1.5 } }""", "drops.ghoulChance")]
    [InlineData("""{ "drops": { "batChance": 2 } }""", "drops.batChance")]
    [InlineData("""{ "drops": { "consecratedAmmoShare": 1.2 } }""", "drops.consecratedAmmoShare")]
    [InlineData("""{ "silver": { "ghoulChance": 1.5 } }""", "silver.ghoulChance")]
    [InlineData("""{ "silver": { "batChance": 2 } }""", "silver.batChance")]
    [InlineData("""{ "keys": { "roomChance": 1.5 } }""", "keys.roomChance")]
    [InlineData("""{ "keys": { "enemyChance": 3 } }""", "keys.enemyChance")]
    [InlineData("""{ "loot": { "higherTierChance": 1.5 } }""", "loot.higherTierChance")]
    [InlineData("""{ "loot": { "itemShare": 2 } }""", "loot.itemShare")]
    [InlineData("""{ "layout": { "corridorChance": 1.5 } }""", "layout.corridorChance")]
    [InlineData("""{ "gorm": { "phase2Health": 1.5 } }""", "gorm.phase2Health")]
    [InlineData("""{ "music": { "tensionHealth": 1.5 } }""", "music.tensionHealth")]
    [InlineData("""{ "music": { "bossVolume": 2.5 } }""", "music.bossVolume")]
    [InlineData("""{ "music": { "boonWindowVolume": 1.5 } }""", "music.boonWindowVolume")]
    [InlineData("""{ "music": { "boonWindowVolume": 0 } }""", "music.boonWindowVolume")]
    [InlineData("""{ "music": { "boonWindowCutoffHz": 50 } }""", "music.boonWindowCutoffHz")]
    [InlineData("""{ "music": { "boonWindowCutoffHz": 30000 } }""", "music.boonWindowCutoffHz")]
    [InlineData("""{ "music": { "boonWindowFadeSeconds": 0.01 } }""", "music.boonWindowFadeSeconds")]
    [InlineData("""{ "music": { "boonWindowFadeSeconds": 9 } }""", "music.boonWindowFadeSeconds")]
    [InlineData("""{ "gorm": { "swingArc": 400 } }""", "gorm.swingArc")]
    [InlineData("""{ "gorm": { "equipmentVampiricChance": 1.5 } }""", "gorm.equipmentVampiricChance")]
    [InlineData("""{ "gorm": { "extraSilver": -1 } }""", "gorm.extraSilver")]
    [InlineData("""{ "difficulty": { "ghoulShareNear": 1.5 } }""", "difficulty.ghoulShareNear")]
    [InlineData("""{ "difficulty": { "ghoulShareFar": 2 } }""", "difficulty.ghoulShareFar")]
    [InlineData("""{ "difficulty": { "batShareNear": 1.1 } }""", "difficulty.batShareNear")]
    [InlineData("""{ "difficulty": { "batShareFar": 3 } }""", "difficulty.batShareFar")]
    [InlineData("""{ "hearing": { "maxPan": 1.2 } }""", "hearing.maxPan")]
    [InlineData("""{ "well": { "hitChance": 1.5 } }""", "well.hitChance")] // issue #438: was well.luckChance
    [InlineData("""{ "well": { "waterVolume": 1.2 } }""", "well.waterVolume")]
    [InlineData("""{ "difficulty": { "doorConeAngle": 91 } }""", "difficulty.doorConeAngle")]
    [InlineData("""{ "grates": { "blockHeight": 3.5 } }""", "grates.blockHeight")]
    [InlineData("""{ "statusEffects": { "marked": { "bonus": 1.5 } } }""", "statusEffects.marked.bonus")]
    [InlineData("""{ "statusEffects": { "marked": { "seconds": 31 } } }""", "statusEffects.marked.seconds")]
    [InlineData("""{ "statusEffects": { "cleansingFlame": { "seconds": 31 } } }""", "statusEffects.cleansingFlame.seconds")]
    [InlineData("""{ "statusEffects": { "cleansingFlame": { "damagePerSecond": 101 } } }""", "statusEffects.cleansingFlame.damagePerSecond")]
    [InlineData("""{ "statusEffects": { "graveChill": { "seconds": 31 } } }""", "statusEffects.graveChill.seconds")]
    [InlineData("""{ "statusEffects": { "graveChill": { "slow": 1 } } }""", "statusEffects.graveChill.slow")]
    [InlineData("""{ "statusEffects": { "graveChill": { "slow": 1.5 } } }""", "statusEffects.graveChill.slow")]
    [InlineData("""{ "statusEffects": { "stun": { "seconds": 5.5 } } }""", "statusEffects.stun.seconds")]
    [InlineData("""{ "stagger": { "light": { "seconds": 5.5 } } }""", "stagger.light.seconds")]
    [InlineData("""{ "stagger": { "light": { "graceSeconds": 61 } } }""", "stagger.light.graceSeconds")]
    [InlineData("""{ "stagger": { "heavy": { "seconds": 5.5 } } }""", "stagger.heavy.seconds")]
    [InlineData("""{ "stagger": { "heavy": { "graceSeconds": 61 } } }""", "stagger.heavy.graceSeconds")]
    [InlineData("""{ "stagger": { "boss": { "seconds": 5.5 } } }""", "stagger.boss.seconds")]
    [InlineData("""{ "stagger": { "boss": { "graceSeconds": 61 } } }""", "stagger.boss.graceSeconds")]
    [InlineData("""{ "statusEffects": { "stun": { "gormSlow": 1.5 } } }""", "statusEffects.stun.gormSlow")]
    [InlineData("""{ "statusEffects": { "leech": { "share": 1.01 } } }""", "statusEffects.leech.share")]
    [InlineData("""{ "statusEffects": { "leech": { "share": 3 } } }""", "statusEffects.leech.share")]
    [InlineData("""{ "skills": { "levelsPerPoint": 21 } }""", "skills.levelsPerPoint")]
    [InlineData("""{ "skills": { "offered": 4 } }""", "skills.offered")]
    [InlineData("""{ "skills": { "ashNova": { "radius": 21 } } }""", "skills.ashNova.radius")]
    [InlineData("""{ "skills": { "ashNova": { "damage": 1001 } } }""", "skills.ashNova.damage")]
    [InlineData("""{ "skills": { "ashNova": { "knockback": 11 } } }""", "skills.ashNova.knockback")]
    [InlineData("""{ "skills": { "ashNova": { "knockbackTime": 3 } } }""", "skills.ashNova.knockbackTime")]
    [InlineData("""{ "skills": { "ashNova": { "cooldown": 601 } } }""", "skills.ashNova.cooldown")]
    [InlineData("""{ "statusEffects": { "weaponShare": 1.5 } }""", "statusEffects.weaponShare")]
    [InlineData("""{ "statusEffects": { "weaponHitChance": { "common": 1.1 } } }""", "statusEffects.weaponHitChance.common")]
    [InlineData("""{ "statusEffects": { "weaponHitChance": { "rare": 2 } } }""", "statusEffects.weaponHitChance.rare")]
    [InlineData("""{ "statusEffects": { "weaponHitChance": { "epic": 1.5 } } }""", "statusEffects.weaponHitChance.epic")]
    [InlineData("""{ "statusEffects": { "weaponHitChance": { "legendary": 1.2 } } }""", "statusEffects.weaponHitChance.legendary")]
    [InlineData("""{ "statusEffects": { "weaponHitChance": { "vampiric": 3 } } }""", "statusEffects.weaponHitChance.vampiric")]
    [InlineData("""{ "variants": { "ghoul": { "chance": 1.5 } } }""", "variants.ghoul.chance")]
    [InlineData("""{ "variants": { "ghoul": { "chancePerStep": 2 } } }""", "variants.ghoul.chancePerStep")]
    [InlineData("""{ "variants": { "ghoul": { "maxChance": 1.2 } } }""", "variants.ghoul.maxChance")]
    [InlineData("""{ "variants": { "ghoul": { "keyChance": 3 } } }""", "variants.ghoul.keyChance")]
    [InlineData("""{ "gorm": { "chargeTurnRate": 361 } }""", "gorm.chargeTurnRate")]
    [InlineData("""{ "gorm": { "chargeSpeed": 31 } }""", "gorm.chargeSpeed")]
    public void Values_above_their_limit_fall_back_to_their_standard(string json, string name)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains(name));
    }

    [Theory]
    [InlineData("doorDistance", 0f)]
    [InlineData("doorDistance", 0.75f)]
    [InlineData("playerDistance", 0f)]
    [InlineData("playerDistance", 0.75f)]
    [InlineData("sideDoorDistance", 0f)]
    [InlineData("sideDoorDistance", 0.75f)]
    public void Door_and_player_distance_below_one_cell_fall_back_to_their_standard(string name, float cells)
    {
        // Issue #445: an enemy must never stand in a doorway nor come out on a player's cell.
        var metres = (cells * Level.CellSize).ToString(CultureInfo.InvariantCulture);
        var result = BalanceFile.Parse($$"""{ "difficulty": { "{{name}}": {{metres}} } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains($"difficulty.{name}"));
    }

    [Theory]
    [InlineData("0.00000001")]
    [InlineData("0.4")]
    public void A_top_speed_of_almost_nothing_falls_back_to_its_standard(string speed)
    {
        // Issue #706: with a tiny top speed the steps would come in floods.
        var result = BalanceFile.Parse($$"""{ "player": { "maxSpeed": {{speed}} } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("player.maxSpeed") && w.Contains("below its limit"));
    }

    [Fact]
    public void A_top_speed_of_half_a_metre_a_second_is_allowed()
    {
        var result = BalanceFile.Parse("""{ "player": { "maxSpeed": 0.5 } }""");

        Assert.Equal(0.5f, result.Balance.Player.MaxSpeed);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Door_and_player_distance_of_one_cell_are_allowed()
    {
        var metres = Level.CellSize.ToString(CultureInfo.InvariantCulture);
        var result = BalanceFile.Parse($$"""{ "difficulty": { "doorDistance": {{metres}}, "playerDistance": {{metres}} } }""");

        Assert.Equal(Level.CellSize, result.Balance.Difficulty.DoorDistance);
        Assert.Equal(Level.CellSize, result.Balance.Difficulty.PlayerDistance);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_side_door_distance_below_the_door_distance_puts_both_back_to_their_standards()
    {
        // Issue #490: beside a door an enemy must keep at least as far as straight in front of it.
        var door = (Balance.Default.Difficulty.SideDoorDistance + Level.CellSize).ToString(CultureInfo.InvariantCulture);
        var side = Balance.Default.Difficulty.SideDoorDistance.ToString(CultureInfo.InvariantCulture);
        var result = BalanceFile.Parse($$"""{ "difficulty": { "doorDistance": {{door}}, "sideDoorDistance": {{side}} } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("difficulty.doorDistance") && w.Contains("difficulty.sideDoorDistance"));
    }

    [Fact]
    public void A_door_cone_of_a_right_angle_and_a_side_distance_equal_to_the_door_distance_are_allowed()
    {
        var metres = Balance.Default.Difficulty.DoorDistance.ToString(CultureInfo.InvariantCulture);
        var result = BalanceFile.Parse($$"""{ "difficulty": { "doorConeAngle": 90, "sideDoorDistance": {{metres}} } }""");

        Assert.Equal(90f, result.Balance.Difficulty.DoorConeAngle);
        Assert.Equal(Balance.Default.Difficulty.DoorDistance, result.Balance.Difficulty.SideDoorDistance);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_grate_that_blocks_up_to_its_open_height_is_allowed()
    {
        var open = SilverAndAsh.Core.Presentation.GratePose.OpenHeight.ToString(CultureInfo.InvariantCulture);
        var result = BalanceFile.Parse($$"""{ "grates": { "blockHeight": {{open}} } }""");

        Assert.Equal(SilverAndAsh.Core.Presentation.GratePose.OpenHeight, result.Balance.Grates.BlockHeight);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_jump_higher_than_the_room_falls_back_to_its_standard()
    {
        // Rooms are 3.5 m high, the player 1.8 m: a jump of 2 m would hit the head on the ceiling every time.
        var result = BalanceFile.Parse("""{ "player": { "jumpHeight": 2 } }""");

        Assert.Equal(Balance.Default.Player.JumpHeight, result.Balance.Player.JumpHeight);
        Assert.Contains(result.Warnings, w => w.Contains("player.jumpHeight"));
    }

    [Theory]
    [InlineData("circleRadiusMin", 7, "circleRadiusMax", 5)]
    [InlineData("turnRoundMin", 5, "turnRoundMax", 3)]
    [InlineData("circleHeightMin", 2.6, "circleHeightMax", 2.2)]
    public void A_minimum_above_its_maximum_falls_back_to_both_standards(string min, double minValue, string max, double maxValue)
    {
        var result = BalanceFile.Parse($$"""{ "bat": { "{{min}}": {{minValue.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "{{max}}": {{maxValue.ToString(System.Globalization.CultureInfo.InvariantCulture)}} } }""");

        Assert.Equal(Balance.Default.Bat, result.Balance.Bat);
        Assert.Contains(result.Warnings, w => w.Contains($"bat.{min}") && w.Contains($"bat.{max}"));
    }

    [Fact]
    public void A_variant_maximum_below_its_chance_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "variants": { "ghoul": { "chance": 0.3, "maxChance": 0.2 } } }""");

        Assert.Equal(Balance.Default.Variants, result.Balance.Variants);
        Assert.Contains(result.Warnings, w => w.Contains("variants.ghoul.chance") && w.Contains("variants.ghoul.maxChance"));
    }

    [Fact]
    public void A_near_distance_beyond_the_hearing_range_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "hearing": { "nearDistance": 12, "range": 10 } }""");

        Assert.Equal(Balance.Default.Hearing, result.Balance.Hearing);
        Assert.Contains(result.Warnings, w => w.Contains("hearing.nearDistance") && w.Contains("hearing.range"));
    }

    [Fact]
    public void A_near_distance_as_far_as_the_hearing_range_is_allowed()
    {
        var result = BalanceFile.Parse("""{ "hearing": { "nearDistance": 10, "range": 10 } }""");

        Assert.Equal(10f, result.Balance.Hearing.NearDistance);
        Assert.Equal(10f, result.Balance.Hearing.Range);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void More_minimum_than_maximum_combat_rooms_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "layout": { "combatRoomsMin": 9, "combatRoomsMax": 4 } }""");

        Assert.Equal(Balance.Default.Layout, result.Balance.Layout);
        Assert.Contains(result.Warnings, w => w.Contains("layout.combatRoomsMin") && w.Contains("layout.combatRoomsMax"));
    }

    [Theory]
    [InlineData("ghoulMin", "ghoulMax")]
    [InlineData("batMin", "batMax")]
    public void More_minimum_than_maximum_silver_falls_back_to_both_standards(string min, string max)
    {
        var result = BalanceFile.Parse($$"""{ "silver": { "{{min}}": 5, "{{max}}": 2 } }""");

        Assert.Equal(Balance.Default.Silver, result.Balance.Silver);
        Assert.Contains(result.Warnings, w => w.Contains($"silver.{min}") && w.Contains($"silver.{max}"));
    }

    [Fact]
    public void Negative_silver_falls_back_to_its_standard_and_no_silver_is_fine()
    {
        var result = BalanceFile.Parse("""{ "silver": { "ghoulMin": -1, "batMin": 0, "batMax": 0, "batChance": 0 } }""");

        Assert.Equal(Balance.Default.Silver.GhoulMin, result.Balance.Silver.GhoulMin);
        Assert.Contains(result.Warnings, w => w.Contains("silver.ghoulMin"));
        Assert.Equal(0, result.Balance.Silver.BatMin);
        Assert.Equal(0, result.Balance.Silver.BatMax);
        Assert.Equal(0f, result.Balance.Silver.BatChance);
        Assert.DoesNotContain(result.Warnings, w => w.Contains("silver.bat"));
    }

    [Fact]
    public void A_chest_place_written_in_part_keeps_the_other_standards_of_its_own_place()
    {
        var result = BalanceFile.Parse("""{ "chests": { "treasure": { "lockedChance": 0.5, "locked": { "rare": 0.3 } } } }""");

        var standard = Balance.Default.Chests;
        Assert.Equal(
            standard.Treasure with { LockedChance = 0.5f, Locked = standard.Treasure.Locked with { Rare = 0.3f } },
            result.Balance.Chests.Treasure);
        Assert.Equal(standard.Secret, result.Balance.Chests.Secret);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("""{ "chests": { "treasureChestsMax": -1 } }""", "chests.treasureChestsMax")]
    [InlineData("""{ "chests": { "treasure": { "lockedChance": 2 } } }""", "chests.treasure.lockedChance")]
    [InlineData("""{ "chests": { "treasure": { "open": { "common": -1.1 } } } }""", "chests.treasure.open.common")]
    [InlineData("""{ "chests": { "secret": { "locked": { "epic": -5 } } } }""", "chests.secret.locked.epic")]
    [InlineData("""{ "chests": { "equipmentChance": { "vampiric": 1.5 } } }""", "chests.equipmentChance.vampiric")]
    [InlineData("""{ "chests": { "equipmentChance": { "common": -0.1 } } }""", "chests.equipmentChance.common")]
    [InlineData("""{ "chests": { "treasure": { "open": { "vampiric": 0.1 } } } }""", "chests.treasure.open.vampiric")]
    public void Wrong_chest_values_fall_back_to_their_standard(string json, string name)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default.Chests, result.Balance.Chests);
        Assert.Contains(result.Warnings, w => w.Contains(name));
    }

    [Fact]
    public void More_minimum_than_maximum_warden_silver_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "silver": { "cryptWardenMin": 90, "cryptWardenMax": 50, "ghoulMin": 4, "ghoulMax": 6 } }""");

        Assert.Equal(Balance.Default.Silver with { GhoulMin = 4, GhoulMax = 6 }, result.Balance.Silver);
        Assert.Contains(result.Warnings, w => w.Contains("silver.cryptWardenMin") && w.Contains("silver.cryptWardenMax"));
    }

    [Fact]
    public void More_minimum_than_maximum_warden_vials_fall_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "drops": { "cryptWardenVialsMin": 5, "cryptWardenVialsMax": 2 } }""");

        Assert.Equal(Balance.Default.Drops, result.Balance.Drops);
        Assert.Contains(result.Warnings, w => w.Contains("drops.cryptWardenVialsMin") && w.Contains("drops.cryptWardenVialsMax"));
    }

    [Theory]
    [InlineData("""{ "keys": { "cryptWardenChance": 1.5 } }""", "keys.cryptWardenChance")]
    [InlineData("""{ "keys": { "cryptWardenChance": -0.1 } }""", "keys.cryptWardenChance")]
    [InlineData("""{ "keys": { "roomChance": 2 } }""", "keys.roomChance")]
    [InlineData("""{ "keys": { "crossbowSkeletonChance": 1.5 } }""", "keys.crossbowSkeletonChance")]
    [InlineData("""{ "keys": { "crossbowSkeletonChance": -0.1 } }""", "keys.crossbowSkeletonChance")]
    public void Wrong_key_chances_fall_back_to_the_standard(string json, string name)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default.Keys, result.Balance.Keys);
        Assert.Contains(result.Warnings, w => w.Contains(name));
    }

    [Fact]
    public void The_removed_chest_kinds_and_their_silver_and_vial_keys_are_reported_and_change_nothing()
    {
        // Issue #1306: the four chest kinds are gone, and with them the place of the silver and vial keys of issue #1304.
        var result = BalanceFile.Parse("""{ "chests": { "king": { "silverMin": 40, "silverMax": 60, "bloodVialChance": 0.5 }, "beggar": { "secretShare": 0 } } }""");

        Assert.Equal(Balance.Default.Chests, result.Balance.Chests);
        Assert.Contains(result.Warnings, w => w.Contains("chests.king"));
        Assert.Contains(result.Warnings, w => w.Contains("chests.beggar"));
    }

    [Fact]
    public void The_removed_combat_room_chest_keys_are_reported_and_change_nothing()
    {
        // Issue #1568: chests stand only in treasure and secret rooms; a file that still asks for combat room chests is told.
        var result = BalanceFile.Parse("""{ "chests": { "combatRoomChance": 1, "combat": { "lockedChance": 0.5 } } }""");

        Assert.Equal(Balance.Default.Chests, result.Balance.Chests);
        Assert.Contains(result.Warnings, w => w.Contains("'chests.combatRoomChance'"));
        Assert.Contains(result.Warnings, w => w.Contains("'chests.combat'"));
    }

    [Fact]
    public void Chests_may_hold_nothing()
    {
        var result = BalanceFile.Parse("""
            { "chests": {
              "secret": { "lockedChance": 0,
                "open": { "common": 0, "rare": 0, "epic": 0, "legendary": 0, "vampiric": 0 },
                "locked": { "common": 0, "rare": 0, "epic": 0, "legendary": 0, "vampiric": 0 } },
              "equipmentChance": { "common": 0, "rare": 0, "epic": 0, "legendary": 0, "vampiric": 0 } } }
            """);

        Assert.Equal(new ChestPlaceBalance(), result.Balance.Chests.Secret);
        Assert.Equal(new ItemTierValues(), result.Balance.Chests.EquipmentChance);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Levels_may_have_no_treasure_rooms_and_treasure_rooms_no_chests()
    {
        var result = BalanceFile.Parse("""
            { "layout": { "treasureRooms": 0 }, "chests": { "treasureChestsMin": 0, "treasureChestsMax": 0 } }
            """);

        Assert.Equal(0, result.Balance.Layout.TreasureRooms);
        Assert.Equal(0, result.Balance.Chests.TreasureChestsMax);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Levels_may_have_no_secret_room()
    {
        var result = BalanceFile.Parse("""{ "layout": { "secretRooms": 0 } }""");

        Assert.Equal(0, result.Balance.Layout.SecretRooms);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_charged_knockback_shorter_than_the_plain_one_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "club": { "knockback": 8, "chargedKnockback": 2 } }""");

        Assert.Equal(Balance.Default.Club, result.Balance.Club);
        Assert.Contains(result.Warnings, w => w.Contains("club.knockback") && w.Contains("club.chargedKnockback"));
    }

    [Fact]
    public void A_flame_pulse_longer_than_the_flame_falls_back_to_both_standards()
    {
        // Issue #507: a flame shorter than one pulse would burn without ever dealing damage.
        var result = BalanceFile.Parse("""{ "statusEffects": { "cleansingFlame": { "seconds": 1, "tickSeconds": 1.5 } } }""");

        Assert.Equal(Balance.Default.StatusEffects.CleansingFlame, result.Balance.StatusEffects.CleansingFlame);
        Assert.Contains(result.Warnings, w => w.Contains("statusEffects.cleansingFlame.tickSeconds") && w.Contains("statusEffects.cleansingFlame.seconds"));
    }

    [Fact]
    public void A_flame_pulse_above_its_limit_falls_back_to_its_standard_alone()
    {
        // Seconds long enough that the pulse stays shorter than the flame: only the limit of the pulse is at fault.
        var result = BalanceFile.Parse("""{ "statusEffects": { "cleansingFlame": { "seconds": 10, "tickSeconds": 6 } } }""");

        Assert.Equal(Balance.Default.StatusEffects.CleansingFlame.TickSeconds, result.Balance.StatusEffects.CleansingFlame.TickSeconds);
        Assert.Equal(10f, result.Balance.StatusEffects.CleansingFlame.Seconds);
        Assert.Contains(result.Warnings, w => w.Contains("statusEffects.cleansingFlame.tickSeconds"));
        Assert.DoesNotContain(result.Warnings, w => w.Contains("statusEffects.cleansingFlame.seconds"));
    }

    [Theory]
    [InlineData("seconds")]
    [InlineData("damagePerSecond")]
    [InlineData("tickSeconds")]
    public void A_flame_value_of_zero_falls_back_to_its_standard(string name)
    {
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "cleansingFlame": { "{{name}}": 0 } } }""");

        Assert.Equal(Balance.Default.StatusEffects.CleansingFlame, result.Balance.StatusEffects.CleansingFlame);
        Assert.Contains(result.Warnings, w => w.Contains($"statusEffects.cleansingFlame.{name}"));
    }

    [Fact]
    public void Flame_values_within_their_limits_are_read()
    {
        var result = BalanceFile.Parse("""{ "statusEffects": { "cleansingFlame": { "seconds": 4, "damagePerSecond": 8, "tickSeconds": 0.25 } } }""");

        Assert.Equal(new CleansingFlameBalance { Seconds = 4f, DamagePerSecond = 8f, TickSeconds = 0.25f }, result.Balance.StatusEffects.CleansingFlame);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("slow", "0")]       // a chill that slows nothing
    [InlineData("slow", "-0.2")]    // one that would speed the enemy up
    [InlineData("seconds", "0")]
    [InlineData("seconds", "-2")]
    public void A_chill_value_of_zero_or_below_falls_back_to_its_standard(string name, string value)
    {
        // Issue #508.
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "graveChill": { "{{name}}": {{value}} } } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains($"statusEffects.graveChill.{name}"));
    }

    [Fact]
    public void Chill_values_within_their_limits_are_read()
    {
        var result = BalanceFile.Parse("""{ "statusEffects": { "graveChill": { "slow": 0.5, "seconds": 4 } } }""");

        Assert.Equal(new GraveChillBalance { Slow = 0.5f, Seconds = 4f }, result.Balance.StatusEffects.GraveChill);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("light", "seconds", "0")]
    [InlineData("heavy", "seconds", "-0.5")]
    [InlineData("boss", "graceSeconds", "0")]   // without a time of grace he could be held in a loop
    [InlineData("light", "graceSeconds", "-1")]
    public void A_stagger_value_of_zero_or_below_falls_back_to_its_standard(string weight, string name, string value)
    {
        // Issue #1086.
        var result = BalanceFile.Parse($$"""{ "stagger": { "{{weight}}": { "{{name}}": {{value}} } } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains($"stagger.{weight}.{name}"));
    }

    [Fact]
    public void The_stagger_of_every_class_can_be_set_in_the_file()
    {
        // Issue #1086: the seconds must stay adjustable afterwards.
        var result = BalanceFile.Parse("""
            { "stagger": {
                "light": { "seconds": 0.4, "graceSeconds": 2 },
                "heavy": { "seconds": 0.7, "graceSeconds": 2.5 },
                "boss": { "seconds": 1, "graceSeconds": 3 } } }
            """);

        Assert.Empty(result.Warnings);
        Assert.Equal(
            new StaggerBalance
            {
                Light = new StaggerStep { Seconds = 0.4f, GraceSeconds = 2f },
                Heavy = new StaggerStep { Seconds = 0.7f, GraceSeconds = 2.5f },
                Boss = new StaggerStep { Seconds = 1f, GraceSeconds = 3f },
            },
            result.Balance.Stagger);
    }

    [Fact]
    public void The_values_of_the_counter_are_read_and_0_is_no_push()
    {
        // Issue #1087: balance.json promises 0 for each of the three pushes, and the warden's factor reaches it.
        var result = BalanceFile.Parse("""
            {
              "counter": { "window": 0.45, "minCharge": 0.8, "knockback": 0, "knockbackTime": 0.4 },
              "weight": { "heavyKnockbackMax": 0 },
              "cryptWarden": { "knockbackFactor": 0 }
            }
            """);

        Assert.Empty(result.Warnings);
        Assert.Equal(new CounterBalance { Window = 0.45f, MinCharge = 0.8f, Knockback = 0f, KnockbackTime = 0.4f }, result.Balance.Counter);
        Assert.Equal(0f, result.Balance.Weight.KnockbackMax(WeightClass.Heavy));
        Assert.Equal(0f, new CryptWarden(1, Vector3.Zero, balance: result.Balance).Knockback.Factor);
    }

    [Fact]
    public void The_damage_the_least_path_and_the_shove_of_an_impact_may_be_zero()
    {
        // Issue #1035: "0 = no damage, any path counts, not moved" is promised in balance.json.
        var result = BalanceFile.Parse("""{ "impact": { "wallDamage": 0, "enemyDamage": 0, "minPathLeft": 0, "shove": 0 } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(Balance.Default.Impact with { WallDamage = 0, EnemyDamage = 0, MinPathLeft = 0f, Shove = 0f }, result.Balance.Impact);
    }

    [Theory]
    [InlineData("""{ "impact": { "wallDamage": -1 } }""", "impact.wallDamage")]
    [InlineData("""{ "impact": { "enemyDamage": -1 } }""", "impact.enemyDamage")]
    [InlineData("""{ "impact": { "minPathLeft": -0.1 } }""", "impact.minPathLeft")]
    [InlineData("""{ "impact": { "shove": -1 } }""", "impact.shove")]
    [InlineData("""{ "impact": { "shoveTime": 0 } }""", "impact.shoveTime")]
    [InlineData("""{ "impact": { "shoveTime": 5.5 } }""", "impact.shoveTime")]
    public void An_impact_value_out_of_its_range_falls_back_to_its_standard(string json, string name)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains(name));
    }

    [Theory]
    [InlineData("""{ "counter": { "window": 0 } }""", "counter.window")]
    [InlineData("""{ "counter": { "window": 5.5 } }""", "counter.window")]
    [InlineData("""{ "counter": { "minCharge": 0 } }""", "counter.minCharge")]
    [InlineData("""{ "counter": { "minCharge": 1.1 } }""", "counter.minCharge")]
    [InlineData("""{ "counter": { "knockback": -1 } }""", "counter.knockback")]
    [InlineData("""{ "counter": { "knockbackTime": 0 } }""", "counter.knockbackTime")]
    [InlineData("""{ "counter": { "knockbackTime": 5.5 } }""", "counter.knockbackTime")]
    [InlineData("""{ "weight": { "heavyKnockbackMax": -0.1 } }""", "weight.heavyKnockbackMax")]
    [InlineData("""{ "cryptWarden": { "knockbackFactor": -1 } }""", "cryptWarden.knockbackFactor")]
    public void A_counter_value_out_of_its_range_falls_back_to_its_standard(string json, string name)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains(name));
    }

    [Theory]
    [InlineData("seconds", "0")]
    [InlineData("seconds", "-0.5")]
    [InlineData("gormSlow", "0")]      // a stun Gorm would not feel
    [InlineData("gormSlow", "-0.2")]   // one that would speed him up
    [InlineData("gormSlow", "-1")]
    [InlineData("gormSlow", "-5")]
    public void A_stun_value_of_zero_or_below_falls_back_to_its_standard(string name, string value)
    {
        // Issue #509.
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "stun": { "{{name}}": {{value}} } } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains($"statusEffects.stun.{name}"));
    }

    [Theory]
    [InlineData("stun")]
    [InlineData("graveChill")]
    public void A_gorm_slow_that_would_stop_him_falls_back_to_its_standard(string section)
    {
        // Issue #1594: a slow of 100 % would stand him still, as a stun did before.
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "{{section}}": { "gormSlow": 1 } } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains($"statusEffects.{section}.gormSlow"));
    }

    [Theory]
    [InlineData(0.3, 0.05)]
    [InlineData(5, 0.99)]     // both limits at their edge
    [InlineData(1, 0.5)]
    public void Stun_values_within_their_limits_are_read(double seconds, double gormSlow)
    {
        var json = string.Create(
            CultureInfo.InvariantCulture,
            $$"""{ "statusEffects": { "stun": { "seconds": {{seconds}}, "gormSlow": {{gormSlow}} } } }""");
        var result = BalanceFile.Parse(json);

        Assert.Equal(new StunBalance { Seconds = (float)seconds, GormSlow = (float)gormSlow }, result.Balance.StatusEffects.Stun);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("0")]       // a Leech that heals nothing
    [InlineData("-0.1")]    // one that would hurt the attacker
    public void A_leech_share_of_zero_or_below_falls_back_to_its_standard(string value)
    {
        // Issue #510.
        var result = BalanceFile.Parse($$"""{ "statusEffects": { "leech": { "share": {{value}} } } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("statusEffects.leech.share"));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.1)]
    [InlineData(1)]         // all the damage back as health: the edge, still allowed
    public void A_leech_share_within_its_limits_is_read(double share)
    {
        var json = string.Create(CultureInfo.InvariantCulture, $$"""{ "statusEffects": { "leech": { "share": {{share}} } } }""");
        var result = BalanceFile.Parse(json);

        Assert.Equal(new LeechBalance { Share = (float)share }, result.Balance.StatusEffects.Leech);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData(2.0, 0.75)]   // 120 ticks, pulse 45: two pulses, 30 ticks burn for nothing
    [InlineData(2.0, 0.3)]    // 120 ticks, pulse 18
    [InlineData(1.0, 0.4)]    // 60 ticks, pulse 24
    [InlineData(3.0, 0.7)]    // 180 ticks, pulse 42
    public void A_flame_that_is_not_a_whole_number_of_pulses_falls_back_to_both_standards(double seconds, double tickSeconds)
    {
        // Issue #507 (review of PR #769): the ticks after the last pulse would burn for nothing - damage would be lost.
        var json = FormattableString.Invariant($$"""{ "statusEffects": { "cleansingFlame": { "seconds": {{seconds}}, "damagePerSecond": 7, "tickSeconds": {{tickSeconds}} } } }""");

        var result = BalanceFile.Parse(json);

        var flame = result.Balance.StatusEffects.CleansingFlame;
        Assert.Equal(Balance.Default.StatusEffects.CleansingFlame.Seconds, flame.Seconds);
        Assert.Equal(Balance.Default.StatusEffects.CleansingFlame.TickSeconds, flame.TickSeconds);
        Assert.Equal(7f, flame.DamagePerSecond);
        var warning = Assert.Single(result.Warnings);
        Assert.Contains("statusEffects.cleansingFlame.seconds", warning);
        Assert.Contains("statusEffects.cleansingFlame.tickSeconds", warning);
    }

    [Theory]
    [InlineData(1.0, 0.3333)]   // in seconds not a whole number of pulses, in ticks 60 = 3 x 20
    [InlineData(1.004, 0.5)]    // 60.24 ticks round to 60 = 2 x 30
    [InlineData(1.0, 0.001)]    // a pulse shorter than a tick is one tick: every tick a pulse
    public void A_flame_is_measured_in_the_ticks_the_game_runs_not_in_seconds(double seconds, double tickSeconds)
    {
        var json = FormattableString.Invariant($$"""{ "statusEffects": { "cleansingFlame": { "seconds": {{seconds}}, "tickSeconds": {{tickSeconds}} } } }""");

        var result = BalanceFile.Parse(json);

        Assert.Empty(result.Warnings);
        Assert.Equal((float)seconds, result.Balance.StatusEffects.CleansingFlame.Seconds);
        Assert.Equal((float)tickSeconds, result.Balance.StatusEffects.CleansingFlame.TickSeconds);
    }

    [Fact]
    public void A_melee_weapon_may_have_no_knockback()
    {
        var result = BalanceFile.Parse("""{ "club": { "knockback": 0, "chargedKnockback": 0 } }""");

        Assert.Equal(0f, result.Balance.Club.Knockback);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void More_minimum_than_maximum_treasure_chests_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "chests": { "treasureChestsMin": 3, "treasureChestsMax": 1 } }""");

        Assert.Equal(Balance.Default.Chests, result.Balance.Chests);
        Assert.Contains(result.Warnings, w => w.Contains("chests.treasureChestsMin") && w.Contains("chests.treasureChestsMax"));
    }

    [Fact]
    public void A_crossbow_skeleton_may_never_drop_a_key()
    {
        var result = BalanceFile.Parse("""{ "keys": { "crossbowSkeletonChance": 0 } }""");

        Assert.Equal(Balance.Default.Keys with { CrossbowSkeletonChance = 0f }, result.Balance.Keys);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Keys_may_never_drop()
    {
        var result = BalanceFile.Parse("""{ "keys": { "roomChance": 0, "enemyChance": 0, "cryptWardenChance": 0 } }""");

        Assert.Equal(new KeysBalance { RoomChance = 0f, EnemyChance = 0f, CryptWardenChance = 0f }, result.Balance.Keys);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Ghoul_variants_may_be_switched_off_and_keep_no_key()
    {
        var result = BalanceFile.Parse("""{ "variants": { "ghoul": { "chance": 0, "chancePerStep": 0, "maxChance": 0, "keyChance": 0, "minDistance": 0 } } }""");

        Assert.Equal(0f, result.Balance.Variants.Ghoul.Chance);
        Assert.Equal(0f, result.Balance.Variants.Ghoul.KeyChance);
        Assert.Equal(0, result.Balance.Variants.Ghoul.MinDistance);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("healthFactor")]
    [InlineData("damageFactor")]
    [InlineData("sizeFactor")]
    [InlineData("bodyFactor")]
    [InlineData("reachFactor")]
    public void A_variant_factor_of_zero_or_less_falls_back_to_its_standard(string name)
    {
        var result = BalanceFile.Parse("{ \"variants\": { \"ghoul\": { \"" + name + "\": 0 } } }");

        Assert.Equal(Balance.Default.Variants, result.Balance.Variants);
        Assert.Contains(result.Warnings, w => w.Contains("variants.ghoul." + name));
    }

    [Fact]
    public void A_variant_body_wider_than_the_widest_figure_falls_back_to_its_standard()
    {
        var tooWide = (BodySizes.Gorm.Radius / BodySizes.Ghoul.Radius) + 0.5f;

        var result = BalanceFile.Parse("{ \"variants\": { \"ghoul\": { \"bodyFactor\": " + tooWide.ToString(System.Globalization.CultureInfo.InvariantCulture) + " } } }");

        Assert.Equal(Balance.Default.Variants.Ghoul.BodyFactor, result.Balance.Variants.Ghoul.BodyFactor);
        Assert.Contains(result.Warnings, w => w.Contains("variants.ghoul.bodyFactor"));
    }

    [Fact]
    public void A_variant_body_exactly_as_wide_as_the_widest_figure_is_taken_and_a_hair_more_is_not()
    {
        var limit = BodySizes.Gorm.Radius / BodySizes.Ghoul.Radius;

        var atLimit = BalanceFile.Parse("{ \"variants\": { \"ghoul\": { \"bodyFactor\": " + limit.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " } } }");
        var above = BalanceFile.Parse("{ \"variants\": { \"ghoul\": { \"bodyFactor\": " + (limit * 1.01f).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " } } }");

        Assert.Equal(limit, atLimit.Balance.Variants.Ghoul.BodyFactor);
        Assert.DoesNotContain(atLimit.Warnings, w => w.Contains("variants.ghoul.bodyFactor"));
        Assert.Equal(Balance.Default.Variants.Ghoul.BodyFactor, above.Balance.Variants.Ghoul.BodyFactor);
        Assert.Contains(above.Warnings, w => w.Contains("variants.ghoul.bodyFactor"));
    }

    [Fact]
    public void The_variant_values_of_a_file_arrive_in_the_balance()
    {
        var result = BalanceFile.Parse("""{ "variants": { "ghoul": { "minDistance": 3, "chance": 0.3, "healthFactor": 4, "keyChance": 0.9 } } }""");

        Assert.Equal(3, result.Balance.Variants.Ghoul.MinDistance);
        Assert.Equal(0.3f, result.Balance.Variants.Ghoul.Chance);
        Assert.Equal(4f, result.Balance.Variants.Ghoul.HealthFactor);
        Assert.Equal(0.9f, result.Balance.Variants.Ghoul.KeyChance);
        Assert.Equal(Balance.Default.Variants.Ghoul.DamageFactor, result.Balance.Variants.Ghoul.DamageFactor);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Gorm_s_stones_may_be_switched_off()
    {
        var result = BalanceFile.Parse("""{ "gorm": { "stoneCount": 0, "stoneDamage": 0 } }""");

        Assert.Equal(Balance.Default.Gorm with { StoneCount = 0, StoneDamage = 0 }, result.Balance.Gorm);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed()
    {
        var result = BalanceFile.Parse("""
            {
              // Faster ghouls for a test.
              "ghoul": { "speed": 6, },
            }
            """);

        Assert.Equal(6f, result.Balance.Ghoul.Speed);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void A_missing_file_gives_the_standard_values_and_a_warning()
    {
        var result = BalanceFile.Load(Path.Combine(Path.GetTempPath(), "silver-and-ash-no-such-file.json"));

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("silver-and-ash-no-such-file.json"));
    }

    [Fact]
    public void It_reads_the_level_costs_as_a_table()
    {
        // Issue #503: the rows replace the standard table as a whole.
        var result = BalanceFile.Parse("""{ "experience": { "levelCosts": [ { "fromLevel": 0, "cost": 50 }, { "fromLevel": 5, "cost": 80 } ] } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal([new LevelCost(0, 50), new LevelCost(5, 80)], result.Balance.Experience.LevelCosts);
        Assert.Equal(Balance.Default.Experience.Ghoul, result.Balance.Experience.Ghoul);
    }

    [Fact]
    public void Without_level_costs_the_standard_table_stays()
    {
        var result = BalanceFile.Parse("""{ "experience": { "ghoul": 40 } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(Balance.Default.Experience.LevelCosts, result.Balance.Experience.LevelCosts);
    }

    [Fact]
    public void An_empty_table_of_level_costs_is_refused()
    {
        var result = BalanceFile.Parse("""{ "experience": { "levelCosts": [] } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts") && w.Contains("empty"));
    }

    [Fact]
    public void A_table_of_level_costs_that_is_null_is_refused()
    {
        var result = BalanceFile.Parse("""{ "experience": { "levelCosts": null } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts") && w.Contains("empty"));
    }

    [Fact]
    public void A_row_of_level_costs_that_is_null_is_refused()
    {
        var result = BalanceFile.Parse("""{ "experience": { "levelCosts": [ { "fromLevel": 0, "cost": 50 }, null ] } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts") && w.Contains("empty row"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Level_costs_that_do_not_start_at_level_zero_are_refused(int first)
    {
        // Below the first row a level would cost nothing - the player would stay on level 0 forever.
        var result = BalanceFile.Parse($$"""{ "experience": { "levelCosts": [ { "fromLevel": {{first}}, "cost": 50 }, { "fromLevel": 5, "cost": 80 } ] } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts") && w.Contains("start at level 0"));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(5, 5)]
    public void Level_costs_whose_thresholds_do_not_rise_are_refused(int second, int third)
    {
        var result = BalanceFile.Parse($$"""
            { "experience": { "levelCosts": [
              { "fromLevel": 0, "cost": 50 }, { "fromLevel": {{second}}, "cost": 80 }, { "fromLevel": {{third}}, "cost": 90 } ] } }
            """);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts") && w.Contains("rise"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Level_costs_of_nothing_or_less_are_refused(int cost)
    {
        // A level that costs nothing would never be climbed (Player.AddExperience stops there).
        var result = BalanceFile.Parse($$"""{ "experience": { "levelCosts": [ { "fromLevel": 0, "cost": 50 }, { "fromLevel": 5, "cost": {{cost}} } ] } }""");

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts") && w.Contains("cost above 0"));
    }

    [Fact]
    public void A_refused_table_of_level_costs_keeps_the_other_experience_values()
    {
        var result = BalanceFile.Parse("""{ "experience": { "ghoul": 40, "levelCosts": [] } }""");

        Assert.Equal(40, result.Balance.Experience.Ghoul);
        Assert.Equal(Balance.Default.Experience.LevelCosts, result.Balance.Experience.LevelCosts);
    }

    [Fact]
    public void A_misspelled_name_in_a_row_of_level_costs_is_reported()
    {
        // The row then lacks its cost (0) and the table is refused as well.
        var result = BalanceFile.Parse("""{ "experience": { "levelCosts": [ { "fromLevel": 0, "cots": 50 } ] } }""");

        Assert.Contains(result.Warnings, w => w.Contains("experience.levelCosts[0].cots"));
        Assert.Equal(Balance.Default.Experience.LevelCosts, result.Balance.Experience.LevelCosts);
    }

    [Fact]
    public void Refusing_a_table_of_level_costs_leaves_the_standard_values_untouched()
    {
        // The standard table is handed over, not changed - the next file still sees the same standard.
        var before = Balance.Default.Experience.LevelCosts.ToList();

        BalanceFile.Parse("""{ "experience": { "levelCosts": [ { "fromLevel": 3, "cost": 0 } ] } }""");

        Assert.Equal(before, Balance.Default.Experience.LevelCosts);
    }

    [Fact]
    public void The_shipped_file_holds_exactly_the_standard_values()
    {
        // Otherwise the game would play differently from what the tests check.
        var result = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Empty(result.Warnings);
        Assert.Equal(Balance.Default, result.Balance);
    }

    [Fact]
    public void The_shipped_file_lists_every_value()
    {
        // A value that is missing from the file still works (standard), but nobody would know it can be changed.
        var text = File.ReadAllText(RepositoryFiles.Find("assets/balance.json"));
        using var file = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

        var missing = SettableNames(typeof(Balance), string.Empty)
            .Where(path => !Has(file.RootElement, path.Split('.')))
            .ToList();

        Assert.Empty(missing);
    }

    private static IEnumerable<string> SettableNames(Type type, string prefix)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.SetMethod is not null))
        {
            var name = prefix + JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            if (property.PropertyType.Namespace == typeof(Balance).Namespace && property.PropertyType.IsClass)
            {
                foreach (var inner in SettableNames(property.PropertyType, name + "."))
                {
                    yield return inner;
                }
            }
            else
            {
                yield return name;
            }
        }
    }

    private static bool Has(JsonElement element, string[] path) =>
        path.Length == 0 || (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(path[0], out var child) && Has(child, path[1..]));
}
