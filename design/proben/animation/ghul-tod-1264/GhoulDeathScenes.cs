using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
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
    ];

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
