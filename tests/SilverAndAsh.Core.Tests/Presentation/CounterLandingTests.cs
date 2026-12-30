using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1087: what the picture does when a counter lands - the flash of the body, the camera and the sparks all begin in the tick in
/// which the weapon arrives and the flight begins, with every weapon. The counters are real ones, played tick by tick.
/// </summary>
public class CounterLandingTests
{
    private const float Frame = SimulationClock.SecondsPerTick;

    private sealed record Seen(List<int> Countered, List<int> Landed, List<int> Flash, List<int> Waits, List<int> LateFlash);

    // One ghoul before the player; a full charge let go in the middle of its window. The picture reads along as the game's does.
    private static (GameWorld World, Seen Seen) Counter(WeaponKind weapon, Action<GameWorld>? afterTick = null, bool inTheWindow = true)
    {
        var balance = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } };
        // Room enough that the struck ghoul flies into no wall: that would be a second hit, with its own flash (issue #1035).
        var world = new GameWorld(
            LevelParser.Parse("..P.....\n..G.....\n........\n........\n........\n........\n........\n........"), 1, balance);
        world.Player.EquipMelee(weapon);
        var ghoul = world.Ghouls[0];
        var blows = new HeldBlows(world.Player.Id);
        var hold = new HitStop(world.Player.Id, HitStopSettings.Default);
        var toImpact = HitStop.SecondsToImpact(weapon, world.Player.MeleeCooldown.DurationTicks * Frame);
        var seen = new Seen([], [], [], [], []);
        var (struck, end) = (false, 600);
        for (var tick = 0; tick < end; tick++)
        {
            PhotoStudio.Face(world.Player, ghoul.Body.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f));
            var open = inTheWindow ? ghoul.CounterWindow is { IsOpen: true, Progress: > 0.3f } : !ghoul.CounterWindow.IsOpen;
            var letGo = struck || (world.Player.MeleeCharge.Fraction >= 1f && open);
            struck |= letGo && world.Player.MeleeCharge.IsCharging;
            world.Tick(PlayerInput.None with { Melee = !struck });
            if (world.Events.Any(e => e is MeleeSwung))
            {
                end = tick + 60;
            }

            blows.Read(world, toImpact);
            foreach (var gameEvent in world.Events)
            {
                hold.OnEvent(gameEvent, toImpact);
            }

            hold.Step(Frame);
            Add(seen.Countered, world.Events.Any(e => e is EnemyCountered));
            Add(seen.Landed, world.Events.Any(e => e is CounterLanded));
            Add(seen.Flash, blows.Shown.Any(e => e is GhoulHit));
            Add(seen.Waits, blows.Shown.OfType<TargetHitBy>().Any(blows.Waits));
            Add(seen.LateFlash, hold.SecondsFor(ghoul.Id) < 0.0001f && hold.FlashSecondsFor(ghoul.Id) > 0.0001f);
            afterTick?.Invoke(world);

            void Add(List<int> ticks, bool now)
            {
                if (now)
                {
                    ticks.Add(tick);
                }
            }
        }

        return (world, seen);
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.SilverBlade)]
    public void The_body_of_a_countered_enemy_flashes_in_the_tick_its_flight_begins(WeaponKind weapon)
    {
        var (_, seen) = Counter(weapon);

        var landed = Assert.Single(seen.Landed);
        Assert.True(landed > Assert.Single(seen.Countered));
        Assert.Equal(landed, Assert.Single(seen.Flash));
        Assert.Equal(landed, Assert.Single(seen.Waits));

        // And it fades in real time while the picture holds, as with axe and blade.
        Assert.NotEmpty(seen.LateFlash);
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void An_ordinary_hit_with_club_or_whip_still_flashes_in_the_tick_of_the_swing(WeaponKind weapon)
    {
        var swung = new List<int>();
        var ticks = 0;
        var (_, seen) = Counter(weapon, inTheWindow: false, afterTick: world =>
        {
            if (world.Events.Any(e => e is MeleeSwung))
            {
                swung.Add(ticks);
            }

            ticks++;
        });

        Assert.Empty(seen.Countered);
        Assert.Equal(Assert.Single(swung), Assert.Single(seen.Flash));
        Assert.Empty(seen.Waits);
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void Only_the_countered_one_of_two_struck_in_one_swing_waits_for_the_weapon(WeaponKind weapon)
    {
        var balance = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } };
        // As above, no wall within reach of either flight; the second ghoul keeps its place seen from the player.
        var world = new GameWorld(
            LevelParser.Parse("..P.....\n..G.....\n........\n.......G\n........\n........\n........\n........"), 1, balance);
        world.Player.EquipMelee(weapon);
        var (countered, other) = (world.Ghouls[0], world.Ghouls[1]);
        var (corner, ahead) = (other.Position, world.Player.Position + new Vector3(0f, 1f, 5f));

        // The other one is kept in its corner, where it announces nothing, until the first draws back before the player.
        var held = 0;
        while (world.Player.MeleeCharge.Fraction < 1f || countered.CounterWindow is not { IsOpen: true, Progress: > 0.3f })
        {
            other.PlaceAt(corner);
            PhotoStudio.Face(world.Player, ahead);
            world.Tick(PlayerInput.None with { Melee = true });
            Assert.True(++held < 3600, "The window never opened with a full charge.");
        }

        countered.PlaceAt(world.Player.Position + new Vector3(-0.5f, 0f, 1.8f));
        other.PlaceAt(world.Player.Position + new Vector3(0.5f, 0f, 1.8f));
        Assert.False(other.CounterWindow.IsOpen);

        // The swing: both take the hit in this tick, one of them is countered. The picture reads along as the game's does.
        var blows = new HeldBlows(world.Player.Id);
        var toImpact = HitStop.SecondsToImpact(weapon, world.Player.MeleeCooldown.DurationTicks * Frame);
        var (hits, shown, heard, landed) = (new List<(int, int)>(), new List<(int, int)>(), new List<(int, int)>(), new List<(int, int)>());
        for (var tick = 0; tick < 30; tick++)
        {
            world.Tick(PlayerInput.None);
            blows.Read(world, toImpact);
            hits.AddRange(world.Events.OfType<GhoulHit>().Select(hit => (tick, hit.GhoulId)));
            landed.AddRange(world.Events.OfType<CounterLanded>().Select(landing => (tick, landing.TargetId)));
            shown.AddRange(blows.Shown.OfType<GhoulHit>().Select(hit => (tick, hit.GhoulId)));
            heard.AddRange(blows.Heard.OfType<GhoulHit>().Select(hit => (tick, hit.GhoulId)));
            Assert.All(world.Events.OfType<TargetHitBy>(), hit => Assert.Equal(hit.TargetId == countered.Id, blows.Waits(hit)));
            Assert.All(world.Events.OfType<EnemyCountered>(), counter => Assert.Equal(countered.Id, counter.TargetId));
        }

        Assert.Equal([(0, countered.Id), (0, other.Id)], hits.Order());
        var arrives = Assert.Single(landed);
        Assert.Equal((SwingTiming.TicksToImpact(toImpact), countered.Id), arrives);
        Assert.Equal([(0, other.Id), arrives], shown);
        Assert.Equal(shown, heard);
    }

    [Fact]
    public void The_zoom_jumps_with_the_landing_and_eases_back_to_nothing()
    {
        // The player chose "2 Zoom hinein", 12 % (issue #1087); the shake and the zoom out are in design/archiv/code/konter-kamera-1087.
        const float peak = 1.12f;
        var zoom = new CounterZoom(0);
        zoom.Step(Frame);
        Assert.Equal(1f, zoom.Magnification);

        zoom.OnEvent(new CounterLanded(5, 1, WeaponKind.Club, Vector3.Zero, Vector3.UnitX));   // another player's
        zoom.Step(Frame);
        Assert.Equal(1f, zoom.Magnification);

        // Two enemies in one swing: one zoom.
        zoom.OnEvent(new CounterLanded(5, 0, WeaponKind.Whip, Vector3.Zero, Vector3.UnitX));
        zoom.OnEvent(new CounterLanded(6, 0, WeaponKind.Whip, Vector3.Zero, Vector3.UnitX));
        var shares = new List<float>();
        for (var tick = 0; tick < 30; tick++)
        {
            zoom.Step(Frame);
            shares.Add((zoom.Magnification - 1f) / (peak - 1f));
        }

        Assert.True(shares[0] > 0.5f, "The first picture shows most of it.");
        Assert.InRange(shares.IndexOf(shares.Max()), 1, 2);
        Assert.Equal(1f, shares.Max(), 0.001f);
        Assert.True(shares.Zip(shares.Skip(1)).All(pair => pair.First - pair.Second < 0.1f), "It never jumps back.");
        Assert.Equal(0f, shares[24], 0.0001f);
    }

    [Fact]
    public void The_setting_camera_shake_scales_the_zoom_and_0_leaves_the_picture_as_it_is()
    {
        Assert.Equal(70f, CameraShake.Zoom(0f, 70f, CounterZoom.Peak));
        Assert.Equal(70f, CameraShake.Zoom(1f, 70f, 1f));
        var (full, half) = (CameraShake.Zoom(1f, 70f, CounterZoom.Peak), CameraShake.Zoom(0.5f, 70f, CounterZoom.Peak));
        Assert.True(full < half && half < 70f);
        Assert.Equal(CounterZoom.Peak, MathF.Tan(35f * MathF.PI / 180f) / MathF.Tan(full * MathF.PI / 360f), 0.0001f);
    }

    [Fact]
    public void A_counter_adds_no_shake_of_its_own_to_that_of_the_hit()
    {
        var shake = new HitShake(0, Balance.Default.HitShake);
        shake.OnEvent(new CounterLanded(5, 0, WeaponKind.Club, Vector3.Zero, Vector3.UnitX));

        Assert.False(shake.IsActive);
    }

    [Fact]
    public void The_sparks_begin_where_the_player_strikes_the_body_and_go_out()
    {
        var sparks = new CounterSparks();
        var (shown, first) = (0, -1f);
        var corners = new Vector2[CounterSparks.FlashCorners];
        Counter(WeaponKind.SilverBlade, world =>
        {
            var landed = world.Events.OfType<CounterLanded>().SingleOrDefault();
            foreach (var gameEvent in world.Events)
            {
                sparks.OnEvent(gameEvent, world);
            }

            if (landed is not null)
            {
                Assert.NotNull(sparks.FlashLayer(0, 0, corners, out var place));
                var body = world.Ghouls[0].Body;
                Assert.InRange(place.Y, body.Position.Y, body.Position.Y + body.Height);
                Assert.Equal(landed.Point.X, place.X);
                first = (place - landed.Point).Y;
            }

            sparks.Step(Frame);
            shown += sparks.Count;
        });

        // The player looks at the middle of the ghoul, below its own eyes.
        Assert.True(first < 0f, "The impact sits at the height of the eyes, not where the player looks.");
        Assert.InRange(shown, 12, 20);
        Assert.Equal(0, sparks.Count);
    }

    [Fact]
    public void One_sweep_that_counters_two_enemies_makes_two_impacts()
    {
        var sparks = new CounterSparks();
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Balance.Default);
        sparks.OnEvent(new CounterLanded(91, 0, WeaponKind.Whip, Vector3.One, Vector3.UnitX), world);
        sparks.OnEvent(new CounterLanded(92, 0, WeaponKind.Whip, Vector3.Zero, Vector3.UnitX), world);
        var squares = new CounterSpark[CounterSparks.SquareCount];

        Assert.Equal(2, sparks.Count);
        Assert.Equal(CounterSparks.SquareCount, sparks.Squares(1, squares));
    }
}
