using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #887: the status effect of a weapon rolls for every hit - every pellet of a blunderbuss shot that hits - not
/// once per enemy and shot. The tests give the blunderbuss its effect (<see cref="WeaponEffects.Give"/>), fire it tick
/// by tick at a ghoul that stands still, and count with <see cref="Balance.Default"/> plus the chance of the test.
/// </summary>
public class EffectPerPelletTests
{
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    /// <summary>4 m down a corridor: close enough for several pellets of a blunderbuss shot, too far for a still ghoul to strike.</summary>
    private const string Corridor = "P\n.\nG";

    private const int Seed = 3;

    /// <summary>Ticks from one blunderbuss shot until the next can fire (reloaded and cooled down).</summary>
    private static readonly int BetweenShots =
        SimulationClock.SecondsToTicks(Balance.Default.Blunderbuss.ReloadTime + Balance.Default.Blunderbuss.Cooldown) + 1;

    /// <summary>A hit sets an effect off with <paramref name="chance"/> in every tier; the ghoul stands still and survives everything.</summary>
    private static Balance WithChance(float chance) => Balance.Default with
    {
        StatusEffects = Balance.Default.StatusEffects with
        {
            WeaponHitChance = new WeaponHitChanceBalance { Worn = chance, Forged = chance, Royal = chance, Vampiric = chance },
        },
        Ghoul = Balance.Default.Ghoul with { Speed = 0f, MaxHealth = 100_000_000 },
    };

    private static GameWorld WorldWith(WeaponKind weapon, StatusKind effect, float chance, string map = Corridor)
    {
        var world = new GameWorld(LevelParser.Parse(map), Seed, WithChance(chance));
        world.WeaponEffects.Give(weapon, effect);
        world.Player.Equip(0, weapon);
        return world;
    }

    /// <summary>
    /// Fires <paramref name="shots"/> blunderbuss shots, aimed at the ghoul's torso each time, reloading after each, and
    /// returns the events of each shot's tick.
    /// </summary>
    private static List<List<GameEvent>> FireBlunderbuss(GameWorld world, int shots, Action<GameWorld>? beforeShot = null)
    {
        var each = new List<List<GameEvent>>();
        for (var shot = 0; shot < shots; shot++)
        {
            beforeShot?.Invoke(world);
            Face(world.Player, Torso(world.Ghouls[0].Position));
            world.Tick(Shoot);
            each.Add(world.Events.ToList());
            world.Tick(PlayerInput.None with { Reload = true });   // one round in the magazine: reload by hand
            RunTicks(world, PlayerInput.None, BetweenShots);
            Assert.False(world.Player.Ranged.Magazine.IsReloading, "The blunderbuss is still reloading.");
        }

        return each;
    }

    private static Vector3 Torso(Vector3 position) => position + new Vector3(0f, BodySizes.Ghoul.TorsoHeight, 0f);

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

    /// <summary>
    /// Aims at the ghoul's shoulder, beside the head (straight at the torso the ray meets the head first), and fires the
    /// weapon in hand - a body shot, not critical.
    /// </summary>
    private static void ShootAtTheBody(GameWorld world)
    {
        var ghoul = world.Ghouls[0];
        Face(world.Player, ghoul.Position + ghoul.Facing * BodySizes.Ghoul.TorsoForward
            + new Vector3(0f, BodySizes.Ghoul.TorsoHeight - 0.1f, 0f)
            + new Vector3(ghoul.Facing.Z, 0f, -ghoul.Facing.X) * (BodySizes.Ghoul.TorsoRadius - 0.1f));
        world.Tick(Shoot);
    }

    private static int PelletsHit(List<GameEvent> shot) => shot.OfType<GhoulHit>().Count();

    private static bool SetOff(List<GameEvent> shot) => shot.OfType<StatusApplied>().Any();

    [Fact]
    public void A_blunderbuss_shot_sets_the_effect_off_when_at_least_one_of_its_pellets_succeeds()
    {
        const float Chance = 0.15f;
        var shots = FireBlunderbuss(WorldWith(WeaponKind.Blunderbuss, StatusKind.Marked, Chance), 400);

        // Every shot with n pellets on the ghoul sets the effect off with 1 - (1 - chance)^n; the sum of the shots is
        // binomial-like, and 4.5 standard deviations are far outside its spread - but a roll per shot is far outside, too.
        var chances = shots.Select(shot => 1.0 - Math.Pow(1.0 - Chance, PelletsHit(shot))).ToList();
        var expected = chances.Sum();
        var spread = Math.Sqrt(chances.Sum(p => p * (1.0 - p)));
        var observed = shots.Count(SetOff);

        var perShotOnce = shots.Count(shot => PelletsHit(shot) > 0) * (double)Chance;
        Assert.True(shots.Average(PelletsHit) > 2.0, "Only a few pellets hit per shot - the test would prove nothing.");
        Assert.True(expected - perShotOnce > 6.0 * spread, "One roll per shot and several would not differ - the test would prove nothing.");
        Assert.InRange(observed, expected - (4.5 * spread), expected + (4.5 * spread));
    }

    [Fact]
    public void Every_pellet_that_hits_takes_one_number_of_the_hit_generator_and_nothing_else_does()
    {
        const float Chance = 0.3f;
        var world = WorldWith(WeaponKind.Blunderbuss, StatusKind.Marked, Chance);
        var shots = FireBlunderbuss(world, 60);

        // The same generator, started the same way: one number per pellet that hit, in the order of the shots.
        var mirror = new WeaponEffects(Seed, WithChance(Chance).StatusEffects, [WeaponKind.SilverBlade, WeaponKind.Pistol]);
        mirror.Give(WeaponKind.Blunderbuss, StatusKind.Marked);
        foreach (var shot in shots)
        {
            var rolls = Enumerable.Range(0, PelletsHit(shot)).Select(_ => mirror.RollHit(WeaponKind.Blunderbuss)).ToList();
            Assert.Equal(rolls.Any(roll => roll is not null), SetOff(shot));
            Assert.True(shot.OfType<StatusApplied>().Count() <= 1, "The effect is put on an enemy once, however many rolls succeed.");
        }
    }

    [Fact]
    public void A_weapon_with_one_bullet_still_rolls_once_per_hit()
    {
        const float Chance = 0.3f;
        var world = WorldWith(WeaponKind.Rifle, StatusKind.Marked, Chance, "P\n.\n.\n.\n.\n.\n.\n.\nG");
        var mirror = new WeaponEffects(Seed, WithChance(Chance).StatusEffects, [WeaponKind.SilverBlade, WeaponKind.Pistol]);
        mirror.Give(WeaponKind.Rifle, StatusKind.Marked);
        var rifle = Balance.Default.Rifle;

        for (var shot = 0; shot < 60; shot++)
        {
            ShootAtTheBody(world);
            var events = world.Events.ToList();
            RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(rifle.Cooldown) + 1);
            if (world.Player.Ranged.Magazine.Rounds == 0)
            {
                world.Tick(PlayerInput.None with { Reload = true });
                RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(rifle.ReloadTime) + 1);
            }

            Assert.Single(events.OfType<GhoulHit>());
            Assert.Equal(mirror.RollHit(WeaponKind.Rifle) is not null, SetOff(events));
        }
    }

    [Fact]
    public void Leech_heals_for_each_pellet_that_succeeds_by_the_damage_of_that_pellet_alone()
    {
        const float Chance = 0.5f;
        var world = WorldWith(WeaponKind.Blunderbuss, StatusKind.Leech, Chance);
        var player = world.Player;
        var share = (decimal)Balance.Default.StatusEffects.Leech.Share;
        var partial = 0;

        var shots = new List<List<GameEvent>>();
        for (var shot = 0; shot < 40; shot++)
        {
            // The player is hurt before every shot, so no heal is lost at the most health.
            player.TakeDamage(player.Health - (player.MaxHealth / 4), []);
            var before = player.Health + player.LeechSaved;
            var events = FireBlunderbuss(world, 1)[0];
            shots.Add(events);

            var damage = events.OfType<GhoulHit>().Sum(hit => hit.Damage);
            var healedDamage = (player.Health + player.LeechSaved - before) / share;
            Assert.InRange(healedDamage, 0m, damage);
            partial += healedDamage > 0m && healedDamage < damage ? 1 : 0;
        }

        // With one roll for the whole shot the heal would be all of its damage or none: here some pellets succeed and
        // others do not, within one shot.
        Assert.True(shots.Any(shot => PelletsHit(shot) > 1), "Never more than one pellet hit - the test would prove nothing.");
        Assert.True(partial > 0, "The heal was always all of a shot's damage or none of it.");
    }

    [Fact]
    public void The_effect_does_not_raise_the_damage_of_the_pellets_that_set_it_off()
    {
        // Marked raises the damage of every later hit, so the pellets of the shot that sets it off are all plain - and so
        // is every pellet of the shot in which it is rolled more than once.
        var world = WorldWith(WeaponKind.Blunderbuss, StatusKind.Marked, 1f);

        var first = FireBlunderbuss(world, 1)[0];

        Assert.True(PelletsHit(first) > 1, "Only one pellet hit - the test would prove nothing.");
        Assert.All(first.OfType<GhoulHit>(), hit => Assert.True(
            hit.Damage == Balance.Default.Blunderbuss.Damage || hit.Critical, $"A pellet did {hit.Damage}."));
    }
}
