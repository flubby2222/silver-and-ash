using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The crossbow skeleton of the level (issue #334) as a player meets it: a bare hall with room to run, the skeleton awake.
/// The one of the showroom has its own scenes (issue #497).
/// </summary>
internal static class CrossbowSkeletonScenes
{
    private const int HallWidth = 9;
    private const int PlayerRow = 2;
    private const int SkeletonRow = PlayerRow + 4;

    public static PhotoScene[] All() =>
    [
        new("crossbow-skeleton-flee-3m", "A crossbow skeleton of the level running away, 3 m off: bent low, the crossbow torn across the belly, the skull looking back (issue #334).",
            studio => Fleeing(studio, 2f, 3f)),
        new("crossbow-skeleton-burning-3m", "A crossbow skeleton of the level running away, 3 m off, set alight by a Cleansing Flame: the flames sit on the moving bones (issue #334).",
            studio => Fleeing(studio, 2f, 3f, StatusKind.CleansingFlame)),
        new("crossbow-skeleton-chilled-3m", "A crossbow skeleton of the level running away, 3 m off, chilled by a Grave Chill: the rime flecks lie on the moving bones (issue #334).",
            studio => Fleeing(studio, 2f, 3f, StatusKind.GraveChill)),
        new("crossbow-skeleton-flee-6m", "A crossbow skeleton of the level running away, 6 m off - can one tell that it flees? (issue #334)",
            studio => Fleeing(studio, 4f, 6f)),
        new("crossbow-skeleton-flee-9m", "A crossbow skeleton of the level running away, 9 m off - with values of its own that let it run so far (issue #334).",
            studio => Fleeing(studio, 6f, 9f)),
        new("crossbow-skeleton-span-8m", "A crossbow skeleton of the level spanning its crossbow 8 m away, the foot in the stirrup: the announcement of its shot (issue #334).",
            studio => Announcing(studio, 0.42f)),
        new("crossbow-skeleton-aim-8m", "A crossbow skeleton of the level taking aim 8 m away, just before the shot - no red eyes (issue #334).",
            studio => Announcing(studio, 0.95f)),
        new("crossbow-skeleton-bolt-8m", "The bolt of a crossbow skeleton 8 m away on its way to the player, 20 ticks after the shot: is it seen coming? (issue #334)",
            studio => new PhotoSetup(Hall(studio, 8f)) { Ticks = 900, StopWhen = PhotoScenes.TicksAfter<CrossbowSkeletonShot>(20) }),
        new("crossbow-skeleton-hit-6m", "A crossbow skeleton of the level 6 m away, five ticks after a shot has hit it: it flashes, chest and skull thrown back (issue #334).",
            studio => new PhotoSetup(Hall(studio, 6f))
            {
                Ticks = 60, Input = tick => PlayerInput.None with { Shoot = tick == 1 }, StopWhen = PhotoScenes.TicksAfter<CrossbowSkeletonHit>(5),
            }),
    ];

    public static MotionScene[] Clips() =>
    [
        new("crossbow-skeleton-fight", "A crossbow skeleton 8 m away from the first shot to its death: it spans, aims, shoots; the player steps aside, runs at it while it spans again, it gives the shot up and runs; shots hit it and it falls apart (issue #334).",
            studio => Fight(studio)),
    ];

    private static PhotoSetup Fleeing(PhotoStudio studio, float from, float metres, StatusKind? status = null)
    {
        var values = studio.Balance.CrossbowSkeleton;
        var world = Hall(studio, from, studio.Balance with
        {
            CrossbowSkeleton = values with { EvadeRange = MathF.Max(values.EvadeRange, from + 0.5f), EvadeEndRange = MathF.Max(values.EvadeEndRange, metres + 1f) },
        });
        if (status is { } kind)
        {
            world.ApplyStatus(world.CrossbowSkeletons[0], kind, world.Player);
        }

        return new PhotoSetup(world)
        {
            Ticks = 400,
            ShowsEnemyBars = status is not null,
            Input = _ => Looking(world),
            StopWhen = now => now.CrossbowSkeletons[0].State == CrossbowSkeletonState.Evading && Distance(now) >= metres,
        };
    }

    private static PhotoSetup Announcing(PhotoStudio studio, float progress) => new(Hall(studio, 8f))
    {
        Ticks = 900,
        StopWhen = world => world.CrossbowSkeletons[0] is { State: CrossbowSkeletonState.Announcing } skeleton && skeleton.WindUpProgress >= progress,
    };

    // Played as a player would, always looking at it.
    private static PhotoSetup Fight(PhotoStudio studio)
    {
        var world = Hall(studio, 8f);
        var (shotFor, fledFor) = (-1, -1);
        return new PhotoSetup(world)
        {
            Ticks = 700, // an elite takes six shots of the pistol; then until the bones have lain there for a while
            ShowsEnemyBars = true,
            ShowsDamageNumbers = true,
            Input = tick =>
            {
                var skeleton = world.CrossbowSkeletons.FirstOrDefault();
                if (skeleton is null || skeleton.IsDead)
                {
                    return PlayerInput.None;
                }

                shotFor = world.Events.OfType<CrossbowSkeletonShot>().Any() ? 0 : shotFor >= 0 ? shotFor + 1 : -1;
                fledFor = fledFor >= 0 || skeleton.State == CrossbowSkeletonState.Evading ? fledFor + 1 : -1;
                var move = shotFor is >= 14 and < 34 ? Vector2.UnitX
                    : fledFor < 0 && shotFor > 60 && skeleton is { State: CrossbowSkeletonState.Announcing, WindUpProgress: > 0.3f } or { State: CrossbowSkeletonState.BreakingOff } ? Vector2.UnitY
                    : fledFor is >= 0 and < 45 ? Vector2.UnitY * 0.6f
                    : Vector2.Zero;
                return Looking(world) with { Move = move, Shoot = fledFor >= 45 && fledFor % 44 == 1 };
            },
        };
    }

    // The view turns as in the game: once a frame, outside the tick (Player.Look).
    private static PlayerInput Looking(GameWorld world)
    {
        var body = world.CrossbowSkeletons[0].Body;
        PhotoStudio.Face(world.Player, body.Position + new Vector3(0f, body.Height * 0.6f, 0f));
        return PlayerInput.None;
    }

    private static float Distance(GameWorld world) => Vector3.Distance(world.Player.Position, world.CrossbowSkeletons[0].Position);

    // A hall of 18 by 32 m, the player near one end, the skeleton `metres` in front of them, both looking at each other.
    private static GameWorld Hall(PhotoStudio studio, float metres, Balance? balance = null)
    {
        const int Depth = 16;
        var text = string.Join('\n', Enumerable.Range(0, Depth).Select(z => new string([.. Enumerable.Range(0, HallWidth).Select(x =>
            x == 0 || z == 0 || x == HallWidth - 1 || z == Depth - 1 ? '#' : x == HallWidth / 2 && z == PlayerRow ? 'P' : '.')])));
        var world = new GameWorld(LevelParser.Parse(text).WithEnemies([], [], null, null, [(HallWidth / 2, SkeletonRow)]), PhotoStudio.Seed, balance ?? studio.Balance);
        var skeleton = world.CrossbowSkeletons[0];
        ((IEnemy)skeleton).PlaceAt(world.Player.Position + new Vector3(0f, 0f, metres));
        Looking(world);
        return world;
    }
}
