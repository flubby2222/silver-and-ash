using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The freshly lost part of Gorm's bar (issue #1711): lit for 0.35 s, then run in over 0.25 s. Played tick by tick in his hall,
/// each tick as the game runs it: the world, the blows on their way, the bar of the HUD, then the trail.
/// </summary>
public class BossTrailTests
{
    private const int Hold = 21;    // 0.35 s at 60 ticks per second
    private const int Drain = 15;   // 0.25 s
    private const float Tolerance = 0.0001f;

    private sealed class Fight
    {
        private readonly float _toImpact;
        private readonly HeldBlows _blows;

        public Fight(BossTrail trail, WeaponKind weapon = WeaponKind.HuntersAxe)
        {
            Trail = trail;

            // He only walks: nothing of his disturbs the player.
            var balance = Balance.Default with
            {
                Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
            };
            World = GormHallWorld(balance: balance);
            EnterGormHall(World);
            World.Player.EquipMelee(weapon);
            _toImpact = HitStop.SecondsToImpact(weapon, Balance.Default.Melee(weapon).Cooldown);
            _blows = new HeldBlows(World.Player.Id);
        }

        public BossTrail Trail { get; }

        public GameWorld World { get; }

        public Gorm Gorm => World.Gorm!;

        public List<GameEvent> Events { get; private set; } = [];

        // One tick; the boss's bar as it is drawn after it.
        public HudBoss? Tick(PlayerInput? input = null)
        {
            Events = Run(World, input ?? PlayerInput.None, 1);
            _blows.Read(World, _toImpact);
            var shown = _blows.Bars(HudReadout.Of(World, World.Player), World.Gorm?.Id);
            Trail.Tick(shown);
            return Trail.Light(shown).Boss;
        }

        public HudBoss Bar(PlayerInput? input = null) => Assert.NotNull(Tick(input));

        // Damage between two ticks, then the tick whose picture shows it.
        public HudBoss Hurt(int damage)
        {
            Gorm.TakeDamage(damage, []);
            return Bar();
        }
    }

    private static Fight Started()
    {
        var fight = new Fight(new BossTrail());
        var bar = fight.Bar();
        Assert.Equal((1f, 1f), (bar.Health, bar.Trail));
        return fight;
    }

    private static int Tenth => Balance.Default.Gorm.MaxHealth / 10;

    [Fact]
    public void The_lost_part_stays_lit_for_0_35_seconds_and_runs_in_over_0_25()
    {
        var fight = Started();

        var bar = fight.Hurt(Tenth);
        var health = bar.Health;
        Assert.Equal(0.9f, health, Tolerance);
        Assert.Equal(1f, bar.Trail, Tolerance);

        for (var tick = 1; tick <= Hold; tick++)
        {
            Assert.Equal(1f, fight.Bar().Trail, Tolerance);
        }

        for (var tick = 1; tick <= Drain; tick++)
        {
            Assert.Equal(1f - ((1f - health) * tick / Drain), fight.Bar().Trail, Tolerance);
        }

        for (var tick = 0; tick < 3; tick++)
        {
            bar = fight.Bar();
            Assert.Equal((health, health), (bar.Health, bar.Trail));
        }
    }

    [Fact]
    public void A_second_hit_while_the_first_is_lit_lights_both_and_holds_anew()
    {
        var fight = Started();
        fight.Hurt(Tenth);
        for (var tick = 0; tick < 10; tick++)
        {
            fight.Bar();
        }

        var bar = fight.Hurt(Tenth);

        Assert.Equal(0.8f, bar.Health, Tolerance);
        Assert.Equal(1f, bar.Trail, Tolerance);
        for (var tick = 1; tick <= Hold; tick++)
        {
            Assert.Equal(1f, fight.Bar().Trail, Tolerance);
        }

        for (var tick = 1; tick < Drain; tick++)
        {
            Assert.True(fight.Bar().Trail > bar.Health + Tolerance, $"run in already {tick} ticks into the drain");
        }

        Assert.Equal(bar.Health, fight.Bar().Trail, Tolerance);
    }

    [Fact]
    public void A_hit_while_the_trail_runs_in_starts_from_where_it_has_got_to()
    {
        var fight = Started();
        fight.Hurt(Tenth);
        var reached = 1f;
        for (var tick = 0; tick < Hold + 6; tick++)
        {
            reached = fight.Bar().Trail;
        }

        Assert.InRange(reached, 0.9f + Tolerance, 1f - Tolerance);

        var bar = fight.Hurt(Tenth);

        Assert.Equal(reached, bar.Trail, Tolerance);
        for (var tick = 1; tick <= Hold; tick++)
        {
            Assert.Equal(reached, fight.Bar().Trail, Tolerance);
        }
    }

    [Theory]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.SilverBlade)]
    public void A_blow_on_its_way_lights_the_trail_only_when_it_arrives(WeaponKind weapon)
    {
        var fight = new Fight(new BossTrail(), weapon);
        fight.World.Player.PlaceAt(fight.Gorm.Position + new Vector3(0f, 0f, -1.8f));
        PhotoStudio.Face(fight.World.Player, fight.Gorm.Position + new Vector3(0f, fight.Gorm.Body.Height / 2f, 0f));
        fight.Bar();

        var bar = fight.Bar(PlayerInput.None with { Melee = true });
        for (var tick = 0; tick < 60 && !fight.Events.Any(e => e is GormHit); tick++)
        {
            bar = fight.Bar();
        }

        // The rules have taken the health, the picture not yet: no trail.
        Assert.Contains(fight.Events, e => e is GormHit);
        Assert.True(fight.Gorm.Health < fight.Gorm.MaxHealth);
        var waited = 0;
        while (bar.Health >= 1f - Tolerance)
        {
            Assert.Equal(1f, bar.Trail, Tolerance);
            bar = fight.Bar();
            Assert.True(++waited < 60, "the blow never arrived");
        }

        Assert.True(waited > 1, "the blow did not wait - the test would prove nothing");
        Assert.Equal(1f, bar.Trail, Tolerance);
        Assert.Equal(1f, fight.Bar().Trail, Tolerance);
    }

    [Fact]
    public void Dead_he_has_no_bar_and_the_trail_is_forgotten()
    {
        var fight = Started();
        fight.Hurt(Tenth);

        fight.Gorm.TakeDamage(Balance.Default.Gorm.MaxHealth, []);
        Assert.Null(fight.Tick());

        // Forgotten: a bar that shows less afterwards is no loss of the old fight.
        var shown = HudReadout.Of(fight.World, fight.World.Player) with { Boss = new HudBoss(Gorm.Name, 0.3f) };
        fight.Trail.Tick(shown);
        Assert.Equal(0.3f, fight.Trail.Light(shown).Boss!.Value.Trail, Tolerance);
    }

    [Fact]
    public void A_new_run_shows_the_new_gorm_without_the_old_trail()
    {
        var trail = new BossTrail();
        var old = new Fight(trail);
        old.Bar();
        old.Hurt(Tenth);

        trail.Reset();   // as HudView does for a new run
        var next = new Fight(trail);

        // Already hurt before the first tick, as in a photo scene: still no trail from the old fight.
        var bar = next.Hurt(5 * Tenth);
        Assert.Equal(0.5f, bar.Health, Tolerance);
        Assert.Equal(0.5f, bar.Trail, Tolerance);
    }

    [Fact]
    public void Without_a_tick_of_the_world_the_trail_stands_still()
    {
        var fight = Started();
        var bar = fight.Hurt(Tenth);

        // Drawing again and again, as under the Esc menu, moves nothing.
        var shown = HudReadout.Of(fight.World, fight.World.Player);
        for (var frame = 0; frame < 600; frame++)
        {
            Assert.Equal(bar.Trail, fight.Trail.Light(shown).Boss!.Value.Trail);
        }
    }
}
