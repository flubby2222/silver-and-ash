using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Clips for the probe of issue #1264, NOT FOR MAIN: a ghoul is killed in the middle of its crawl or its wind-up, seen by a
/// player standing still, or from the side (the player steps there on the tick of the death).
/// </summary>
public static class GhoulDeathScenes
{
    /// <summary>The ticks shown from the death on: the body lies for 120 ticks before it is gone.</summary>
    public const int After = 116;

    public static IReadOnlyList<MotionScene> All { get; } =
    [
        Scene("ghul-tod-kriechen-2m", 2.2f, false, false, false),
        Scene("ghul-tod-kriechen-6m", 6f, false, false, false),
        Scene("ghul-tod-ausholen-2m", 0f, true, false, false),
        Scene("ghul-tod-kriechen-seite", 4f, false, false, true),
        Scene("ghul-tod-ausholen-seite", 0f, true, false, true),
        Scene("ghul-tod-stark-2m", 2.2f, false, true, false),
        Scene("ghul-tod-stark-seite", 4f, false, true, true),
        Scene("ghul-tod-stark-ausholen-seite", 0f, true, true, true),
        AtWall("ghul-tod-wand-schraeg", 4, 4, false, false),
        AtWall("ghul-tod-wand-vor", 0, 6, false, false),
        AtWall("ghul-tod-wand-ausholen", 4, 4, true, false),
        AtWall("ghul-tod-wand-stark", 4, 4, false, true),
        Starts("ghul-tod-anlaufen"),
    ];

    // Round 4: the ghoul crawls towards a player who stands so many metres to the side and ahead; on the tick of the death it is set
    // 0.05 m in front of the wall ahead, as it happens in played runs (messung/Echt.cs), and the player steps beside it.
    private static MotionScene AtWall(string name, int across, int ahead, bool windUp, bool strong) => new(
        name,
        "Probe #1264: a ghoul dies next to a wall.",
        studio =>
        {
            const int Cells = 9;
            const float Wall = (Cells - 1) * Level.CellSize;
            var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Cells).Select(z => new string([.. Enumerable.Range(0, Cells).Select(x =>
                x is 0 or Cells - 1 || z is 0 or Cells - 1 ? '#' : (x, z) == (5, 5) ? 'P' : (x, z) == (5 - (across / 2), 5 - (ahead / 2)) ? 'G' : '.')]))));
            var world = new GameWorld(level, PhotoStudio.Seed, strong ? studio.WithStrongGhouls() : studio.Balance) { Surfaces = SurfaceVariants.Plain };
            var ghoul = world.Ghouls[0];
            var since = -1;
            return new PhotoSetup(world)
            {
                Ticks = 400,
                ShowsOnlyTheWorld = true,
                Input = _ =>
                {
                    if (since >= 0)
                    {
                        since++;
                        return PlayerInput.None;
                    }

                    var way = (world.Player.Position - ghoul.Position) with { Y = 0f };
                    PhotoStudio.Face(world.Player, ghoul.Position + new System.Numerics.Vector3(0f, 0.35f, 0f));
                    if (windUp ? ghoul.WindUpProgress > 0.8f : way.Length() <= 3f)
                    {
                        since = 0;
                        ghoul.PlaceAt(new(8f, 0f, Wall - (0.4f * ghoul.SizeScale) - 0.05f));
                        ghoul.TakeDamage(100000, []);
                        world.Player.PlaceAt(ghoul.Position + (new System.Numerics.Vector3(ghoul.Facing.Z, 0f, -ghoul.Facing.X) * 2.3f) - (ghoul.Facing * 0.5f));
                        PhotoStudio.Face(world.Player, ghoul.Position + new System.Numerics.Vector3(0.1f, 0.25f, 0.1f));
                    }

                    return PlayerInput.None;
                },
                StopWhen = _ => since >= After,
            };
        },
        FrameEvery: 1);

    // Round 4: the ghoul dies in the second tick of its way, at full speed while its crawl has hardly begun.
    private static MotionScene Starts(string name) => new(
        name,
        "Probe #1264: a ghoul dies as it starts.",
        studio =>
        {
            var world = studio.Arena('G', 8);
            var ghoul = world.Ghouls[0];
            var (since, went) = (-1, 0);
            return new PhotoSetup(world)
            {
                Ticks = 400,
                ShowsOnlyTheWorld = true,
                Input = _ =>
                {
                    went += ghoul.Velocity.Length() > 1f ? 1 : 0;
                    if (since >= 0)
                    {
                        since++;
                    }
                    else if (went >= 2)
                    {
                        since = 0;
                        ghoul.TakeDamage(100000, []);
                        world.Player.PlaceAt(ghoul.Position + new System.Numerics.Vector3(2.4f, 0f, -0.2f));
                        PhotoStudio.Face(world.Player, ghoul.Position + new System.Numerics.Vector3(0f, 0.3f, -0.2f));
                    }

                    return PlayerInput.None;
                },
                StopWhen = _ => since >= After,
            };
        },
        FrameEvery: 1);

    private static MotionScene Scene(string name, float metres, bool windUp, bool strong, bool side) => new(
        name,
        "Probe #1264: a ghoul dies.",
        studio =>
        {
            var world = strong ? studio.ArenaStrongGhoul(8) : studio.Arena('G', 8);
            var ghoul = world.Ghouls[0];
            var since = -1;
            return new PhotoSetup(world)
            {
                Ticks = 400,
                ShowsOnlyTheWorld = true,
                Input = _ =>
                {
                    if (since >= 0)
                    {
                        since++;
                        return PlayerInput.None;
                    }

                    var way = world.Player.Position - ghoul.Position;
                    way.Y = 0f;
                    if (windUp ? ghoul.WindUpProgress > 0.8f : way.Length() <= metres)
                    {
                        since = 0;
                        ghoul.TakeDamage(100000, []);
                        if (side)
                        {
                            var ahead = System.Numerics.Vector3.Normalize(way);
                            var middle = ghoul.Position + (ahead * 0.2f);
                            world.Player.PlaceAt(middle + (new System.Numerics.Vector3(ahead.Z, 0f, -ahead.X) * 2.4f));
                            PhotoStudio.Face(world.Player, middle + new System.Numerics.Vector3(0f, 0.3f, 0f));
                        }
                    }
                    else
                    {
                        // The look the player keeps: at the middle of the ghoul as it comes.
                        PhotoStudio.Face(world.Player, ghoul.Position + new System.Numerics.Vector3(0f, 0.35f, 0f));
                    }

                    return PlayerInput.None;
                },
                StopWhen = _ => since >= After,
            };
        },
        FrameEvery: 1);
}
