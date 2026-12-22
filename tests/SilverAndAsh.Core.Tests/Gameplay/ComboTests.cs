using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1016: the combo of both hands - a hit of one hand and then, within the window, one of the other on the same
/// target is critical. The tests play it tick by tick with <see cref="Balance.Default"/>; only the health of what is hit
/// is raised, so it survives the whole row of hits.
/// </summary>
public class ComboTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    private static readonly Balance Sturdy = Balance.Default with { Dummy = Balance.Default.Dummy with { MaxHealth = 100_000 } };

    private static readonly int Window = SimulationClock.SecondsToTicks(Balance.Default.Combo.Window);

    private static readonly int Blade = Balance.Default.Blade.Damage;
    private static readonly int Pistol = Balance.Default.Pistol.Damage;

    // Long enough for the blade and the pistol to be ready again, well within the window.
    private static readonly int Ready = SimulationClock.SecondsToTicks(
        MathF.Max(Balance.Default.Blade.Cooldown, Balance.Default.Pistol.Cooldown)) + 1;

    private static int Critical(int damage) =>
        (int)MathF.Round(damage * Balance.Default.Combo.DamageMultiplier, MidpointRounding.AwayFromZero);

    [Fact]
    public void A_swing_after_a_shot_is_critical()
    {
        var world = AtADummy();

        AssertNormal(Shot(world), Pistol);
        AssertCombo(Swing(world), Blade);
    }

    [Fact]
    public void A_shot_after_a_swing_is_critical()
    {
        var world = AtADummy();

        AssertNormal(Swing(world), Blade);
        AssertCombo(Shot(world), Pistol);
    }

    [Theory]
    [InlineData(0, true)]    // the last tick of the window
    [InlineData(1, false)]   // one tick too late
    public void The_window_is_counted_from_the_shot_to_the_swing(int over, bool combo)
    {
        var world = AtADummy();
        Shot(world);
        var shotTick = world.Ticks - 1;   // Shot ticks once more after the shot itself

        RunTicks(world, PlayerInput.None, Window + over - 3);
        var swing = Swing(world);

        Assert.Equal(Window + over, world.Ticks - shotTick);
        Assert.Equal(combo, Assert.Single(swing).Critical);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void The_window_is_counted_from_the_swing_to_the_shot(int over, bool combo)
    {
        var world = AtADummy();
        Swing(world);
        var swingTick = world.Ticks;

        RunTicks(world, PlayerInput.None, Window + over - 1);
        world.Tick(Shoot);

        Assert.Equal(Window + over, world.Ticks - swingTick);
        Assert.Equal(combo, Assert.Single(world.Events.OfType<DummyHit>()).Critical);
    }

    [Fact]
    public void The_same_hand_twice_is_no_combo()
    {
        var world = AtADummy();

        AssertNormal(Shot(world), Pistol);
        RunTicks(world, PlayerInput.None, Ready);
        AssertNormal(Shot(world), Pistol);
        RunTicks(world, PlayerInput.None, Window + 1);

        AssertNormal(Swing(world), Blade);
        RunTicks(world, PlayerInput.None, Ready);
        AssertNormal(Swing(world), Blade);
    }

    [Fact]
    public void The_window_runs_from_the_latest_hit()
    {
        var world = AtADummy();
        Shot(world);
        RunTicks(world, PlayerInput.None, Window - 10);
        Shot(world);   // marks anew
        RunTicks(world, PlayerInput.None, Window - 10);

        AssertCombo(Swing(world), Blade);
    }

    [Fact]
    public void The_bonus_hit_uses_the_mark_up_and_the_next_one_needs_a_fresh_change_of_hands()
    {
        var world = AtADummy();

        AssertNormal(Shot(world), Pistol);
        AssertCombo(Swing(world), Blade);
        RunTicks(world, PlayerInput.None, Ready);

        // The critical swing left no mark: neither a shot nor a second swing gets the bonus from it.
        AssertNormal(Shot(world), Pistol);
        AssertCombo(Swing(world), Blade);
        RunTicks(world, PlayerInput.None, Ready);
        AssertNormal(Swing(world), Blade);
        AssertCombo(Shot(world), Pistol);
    }

    [Fact]
    public void A_headshot_of_a_combo_gets_both_bonuses()
    {
        var world = AtADummy();
        Swing(world);
        var body = world.Dummies[0].Body;
        Face(world.Player, body.Position + new Vector3(0f, body.Height - 0.15f, 0f));

        var hit = Assert.Single(Shot(world));

        Assert.True(hit.Critical);
        Assert.Equal(Critical((int)(Pistol * Balance.Default.Pistol.HeadshotMultiplier)), hit.Damage);
    }

    [Fact]
    public void Every_pellet_of_the_shot_that_completes_the_combo_is_critical()
    {
        var world = AtADummy();
        world.Player.Equip(0, WeaponKind.Blunderbuss);
        Swing(world);

        var pellets = Shot(world);

        Assert.True(pellets.Count > 1, $"Only {pellets.Count} pellet hit - the test proves nothing.");
        AssertCombo(pellets, Balance.Default.Blunderbuss.Damage);
        RunTicks(world, PlayerInput.None, Ready);
        AssertNormal(Swing(world), Blade);   // the whole shot used the mark up
    }

    [Fact]
    public void The_pellets_of_one_shot_are_no_combo_with_each_other_and_leave_one_mark()
    {
        var world = AtADummy();
        world.Player.Equip(0, WeaponKind.Blunderbuss);

        var pellets = Shot(world);

        Assert.True(pellets.Count > 1, $"Only {pellets.Count} pellet hit - the test proves nothing.");
        AssertNormal(pellets, Balance.Default.Blunderbuss.Damage);
        AssertCombo(Swing(world), Blade);
    }

    [Fact]
    public void Each_target_has_its_own_mark()
    {
        // Two dummies side by side ahead; the player steps between them, so one swing reaches both.
        var world = new GameWorld(LevelParser.Parse(".P\nDD"), 0, Sturdy);
        var middle = (world.Dummies[0].Position.X + world.Dummies[1].Position.X) / 2f;
        RunTicks(world, PlayerInput.None with { Move = new Vector2(1f, 0f) }, 60,
            () => MathF.Abs(world.Player.Position.X - middle) <= 0.3f);
        RunTicks(world, PlayerInput.None, 10);
        FaceBody(world, 0);
        Assert.Equal(0, Assert.Single(Shot(world)).DummyId);

        Face(world.Player, new Vector3(middle, world.Dummies[0].Body.Position.Y + 0.8f, world.Dummies[0].Body.Position.Z));
        var swing = Swing(world);

        Assert.Equal(2, swing.Count);
        Assert.True(swing.Single(hit => hit.DummyId == 0).Critical);
        Assert.False(swing.Single(hit => hit.DummyId == 1).Critical);
    }

    [Fact]
    public void A_thrown_knife_counts_when_it_lands_not_when_it_leaves_the_hand()
    {
        var world = AtADummy();
        world.Player.Equip(0, WeaponKind.ThrowingKnives);

        // The knife leaves first, but the blade is there before it: the knife completes the combo.
        world.Tick(Shoot);
        var events = world.Events.ToList();
        events.AddRange(Run(world, Melee, 1));
        events.AddRange(Run(world, PlayerInput.None, Ready));

        var hits = events.OfType<DummyHit>().ToList();
        Assert.Equal(2, hits.Count);
        Assert.Equal(new[] { (Blade, false), (Critical(Balance.Default.ThrowingKnives.Damage), true) },
            hits.Select(hit => (hit.Damage, hit.Critical)));
    }

    [Fact]
    public void A_swing_after_a_landed_knife_is_critical()
    {
        var world = AtADummy();
        world.Player.Equip(0, WeaponKind.ThrowingKnives);

        world.Tick(Shoot);
        var events = world.Events.ToList();
        events.AddRange(Run(world, PlayerInput.None, Ready));

        AssertNormal(events.OfType<DummyHit>().ToList(), Balance.Default.ThrowingKnives.Damage);
        AssertCombo(Swing(world), Blade);
    }

    [Fact]
    public void A_guarded_hit_marks_and_the_guard_still_holds_against_the_combo()
    {
        // A crypt warden one cell ahead looks at the player: its front lets a tenth through.
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : ".......")))
            .WithEnemies([], [], null, [(3, 5)]);
        var world = new GameWorld(level, 0, Balance.Default);
        var front = Balance.Default.CryptWarden.FrontDamageFactor;
        Face(world.Player, world.CryptWardens[0].Position + new Vector3(0f, 1f, 0f));

        world.Tick(Shoot);
        var shot = Assert.Single(world.Events.OfType<CryptWardenHit>());
        world.Tick(Melee);
        world.Tick(PlayerInput.None);
        var swing = Assert.Single(world.Events.OfType<CryptWardenHit>());

        Assert.False(shot.Critical);
        Assert.True(swing.Critical);
        Assert.Equal(
            (int)MathF.Round(Blade * front * Balance.Default.Combo.DamageMultiplier, MidpointRounding.AwayFromZero),
            swing.Damage);
    }

    [Fact]
    public void Each_player_has_a_mark_of_their_own()
    {
        var combo = new WeaponCombo(Balance.Default.Combo);
        const int Target = 5;

        combo.Record(Target, 0, Weapon.Pistol, 10);

        Assert.False(combo.Completes(Target, 1, Weapon.Blade, 11));   // another player's shot is no mark of mine
        combo.Record(Target, 1, Weapon.Blade, 11);
        Assert.True(combo.Completes(Target, 0, Weapon.Blade, 12));    // and another's swing takes nothing from me
        Assert.True(combo.Completes(Target, 1, Weapon.Pistol, 12));
        combo.Record(Target, 0, Weapon.Blade, 12);                     // used up for the one player only
        Assert.False(combo.Completes(Target, 0, Weapon.Pistol, 13));
        Assert.True(combo.Completes(Target, 1, Weapon.Pistol, 13));
    }

    [Fact]
    public void A_flame_pulse_neither_completes_a_combo_nor_touches_the_mark()
    {
        var combo = new WeaponCombo(Balance.Default.Combo);
        combo.Record(5, 0, Weapon.Pistol, 10);

        Assert.False(combo.Completes(5, 0, Weapon.CleansingFlame, 11));
        combo.Record(5, 0, Weapon.CleansingFlame, 11);

        Assert.True(combo.Completes(5, 0, Weapon.Blade, 12));
    }

    [Fact]
    public void Every_weapon_in_the_hand_takes_part()
    {
        foreach (var kind in Enum.GetValues<WeaponKind>())
        {
            var other = Weapons.Info(kind).Hand == WeaponHand.Melee ? Weapon.Pistol : Weapon.Blade;
            var combo = new WeaponCombo(Balance.Default.Combo);
            combo.Record(1, 0, other, 0);

            Assert.True(combo.Completes(1, 0, Weapons.ForDamage(kind), 1), $"{kind} does not complete a combo.");
        }
    }

    private static GameWorld AtADummy()
    {
        var world = new GameWorld(LevelParser.Parse("P\nD"), 0, Sturdy);
        FaceBody(world, 0);
        return world;
    }

    // One swing: press and let go. Returns the hits of the tick the blade struck in.
    private static List<DummyHit> Swing(GameWorld world)
    {
        world.Tick(Melee);
        world.Tick(PlayerInput.None);
        return world.Events.OfType<DummyHit>().ToList();
    }

    // One press of the trigger, then a tick with it let go. Returns the hits of the tick of the shot.
    private static List<DummyHit> Shot(GameWorld world)
    {
        world.Tick(Shoot);
        var hits = world.Events.OfType<DummyHit>().ToList();
        world.Tick(PlayerInput.None);
        return hits;
    }

    private static void AssertNormal(List<DummyHit> hits, int damage)
    {
        Assert.NotEmpty(hits);
        Assert.All(hits, hit => Assert.Equal((damage, false), (hit.Damage, hit.Critical)));
    }

    private static void AssertCombo(List<DummyHit> hits, int damage)
    {
        Assert.NotEmpty(hits);
        Assert.All(hits, hit => Assert.Equal((Critical(damage), true), (hit.Damage, hit.Critical)));
    }

    // Aims at the middle of the dummy's body - level eyes would meet its head.
    private static void FaceBody(GameWorld world, int dummy)
    {
        var body = world.Dummies[dummy].Body;
        Face(world.Player, body.Position + new Vector3(0f, body.Height / 2f, 0f));
    }

    /// <summary>Turns the player's view (through the mouse, as in the game) straight at <paramref name="point"/>.</summary>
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
}
