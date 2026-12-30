using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Probe for issue #1795, never for main: the clips behind the sign of a stunned Gorm. The statuses are put on as a weapon
/// would and put on again as soon as they run out, until a second and a half before the end, so one also sees them go.
/// </summary>
internal static class SlowSignProbeScenes
{
    public static IEnumerable<MotionScene> Clips() =>
    [
        new("p1795-near", "Issue #1795: Gorm stunned, the player walks up close; he goes on attacking.",
            studio => Near(studio)),
        new("p1795-far", "Issue #1795: Gorm stunned from 10 m: the hook throw, then he walks in and attacks.",
            studio => Far(studio, StatusKind.Stun)),
        new("p1795-both", "Issue #1795: like p1795-far with Grave Chill and stun at once.",
            studio => Far(studio, StatusKind.Stun, StatusKind.GraveChill)),
        new("p1795-chill", "Issue #1795: like p1795-far with Grave Chill alone.",
            studio => Far(studio, StatusKind.GraveChill)),
        new("p1795-ghoul", "Issue #1795: a stunned ghoul for comparison: it stands still.",
            studio => Ghoul(studio)),
    ];

    private static PhotoSetup Near(PhotoStudio studio)
    {
        var world = studio.Arena('T', 6, RoomTemplate.RoomCeilingHeight);
        const int Ticks = 390;
        return new PhotoSetup(world)
        {
            Ticks = Ticks,
            Input = tick =>
            {
                Keep(world, world.Gorm!, tick, 12, Ticks - 90, StatusKind.Stun);
                var apart = Vector2.Distance(
                    new(world.Gorm!.Position.X, world.Gorm.Position.Z), new(world.Player.Position.X, world.Player.Position.Z));
                return PlayerInput.None with { Move = tick >= 6 && tick < 60 && apart > 2.6f ? Vector2.UnitY : Vector2.Zero };
            },
        };
    }

    private static PhotoSetup Far(PhotoStudio studio, params StatusKind[] kinds)
    {
        var world = studio.Arena('T', 10, RoomTemplate.RoomCeilingHeight);
        const int Ticks = 450;
        return new PhotoSetup(world)
        {
            Ticks = Ticks,
            Input = tick =>
            {
                Keep(world, world.Gorm!, tick, 12, Ticks - 90, kinds);

                // A step to the side as the hook comes, so it misses, and the view turns with him: Gorm stays in the middle
                // of the picture, clear of the weapons in the hands.
                PhotoStudio.Face(world.Player, world.Gorm!.Position + new Vector3(0f, 1.3f, 0f));
                return PlayerInput.None with { Move = tick >= 24 && tick < 46 ? Vector2.UnitX : Vector2.Zero };
            },
        };
    }

    private static PhotoSetup Ghoul(PhotoStudio studio)
    {
        var world = studio.Arena('G', 6);
        return new PhotoSetup(world)
        {
            Ticks = 180,
            Input = tick =>
            {
                Keep(world, world.Ghouls[0], tick, 24, 100, StatusKind.Stun);
                return PlayerInput.None;
            },
        };
    }

    private static void Keep(GameWorld world, IEnemy enemy, int tick, int from, int until, params StatusKind[] kinds)
    {
        if (tick < from || tick > until)
        {
            return;
        }

        foreach (var kind in kinds.Where(kind => !enemy.Status.Has(kind)))
        {
            world.ApplyStatus(enemy, kind, world.Player);
        }
    }
}
