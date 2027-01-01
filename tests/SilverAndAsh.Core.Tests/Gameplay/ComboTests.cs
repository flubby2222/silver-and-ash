using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1593 (it replaces the rule of #1016): the combo of both hands - every hit on an enemy with the other hand counts
/// one up, the same hand again starts anew, and switched to experience (<see cref="ComboBalance.BonusIsDamage"/> off) no
/// hit does more damage for it. The tests play it tick by tick with <see cref="Balance.Default"/> and that switch off; what
/// is hit stands still and has health for the whole row of hits. The time, the tiers and the experience:
/// <see cref="HandComboTests"/>; the damage the combo gives as shipped (issue #1797): <see cref="ComboDamageTests"/>.
/// </summary>
public class ComboTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    private static readonly Balance Sturdy = Balance.Default with
    {
        Combo = Balance.Default.Combo with { BonusIsDamage = false },
        Dummy = Balance.Default.Dummy with { MaxHealth = 100_000 },
        Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000, SightRange = 0.1f, Speed = 0.001f, HitReach = 0.01f },
    };

    // How long a combo waits for the next hit with the blade and the pistol in the hands.
    private static readonly int Window =
        SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown)
        + SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown)
        + SimulationClock.SecondsToTicks(Balance.Default.Combo.ExtraTime);

    private static readonly int Blade = Balance.Default.Blade.Damage;
    private static readonly int Pistol = Balance.Default.Pistol.Damage;

    // Long enough for the blade and the pistol to be ready again, well within the window.
    private static readonly int Ready = SimulationClock.SecondsToTicks(
        MathF.Max(Balance.Default.Blade.Cooldown, Balance.Default.Pistol.Cooldown)) + 1;

    [Fact]
    public void A_swing_after_a_shot_counts_and_does_its_plain_damage()
    {
        var world = AtAGhoul();

        AssertPlain(Shot(world), Pistol);
        AssertCombo(world, 1, WeaponHand.Melee);
        AssertPlain(Swing(world), Blade);
        AssertCombo(world, 2, WeaponHand.Ranged);
    }

    [Fact]
    public void A_shot_after_a_swing_counts_and_does_its_plain_damage()
    {
        var world = AtAGhoul();

        AssertPlain(Swing(world), Blade);
        AssertCombo(world, 1, WeaponHand.Ranged);
        AssertPlain(Shot(world), Pistol);
        AssertCombo(world, 2, WeaponHand.Melee);
    }

    [Theory]
    [InlineData(-1, 2)]   // the last tick of the time
    [InlineData(0, 1)]    // one tick too late: the first hit of a new combo
    public void The_window_is_counted_from_the_shot_to_the_swing(int over, int hits)
    {
        var world = AtAGhoul();
        Shot(world);
        var shotTick = world.Ticks - 1;   // Shot ticks once more after the shot itself

        // Waiting with the blade up would hold the time (issue #1593), so it swings at once: one tick stands still.
        RunTicks(world, PlayerInput.None, Window + over - 2);
        var swing = Swing(world);

        Assert.Equal(Window + over + 1, world.Ticks - shotTick);
        Assert.Single(swing);
        Assert.Equal(hits, world.Player.Combo.Hits);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(0, 1)]
    public void The_window_is_counted_from_the_swing_to_the_shot(int over, int hits)
    {
        var world = AtAGhoul();
        Swing(world);
        var swingTick = world.Ticks;

        RunTicks(world, PlayerInput.None, Window + over - 1);
        world.Tick(Shoot);

        Assert.Equal(Window + over, world.Ticks - swingTick);
        Assert.Single(world.Events.OfType<GhoulHit>());
        Assert.Equal(hits, world.Player.Combo.Hits);
    }

    [Fact]
    public void The_same_hand_twice_ends_the_combo_and_starts_the_next_one()
    {
        var world = AtAGhoul();
        Shot(world);
        Swing(world);
        RunTicks(world, PlayerInput.None, Ready);
        AssertCombo(world, 2, WeaponHand.Ranged);

        world.Tick(Melee);
        world.Tick(PlayerInput.None);

        var id = world.Player.Id;
        Assert.Equal(
            new GameEvent[] { new ComboEnded(id, 2, ComboEnd.SameHand), new ComboCounted(id, 1, WeaponHand.Ranged) },
            world.Events.Where(gameEvent => gameEvent is ComboEnded or ComboCounted));
        AssertCombo(world, 1, WeaponHand.Ranged);
        Assert.Equal(Window, world.Player.Combo.TicksLeft);

        Shot(world);
        AssertCombo(world, 2, WeaponHand.Melee);
        RunTicks(world, PlayerInput.None, Ready);
        Shot(world);
        AssertCombo(world, 1, WeaponHand.Melee);
    }

    [Fact]
    public void The_window_runs_from_the_latest_hit()
    {
        var world = AtAGhoul();
        Shot(world);
        RunTicks(world, PlayerInput.None, Window - 10);
        Swing(world);   // sets the time anew
        RunTicks(world, PlayerInput.None, Window - 10);

        Shot(world);
        AssertCombo(world, 3, WeaponHand.Melee);
    }

    [Fact]
    public void Every_change_of_hands_counts_one_up()
    {
        var world = AtAGhoul();

        for (var hits = 1; hits <= 6; hits += 2)
        {
            AssertPlain(Shot(world), Pistol);
            AssertCombo(world, hits, WeaponHand.Melee);
            AssertPlain(Swing(world), Blade);
            AssertCombo(world, hits + 1, WeaponHand.Ranged);
            RunTicks(world, PlayerInput.None, Ready);
        }
    }

    [Fact]
    public void A_headshot_in_a_combo_gets_the_headshot_bonus_only()
    {
        var world = AtAGhoul();
        Swing(world);
        var ghoul = world.Ghouls[0];
        Face(world.Player, ghoul.ShotBodies[1].Position + new Vector3(0f, ghoul.ShotBodies[1].Height / 2f, 0f));

        var hit = Assert.Single(Shot(world));

        Assert.True(hit.Critical);
        Assert.Equal((int)MathF.Round(Pistol * Balance.Default.Player.CritDamage, MidpointRounding.AwayFromZero), hit.Damage);
        AssertCombo(world, 2, WeaponHand.Melee);
    }

    [Fact]
    public void The_pellets_of_a_shot_count_once_and_do_their_plain_damage()
    {
        var world = AtAGhoul();
        world.Player.Equip(0, WeaponKind.Blunderbuss);
        Swing(world);

        var pellets = Shot(world);

        Assert.True(pellets.Count > 1, $"Only {pellets.Count} pellet hit - the test proves nothing.");
        AssertPlain(pellets, Balance.Default.Blunderbuss.Damage);
        AssertCombo(world, 2, WeaponHand.Melee);
    }

    [Fact]
    public void The_pellets_of_one_shot_do_not_break_the_combo_they_start()
    {
        var world = AtAGhoul();
        world.Player.Equip(0, WeaponKind.Blunderbuss);

        world.Tick(Shoot);

        var pellets = world.Events.OfType<GhoulHit>().ToList();
        Assert.True(pellets.Count > 1, $"Only {pellets.Count} pellet hit - the test proves nothing.");
        Assert.Single(world.Events.OfType<ComboCounted>());
        Assert.Empty(world.Events.OfType<ComboEnded>());
        AssertPlain(Swing(world), Blade);
        AssertCombo(world, 2, WeaponHand.Ranged);
    }

    [Fact]
    public void The_combo_goes_on_from_one_enemy_to_the_next()
    {
        // Two ghouls side by side ahead, both in the blade's reach from between them.
        var world = new GameWorld(LevelParser.Parse(".P\n..").WithEnemies([(0, 1), (1, 1)], []), 0, Sturdy);
        var middle = (world.Ghouls[0].Position.X + world.Ghouls[1].Position.X) / 2f;
        RunTicks(world, PlayerInput.None with { Move = new Vector2(1f, 0f) }, 60,
            () => MathF.Abs(world.Player.Position.X - middle) <= 0.3f);
        RunTicks(world, PlayerInput.None, 10);

        FaceBody(world, 0);
        Assert.Equal(world.Ghouls[0].Id, Assert.Single(Shot(world)).GhoulId);
        Face(world.Player, new Vector3(middle, world.Ghouls[0].Position.Y + 0.8f, world.Ghouls[0].Position.Z));
        Assert.Equal(2, Swing(world).Count);   // one swing through both of them counts once
        AssertCombo(world, 2, WeaponHand.Ranged);
        RunTicks(world, PlayerInput.None, Ready);
        FaceBody(world, 1);
        Assert.Equal(world.Ghouls[1].Id, Assert.Single(Shot(world)).GhoulId);
        AssertCombo(world, 3, WeaponHand.Melee);
    }

    [Fact]
    public void Training_dummies_count_for_nothing()
    {
        var world = new GameWorld(LevelParser.Parse("P\nD"), 0, Sturdy);
        var body = world.Dummies[0].Body;
        Face(world.Player, body.Position + new Vector3(0f, body.Height / 2f, 0f));

        var events = Run(world, Shoot, 1);
        events.AddRange(Run(world, Melee, 1));
        events.AddRange(Run(world, PlayerInput.None, 1));

        Assert.Equal(new[] { (Pistol, false), (Blade, false) }, events.OfType<DummyHit>().Select(hit => (hit.Damage, hit.Critical)));
        Assert.Empty(events.OfType<ComboCounted>());
        Assert.Equal(0, world.Player.Combo.Hits);
    }

    [Fact]
    public void A_thrown_knife_counts_when_it_lands_not_when_it_leaves_the_hand()
    {
        var world = AtAGhoul();
        world.Player.Equip(0, WeaponKind.ThrowingKnives);

        // The knife leaves first, but the blade is there before it: the knife is the second hit of the combo.
        world.Tick(Shoot);
        var events = world.Events.ToList();
        Assert.Equal(0, world.Player.Combo.Hits);
        events.AddRange(Run(world, Melee, 1));
        events.AddRange(Run(world, PlayerInput.None, Ready));

        Assert.Equal(
            new[] { (Blade, false), (Balance.Default.ThrowingKnives.Damage, false) },
            events.OfType<GhoulHit>().Select(hit => (hit.Damage, hit.Critical)));
        Assert.Equal(
            new[] { new ComboCounted(world.Player.Id, 1, WeaponHand.Ranged), new ComboCounted(world.Player.Id, 2, WeaponHand.Melee) },
            events.OfType<ComboCounted>());
    }

    [Fact]
    public void A_swing_after_a_landed_knife_counts_up()
    {
        var world = AtAGhoul();
        world.Player.Equip(0, WeaponKind.ThrowingKnives);

        world.Tick(Shoot);
        var events = world.Events.ToList();
        events.AddRange(Run(world, PlayerInput.None, Ready));

        AssertPlain(events.OfType<GhoulHit>().ToList(), Balance.Default.ThrowingKnives.Damage);
        AssertPlain(Swing(world), Blade);
        AssertCombo(world, 2, WeaponHand.Ranged);
    }

    [Fact]
    public void A_guarded_hit_counts_and_does_only_what_the_guard_lets_through()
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
        Assert.False(swing.Critical);
        Assert.Equal((int)MathF.Round(Blade * front, MidpointRounding.AwayFromZero), swing.Damage);
        AssertCombo(world, 2, WeaponHand.Ranged);
    }

    [Fact]
    public void Each_player_has_a_combo_of_their_own()
    {
        var level = LevelParser.Parse("P");
        var one = new Player(level, new Random(0)) { Id = 0 };
        var other = new Player(level, new Random(0)) { Id = 1 };
        var events = new List<GameEvent>();

        one.Combo.Count(WeaponHand.Ranged, events);
        other.Combo.Count(WeaponHand.Ranged, events);   // another player's shot breaks nothing of mine
        one.Combo.Count(WeaponHand.Melee, events);

        Assert.Equal((2, 1), (one.Combo.Hits, other.Combo.Hits));
        Assert.Equal((WeaponHand.Ranged, WeaponHand.Melee), (one.Combo.NextHand, other.Combo.NextHand));
        Assert.Equal(new[] { 0, 1, 0 }, events.OfType<ComboCounted>().Select(counted => counted.PlayerId));
    }

    [Fact]
    public void A_flame_pulse_neither_counts_nor_breaks_nor_sets_the_time_anew()
    {
        var world = AtAGhoul();
        Shot(world);
        Assert.True(world.ApplyStatus(world.Ghouls[0], StatusKind.CleansingFlame, world.Player));
        var left = world.Player.Combo.TicksLeft;

        var events = Run(world, PlayerInput.None, left - 1);

        Assert.NotEmpty(events.OfType<GhoulHit>());
        Assert.Empty(events.OfType<ComboCounted>());
        AssertCombo(world, 1, WeaponHand.Melee);
        Assert.Equal(1, world.Player.Combo.TicksLeft);
    }

    [Fact]
    public void Every_weapon_in_the_hand_takes_part()
    {
        foreach (var kind in Enum.GetValues<WeaponKind>())
        {
            Assert.Equal(Weapons.Info(kind).Hand, HandCombo.HandOf(Weapons.ForDamage(kind)));
        }

        Assert.Null(HandCombo.HandOf(Weapon.CleansingFlame));
    }

    private static GameWorld AtAGhoul()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.").WithEnemies([(0, 1)], []), 0, Sturdy);
        FaceBody(world, 0);
        return world;
    }

    // One swing: press and let go. Returns the hits of the tick the blade struck in.
    private static List<GhoulHit> Swing(GameWorld world)
    {
        world.Tick(Melee);
        world.Tick(PlayerInput.None);
        return world.Events.OfType<GhoulHit>().ToList();
    }

    // One press of the trigger, then a tick with it let go. Returns the hits of the tick of the shot.
    private static List<GhoulHit> Shot(GameWorld world)
    {
        world.Tick(Shoot);
        var hits = world.Events.OfType<GhoulHit>().ToList();
        world.Tick(PlayerInput.None);
        return hits;
    }

    private static void AssertPlain(List<GhoulHit> hits, int damage)
    {
        Assert.NotEmpty(hits);
        Assert.All(hits, hit => Assert.Equal((damage, false), (hit.Damage, hit.Critical)));
    }

    private static void AssertCombo(GameWorld world, int hits, WeaponHand next) =>
        Assert.Equal((hits, next), (world.Player.Combo.Hits, world.Player.Combo.NextHand));

    // Aims low at the ghoul's body: it stoops, so a line from the eyes to its middle would meet the head in front.
    private static void FaceBody(GameWorld world, int ghoul)
    {
        var body = world.Ghouls[ghoul].Body;
        Face(world.Player, body.Position + new Vector3(0f, body.Height * 0.2f, 0f));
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
