using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The secret room of earth (issue #1416), its wall broken but for one picture: from the views of the accepted sample (issue #1402), so the
/// pictures lie side by side with it. Places are metres from the corner of its inside: it is 10 x 6 m, the door lies at
/// 4 to 6 m, 2 m deep before z = 0.
/// </summary>
internal static class EarthRoomScenes
{
    // Ticks of a look to one side and back.
    private const int Turn = 100;

    public static PhotoScene[] All() =>
    [
        Scene("earth-room", "from the opening in its wall", new(5f, 0f, 0.05f), new(5f, 1.15f, 4f)),
        Scene("earth-room-around", "from the opening in its wall, the earth laid once round the room in tiles of 6.4 m for comparison",
            new(5f, 0f, 0.05f), new(5f, 1.15f, 4f), EarthLayout.Around),
        Scene("earth-room-corner", "from the corner beside the opening, along the long wall", new(0.9f, 0f, 0.9f), new(7f, 1.3f, 4.6f)),
        Scene("earth-room-corner-around", "from the same corner, the earth laid once round the room in tiles of 6.4 m for comparison",
            new(0.9f, 0f, 0.9f), new(7f, 1.3f, 4.6f), EarthLayout.Around),
        Scene("earth-room-yoke", "a yoke of its timber close by, the boards behind it", new(2.9f, 0f, 2.6f), new(3.8f, 1.9f, 6f)),
        Scene("earth-room-gap", "from outside: where the stone ends and the earth begins", new(5.55f, 0f, -4.3f), new(4.75f, 1.35f, 0.5f)),
        Scene("earth-room-10m", "from 10 m before its back wall, through the opening", new(5f, 0f, -4f), new(5f, 1.6f, 6f)),
        Scene("earth-room-frame", "from inside back to the opening and its timber frame", new(6.6f, 0f, 5f), new(4.9f, 1.7f, 0f)),
        new("earth-room-wall", "The secret room of earth from inside, the cracked wall in its frame still standing (issue #1416).",
            studio => new PhotoSetup(studio.AtEarthRoom(new(6.6f, 0f, 5f), new(4.9f, 1.4f, 0f), broken: false))),
    ];

    /// <summary>The clip: a player walks from outside through the opening into the room and looks round in it.</summary>
    public static MotionScene WalkIn() => new(
        "earth-room-enter", "Walking from outside through the broken wall into the secret room of earth and looking round (issue #1416).",
        studio =>
        {
            const int Rest = 20;
            const float Way = 5.8f; // m: past the frame, before the chest
            const float TurnPixels = 0.6f * MathF.PI / ControlSettings.MouseSensitivity;
            var world = studio.AtEarthRoom(new(4.7f, 0f, -4.5f), new(4.7f, 1.45f, 4f));
            var start = world.Player.Position;
            var inside = -1; // the tick they arrived
            return new PhotoSetup(world)
            {
                Ticks = 342, // the way in, a look to both sides and a moment of rest
                Input = tick =>
                {
                    if (inside < 0 && Vector3.Distance(start, world.Player.Position) >= Way)
                    {
                        inside = tick;
                    }

                    var walks = tick >= Rest && inside < 0;
                    if (inside >= 0)
                    {
                        // The window turns the view with every picture, not with the tick.
                        world.Player.Look(PlayerInput.None with { Look = new Vector2(LookAround(tick - inside - Rest) * TurnPixels / Turn, 0f) });
                    }

                    return PlayerInput.None with { Move = walks ? Vector2.UnitY : Vector2.Zero };
                },
            };
        });

    // A look to the one side for a quarter of the time, then back past the middle and twice as far to the other.
    private static float LookAround(int tick) => tick is < 0 or >= 2 * Turn ? 0f : tick < Turn / 2 ? -1f : 1f;

    private static PhotoScene Scene(string name, string what, Vector3 feet, Vector3 target, EarthLayout earth = EarthLayout.Mirrored) =>
        new(name, $"The secret room of earth {what} (issue #1416).", studio => new PhotoSetup(studio.AtEarthRoom(feet, target, earth)));
}
