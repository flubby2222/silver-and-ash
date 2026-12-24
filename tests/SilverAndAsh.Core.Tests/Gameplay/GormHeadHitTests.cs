using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1534: while Gorm winds up, his drawn head lies within his round body. A shot or knife meets the body first and
/// counts as head if it flies on through the head - not from behind, and not past stone. In a real world, at the point of
/// the hammer's wind-up where the head is farthest back (where the head is drawn: GormHeadTests).
/// </summary>
public class GormHeadHitTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    private static GameWorld WorldWithGormAboutToStrike(WeaponKind? weapon = null, Level? level = null)
    {
        var world = GormHallWorld(level, balance: Tough);
        EnterGormHall(world);
        if (weapon is { } kind)
        {
            world.Player.Equip(0, kind);
        }

        Assert.True(
            RunUntil(world, PlayerInput.None, 60 * Second, w => w.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.6f }),
            "Gorm never wound up his hammer.");
        return world;
    }

    private static Vector3 HeadMiddle(Gorm gorm) => gorm.ShotBodies[1].Position + new Vector3(0f, gorm.ShotBodies[1].Height / 2f, 0f);

    // A shot from `side` of him (a unit vector, flat) at the middle of his head, from 4 m at its height: where it meets
    // him and which way it flies.
    private static (Vector3 Entry, Vector3 Direction) ShotAtHead(Gorm gorm, Vector3 side)
    {
        var head = HeadMiddle(gorm);
        var origin = head + (side * 4f);
        var direction = Vector3.Normalize(head - origin);
        var distance = gorm.ShotBodies.Min(body => Raycast.AgainstCylinder(origin, direction, body));
        return (origin + (direction * distance!.Value), direction);
    }

    [Fact]
    public void A_shot_through_his_round_body_into_the_head_behind_its_front_counts_as_head()
    {
        var gorm = WorldWithGormAboutToStrike().Gorm!;
        var (entry, direction) = ShotAtHead(gorm, gorm.Facing);

        Assert.True(gorm.Body.Contains(entry, 0.01f), "The test needs a shot that meets his round body first.");
        Assert.Equal(HitZone.Body, gorm.ZoneAt(entry));
        Assert.Equal(HitZone.BossHead, gorm.ZoneAlong(entry, direction, 100f));
    }

    [Fact]
    public void With_stone_before_the_head_the_shot_is_a_body_hit()
    {
        var gorm = WorldWithGormAboutToStrike().Gorm!;
        var (entry, direction) = ShotAtHead(gorm, gorm.Facing);

        Assert.Equal(HitZone.Body, gorm.ZoneAlong(entry, direction, 0.1f));
    }

    [Fact]
    public void From_behind_his_back_covers_the_head()
    {
        var gorm = WorldWithGormAboutToStrike().Gorm!;
        var (entry, direction) = ShotAtHead(gorm, -gorm.Facing);

        Assert.True(gorm.Body.Contains(entry, 0.01f), "The test needs a shot that meets his back first.");
        Assert.Equal(HitZone.Body, gorm.ZoneAlong(entry, direction, 100f));
    }

    [Theory]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.ThrowingKnives)]
    public void The_weapon_deals_head_damage_for_it(WeaponKind weapon)
    {
        var atHead = DamageAimingAt(weapon, HeadMiddle);
        var atBody = DamageAimingAt(weapon, gorm => gorm.Position + new Vector3(0f, 1.2f, 0f));

        Assert.True(atHead > atBody, $"{weapon}: {atHead} at the head, {atBody} at the body.");
    }

    // The weapons tell him how far the shot or knife could fly on before stone: under a ceiling so low that his whole
    // head is up in it, a hit that meets his round body below is a body hit.
    [Theory]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.ThrowingKnives)]
    public void With_stone_between_his_body_and_the_head_the_weapon_deals_body_damage(WeaponKind weapon)
    {
        const float Ceiling = 2.4f;
        var hall = LevelParser.Parse(GormHallMap);
        var low = hall.WithCells(
            from x in Enumerable.Range(0, hall.Width)
            from z in Enumerable.Range(0, hall.Depth)
            where !hall[x, z].IsSolid
            select (x, z, hall[x, z] with { CeilingHeight = Ceiling }));
        static Vector3 Head(Gorm gorm)
        {
            Assert.True(gorm.ShotBodies[1].Position.Y > Ceiling, "The test needs the whole head above the ceiling.");
            return HeadMiddle(gorm);
        }

        // From close by, so that the ray meets his body below the ceiling and only its way on to the head is in stone.
        var underStone = DamageAimingAt(weapon, Head, low, 1.5f);
        var atBody = DamageAimingAt(weapon, gorm => gorm.Position + new Vector3(0f, 1.2f, 0f), low, 1.5f);

        Assert.Equal(atBody, underStone);
    }

    // The damage of the first hit of one shot of `weapon` from `from` metres in front of him at `target`, fired while
    // his head is still far back.
    private static int DamageAimingAt(WeaponKind weapon, Func<Gorm, Vector3> target, Level? level = null, float from = 3f)
    {
        var world = WorldWithGormAboutToStrike(weapon, level);
        var gorm = world.Gorm!;
        var player = world.Player;
        var point = target(gorm);
        player.PlaceAt((point + (gorm.Facing * from)) with { Y = gorm.Position.Y });
        var aim = point - player.EyePosition;
        var yaw = MathF.Atan2(aim.X, aim.Z);
        var pitch = MathF.Asin(aim.Y / aim.Length());
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                (player.View.YawRadians - yaw) / ControlSettings.MouseSensitivity,
                (player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity),
        });

        var health = gorm.Health;
        world.Tick(PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < Second / 4 && gorm.Health == health; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.True(gorm.Health < health, $"{weapon} never hit him.");
        return health - gorm.Health;
    }
}
