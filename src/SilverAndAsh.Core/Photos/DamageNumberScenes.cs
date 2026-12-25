using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The clips of the damage numbers (issue #343): a hit on the body, on the head, with the critical damage raised, a
/// blunderbuss, burning and Gorm. The numbers are off as delivered; these scenes show them.
/// </summary>
public static class DamageNumberScenes
{
    /// <summary>The first shot; then one every <see cref="ShotEvery"/> ticks.</summary>
    public const int FirstShot = 20;

    /// <summary>Ticks between two shots - longer than any weapon needs between them.</summary>
    public const int ShotEvery = 60;

    // The slot the blunderbuss goes into (the place of the second ranged weapon).
    private const int GunSlot = 2;

    /// <summary>The clips.</summary>
    public static MotionScene[] Clips() =>
    [
        new("damage-numbers-body", "Three pistol shots into the body of a ghoul 6 m away: one number each (issue #343).",
            studio => OnGhoul(studio, 6, Aim.Body, shots: 3)),
        new("damage-numbers-head", "Two pistol shots at the head of a ghoul 6 m away: larger gold numbers (issue #343).",
            studio => OnGhoul(studio, 6, Aim.Head, shots: 2)),
        new("damage-numbers-crit", "The same head shots with Hunter's Eye: more critical damage, the same gold (issue #343).",
            studio => OnGhoul(studio, 6, Aim.Head, shots: 2, ItemKind.HuntersEye)),
        new("damage-numbers-blunderbuss", "Two blunderbuss shots at a ghoul 4 m away: all pellets of a shot are one number (issue #343).",
            Blunderbuss),
        new("damage-numbers-burn", "A ghoul 6 m away set alight by a Cleansing Flame, after one pistol shot: the burning comes in bundles (issue #343).",
            Burning),
        new("damage-numbers-gorm", "Pistol shots at Gorm's body and head from 8 m (issue #343).",
            Gorm),
    ];

    private enum Aim
    {
        Body,
        Head,
    }

    // Enemies that stand, do not strike and survive the clip.
    private static Balance Still(Balance balance) => balance with
    {
        Ghoul = balance.Ghoul with { MaxHealth = 600, Speed = 0, AttackReach = 0.1f, HitReach = 0.1f, KnockbackFactor = 0 },
    };

    private static PhotoSetup OnGhoul(PhotoStudio studio, int metres, Aim aim, int shots, ItemKind? item = null)
    {
        var world = studio.Arena('G', metres, balance: Still(studio.Balance));
        if (item is { } kind)
        {
            world.Player.Take(kind);
        }

        return Shooting(world, _ => PointOn(world.Player, world.Ghouls[0], aim), shots);
    }

    private static PhotoSetup Blunderbuss(PhotoStudio studio)
    {
        var world = studio.Arena('G', 4, balance: Still(studio.Balance));
        world.Player.Equip(GunSlot, WeaponKind.Blunderbuss);
        world.Tick(PlayerInput.None with { SelectSlot = GunSlot });

        // One barrel: a reload lies between the two shots.
        const int betweenShots = 160;
        var setup = Shooting(world, _ => PointOn(world.Player, world.Ghouls[0], Aim.Body), shots: 2, start: FirstShot + 20, every: betweenShots);
        var shoot = setup.Input!;
        return setup with { Input = tick => shoot(tick) with { Reload = tick == FirstShot + 30 } };
    }

    private static PhotoSetup Burning(PhotoStudio studio)
    {
        var world = studio.Arena('G', 6, balance: Still(studio.Balance));
        world.ApplyStatus(world.Ghouls[0], StatusKind.CleansingFlame, world.Player);
        var setup = Shooting(world, _ => PointOn(world.Player, world.Ghouls[0], Aim.Body), shots: 1);
        return setup with { Ticks = SimulationClock.SecondsToTicks(world.Balance.StatusEffects.CleansingFlame.Seconds) + 70 };
    }

    private static PhotoSetup Gorm(PhotoStudio studio)
    {
        var balance = studio.Balance with { Gorm = studio.Balance.Gorm with { Speed = 0f } };
        var world = studio.Arena('T', 8, Cell.DefaultCeilingHeight, balance: balance);
        return Shooting(world, shot => PointOn(world.Player, world.Gorm!, shot < 2 ? Aim.Body : Aim.Head), shots: 4);
    }

    // Looks at the point of each shot (counted from 0) the tick before and fires: a shot is a press, so one tick is enough.
    private static PhotoSetup Shooting(GameWorld world, Func<int, Vector3> point, int shots, int start = FirstShot, int every = ShotEvery)
    {
        PhotoStudio.Face(world.Player, point(0));
        return new PhotoSetup(world)
        {
            ShowsDamageNumbers = true,
            Ticks = start + (shots * every) + 20,
            Input = tick =>
            {
                var next = tick + 1 - start;
                if (next >= 0 && next % every == 0 && next / every < shots)
                {
                    PhotoStudio.Face(world.Player, point(next / every));
                }

                var since = tick - start;
                return PlayerInput.None with { Shoot = since >= 0 && since % every == 0 && since / every < shots };
            },
        };
    }

    // The head: near the top of the narrowest shot body (Gorm's is the top of his one body until he swings). The body: the widest one, aimed at beside its middle, for a ghoul's
    // head hangs before its torso.
    private static Vector3 PointOn(Player player, ITarget target, Aim aim)
    {
        var bodies = target.ShotBodies;
        if (aim == Aim.Head)
        {
            var head = bodies.MinBy(body => body.Radius);
            return head.Position + new Vector3(0f, head.Height - 0.15f, 0f);
        }

        var torso = bodies.MaxBy(body => body.Radius);
        var across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, torso.Position - player.Position));
        return torso.Position + new Vector3(0f, torso.Height * 0.45f, 0f) + (across * (torso.Radius - 0.12f));
    }
}
