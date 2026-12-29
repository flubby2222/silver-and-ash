using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// An enemy killed by the axe is dead in the rules at once, but in the picture it stays as it was until the edge arrives (issue #1541).
/// The fights are the game's, tick by tick: every tick is read as RunEvents does it (blows, doomed, events, bats), then one frame passes.
/// </summary>
public class DoomedEnemiesTests
{
    private const int TicksToImpact = 8;    // 8.4, in whole ticks
    private const float Tolerance = 0.0001f;

    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput Paused = PlayerInput.None with { Paused = true };

    // The world with its picture, one frame per tick.
    private sealed class Picture
    {
        public Picture(GameWorld world, WeaponKind weapon)
        {
            World = world;
            World.Player.EquipMelee(weapon);
            Blows = new HeldBlows(World.Player.Id);
            Hold = new HitStop(World.Player.Id, HitStopSettings.Default);
            Hands = new HandsMotion(World.Player.Id);
        }

        public GameWorld World { get; }

        public HeldBlows Blows { get; }

        public HitStop Hold { get; }

        public HandsMotion Hands { get; }

        public BatMotion Bats { get; } = new();

        public CryptWardenReactions Wardens { get; } = new();

        public float Seconds { get; private set; }

        public IReadOnlyList<GameEvent> Step(PlayerInput input)
        {
            var before = World.Ticks;
            World.Tick(input);
            var wentOn = World.Ticks != before;
            var toImpact = HitStop.SecondsToImpact(World.Player.Melee, World.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            Blows.Read(World, toImpact);
            foreach (var enemyId in Blows.Doomed)
            {
                Hold.Stand(enemyId, toImpact);
                Bats.Doom(enemyId, Seconds);
            }

            foreach (var gameEvent in Blows.Shown)
            {
                Bats.OnEvent(gameEvent);
                Wardens.OnEvent(gameEvent);
            }

            foreach (var gameEvent in World.Events)
            {
                Hold.OnEvent(gameEvent, toImpact);
                Hands.OnEvent(gameEvent);
            }

            if (wentOn)
            {
                Bats.Tick(World.Bats, Seconds);
            }

            var blowSeconds = Blows.SecondsOnTheWay(SimulationClock.SecondsPerTick, worldStands: !wentOn);
            Hold.Step(blowSeconds);
            Wardens.Update(Hold);
            Hands.Step(blowSeconds, World.Player);
            Seconds += SimulationClock.SecondsPerTick;
            return [.. World.Events];
        }

        public BatLook Bat() => Bats.Look(World.Bats[0], Seconds);

        public IReadOnlyList<EnemyLifeBar> Bars()
        {
            var eye = World.Player.Position + new Vector3(0f, 1.6f, 0f);
            return Blows.Bars(EnemyLifeBarLayout.Of(World, eye, Vector3.UnitZ, barsOn: true, timerLift: null, Blows.StandOf));
        }
    }

    // A bat close above, seen alive for a moment, the player looking at its middle.
    private static Picture WithBat(WeaponKind weapon, int health = 40)
    {
        var balance = Balance.Default with { Bat = Balance.Default.Bat with { MaxHealth = health } };
        var picture = new Picture(new GameWorld(LevelParser.Parse("P\nB"), 1, balance), weapon);
        for (var tick = 0; tick < 5; tick++)
        {
            StepAimed(picture, PlayerInput.None);
        }

        return picture;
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

    private static IReadOnlyList<GameEvent> StepAimed(Picture picture, PlayerInput input)
    {
        AimAt(picture.World.Player, picture.World.Bats[0].Position + new Vector3(0f, BodySizes.Bat.Height / 2f, 0f));
        return picture.Step(input);
    }

    [Fact]
    public void A_bat_the_axe_kills_hangs_as_it_was_until_the_impact_and_then_falls_as_in_the_rules_without_a_jump()
    {
        var picture = WithBat(WeaponKind.HuntersAxe);
        var bat = picture.World.Bats[0];
        StepAimed(picture, Melee);
        while (!bat.IsDead)
        {
            Assert.Equal(bat.ShownPosition, picture.Bat().Place);
            Assert.True(picture.World.Ticks < 60, "The axe never hits the bat.");
            var (last, bar) = (picture.Bat(), Assert.Single(picture.Bars()));
            var events = StepAimed(picture, PlayerInput.None);
            if (!bat.IsDead)
            {
                continue;
            }

            Assert.Contains(events, e => e is TargetHitBy { Weapon: Weapon.HuntersAxe });
            var fallen = new List<Vector3>();
            for (var tick = 0; tick < TicksToImpact; tick++)
            {
                // Place, stance and wings to the last digit as drawn before the blow; its bar as well.
                Assert.Equal(last, picture.Bat());
                Assert.Equal(bar, Assert.Single(picture.Bars()));
                fallen.Add(bat.ShownPosition);
                picture.Step(PlayerInput.None);
            }

            // The impact: it falls the way it fell in the rules, 8 ticks later - not from where the rules have it by now.
            var drop = Vector3.Distance(last.Place, bat.ShownPosition);
            Assert.True(drop > 0.1f, $"The bat has fallen only {drop:0.000} m by the impact: the test would see no jump.");
            Assert.Empty(picture.Bars());
            var before = last.Place;
            for (var tick = 0; tick < 40 && !bat.IsGone; tick++)
            {
                var look = picture.Bat();
                Assert.Equal(BatStance.Diving, look.Stance);
                Assert.Equal(0f, look.Star);
                Assert.Equal(fallen[tick], look.Place);
                Assert.True(tick > 0 || Vector3.Distance(before, look.Place) < 0.02f, $"At the impact the bat jumps {Vector3.Distance(before, look.Place):0.000} m.");
                before = look.Place;
                fallen.Add(bat.ShownPosition);
                picture.Step(PlayerInput.None);
            }
        }
    }

    [Theory]
    [InlineData(WeaponKind.Whip)]
    [InlineData(null)]
    public void A_bat_killed_by_another_weapon_falls_at_once_as_before(WeaponKind? melee)
    {
        // null: shot with the pistol while the axe is in the other hand.
        var picture = WithBat(melee ?? WeaponKind.HuntersAxe, health: 10);
        var bat = picture.World.Bats[0];
        StepAimed(picture, melee is null ? Shoot : Melee);
        for (var tick = 0; tick < 60 && !bat.IsDead; tick++)
        {
            StepAimed(picture, PlayerInput.None);
        }

        Assert.True(bat.IsDead);
        for (var tick = 0; tick < 20; tick++)
        {
            Assert.Equal((bat.ShownPosition, BatStance.Diving), (picture.Bat().Place, picture.Bat().Stance));
            Assert.Empty(picture.Bars());
            picture.Step(PlayerInput.None);
        }
    }

    [Fact]
    public void A_bat_shot_dead_while_the_axe_is_on_its_way_falls_at_once()
    {
        var picture = WithBat(WeaponKind.HuntersAxe, health: Balance.Default.HuntersAxe.Damage + 1);
        var bat = picture.World.Bats[0];
        StepAimed(picture, Melee);
        while (bat.Health > 1)
        {
            Assert.True(picture.World.Ticks < 60, "The axe never hits the bat.");
            StepAimed(picture, PlayerInput.None);
        }

        var ticks = 0;
        while (!bat.IsDead && ticks++ < TicksToImpact)
        {
            StepAimed(picture, Shoot);
        }

        Assert.True(bat.IsDead && ticks < TicksToImpact, $"The shot came after {ticks} ticks.");
        Assert.Equal((bat.ShownPosition, BatStance.Diving), (picture.Bat().Place, picture.Bat().Stance));
        Assert.Empty(picture.Bars());
    }

    [Fact]
    public void The_star_of_a_ghoul_killed_in_its_window_stands_until_the_impact()
    {
        // Issue #1087: the star of the counter in place of the red glow, by the same rule as before.
        var balance = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 1 } };
        var picture = new Picture(new GameWorld(LevelParser.Parse("P\nG"), 1, balance), WeaponKind.HuntersAxe);
        var ghoul = picture.World.Ghouls[0];
        float Star() => CounterStar.Size(ghoul.CounterWindow, ghoul.IsDead, picture.Hold.Stands(ghoul.Id));
        var star = KillWhileDrawingBack(picture, () => ghoul.CounterWindow.IsOpen, () => ghoul.IsDead, Star);

        Assert.True(star > 0f);
        for (var tick = 0; tick < 20; tick++)
        {
            Assert.Equal(tick < TicksToImpact ? star : 0f, Star());
            picture.Step(PlayerInput.None);
        }
    }

    [Fact]
    public void The_star_of_a_warden_killed_in_its_window_stands_until_the_impact()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : "......."))).WithEnemies([], [], null, [(3, 5)]);
        var picture = new Picture(new GameWorld(level, 0, Balance.Default), WeaponKind.HuntersAxe);
        var warden = picture.World.CryptWardens[0];
        AimAt(picture.World.Player, warden.Position + new Vector3(0f, 1f, 0f));
        warden.TakeDamage(warden.Health - 1, []);
        var star = KillWhileDrawingBack(picture, () => warden.CounterWindow.IsOpen, () => warden.IsDead, () => picture.Wardens.StarOf(warden));

        Assert.True(star > 0f);
        for (var tick = 0; tick < 20; tick++)
        {
            Assert.Equal(tick < TicksToImpact ? star : 0f, picture.Wardens.StarOf(warden));
            picture.Step(PlayerInput.None);
        }
    }

    // Waits until the enemy draws back, strikes, and returns what was drawn in the tick before its death.
    private static T KillWhileDrawingBack<T>(Picture picture, Func<bool> drawsBack, Func<bool> isDead, Func<T> drawn)
    {
        for (var tick = 0; tick < 600 && !drawsBack(); tick++)
        {
            picture.Step(PlayerInput.None);
        }

        Assert.True(drawsBack(), "The enemy never draws back.");
        var last = drawn();
        picture.Step(Melee);
        for (var tick = 0; tick < 20 && !isDead(); tick++)
        {
            Assert.True(drawsBack(), "The enemy struck before the axe did.");
            last = drawn();
            picture.Step(PlayerInput.None);
        }

        Assert.True(isDead());
        return last;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    public void In_a_menu_the_blow_on_its_way_stands_still_and_arrives_together_with_the_axe(int pausedFrames)
    {
        var picture = WithBat(WeaponKind.HuntersAxe);
        var bat = picture.World.Bats[0];
        StepAimed(picture, Melee);
        while (!bat.IsDead)
        {
            Assert.True(picture.World.Ticks < 60, "The axe never hits the bat.");
            StepAimed(picture, PlayerInput.None);
        }

        for (var tick = 1; tick < 4; tick++)
        {
            picture.Step(PlayerInput.None);
        }

        var (swing, look, bars) = (picture.Hands.Swing, picture.Bat(), picture.Bars());
        Assert.InRange(swing, 0.05f, 0.24f);
        for (var frame = 0; frame < pausedFrames; frame++)
        {
            picture.Step(Paused);
            Assert.Equal(swing, picture.Hands.Swing);
            Assert.Equal(look, picture.Bat());
            Assert.Equal(bars, picture.Bars());
            Assert.True(picture.Hold.Stands(bat.Id));
        }

        // The rest of the way: the death is told in the frame in which the axe arrives (8.4 of 33.6 ticks) and the hold ends.
        for (var tick = 4; tick <= TicksToImpact; tick++)
        {
            Assert.True(picture.Hold.Stands(bat.Id));
            Assert.DoesNotContain(picture.Blows.Shown, e => e is BatDied);
            picture.Step(PlayerInput.None);
        }

        Assert.Contains(picture.Blows.Shown, e => e is BatDied);
        Assert.False(picture.Hold.Stands(bat.Id));
        Assert.Equal((TicksToImpact + 1) / AxeStrike.SwingTicks, picture.Hands.Swing, 0.002f);
    }

    [Fact]
    public void In_a_menu_without_a_blow_on_its_way_the_hands_move_on_as_before()
    {
        var blows = new HeldBlows(0);

        Assert.Equal(0.02f, blows.SecondsOnTheWay(0.02f, worldStands: true), Tolerance);
        Assert.Equal(0.02f, blows.SecondsOnTheWay(0.02f, worldStands: false), Tolerance);
    }
}
