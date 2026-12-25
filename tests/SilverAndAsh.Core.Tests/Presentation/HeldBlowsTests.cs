using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The blows of the axe that wait for their edge (<see cref="HeldBlows"/>, issue #1541): flash, sound, life bar and death come with the
/// impact, 8.4 ticks after the swing - only in the picture and only for the axe and the blade (issue #1583, <see cref="BladeBlowsTests"/>).
/// The rules deal the damage in the tick of the swing.
/// </summary>
public class HeldBlowsTests
{
    private const int Target = 7;
    private const int FullHealth = 100;
    private const int TicksToImpact = 8;    // 8.4, in whole ticks: the frame in which the hit-stop begins to hold
    private const float Tolerance = 0.0001f;

    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly float ToImpact = HitStop.SecondsToImpact(WeaponKind.HuntersAxe, Balance.Default.HuntersAxe.Cooldown);

    private static GameEvent[] Struck(Weapon weapon, int damage = 40, int player = 0) =>
        [new GhoulHit(Target, damage), new TargetHitBy(Target, player, weapon)];

    private static void Read(HeldBlows blows, long tick, params GameEvent[] events) =>
        blows.Read(events, tick, ToImpact, _ => FullHealth);

    // The bar as drawn; share: what Core says, the health after everything that has hit so far.
    private static float Bar(HeldBlows blows, float share, int target = Target) =>
        Assert.Single(blows.Bars([new EnemyLifeBar(target, EnemyClass.Normal, share, Vector3.Zero, 2f)])).Share;

    private static GameWorld World(WeaponKind weapon, int ghoulHealth, string map = "P\nG")
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = ghoulHealth } });
        world.Player.EquipMelee(weapon);
        return world;
    }

    [Fact]
    public void The_rules_deal_the_damage_of_the_axe_in_the_tick_of_the_swing_and_the_waiting_picture_changes_nothing()
    {
        // The same world twice, once read as the game does: not one event and not one point of health is different.
        var (plain, read) = (World(WeaponKind.HuntersAxe, 10_000), World(WeaponKind.HuntersAxe, 10_000));
        var blows = new HeldBlows(read.Player.Id);
        for (var tick = 0; tick < 40; tick++)
        {
            var input = tick == 0 ? Melee : PlayerInput.None;
            var expected = Run(plain, input, 1);
            var actual = Run(read, input, 1);
            blows.Read(read, ToImpact);

            Assert.Equal(expected, actual);
            Assert.Equal(plain.Ghouls[0].Health, read.Ghouls[0].Health);
            Assert.Equal(actual.Any(e => e is MeleeSwung), actual.Any(e => e is GhoulHit));
        }

        Assert.Equal(10_000 - Balance.Default.HuntersAxe.Damage, read.Ghouls[0].Health);
    }

    [Fact]
    public void In_the_game_the_hit_of_the_axe_is_shown_in_the_frame_in_which_the_hit_stop_begins_to_hold()
    {
        var world = World(WeaponKind.HuntersAxe, 10_000);
        var blows = new HeldBlows(world.Player.Id);
        var hold = new HitStop(world.Player.Id, HitStopSettings.Default);
        var (swung, shown, held) = (-1, -1, -1);
        for (var tick = 0; tick < 40; tick++)
        {
            var events = Run(world, tick == 0 ? Melee : PlayerInput.None, 1);
            blows.Read(world, ToImpact);
            events.ForEach(e => hold.OnEvent(e, ToImpact));
            hold.Step(SimulationClock.SecondsPerTick);
            swung = swung < 0 && events.Any(e => e is MeleeSwung) ? tick : swung;
            shown = shown < 0 && blows.Shown.Any(e => e is GhoulHit) ? tick : shown;
            held = held < 0 && hold.SecondsFor(world.Ghouls[0].Id) < SimulationClock.SecondsPerTick - Tolerance ? tick : held;
        }

        Assert.True(swung >= 0);
        Assert.Equal(swung + TicksToImpact, shown);
        Assert.Equal(held, shown);
    }

    [Fact]
    public void The_life_bar_goes_down_with_the_impact_of_the_axe()
    {
        var blows = new HeldBlows(0);
        Read(blows, 100, Struck(Weapon.HuntersAxe));
        Assert.Empty(blows.Shown);
        for (var tick = 101; tick < 100 + TicksToImpact; tick++)
        {
            Read(blows, tick);
            Assert.Equal(1f, Bar(blows, 0.6f), Tolerance);
            Assert.Equal(0.3f, Bar(blows, 0.3f, target: Target + 1), Tolerance);
        }

        Read(blows, 100 + TicksToImpact);

        Assert.Equal(0.6f, Bar(blows, 0.6f), Tolerance);
        Assert.Equal(Struck(Weapon.HuntersAxe), blows.Shown);
        Assert.Equal(Struck(Weapon.HuntersAxe), blows.Heard);
        Read(blows, 101 + TicksToImpact);
        Assert.Empty(blows.Shown);
    }

    [Theory]
    [InlineData(Weapon.Club)]
    [InlineData(Weapon.Whip)]
    [InlineData(Weapon.Pistol)]
    [InlineData(Weapon.Rifle)]
    public void The_hits_of_every_other_weapon_are_shown_at_once(Weapon weapon)
    {
        var blows = new HeldBlows(0);

        Read(blows, 100, Struck(weapon));

        Assert.Equal(Struck(weapon), blows.Shown);
        Assert.Equal(0.6f, Bar(blows, 0.6f), Tolerance);
    }

    [Fact]
    public void Another_players_axe_does_not_wait_in_this_players_picture()
    {
        var blows = new HeldBlows(0);

        Read(blows, 100, Struck(Weapon.HuntersAxe, player: 1));

        Assert.Equal(Struck(Weapon.HuntersAxe, player: 1), blows.Shown);
        Assert.Equal(0.6f, Bar(blows, 0.6f), Tolerance);
    }

    [Fact]
    public void A_pistol_hit_while_the_axe_is_on_its_way_is_off_the_bar_at_once()
    {
        var blows = new HeldBlows(0);
        Read(blows, 100, Struck(Weapon.HuntersAxe));         // 100 -> 60, still shown as 100

        Read(blows, 103, Struck(Weapon.Pistol, damage: 15)); // 60 -> 45, shown as 85

        Assert.Equal(Struck(Weapon.Pistol, damage: 15), blows.Shown);
        Assert.Equal(0.85f, Bar(blows, 0.45f), Tolerance);
        Read(blows, 100 + TicksToImpact);
        Assert.Equal(0.45f, Bar(blows, 0.45f), Tolerance);
    }

    [Fact]
    public void An_enemy_the_blow_kills_keeps_its_bar_until_the_impact_and_its_death_is_heard_with_it()
    {
        var blows = new HeldBlows(0);
        var died = new GhoulDied(Target);

        Read(blows, 100, [.. Struck(Weapon.HuntersAxe, damage: 60), died]);

        // The ghoul's view knows at once (it falls from the pose it was alive in) and stands until then (HitStop.Stand).
        Assert.Equal([died], blows.Shown);
        Assert.Empty(blows.Heard);
        Assert.Equal([Target], blows.Doomed);
        for (var tick = 101; tick < 100 + TicksToImpact; tick++)
        {
            Assert.Equal(0.6f, Bar(blows, 0f), Tolerance);
            Read(blows, tick);
        }

        Assert.Equal(0.6f, Bar(blows, 0f), Tolerance);
        Read(blows, 100 + TicksToImpact);
        Assert.Equal(0f, Bar(blows, 0f), Tolerance);
        Assert.Equal(Struck(Weapon.HuntersAxe, damage: 60), blows.Shown);
        Assert.Equal([.. Struck(Weapon.HuntersAxe, damage: 60), died], blows.Heard);
        Assert.Empty(blows.Doomed);
    }

    [Fact]
    public void In_the_game_a_ghoul_the_axe_kills_shows_its_bar_as_before_the_blow_until_the_impact_and_never_again()
    {
        // Hurt before (10 of 100 left), so the blow of 80 takes much more than is left: the bar must not fill up either.
        var world = World(WeaponKind.HuntersAxe, ghoulHealth: 100);
        world.Ghouls[0].TakeDamage(90, []);
        var blows = new HeldBlows(world.Player.Id);
        var killedAt = -1;
        EnemyLifeBar? before = null;
        for (var tick = 0; tick < 40; tick++)
        {
            // The swing comes in the third tick: the picture has seen the ghoul alive, as in the game.
            killedAt = Run(world, tick == 2 ? Melee : PlayerInput.None, 1).Any(e => e is GhoulDied) ? tick : killedAt;
            blows.Read(world, ToImpact);
            var bars = blows.Bars(EnemyLifeBarLayout.Of(
                world, world.Player.Position + new Vector3(0f, 1.6f, 0f), Vector3.UnitZ, barsOn: true, timerLift: null, blows.StandOf));
            if (killedAt >= 0 && tick >= killedAt + TicksToImpact)
            {
                Assert.True(bars.Count == 0, $"tick {tick}: the dead ghoul still has a bar.");
                continue;
            }

            var bar = Assert.Single(bars);
            Assert.Equal(0.1f, bar.Share, Tolerance);
            Assert.True(killedAt < 0 || bar == before, $"tick {tick}: the bar of the doomed ghoul moved from {before} to {bar}.");
            before = bar;
        }

        Assert.True(killedAt >= 2);
    }

    [Fact]
    public void Killed_by_something_else_while_the_blow_is_on_its_way_it_dies_at_once_and_the_blow_is_shown_with_it()
    {
        var blows = new HeldBlows(0);
        var died = new GhoulDied(Target);
        Read(blows, 100, Struck(Weapon.HuntersAxe));

        Read(blows, 103, [.. Struck(Weapon.Pistol, damage: 60), died]);

        Assert.Equal([.. Struck(Weapon.Pistol, damage: 60), .. Struck(Weapon.HuntersAxe), died], blows.Shown);
        Assert.Empty(blows.Doomed);
        Read(blows, 100 + TicksToImpact);
        Assert.Empty(blows.Shown);
    }

    [Fact]
    public void Burning_to_death_does_not_wait_for_the_blow_either()
    {
        var blows = new HeldBlows(0);
        Read(blows, 100, Struck(Weapon.HuntersAxe));

        Read(blows, 103, new GhoulHit(Target, 60), new GhoulDied(Target));

        Assert.Contains(new GhoulDied(Target), blows.Shown);
        Assert.Contains(new GhoulDied(Target), blows.Heard);
        Assert.Empty(blows.Doomed);
    }

    [Fact]
    public void The_boss_bar_in_the_HUD_waits_like_the_others()
    {
        var world = World(WeaponKind.HuntersAxe, 100);
        var readout = HudReadout.Of(world, world.Player) with { Boss = new HudBoss("Gorm", 0.5f) };
        var blows = new HeldBlows(0);
        Read(blows, 100, new GormHit(Target, 10), new TargetHitBy(Target, 0, Weapon.HuntersAxe));

        Assert.Equal(0.6f, blows.Bars(readout, Target).Boss!.Value.Health, Tolerance);
        Assert.Equal(0.5f, blows.Bars(readout, Target + 1).Boss!.Value.Health, Tolerance);
        Assert.Equal(readout, blows.Bars(readout, null));
        Read(blows, 100 + TicksToImpact);
        Assert.Equal(0.5f, blows.Bars(readout, Target).Boss!.Value.Health, Tolerance);
    }

    [Fact]
    public void The_hit_is_heard_with_the_impact_and_the_swing_that_lands_makes_no_sound()
    {
        var (axe, swungAt) = Heard(WeaponKind.HuntersAxe, "P\nG");
        var (blade, bladeAt) = Heard(WeaponKind.SilverBlade, "P\nG");
        var (miss, missedAt) = Heard(WeaponKind.HuntersAxe, "P\n.");

        Assert.Equal(swungAt + TicksToImpact, axe.Single(cue => cue.Kind == SoundKind.AxeHit).Tick);
        Assert.DoesNotContain(axe, cue => cue.Kind == SoundKind.AxeSwing);
        Assert.Equal(missedAt, miss.Single(cue => cue.Kind == SoundKind.AxeSwing).Tick);

        // The blade too is heard when its point arrives, 9.17 ticks after the swing (issue #1583), and only once.
        Assert.Equal([(bladeAt + 9, SoundKind.Blade)], blade);
    }

    // The audible cues of one tap by tick, as the game's tick loop asks for them, and the tick of the swing.
    private static (List<(int Tick, SoundKind Kind)> Cues, int SwungAt) Heard(WeaponKind weapon, string map)
    {
        SoundKind[] ofTheWeapon = [SoundKind.AxeHit, SoundKind.AxeSwing, SoundKind.Blade, SoundKind.BladeSwing];
        var world = World(weapon, 10_000, map);
        var blows = new HeldBlows(world.Player.Id);
        var sounds = new SoundCues(world.Seed);
        var (cues, swungAt) = (new List<(int, SoundKind)>(), -1);
        for (var tick = 0; tick < 14; tick++)
        {
            swungAt = Run(world, tick == 0 ? Melee : PlayerInput.None, 1).Any(e => e is MeleeSwung) ? tick : swungAt;
            blows.Read(world, HitStop.SecondsToImpact(weapon, Balance.Default.Melee(weapon).Cooldown));
            foreach (var cue in sounds.For(world, blows, SoundPack.Pack1, SoundListener.Of(world.Player)))
            {
                if (cue.Volume > 0f && ofTheWeapon.Contains(cue.Kind))
                {
                    cues.Add((tick, cue.Kind));
                }
            }
        }

        return (cues, swungAt);
    }

    [Fact]
    public void A_doomed_enemy_stands_until_the_impact_and_moves_on_after_it()
    {
        // Also with the hit-stop switched off.
        var hold = new HitStop(0, HitStopSettings.Default with { LightSeconds = 0f, HeavySeconds = 0f });
        hold.Stand(Target, ToImpact);
        var stood = 0;
        for (var frame = 0; frame < 20; frame++)
        {
            hold.Step(SimulationClock.SecondsPerTick);
            stood += hold.SecondsFor(Target) <= Tolerance ? 1 : 0;
            Assert.Equal(frame < TicksToImpact, hold.Stands(Target));
            Assert.Equal(SimulationClock.SecondsPerTick, hold.SecondsFor(Target + 1), Tolerance);
        }

        Assert.Equal(TicksToImpact, stood);
        Assert.Equal(SimulationClock.SecondsPerTick, hold.SecondsFor(Target), Tolerance);
    }

    [Fact]
    public void A_dead_warden_stands_until_the_blow_that_killed_it_arrives()
    {
        var hold = new HitStop(0, HitStopSettings.Default);
        var reactions = new CryptWardenReactions();
        Assert.False(reactions.StillStands(Target));
        hold.Stand(Target, ToImpact);
        hold.Step(SimulationClock.SecondsPerTick);
        reactions.Update(hold);
        Assert.True(reactions.StillStands(Target));
        Assert.False(reactions.StillStands(Target + 1));

        hold.Step(ToImpact);
        reactions.Update(hold);
        Assert.False(reactions.StillStands(Target));
    }

    [Theory]
    [InlineData(Weapon.HuntersAxe, true)]
    [InlineData(Weapon.Club, false)]
    [InlineData(Weapon.Blade, true)]
    public void Through_the_hold_only_the_flash_of_the_axe_and_the_blade_fades_on(Weapon weapon, bool fades)
    {
        var hold = new HitStop(0, HitStopSettings.Default);
        hold.OnEvent(new TargetHitBy(Target, 0, weapon), ToImpact);
        var heldFrames = 0;
        for (var frame = 0; frame < 40; frame++)
        {
            hold.Step(SimulationClock.SecondsPerTick);
            var (pose, flash) = (hold.SecondsFor(Target), hold.FlashSecondsFor(Target));
            if (pose <= Tolerance)
            {
                heldFrames++;
                Assert.Equal(fades ? SimulationClock.SecondsPerTick : 0f, flash, Tolerance);
            }
        }

        Assert.True(heldFrames > 0);
        Assert.Equal(SimulationClock.SecondsPerTick, hold.FlashSecondsFor(Target), Tolerance);
        Assert.Equal(SimulationClock.SecondsPerTick, hold.FlashSecondsFor(Target + 1), Tolerance);
    }

    [Fact]
    public void Without_a_time_of_its_own_the_flash_falls_with_the_reaction_as_before()
    {
        foreach (var critical in (bool[])[false, true])
        {
            var struck = HitReaction.Struck(critical);

            Assert.Equal(struck.After(0.05f, 0.05f), struck.After(0.05f));
            Assert.Equal(1f - (0.05f / (critical ? HitReaction.CriticalFlashSeconds : HitReaction.FlashSeconds)), struck.After(0.05f).Flash, Tolerance);
            Assert.Equal(1f - (0.05f / HitReaction.FlinchSeconds), struck.After(0.05f).Flinch, Tolerance);
            Assert.Equal(1f, struck.After(0f, 0.05f).Flinch);
            Assert.True(struck.After(0f, 0.05f).Flash < 1f);
        }
    }
}
