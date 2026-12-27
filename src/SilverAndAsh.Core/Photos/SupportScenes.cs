using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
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
        new("pillar-squat", "saeule_gedrungen_3", "The squat pillar", 6f, 0f, 1.5f, false, "box -0.625 -0.625 0.625 0.625 0 3"),
        new("pillar-square-3", "pfeiler_eckig_3", "The square pillar of 3 m", 6f, 0f, 1.5f, false, "box -0.5 -0.5 0.5 0.5 0 3"),
        new("pillar-square-5", "pfeiler_eckig_5", "The square pillar of 5 m in a room of 8 m", 8f, 0f, 2.5f, false, "box -0.5 -0.5 0.5 0.5 0 5"),
        new("pillar-stump", "stumpf_buendel", "The stump of a bundled pillar", 6f, 0f, 1f, false, "round 0.56 0 1.9"),
        new("corbel-bell", "konsole_kelch", "The bell corbel, its top 3 m up", 6f, 3f, 2.4f, true, "box -0.4 0 0.4 0.45 -0.75 0"),
        new("corbel-face", "konsole_neidkopf", "The corbel with the face, its top 3 m up", 6f, 3f, 2.5f, true, "box -0.35 0 0.35 0.45 -0.75 0"),
    ];

    // What a player shoots and throws at a piece before the picture: four shots, then two knives, each from ShotMetres away.
    private const float ShotMetres = 2f;
    private const int Shots = 4;

    // So far before the axis of the piece the player looks past it: the marks lie in the middle of the picture, not the stone.
    private const float MarksBeforeMiddle = 0.42f;

    // From where the marks are looked at: near, and well to the side of the shots, so a mark that hangs before the stone shows.
    private static readonly Marks[] MarkPictures =
    [
        new(Pieces[0], 75f, 1.5f, 1.4f, [(0f, 1.2f), (30f, 1.5f), (45f, 0.7f), (45f, 2.1f), (45f, 1.2f), (15f, 1.8f)]),
        new(Pieces[1], 75f, 1.5f, 1.4f, [(0f, 1.2f), (45f, 1.6f), (20f, 0.7f), (45f, 2.1f), (45f, 1.2f), (0f, 1.7f)]),
        new(Pieces[3], 75f, 1.4f, 0.9f, [(0f, 0.8f), (22f, 1f), (45f, 0.7f), (10f, 0.4f), (22f, 0.8f), (0f, 1.1f)]),
        new(Pieces[3], 250f, 1.4f, 1.4f, [(180f, 1.3f), (200f, 1.5f), (225f, 1.1f), (270f, 1.2f), (195f, 1.4f), (270f, 1.5f)], "break"),
        new(Pieces[4], 55f, 1.7f, 2.5f, [(0f, 2.85f), (0f, 2.45f), (25f, 2.65f), (-25f, 2.3f), (0f, 2.65f), (15f, 2.3f)]),
        new(Pieces[5], 55f, 1.7f, 2.5f, [(0f, 2.85f), (0f, 2.45f), (25f, 2.65f), (-15f, 2.3f), (0f, 2.6f), (15f, 2.3f)]),
    ];

    public static PhotoScene[] All() =>
        [.. Pieces.SelectMany(piece => Distances.Select(metres => Scene(piece, metres))), .. MarkPictures.Select(MarkScene)];

    private static PhotoScene Scene(Piece piece, float metres) => new(
        $"{piece.Name}-{metres:0}m",
        $"{piece.What}, from {metres:0} m, by the lantern alone (issue #1532).",
        studio =>
        {
            var world = World(studio, piece);
            var place = PlaceOf(world);
            world.Player.PlaceAt(new Vector3(place.X, 0f, place.Z + metres));
            PhotoStudio.Face(world.Player, place with { Y = piece.LookAt });
            return new PhotoSetup(world);
        });

    private static PhotoScene MarkScene(Marks marks) => new(
        $"{marks.Piece.Name}-{marks.Name}",
        $"{marks.Piece.What} after {Shots} shots of the pistol and {marks.Aims.Length - Shots} throwing knives, near and from the side: every mark and every knife sits on the stone (issue #1532).",
        studio =>
        {
            // The knives stick in the first stone: with the game's ricochets (issue #822) none would end in the piece.
            var values = studio.Balance with { KnifeFlight = studio.Balance.KnifeFlight with { Ricochets = 0 } };
            var world = World(studio, marks.Piece, values);
            var (player, place) = (world.Player, PlaceOf(world));
            player.Equip(1, WeaponKind.ThrowingKnives);
            var pause = SimulationClock.SecondsToTicks(MathF.Max(values.Pistol.Cooldown, values.ThrowingKnives.Cooldown)) + 1;

            Vector3 Beside(float degrees, float metres, float height)
            {
                var (sine, cosine) = MathF.SinCos(degrees * MathF.PI / 180f);
                return new Vector3(place.X + (metres * sine), height, place.Z + (metres * cosine));
            }

            return new PhotoSetup(world)
            {
                // After the last knife one more pause: it has arrived, and its sparks are gone.
                Ticks = (marks.Aims.Length + 1) * pause,
                Input = tick =>
                {
                    var turn = tick / pause;
                    if (turn >= marks.Aims.Length)
                    {
                        player.PlaceAt(Beside(marks.ViewDegrees, marks.ViewMetres, 0f));
                        PhotoStudio.Face(player, Beside(marks.Aims[0].Degrees, MarksBeforeMiddle, marks.LookAt));
                        return PlayerInput.None;
                    }

                    player.PlaceAt(Beside(marks.Aims[turn].Degrees, ShotMetres, 0f));
                    PhotoStudio.Face(player, place with { Y = marks.Aims[turn].Height });
                    return PlayerInput.None with
                    {
                        Shoot = tick % pause == pause - 1,
                        SelectSlot = tick == Shots * pause ? 1 : null,
                    };
                },
            };
        });

    private static GameWorld World(PhotoStudio studio, Piece piece, Balance? balance = null)
    {
        var z = piece.OnWall ? WallZ : FreeZ;
        var template = RoomTemplateParser.Parse(
            string.Join('\n', [string.Create(CultureInfo.InvariantCulture, $"ceiling: {piece.Ceiling}"), .. Room]), RoomKind.Combat, "combat/support.txt");
        string[] lines =
        [
            $"body {piece.Model} {piece.Body}{(studio.StoneOf is null ? string.Empty : " shots drawn")}",
            string.Create(CultureInfo.InvariantCulture, $"model {piece.Model} {X} {piece.Height} {z} 0"),
        ];
        var fittings = RoomFittingsParser.Parse(string.Join('\n', lines), "combat/support.fittings", template, _ => true, studio.StoneOf);
        return new RoomPreview(template.WithFittings(fittings), withEnemies: false).NewWorld(PhotoStudio.Seed, balance ?? studio.Balance);
    }

    // The preview lays a ring of wall round the template: where the piece stands is asked of the world.
    private static Vector3 PlaceOf(GameWorld world) => world.Fittings.Models.Single().Position;

    // Height: where the origin of the model lies; LookAt: the height the player looks at; Body: what stands in the way.
    private sealed record Piece(string Name, string Model, string What, float Ceiling, float Height, float LookAt, bool OnWall, string Body);

    // Degrees round the piece, 0 in front of it; Aims: from where and at what height of its axis.
    private sealed record Marks(
        Piece Piece, float ViewDegrees, float ViewMetres, float LookAt, (float Degrees, float Height)[] Aims, string Name = "marks");
}
