using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1249: after his hammer came down, Gorm crouches and his head hangs in front of his round body. A shot at the
/// drawn head used to fly past him from the side; now it hits from every side - and the crouching Gorm is hit from every
/// side with the blade and with a shot, like standing.
/// </summary>
public class GormCrouchHitTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    /// <summary>The world of the real fight: the player jumps over the first hammer wave, so the club sticks. Runs on until he crouches.</summary>
    private static GameWorld WorldWithGormStuck(bool jump = true, GormState wanted = GormState.Stuck)
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer }),
            "Gorm never wound up his hammer.");
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, w => w.Gorm!.State == GormState.Slamming), "The hammer never came down.");
        world.Tick(PlayerInput.None with { Jump = jump });
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, w => w.Gorm!.State == wanted), $"Gorm never reached {wanted}.");
        return world;
    }

    /// <summary>Puts the player <paramref name="away"/> metres from Gorm along <paramref name="direction"/> (flat), looking at him.</summary>
    private static void StandAt(GameWorld world, Vector3 direction, float away)
    {
        var gorm = world.Gorm!;
        var player = world.Player;
        player.PlaceAt(gorm.Position + (direction * away));
        var wanted = MathF.Atan2(-direction.X, -direction.Z);
        player.Look(PlayerInput.None with { Look = new Vector2((player.View.YawRadians - wanted) / ControlSettings.MouseSensitivity, 0f) });
        Assert.Equal(-direction.X, player.View.Forward.X, 0.01f);
        Assert.Equal(-direction.Z, player.View.Forward.Z, 0.01f);
    }

    private static Vector3 Dir(Gorm gorm, string side) => side switch
    {
        "front" => gorm.Facing,
        "back" => -gorm.Facing,
        "left" => new Vector3(-gorm.Facing.Z, 0f, gorm.Facing.X),
        _ => new Vector3(gorm.Facing.Z, 0f, -gorm.Facing.X),
    };

    /// <summary>
    /// The middle of the head body he has while he attacks - where his head is drawn (GormHeadTests holds the two
    /// together, issue #1534).
    /// </summary>
    private static Vector3 HeadMiddle(Gorm gorm)
    {
        var head = gorm.ShotBodies[1];
        return head.Position + new Vector3(0f, head.Height / 2f, 0f);
    }

    /// <summary>The player stands <paramref name="away"/> metres from <paramref name="point"/> on one side of Gorm and aims at it.</summary>
    private static void AimAt(GameWorld world, Vector3 point, string side, float away)
    {
        var player = world.Player;
        var gorm = world.Gorm!;
        player.PlaceAt((point + (Dir(gorm, side) * away)) with { Y = gorm.Position.Y });
        var aim = point - player.EyePosition;
        var yaw = MathF.Atan2(aim.X, aim.Z);
        var pitch = MathF.Asin(aim.Y / aim.Length());
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                (player.View.YawRadians - yaw) / ControlSettings.MouseSensitivity,
                (player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity),
        });
    }

    [Theory]
    [InlineData("front", false)]
    [InlineData("left", false)]
    [InlineData("right", false)]
    [InlineData("back", false)]
    [InlineData("front", true)]
    [InlineData("left", true)]
    [InlineData("right", true)]
    [InlineData("back", true)]
    public void A_crouching_gorm_is_hit_from_every_side(string side, bool shot)
    {
        var world = WorldWithGormStuck();
        var gorm = world.Gorm!;
        var health = gorm.Health;
        StandAt(world, Dir(gorm, side), 1.8f);

        var input = shot ? PlayerInput.None with { Shoot = true } : PlayerInput.None with { Melee = true };
        var events = Run(world, input, 1);
        Run(world, PlayerInput.None, 20);

        Assert.True(gorm.State == GormState.Stuck || events.Any(e => e is GormHit), "The test needs him crouching.");
        Assert.True(gorm.Health < health, $"{(shot ? "Shot" : "Blade")} from the {side} did nothing (state {gorm.State}).");
    }

    [Theory]
    [InlineData(GormState.Slamming, "left")]
    [InlineData(GormState.Slamming, "right")]
    [InlineData(GormState.Slamming, "front")]
    [InlineData(GormState.Slamming, "back")]
    [InlineData(GormState.Stuck, "left")]
    [InlineData(GormState.Stuck, "right")]
    [InlineData(GormState.Stuck, "front")]
    [InlineData(GormState.Stuck, "back")]
    public void A_shot_at_the_bent_head_hits_him_from_every_side(GormState state, string side)
    {
        var world = WorldWithGormStuck(state == GormState.Stuck, state);
        var gorm = world.Gorm!;
        var health = gorm.Health;
        AimAt(world, HeadMiddle(gorm), side, 3f);

        Run(world, PlayerInput.None with { Shoot = true }, 1);
        Run(world, PlayerInput.None, 20);

        Assert.True(gorm.Health < health, $"A shot at his head from the {side} ({state}) flew past him.");
    }

    [Theory]
    [InlineData(GormState.Slamming, "left")]
    [InlineData(GormState.Slamming, "right")]
    [InlineData(GormState.Slamming, "front")]
    [InlineData(GormState.Slamming, "back")]
    [InlineData(GormState.Stuck, "left")]
    [InlineData(GormState.Stuck, "right")]
    [InlineData(GormState.Stuck, "front")]
    [InlineData(GormState.Stuck, "back")]
    public void A_blade_blow_at_the_bent_head_hits_him_from_every_side(GormState state, string side)
    {
        var world = WorldWithGormStuck(state == GormState.Stuck, state);
        var gorm = world.Gorm!;
        var health = gorm.Health;

        // The blade reaches 2.5 m from the eyes: from the front the head is the near part, from the other sides it is the far one.
        AimAt(world, HeadMiddle(gorm), side, side == "front" ? 1.5f : 2.5f);

        Run(world, PlayerInput.None with { Melee = true }, 1);
        Run(world, PlayerInput.None, 20);

        Assert.True(gorm.Health < health, $"A blow at his head from the {side} ({state}) did nothing.");
    }

    [Theory]
    [InlineData(GormState.Slamming)]
    [InlineData(GormState.Stuck)]
    public void The_bent_head_counts_as_his_head(GormState state)
    {
        var gorm = WorldWithGormStuck(state == GormState.Stuck, state).Gorm!;

        Assert.Equal(HitZone.BossHead, gorm.ZoneAt(HeadMiddle(gorm)));
    }

    [Fact]
    public void Walking_his_head_is_a_body_of_its_own()
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);

        // Issue #1683: walking, too, his head is a body of its own, where it is drawn (GormWalkHeadTests).
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Gorm!.State == GormState.Walking), "Gorm never walked.");
        Assert.Equal(2, world.Gorm!.ShotBodies.Count);
        Assert.Equal(HitZone.BossHead, world.Gorm.ZoneAt(HeadMiddle(world.Gorm)));
    }

    // Issue #1683: from half the side, a knife at his head meets his round body first. It counts as a head hit, so it
    // sticks in the head and goes where the head goes - not where the body's skin was, which the next blow leaves behind.
    [Theory]
    [InlineData(60f)]
    [InlineData(-60f)]
    public void A_knife_from_the_side_that_counts_as_head_sticks_in_the_head(float degrees)
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Gorm!.State == GormState.Walking), "Gorm never walked.");
        var gorm = world.Gorm!;
        var towards = Vector3.Transform(gorm.Facing, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180f));
        var origin = gorm.Position + (towards * 3f) + new Vector3(0f, BodySizes.Player.EyeHeight, 0f);
        var direction = Vector3.Normalize(HeadMiddle(gorm) - origin);
        var round = Raycast.AgainstCylinder(origin, direction, gorm.ShotBodies[0]);
        var head = Raycast.AgainstCylinder(origin, direction, gorm.ShotBodies[1]);
        Assert.True(round < head, $"The test needs the knife to meet the round body first ({round} and {head}).");

        var knives = new ThrownKnives();
        var zone = HitZone.Body;
        knives.Throw(world.Player, WeaponKind.ThrowingKnives, origin, direction, Tough.Thrown(WeaponKind.ThrowingKnives)!, 20f);
        for (var tick = 0; tick < Second && knives.Stuck.Count == 0; tick++)
        {
            knives.Move(world.Level, [gorm], (_, _, hit) => { zone = hit; return true; }, new List<GameEvent>());
        }

        var knife = Assert.Single(knives.Stuck);
        Assert.Equal(HitZone.BossHead, zone);
        Assert.True(gorm.ShotBodies[1].Contains(knife.Point, 0.01f), $"The knife does not stick in the head but at {knife.Point}.");
        var offset = knife.Point - gorm.ShotBodies[1].Position;

        gorm.BeginPhase2(new List<GameEvent>());
        Run(world, PlayerInput.None, Second);

        Assert.True(Vector3.Distance(knife.Point - gorm.ShotBodies[1].Position, offset) < 0.001f, "The knife did not go with the head.");
    }

    [Theory]
    [InlineData(GormState.Slamming)]
    [InlineData(GormState.Stuck)]
    public void A_knife_in_the_bent_head_does_not_hang_in_the_air_when_he_stands_up(GormState state)
    {
        var world = WorldWithGormStuck(state == GormState.Stuck, state);
        var gorm = world.Gorm!;
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        AimAt(world, HeadMiddle(gorm), "left", 3f);

        world.Tick(PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 2 * Second && world.StuckKnives.Count == 0; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var knife = Assert.Single(world.StuckKnives);
        Assert.False(gorm.Body.Contains(knife.Point, 0.01f), "The test needs the knife in the bent head, not in his round body.");

        var stoodUp = false;
        for (var tick = 0; tick < 12 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            stoodUp |= gorm.State is not (GormState.Slamming or GormState.Stuck);
            Assert.All(world.StuckKnives, stuck => Assert.True(
                gorm.ShotBodies.Any(body => body.Contains(stuck.Point, 0.01f)),
                $"The knife hangs outside Gorm at {stuck.Point} (state {gorm.State}, tick {tick})."));
        }

        Assert.True(stoodUp, "Gorm never stood up again.");
        // Issue #1683: the head keeps a body of its own while he walks, so the knife goes on with it.
        Assert.True(gorm.ShotBodies[1].Contains(Assert.Single(world.StuckKnives).Point, 0.01f), "The knife left the head.");
    }

    // Issue #1562: the roar into phase 2 breaks him off while the knife is in his head (in a world on the drop of the music).
    [Fact]
    public void A_knife_in_the_bent_head_stays_in_it_through_the_roar_and_on_into_his_walk()
    {
        var world = WorldWithGormStuck();
        var gorm = world.Gorm!;
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        AimAt(world, HeadMiddle(gorm), "left", 3f);
        world.Tick(PlayerInput.None with { Shoot = true });
        Assert.True(RunUntil(world, PlayerInput.None, 2 * Second, w => w.StuckKnives.Count > 0), "The knife never stuck.");
        Assert.False(gorm.Body.Contains(Assert.Single(world.StuckKnives).Point, 0.01f), "The test needs the knife in the bent head, not in his round body.");
        Assert.Equal(GormState.Stuck, gorm.State);

        gorm.BeginPhase2(new List<GameEvent>());
        var roared = 0;
        for (var tick = 0; tick < 5 * Second && gorm.State == GormState.Roaring; tick++)
        {
            var knife = Assert.Single(world.StuckKnives);
            Assert.True(gorm.ShotBodies[1].Contains(knife.Point, 0.01f), $"The knife hangs outside the head at {knife.Point} (tick {tick}).");
            roared++;
            world.Tick(PlayerInput.None);
        }

        Assert.True(roared >= 119, $"Only {roared} ticks of the roar.");
        Assert.Equal(GormState.Walking, gorm.State);
        // Issue #1683: and on into his walk.
        Assert.True(gorm.ShotBodies[1].Contains(Assert.Single(world.StuckKnives).Point, 0.01f), "The knife left the head.");
    }

    [Fact]
    public void A_knife_in_his_round_body_stays_when_he_stands_up()
    {
        var world = WorldWithGormStuck();
        var gorm = world.Gorm!;
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        AimAt(world, gorm.Position + new Vector3(0f, 0.8f, 0f), "left", 3f);

        world.Tick(PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 2 * Second && world.StuckKnives.Count == 0; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.True(gorm.Body.Contains(Assert.Single(world.StuckKnives).Point, 0.01f), "The test needs the knife in his round body.");
        Assert.True(RunUntil(world, PlayerInput.None, 12 * Second, w => w.Gorm!.State is not (GormState.Slamming or GormState.Stuck)), "Gorm never stood up again.");

        Assert.Single(world.StuckKnives);
    }

    [Fact]
    public void A_knife_in_the_head_goes_with_it_from_the_hammer_blow_to_the_stuck_club()
    {
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer }),
            "Gorm never wound up his hammer.");
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, w => w.Gorm!.State == GormState.Slamming), "The hammer never came down.");
        var gorm = world.Gorm!;
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        AimAt(world, HeadMiddle(gorm), "left", 3f);

        world.Tick(PlayerInput.None with { Jump = true, Shoot = true });
        for (var tick = 0; tick < Second && world.StuckKnives.Count == 0; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var knife = Assert.Single(world.StuckKnives);
        Assert.Equal(GormState.Slamming, gorm.State);
        Assert.False(gorm.Body.Contains(knife.Point, 0.01f), "The test needs the knife in the bent head, not in his round body.");

        var stuckTicks = 0;
        for (var tick = 0; tick < 12 * Second && world.StuckKnives.Count > 0; tick++)
        {
            world.Tick(PlayerInput.None);
            stuckTicks += gorm.State == GormState.Stuck && world.StuckKnives.Count > 0 ? 1 : 0;
            Assert.All(world.StuckKnives, stuck => Assert.True(
                gorm.ShotBodies.Any(body => body.Contains(stuck.Point, 0.01f)),
                $"The knife hangs outside Gorm at {stuck.Point} (state {gorm.State}, tick {tick})."));
        }

        Assert.True(stuckTicks > Second, $"The test needs the knife in him while the club sticks ({stuckTicks} ticks).");
        // Issue #1683: after he stood up it is still in his head.
        Assert.True(gorm.ShotBodies[1].Contains(Assert.Single(world.StuckKnives).Point, 0.01f), "The knife left the head.");
    }
}
