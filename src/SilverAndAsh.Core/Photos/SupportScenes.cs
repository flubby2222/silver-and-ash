using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The pillars, the stump and the corbels of issue #1532, each from 2 m and from 9 m, by the lantern alone. The vaults they
/// are made to bear are not in the game yet (issue #1454): what ends at 3 m or 5 m bears nothing in these pictures.
/// </summary>
internal static class SupportScenes
{
    // Where the piece stands: on the floor in the middle of the room, or on its north wall. In metres of the room below.
    private const float X = 8f;
    private const float FreeZ = 6f;
    private const float WallZ = Level.CellSize;

    // The door is off to the side: a piece on the wall beside a door is left out.
    // Eight cells deep behind the north wall: 9 m from a pillar in the room still leave the wall behind the player.
    private static readonly string[] Room =
    [
        "##+#####",
        "#......#",
        "#......#",
        "#......#",
        "#......#",
        "#......#",
        "#......#",
        "#...G..#",
        "#......#",
        "########",
    ];

    private static readonly float[] Distances = [2f, 9f];

    private static readonly Piece[] Pieces =
    [
        new("pillar-squat", "saeule_gedrungen_3", "The squat pillar", 6f, 0f, 1.5f, false),
        new("pillar-square-3", "pfeiler_eckig_3", "The square pillar of 3 m", 6f, 0f, 1.5f, false),
        new("pillar-square-5", "pfeiler_eckig_5", "The square pillar of 5 m in a room of 8 m", 8f, 0f, 2.5f, false),
        new("pillar-stump", "stumpf_buendel", "The stump of a bundled pillar", 6f, 0f, 1f, false),
        new("corbel-bell", "konsole_kelch", "The bell corbel, its top 3 m up", 6f, 3f, 2.4f, true),
        new("corbel-face", "konsole_neidkopf", "The corbel with the face, its top 3 m up", 6f, 3f, 2.5f, true),
    ];

    public static PhotoScene[] All() => [.. Pieces.SelectMany(piece => Distances.Select(metres => Scene(piece, metres)))];

    private static PhotoScene Scene(Piece piece, float metres) => new(
        $"{piece.Name}-{metres:0}m",
        $"{piece.What}, from {metres:0} m, by the lantern alone (issue #1532).",
        studio =>
        {
            var z = piece.OnWall ? WallZ : FreeZ;
            var template = RoomTemplateParser.Parse(
                string.Join('\n', [string.Create(CultureInfo.InvariantCulture, $"ceiling: {piece.Ceiling}"), .. Room]), RoomKind.Combat, "combat/support.txt");
            var fittings = RoomFittingsParser.Parse(
                string.Create(CultureInfo.InvariantCulture, $"model {piece.Model} {X} {piece.Height} {z} 0"),
                "combat/support.fittings", template, _ => true);
            var world = new RoomPreview(template.WithFittings(fittings), withEnemies: false).NewWorld(PhotoStudio.Seed, studio.Balance);

            // The preview lays a ring of wall round the template.
            var place = world.Fittings.Models.Single().Position;
            world.Player.PlaceAt(new Vector3(place.X, 0f, place.Z + metres));
            PhotoStudio.Face(world.Player, place with { Y = piece.LookAt });
            return new PhotoSetup(world);
        });

    // Height: where the origin of the model lies; LookAt: the height the player looks at.
    private sealed record Piece(string Name, string Model, string What, float Ceiling, float Height, float LookAt, bool OnWall);
}
