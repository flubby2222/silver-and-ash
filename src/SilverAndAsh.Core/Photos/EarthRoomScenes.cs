using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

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
        Scene("earth-room-back", "from inside back to the opening", new(6.6f, 0f, 5f), new(4.9f, 1.7f, 0f)),
        new("earth-room-wall", "The secret room of earth from inside, the cracked wall still standing (issue #1416).",
            studio => new PhotoSetup(studio.AtEarthRoom(new(6.6f, 0f, 5f), new(4.9f, 1.4f, 0f), broken: false))),
        .. TextureVariants.Of(SurfaceKind.Wall).Select(wall => Breach(
            $"earth-room-breach-{wall.ToString().ToLowerInvariant()}", $"in a wall of the variant {wall}", wall, mirrored: false)),
        Breach("earth-room-breach-mirrored", "before a room that lies mirrored", masonry: null, mirrored: true),
    ];

    // The hole from outside, the wall round it on all sides: does the broken edge carry its stones on?
    private static PhotoScene Breach(string name, string what, TextureVariant? masonry, bool mirrored) => new(
        name, $"The hole broken into the secret room of earth from outside, {what} (issue #1416).",
        studio => new PhotoSetup(studio.AtEarthRoom(new(5.7f, 0f, -5.4f), new(5f, 1.65f, -2f), masonry: masonry, mirrored: mirrored)));

    /// <summary>The clip: a player walks from outside through the opening into the room and looks round in it.</summary>
    public static MotionScene WalkIn() => new(
        "earth-room-enter", "Walking from outside through the broken wall into the secret room of earth and looking round (issue #1416).",
        studio =>
        {
            var world = studio.AtEarthRoom(new(4.7f, 0f, -4.5f), new(4.7f, 1.45f, 4f));
            return new PhotoSetup(world) { Ticks = 342, Input = WalkInAndLookRound(world, way: 5.8f, from: _ => true) };
        });

    /// <summary>The clip: a player breaks the wall with a charged blow, walks through the hole and looks round in the room.</summary>
    public static MotionScene BreakAndWalkIn() => new(
        "earth-room-break", "The cracked wall before the secret room of earth broken with a charged blow, then through the hole and a look round (issue #1416).",
        studio =>
        {
            var world = studio.AtEarthRoom(new(5f, 0f, -3.4f), new(5f, 1.45f, 4f), broken: false);
            var walk = WalkInAndLookRound(world, way: 4.7f, from: run => run.Doors.Any(door => door.Kind == DoorKind.Cracked && door.IsOpen));
            var released = false;
            return new PhotoSetup(world)
            {
                Ticks = 460,
                Input = tick =>
                {
                    released |= world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f };
                    return walk(tick) with { Melee = !released };
                },
            };
        });

    // Straight on for so many metres, a moment of rest after `from` holds, then a look to both sides.
    private static Func<int, PlayerInput> WalkInAndLookRound(GameWorld world, float way, Func<GameWorld, bool> from)
    {
        const int Rest = 20;
        const float TurnPixels = 0.6f * MathF.PI / ControlSettings.MouseSensitivity;
        var start = world.Player.Position;
        var (free, inside) = (-1, -1); // the ticks the way was free and they arrived
        return tick =>
        {
            free = free < 0 && from(world) ? tick : free;
            inside = inside < 0 && Vector3.Distance(start, world.Player.Position) >= way ? tick : inside;
            if (inside >= 0)
            {
                // The window turns the view with every picture, not with the tick.
                world.Player.Look(PlayerInput.None with { Look = new Vector2(LookAround(tick - inside - Rest) * TurnPixels / Turn, 0f) });
            }

            var walks = free >= 0 && tick >= free + Rest && inside < 0;
            return PlayerInput.None with { Move = walks ? Vector2.UnitY : Vector2.Zero };
        };
    }

    // A look to the one side for a quarter of the time, then back past the middle and twice as far to the other.
    private static float LookAround(int tick) => tick is < 0 or >= 2 * Turn ? 0f : tick < Turn / 2 ? -1f : 1f;

    private static PhotoScene Scene(string name, string what, Vector3 feet, Vector3 target, EarthLayout earth = EarthLayout.Mirrored) =>
        new(name, $"The secret room of earth {what} (issue #1416).", studio => new PhotoSetup(studio.AtEarthRoom(feet, target, earth)));
}
