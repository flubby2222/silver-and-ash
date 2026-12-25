using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hits of the silver blade show and sound when its point arrives (issue #1583), 9.17 ticks after the swing, by the way the axe has
/// (<see cref="HeldBlows"/>, <see cref="HitStop"/>, issue #1541). The rules still deal the damage in the tick of the swing. The fights are the
/// game's, tick by tick: every tick is read as RunEvents does it, then one frame passes.
/// </summary>
public class BladeBlowsTests
{
    private const int TicksToImpact = 9;    // 9.17, in whole ticks: the frame in which the hit-stop begins to hold
    private const float Tolerance = 0.0001f;

    private static readonly SoundKind[] BladeSounds = [SoundKind.Blade, SoundKind.BladeSwing];

    // The world with its picture and its sounds, one frame per tick.
    private sealed class Fight
    {
        private readonly SoundCues _sounds;
        private float _seconds;

        public Fight(string map, int health)
        {
            var balance = Balance.Default with
            {
                Ghoul = Balance.Default.Ghoul with { MaxHealth = health },
                Bat = Balance.Default.Bat with { MaxHealth = health },
            };
            World = new GameWorld(LevelParser.Parse(map), 1, balance);
            World.Player.EquipMelee(WeaponKind.SilverBlade);
            Blows = new HeldBlows(World.Player.Id);
            Hold = new HitStop(World.Player.Id, HitStopSettings.Default);
            _sounds = new SoundCues(World.Seed);
        }

        public GameWorld World { get; }

        public HeldBlows Blows { get; }

        public HitStop Hold { get; }

        public BatMotion Bats { get; } = new();

        public BatLook Bat => Bats.Look(World.Bats[0], _seconds);

        /// <summary>The sounds of the blade in the last tick.</summary>
        public List<SoundKind> Heard { get; private set; } = [];

        public IReadOnlyList<GameEvent> Step(bool melee)
        {
            World.Tick(PlayerInput.None with { Melee = melee });
            var toImpact = HitStop.SecondsToImpact(World.Player.Melee, World.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            Blows.Read(World, toImpact);
            foreach (var enemyId in Blows.Doomed)
            {
                Hold.Stand(enemyId, toImpact);
                Bats.Doom(enemyId, _seconds);
            }

            foreach (var gameEvent in Blows.Shown)
            {
                Bats.OnEvent(gameEvent);
            }

            foreach (var gameEvent in World.Events)
            {
                Hold.OnEvent(gameEvent, toImpact);
            }

            Bats.Tick(World.Bats, _seconds);
            Hold.Step(SimulationClock.SecondsPerTick);
            _seconds += SimulationClock.SecondsPerTick;
            Heard = [.. _sounds.For(World, Blows, SoundPack.Pack1, SoundListener.Of(World.Player))
                .Where(cue => cue.Volume > 0f && BladeSounds.Contains(cue.Kind)).Select(cue => cue.Kind)];
            return [.. World.Events];
        }

        public float Bar()
        {
            var eye = World.Player.Position + new Vector3(0f, 1.6f, 0f);
            return Assert.Single(Blows.Bars(EnemyLifeBarLayout.Of(World, eye, Vector3.UnitZ, barsOn: true, timerLift: null, Blows.StandOf))).Share;
        }
    }

    // Steps until the blade swings, the button held for `held` ticks; the events of that tick.
    private static IReadOnlyList<GameEvent> Swing(Fight fight, int held = 1)
    {
        for (var tick = 0; tick < held + 60; tick++)
        {
            var events = fight.Step(tick < held);
            if (events.Any(gameEvent => gameEvent is MeleeSwung))
            {
                return events;
            }
        }

        throw new InvalidOperationException("The blade never swings.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_hit_is_shown_and_heard_with_the_impact_though_the_damage_falls_with_the_swing(bool charged)
    {
        var fight = new Fight("P\nG", 10_000);
        var ghoul = fight.World.Ghouls[0];
        var events = Swing(fight, charged ? fight.World.Player.MeleeCharge.FullTicks + 10 : 1);

        // The rules: damage and event in the tick of the swing.
        var hit = Assert.Single(events.OfType<GhoulHit>());
        Assert.Equal(charged, hit.Damage > Balance.Default.Blade.Damage);
        Assert.Equal(10_000 - hit.Damage, ghoul.Health);

        // The picture and the sound: nothing yet, not even the swing (its hit is still to come).
        for (var tick = 0; tick < TicksToImpact; tick++)
        {
            Assert.DoesNotContain(fight.Blows.Shown, gameEvent => gameEvent is GhoulHit);
            Assert.Empty(fight.Heard);
            Assert.False(fight.Hold.IsHolding);
            Assert.Equal(1f, fight.Bar(), Tolerance);
            fight.Step(false);
        }

        // The impact: flash, sound, bar and hit-stop in one tick.
        Assert.Contains(hit, fight.Blows.Shown);
        Assert.Equal([SoundKind.Blade], fight.Heard);
        Assert.True(fight.Hold.SecondsFor(ghoul.Id) < SimulationClock.SecondsPerTick - Tolerance, "The hit-stop does not begin with the flash.");
        Assert.Equal(ghoul.Health / 10_000f, fight.Bar(), Tolerance);
    }

    [Fact]
    public void Two_thrusts_in_a_row_each_show_their_own_hit()
    {
        var fight = new Fight("P\nG", 10_000);
        for (var thrust = 0; thrust < 2; thrust++)
        {
            Assert.Contains(Swing(fight), gameEvent => gameEvent is GhoulHit);
            var (shown, heard) = (new List<int>(), new List<int>());
            for (var tick = 1; tick <= 20; tick++)
            {
                fight.Step(false);
                shown.AddRange(fight.Blows.Shown.Where(gameEvent => gameEvent is GhoulHit).Select(_ => tick));
                heard.AddRange(fight.Heard.Select(_ => tick));
            }

            Assert.Equal([TicksToImpact], shown);
            Assert.Equal([TicksToImpact], heard);
        }
    }

    [Fact]
    public void A_thrust_into_the_air_is_heard_at_once()
    {
        var fight = new Fight("P\n.", 100);
        Swing(fight);
        Assert.Equal([SoundKind.BladeSwing], fight.Heard);
    }

    [Fact]
    public void A_ghoul_the_blade_kills_stands_until_the_impact_and_is_heard_to_die_then()
    {
        var fight = new Fight("P\nG", 10);
        var ghoul = fight.World.Ghouls[0];
        Swing(fight);
        Assert.True(ghoul.IsDead);
        Assert.Equal([ghoul.Id], fight.Blows.Doomed);
        for (var tick = 0; tick < TicksToImpact; tick++)
        {
            Assert.DoesNotContain(fight.Blows.Heard, gameEvent => gameEvent is GhoulDied);
            Assert.Equal(1f, fight.Bar(), Tolerance);
            Assert.Equal(0f, fight.Hold.SecondsFor(ghoul.Id), Tolerance);
            fight.Step(false);
        }

        Assert.Contains(fight.Blows.Heard, gameEvent => gameEvent is GhoulDied);
        Assert.Null(fight.Blows.StandOf(ghoul.Id));
    }

    [Fact]
    public void A_bat_the_blade_kills_hangs_as_it_was_until_the_impact_and_then_falls()
    {
        var fight = new Fight("P\nB", 10);
        var bat = fight.World.Bats[0];
        var last = fight.Bat;
        for (var tick = 0; tick < 60 && !bat.IsDead; tick++)
        {
            last = fight.Bat;
            AimAt(fight.World.Player, bat.Position + new Vector3(0f, BodySizes.Bat.Height / 2f, 0f));
            fight.Step(tick == 5);
        }

        Assert.True(bat.IsDead, "The blade never hits the bat.");
        for (var tick = 0; tick < TicksToImpact; tick++)
        {
            Assert.Equal(last.Place, fight.Bat.Place);
            fight.Step(false);
        }

        fight.Step(false);
        Assert.Equal(BatStance.Diving, fight.Bat.Stance);
        Assert.NotEqual(last.Place, fight.Bat.Place);
    }

    [Fact]
    public void Its_flash_begins_with_the_hold_and_fades_through_it()
    {
        var fight = new Fight("P\nG", 10_000);
        var id = fight.World.Ghouls[0].Id;
        Swing(fight);
        var held = 0;
        for (var tick = 0; tick < 30; tick++)
        {
            fight.Step(false);
            if (fight.Hold.SecondsFor(id) <= Tolerance)
            {
                held++;
                Assert.Equal(SimulationClock.SecondsPerTick, fight.Hold.FlashSecondsFor(id), Tolerance);
            }
        }

        Assert.True(held > 0, "The hit-stop never holds.");
    }

    private static void AimAt(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }
}
