using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The marks of hits at doors (issue #1569): the pistol shoots at both posts, the lintel, the threshold and the leaf or the
/// grate of a door, then the player looks at the doorway from the side, where a mark in front of what is drawn would show.
/// </summary>
internal static class DoorMarkScenes
{
    private const int FirstShot = 150;      // a grate is down by then
    private const int TicksBetween = 50;    // more than the pistol's cooldown
    private const int TicksAfter = 60;      // the sparks and the muzzle flash are gone

    public static PhotoScene[] All() =>
    [
        Marks("door-marks-normal", "a wooden double door, from the side", DoorKind.Normal),
        Marks("door-marks-normal-front", "a wooden double door, from the front", DoorKind.Normal, front: true),
        Marks("door-marks-locked", "a locked door, from the side", DoorKind.Locked),
        Marks("door-marks-iron", "an iron door, from the side", DoorKind.Iron),
        Marks("door-marks-boss", "the boss portal, from the side", DoorKind.Boss),
        Marks("door-marks-grate", "a shut wooden door with its grate down, from the side", DoorKind.Normal, grate: true),
        Marks("door-marks-open", "the open arch of a wooden door, from the side", DoorKind.Normal, open: true),
    ];

    private static PhotoScene Marks(string name, string what, DoorKind kind, bool open = false, bool grate = false, bool front = false) =>
        new(name, $"Pistol shots at posts, lintel, threshold and middle of {what}: every mark lies on what is drawn (issue #1569).",
            studio => Shots(studio, kind, open, grate, front));

    private static PhotoSetup Shots(PhotoStudio studio, DoorKind kind, bool open, bool grate, bool front)
    {
        var world = studio.DoorHall(kind, open: open, grate: grate);
        var door = world.Doors[0];
        var face = door.BoxMin.Z;
        var middle = (door.BoxMin.X + door.BoxMax.X) / 2f;
        var half = (door.BoxMax.X - door.BoxMin.X) / 2f;
        var top = door.BoxMax.Y;
        var boss = kind == DoorKind.Boss;

        // Across from the middle and up, on the face of the doorway: left post, right post, lintel twice, threshold, middle.
        (float Across, float Up)[] targets =
        [
            (half - 0.12f, 1.3f),
            (0.15f - half, 1.9f),
            (0f, top - 0.45f),
            (0.55f, top - 0.7f),
            (-0.2f, 0.07f),
            (-0.45f, 1.3f),
        ];

        var last = FirstShot + ((targets.Length - 1) * TicksBetween);
        return new PhotoSetup(world)
        {
            Ticks = last + TicksAfter,
            Input = tick =>
            {
                if (grate && tick == 1)
                {
                    door.Bar();
                }

                var shot = tick - FirstShot;
                if (shot >= 0 && tick <= last && shot % TicksBetween == 0)
                {
                    var (across, up) = targets[shot / TicksBetween];
                    Aim(world.Player, new Vector3(middle + across, up, face));
                    return PlayerInput.None with { Shoot = true };
                }

                if (tick == last + 2)
                {
                    var stand = front
                        ? new Vector3(middle, 0f, face - 2.6f)
                        : new Vector3(middle - (boss ? 2.4f : 1.3f), 0f, face - (boss ? 4.2f : 2.2f));
                    world.Player.PlaceAt(stand);
                    Aim(world.Player, new Vector3(middle + (front ? 0f : 0.1f), boss ? 2.4f : 1.6f, face + 0.4f));
                }

                return PlayerInput.None;
            },
        };
    }

    // Turns the view straight at the target (sensitivity 1: the delta is in radians).
    private static void Aim(Player player, Vector3 target)
    {
        var aim = Vector3.Normalize(target - player.EyePosition);
        var view = player.View;
        view.ApplyMouse(new Vector2(view.YawRadians - MathF.Atan2(aim.X, aim.Z), view.PitchRadians - MathF.Asin(aim.Y)), 1f);
    }
}
