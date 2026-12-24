using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The ceiling heights a room template may name (issue #1405): for each of them the room before an open door with a room
/// of another height behind it, so every transition shows from the higher and from the lower side; and the staircase
/// reaching the highest ceiling.
/// </summary>
internal static class HeightScenes
{
    // Cells (2 m each) from the player to the door: far enough to see the wall above it.
    private const int Cells = 4;

    // Where the player looks, as a share of the ceiling before the door: floor, door and ceiling all in the picture.
    private const float LookShare = 0.45f;

    public static PhotoScene[] All() =>
    [
        Door("height-35", 3.5f, 8f),
        Door("height-45", 4.5f, 6f),
        Door("height-60", 6f, 4.5f),
        Door("height-80", 8f, 3.5f),
        new("height-stairs-80", "The spiral staircase after Gorm's death in a boss room of 8 m: it reaches the ceiling (issue #1405).",
            studio => new PhotoSetup(studio.AfterGorm(10f, RoomTemplate.MaxCeilingHeight))
            {
                Ticks = 600,
                StopWhen = world => world.Stairs is { CanInteract: true },
            }),
    ];

    private static PhotoScene Door(string name, float near, float far) => new(
        name,
        string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"An open wooden door between a room of {near} m before it and a room of {far} m behind it (issue #1405)."),
        studio =>
        {
            var world = studio.DoorHall(DoorKind.Normal, open: true, cells: Cells, ceilings: (near, far));
            var door = world.Doors[0];
            var middle = (door.BoxMin + door.BoxMax) / 2f;
            PhotoStudio.Face(world.Player, new Vector3(middle.X, near * LookShare, middle.Z));
            return new PhotoSetup(world)
            {
                Ticks = 600,
                StopWhen = opened => opened.Doors[0].OpenFraction >= 1f,
            };
        });
}
