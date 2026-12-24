using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// PROBE #1264, NOT FOR MAIN: the death of the crypt warden and of the crossbow skeleton, seen by a player standing still,
/// or from the side (the player steps there on the tick of the death). The warden is really killed; the skeleton is only an
/// exhibit and cannot die, so the player fires at tick 30 and the view plays the table from there.
/// </summary>
public static class TodScenes
{
    /// <summary>The ticks shown from the death on.</summary>
    private const int After = 162;

    /// <summary>Tick of the warden's death and of the shot at the skeleton.</summary>
    private const int Before = 30;

    public static IReadOnlyList<MotionScene> All { get; } =
    [
        Warden("tod-waechter-vorn", false),
        Warden("tod-waechter-seite", true),
        Placed("tod-waechter-fern", new(9f, 0f, 13f), new(9f, 0f, 5f)),
        Placed("tod-waechter-wand", new(2.55f, 0f, 11f), new(3.7f, 0f, 7.3f)),
        Placed("tod-waechter-saeule", new(9f, 0f, 11f), new(10.8f, 0f, 7.5f), column: true),
        Placed("tod-waechter-ring", new(9f, 0f, 11f), new(9f, 0f, 6.5f), ring: true),
        Skeleton("tod-skelett-vorn", false),
        Skeleton("tod-skelett-seite", true),
    ];

    private static MotionScene Warden(string name, bool side) => new(
        name,
        "Probe #1264: a crypt warden dies.",
        studio =>
        {
            var world = studio.ArenaCryptWarden(6);
            var warden = world.CryptWardens[0];
            var tick = 0;
            return new PhotoSetup(world)
            {
                Ticks = 400,
                ShowsOnlyTheWorld = true,
                Input = _ =>
                {
                    tick++;
                    if (tick <= Before)
                    {
                        PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, 1.1f, 0f));
                    }

                    if (tick == Before)
                    {
                        var ahead = world.Player.Position - warden.Position;
                        ahead.Y = 0f;
                        ahead = Vector3.Normalize(ahead);
                        warden.TakeDamage(100000, []);
                        if (side)
                        {
                            // The side without the staff, so it does not hide the body.
                            var across = -new Vector3(ahead.Z, 0f, -ahead.X);
                            var middle = warden.Position + (ahead * 0.5f);
                            world.Player.PlaceAt(middle + (across * 3.6f));
                            PhotoStudio.Face(world.Player, middle + new Vector3(0f, 0.8f, 0f));
                        }
                        else
                        {
                            world.Player.PlaceAt(warden.Position + (ahead * 3.6f));
                            PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, 0.8f, 0f));
                        }
                    }

                    return PlayerInput.None;
                },
                StopWhen = _ => tick >= Before + After,
            };
        },
        FrameEvery: 1);

    // Round 2: the warden at a chosen place in a bare hall of 9 by 10 cells (walls from x = 2 m and up to x = 16 m),
    // seen from a chosen place. The column stands where his staff comes to stand. With the ring he dies while he announces it.
    private static MotionScene Placed(string name, Vector3 stands, Vector3 from, bool column = false, bool ring = false) => new(
        name,
        "Probe #1264: a crypt warden dies.",
        studio =>
        {
            var text = string.Join('\n', Enumerable.Range(0, 10).Select(z => new string(
                [.. Enumerable.Range(0, 9).Select(x => x == 0 || z == 0 || x == 8 || z == 9 ? '#' : x == 4 && z == 2 ? 'P' : '.')])));
            var level = LevelParser.Parse(text).WithEnemies([], [], null, [((int)(stands.X / Level.CellSize), (int)(stands.Z / Level.CellSize))]);
            var ahead = Vector3.Normalize(from - stands);
            if (column)
            {
                var side = new Vector3(ahead.Z, 0f, -ahead.X);   // the warden's staff side
                var at = stands + (side * 0.95f) + (ahead * 1.05f);
                level = level.WithColumns([new Column(at.X, at.Z)]);
            }

            var balance = ring
                ? Balance.Default with { CryptWarden = Balance.Default.CryptWarden with { RingInterval = 0.1f, RingIntervalHurtAllies = 0.1f } }
                : Balance.Default;
            var world = new GameWorld(level, 1, balance) { Surfaces = SurfaceVariants.Plain };
            var warden = world.CryptWardens[0];
            var tick = 0;
            var killAt = ring ? Before + 40 : Before;
            return new PhotoSetup(world)
            {
                Ticks = 400,
                ShowsOnlyTheWorld = true,
                Input = _ =>
                {
                    tick++;
                    if (tick == 1)
                    {
                        world.Player.PlaceAt(from);
                        warden.PlaceAt(stands);
                    }

                    if (tick < killAt && !ring)
                    {
                        warden.PlaceAt(stands);
                    }

                    PhotoStudio.Face(world.Player, stands + new Vector3(0f, 0.9f, 0f));
                    if (tick == killAt)
                    {
                        warden.TakeDamage(100000, []);
                    }

                    return PlayerInput.None;
                },
                StopWhen = _ => tick >= killAt + After,
            };
        },
        FrameEvery: 1);

    private static MotionScene Skeleton(string name, bool side) => new(
        name,
        "Probe #1264: the crossbow skeleton is shot and dies.",
        studio =>
        {
            var world = PhotoScenes.BeforeEquipment(studio, piece => piece is CrossbowSkeletonPiece shown && shown.Stance == CrossbowSkeletonStance.Rest);
            var skeleton = world.Showroom!.CrossbowSkeletons.First(exhibit => exhibit.Stance == CrossbowSkeletonStance.Rest);
            var across = new Vector3(skeleton.Facing.Z, 0f, -skeleton.Facing.X);
            var from = side ? skeleton.Position + (across * 2.6f) + (skeleton.Facing * 0.3f) : skeleton.Position + (skeleton.Facing * 3f);
            var tick = 0;
            return new PhotoSetup(world)
            {
                Ticks = Before + After,
                ShowsOnlyTheWorld = true,
                Input = _ =>
                {
                    if (tick++ == 0)
                    {
                        world.Player.PlaceAt(from);
                        PhotoStudio.Face(world.Player, skeleton.Position + new Vector3(0f, side ? 0.6f : 0.8f, 0f) + (skeleton.Facing * (side ? 0.3f : 0f)));
                    }

                    return PlayerInput.None with { Shoot = tick == Before };
                },
            };
        },
        FrameEvery: 1);
}
