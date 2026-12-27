using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1585: the file with the fixed fittings of a room is read piece by piece, and what cannot be right is refused with its line.</summary>
public class RoomFittingsParserTests
{
    // Six by six cells of a combat room, two door slots in the north wall, 6 m high.
    private const string Room = "##++##\n#....#\n#....#\n#....#\n#.GG.#\n######";
    private const string Name = "combat/trial.fittings";

    private static RoomTemplate Template(string room = Room) => RoomTemplateParser.Parse(room, RoomKind.Combat, "combat/trial.txt");

    private static RoomFittings Read(string text) => RoomFittingsParser.Parse(text, Name, Template(), model => model is "coffin" or "flame");

    [Fact]
    public void Every_word_gives_its_piece()
    {
        var fittings = Read(
            """
            # a comment, then an empty line

            look D A C
            look D D C  1 1 2 2      # a part of the room
            gate 2 0 3 0
            body coffin box -0.9 -0.3 0.9 0.3  0 0.8
            tile TombLow 1 2 west
            niche DeepWithShelf Candles 1 4 west lit
            pillar 2 6 west
            hole 4 2 east 0 1.9375
            hole 4 3 east 0 1.5 0.25 1.75
            model coffin 3 0 5 90
            prop coffin 5 1 5 0
            flame flame 5 0.5 7 -20
            light candelabrum 5 1 7
            moss 3 0 3  1.5 0.5
            soot 2 1 5 west 1 0.5
            """);

        Assert.Equal(
            [new FittedLook(new RoomLook(TextureVariant.D, TextureVariant.A, TextureVariant.C)), new FittedLook(new RoomLook(TextureVariant.D, TextureVariant.D, TextureVariant.C), (1, 1), (2, 2))],
            fittings.Looks);
        Assert.Equal(new FittedGate((2, 0), (3, 0)), fittings.Gate);
        Assert.All(fittings.Groups, group => Assert.False(group.AtGate));
        var body = new FittedBody(new Vector2(-0.9f, -0.3f), new Vector2(0.9f, 0.3f), 0f, 0.8f, IsRound: false);
        Fitting[] pieces =
        [
            new FittedTile(1, 2, RoomSide.West, WallTileKind.TombLow),
            new FittedNiche(1, 4, RoomSide.West, WallNicheForm.DeepWithShelf, WallNicheFilling.Candles, IsLit: true),
            new FittedPillar(new Vector3(2f, 0f, 6f), RoomSide.West),
            new FittedHole(4, 2, RoomSide.East, 0f, 2f, 0f, 1.9375f),
            new FittedHole(4, 3, RoomSide.East, 0.25f, 1.75f, 0f, 1.5f),
            new FittedModel("coffin", new Vector3(3f, 0f, 5f), 90f, FittedModelKind.Stone, body),
            new FittedModel("coffin", new Vector3(5f, 1f, 5f), 0f, FittedModelKind.Prop, body),
            new FittedModel("flame", new Vector3(5f, 0.5f, 7f), -20f, FittedModelKind.Flame),
            new FittedLight(RoomLightKind.Candelabrum, new Vector3(5f, 1f, 7f)),
            new FittedLayer(SurfaceLayer.Round(SurfaceLayerKind.Moss, new Vector3(3f, 0f, 3f), 1.5f, 0.5f)),
            new FittedLayer(SurfaceLayer.OnWall(SurfaceLayerKind.Soot, new Vector3(2f, 1f, 5f), RoomSide.West, 1f, 0.5f)),
        ];
        Assert.Equal(pieces, fittings.Groups.Select(group => Assert.Single(group.Pieces)));
    }

    [Theory]
    [InlineData("moss", SurfaceLayerKind.Moss)]
    [InlineData("earth", SurfaceLayerKind.Earth)]
    [InlineData("damp", SurfaceLayerKind.Damp)]
    public void Every_kind_that_lies_round_a_place_has_its_word(string word, SurfaceLayerKind kind)
    {
        var layer = Assert.IsType<FittedLayer>(Assert.Single(Assert.Single(Read($"{word} 3 0 5  1.5 0.5 1.4").Groups).Pieces)).Layer;

        Assert.Equal(SurfaceLayer.Round(kind, new Vector3(3f, 0f, 5f), 1.5f, 0.5f, 1.4f), layer);
    }

    [Theory]
    [InlineData("soot", SurfaceLayerKind.Soot)]
    [InlineData("water", SurfaceLayerKind.Water)]
    public void Every_kind_that_runs_on_a_wall_has_its_word(string word, SurfaceLayerKind kind)
    {
        var layer = Assert.IsType<FittedLayer>(Assert.Single(Assert.Single(Read($"{word} 2 1 5 west 1 0.5").Groups).Pieces)).Layer;

        Assert.Equal(SurfaceLayer.OnWall(kind, new Vector3(2f, 1f, 5f), RoomSide.West, 1f, 0.5f), layer);
    }

    [Fact]
    public void A_group_holds_what_stands_between_its_lines()
    {
        var fittings = Read("gate 2 0 3 0\ngroup gate\nmodel coffin 3 0 5 0\nlight brazier 3 2 5\nend\ngroup\nprop coffin 3 0 7 0\nend");

        Assert.Equal([(2, true), (1, false)], fittings.Groups.Select(group => (group.Pieces.Count, group.AtGate)));
    }

    [Theory]
    [InlineData("window 1 2 west", "Unknown word 'window'")]
    [InlineData("model barrel 3 0 5 0", "no model assets/models/barrel.glb")]
    [InlineData("body barrel round 0.4 0 1", "no model assets/models/barrel.glb")]
    [InlineData("model coffin 13 0 5 0", "outside the room")]
    [InlineData("model coffin -1 0 5 0", "outside the room")]
    [InlineData("model coffin 3 0 -1 0", "outside the room")]
    [InlineData("model coffin 3 0 40 0", "outside the room")]
    [InlineData("model coffin 3 -1 5 0", "outside the room")]
    [InlineData("light brazier 3 7 5", "outside the room")]
    [InlineData("light lamp 3 1 5", "lamp")]
    [InlineData("tile TombLow 7 2 west", "outside the room")]
    [InlineData("tile TombLow 2 2 west", "no open cell with a wall on its West side")]
    [InlineData("tile TombLow 1 2 up", "up")]
    [InlineData("tile Crypt 1 2 west", "Crypt")]
    [InlineData("hole 1 2 west 1 7", "does not lie within its wall field")]
    [InlineData("hole 1 2 west 0 1 1.5 2.5", "does not lie within its wall field")]
    [InlineData("look D A", "ceiling")]
    [InlineData("look E A A", "There is no wall E")]
    [InlineData("look A A A 3 3 2 2", "north-west")]
    [InlineData("look A A A 1 1 2 6", "outside the room")]
    [InlineData("gate 2 1 3 1", "A gate lies in one wall")]
    [InlineData("group gate", "needs a 'gate' line")]
    [InlineData("group door", "Unknown group 'door'")]
    [InlineData("end", "without a 'group'")]
    [InlineData("body coffin box 1 0 0 1 0 1", "smaller numbers first")]
    [InlineData("body coffin ball 1 0 1", "Unknown form 'ball'")]
    [InlineData("model coffin 3 0 five 0", "five")]
    [InlineData("model coffin 3 0 5 NaN", "NaN")]
    [InlineData("model coffin 3 0 5", "degrees")]
    [InlineData("model coffin 3 0 5 0 7", "7")]
    [InlineData("moss 3 0 3 -1 0.5", "must be above 0")]
    public void What_cannot_be_right_is_refused_with_its_line(string line, string part)
    {
        var problem = Assert.Throws<LevelFormatException>(() => Read($"# first line\nmodel coffin 3 0 5 0\n{line}\n"));

        Assert.Equal(3, problem.LineNumber);
        Assert.Contains(Name, problem.Message, StringComparison.Ordinal);
        Assert.Contains(part, problem.Message, StringComparison.Ordinal);
    }

    // Issue #1532: the last two words of a body.
    [Fact]
    public void Shots_drawn_gives_a_body_the_stone_of_its_model()
    {
        const string Line = "body coffin box -1 -1 1 1 0 1";
        var stone = new DrawnStone([Vector3.Zero, Vector3.UnitX, Vector3.UnitY], [0, 1, 2]);
        FittedBody BodyFrom(string text) => Assert.IsType<FittedModel>(Assert.Single(RoomFittingsParser.Parse(
            $"{text}\nmodel coffin 3 0 5 0", Name, Template(), _ => true, model => model == "coffin" ? stone : throw new InvalidDataException(model)).Groups).Pieces.Single()).Body!;

        Assert.Null(BodyFrom(Line).Stone);
        Assert.Same(stone, BodyFrom($"{Line} shots drawn").Stone);
        Assert.Equal(BodyFrom(Line), BodyFrom($"{Line} shots drawn") with { Stone = null });
    }

    [Theory]
    [InlineData("shots", "The end of shots of 'body' is missing")]
    [InlineData("shots body", "nothing or 'shots drawn'")]
    [InlineData("drawn shots", "nothing or 'shots drawn'")]
    [InlineData("shots drawn 1", "one value too many")]
    [InlineData("shots drawn", "no part")]
    public void Shots_drawn_is_refused_with_its_line_if_it_cannot_be(string words, string part)
    {
        var problem = Assert.Throws<LevelFormatException>(() => RoomFittingsParser.Parse(
            $"\nbody coffin round 1 0 1 {words}", Name, Template(), _ => true,
            _ => words == "shots drawn" ? throw new InvalidDataException("no part") : new DrawnStone([Vector3.Zero, Vector3.UnitX, Vector3.UnitY], [0, 1, 2])));

        Assert.Equal(2, problem.LineNumber);
        Assert.Contains(part, problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Shots_drawn_needs_somebody_who_reads_the_model()
    {
        var problem = Assert.Throws<LevelFormatException>(() => Read("body coffin round 1 0 1 shots drawn"));

        Assert.Contains("Nobody reads the model 'coffin'", problem.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tile TombLow 1 2 west\nhole 1 2 west 0 1", 2, "already has")]
    [InlineData("gate 2 0 3 0\ngate 2 0 3 0", 2, "Second 'gate'")]
    [InlineData("body coffin round 1 0 1\nbody coffin round 1 0 1", 2, "Second body")]
    [InlineData("group\ngroup", 2, "group inside a group")]
    [InlineData("group\nend", 2, "empty")]
    [InlineData("\ngroup\nmodel coffin 3 0 5 0\n", 2, "no 'end'")]
    public void Lines_that_do_not_go_together_are_refused(string text, int line, string part)
    {
        var problem = Assert.Throws<LevelFormatException>(() => Read(text));

        Assert.Equal(line, problem.LineNumber);
        Assert.Contains(part, problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_hall_of_the_game_brings_its_fittings_and_no_other_room_has_any()
    {
        var templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

        Assert.Equal(["boss/great-hall.txt"], templates.Where(template => template.Fittings is not null).Select(template => template.Name));
        Assert.True(templates.Single(template => template.Fittings is not null).Fittings!.Groups.Count > 50);
    }

    [Fact]
    public void Fittings_without_their_room_are_refused_when_the_rooms_are_loaded()
    {
        var folder = Directory.CreateTempSubdirectory("rooms");
        try
        {
            foreach (var source in Directory.GetFiles(RepositoryFiles.Find("assets/rooms"), "*.txt", SearchOption.AllDirectories))
            {
                var target = Path.Combine(folder.FullName, Path.GetFileName(Path.GetDirectoryName(source))!, Path.GetFileName(source));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
            }

            Assert.NotEmpty(RoomTemplateParser.LoadAll(folder.FullName)); // the copy itself is sound
            File.WriteAllText(Path.Combine(folder.FullName, "boss", "great-hal.fittings"), "look A A A\n");

            var problem = Assert.Throws<LevelFormatException>(() => RoomTemplateParser.LoadAll(folder.FullName));
            Assert.Contains("great-hal", problem.Message, StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
