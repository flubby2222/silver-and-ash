using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Two rooms with a boss door between them, for the ghouls that die at its portal (issue #1501). The portal is the one the
/// world itself puts into its boss door. Places are given in the portal's own measure: metres across from the middle of the
/// passage and along from the door plane, negative towards the room the ghoul is in.
/// </summary>
internal sealed record PortalHall(bool PassesAlongZ)
{
    /// <summary>The door in the south wall: the passage runs along Z, the portal's middle at (10, 9).</summary>
    public string Map => PassesAlongZ
        ? "##########\n#....P...#\n#........#\n#..G.....#\n####..####\n#........#\n#........#\n##########"
        : "########\n#...#..#\n#...#..#\n#...#..#\n#P.....#\n#......#\n#.G.#..#\n#...#..#\n#...#..#\n########";

    public IReadOnlyList<LevelDoor> Doors =>
    [
        PassesAlongZ
            ? new(4, 4, 0, 1, RoomSide.South, DoorKind.Boss) { MoreCells = [(5, 4)] }
            : new(4, 4, 0, 1, RoomSide.East, DoorKind.Boss) { MoreCells = [(4, 5)] },
    ];

    /// <summary>The place <paramref name="across"/> and <paramref name="along"/> from the middle of the portal, on the floor.</summary>
    public Vector3 At(float across, float along) =>
        PassesAlongZ ? new(10f + across, 0f, 9f + along) : new(9f + along, 0f, 10f + across);

    /// <summary>A world of these rooms; the boss door is still closed.</summary>
    public GameWorld World() => new(LevelParser.Parse(Map), 7, Balance.Default, Doors);
}
