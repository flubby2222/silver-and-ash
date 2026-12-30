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

    [Fact]
    public void The_edge_of_a_broken_wall_needs_its_model_for_every_wall()
    {
        // Issue #1416: 'masonry' names one model for each variant of the wall, a to d.
        RoomFittings With(params string[] models) =>
            RoomFittingsParser.Parse("\nmasonry edge 3 0 5 180", Name, Template(), model => models.Contains(model));

        var piece = Assert.Single(Assert.Single(With("edge_a", "edge_b", "edge_c", "edge_d").Groups).Pieces);
        Assert.Equal(new FittedModel("edge", new Vector3(3f, 0f, 5f), 180f, FittedModelKind.Stone) { FollowsMasonry = true }, piece);

        var problem = Assert.Throws<LevelFormatException>(() => With("edge", "edge_a", "edge_b", "edge_d"));
        Assert.Equal(2, problem.LineNumber);
        Assert.Contains("no model assets/models/edge_c.glb", problem.Message, StringComparison.Ordinal);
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
    public void A_round_body_is_a_cylinder_of_its_radius()
    {
        var piece = Assert.IsType<FittedModel>(Assert.Single(Assert.Single(Read("body coffin round 0.4 0.1 1.2\nprop coffin 3 0 5 0").Groups).Pieces));

        Assert.Equal(new FittedBody(new Vector2(-0.4f), new Vector2(0.4f), 0.1f, 1.2f, IsRound: true), piece.Body);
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
    public void The_hall_and_the_room_of_earth_bring_their_fittings_and_no_other_room_has_any()
    {
        // The second one came with issue #1416 (secret/nook.fittings), the third with issue #1815 (the coffins of
        // treasure/crypt.fittings).
        var templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

        Assert.Equal(["boss/great-hall.txt", "secret/nook.txt", "treasure/crypt.txt"], templates.Where(template => template.Fittings is not null).Select(template => template.Name).Order());
        Assert.True(templates.Single(template => template.Name == "boss/great-hall.txt").Fittings!.Groups.Count > 50);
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

    // ---- The place of the staircase of a boss room (issue #1813) ----------------------------------------------------

    private const string BossRoom = "##+###\n#....#\n#.##.#\n#....#\n#.T..#\n######";

    private static RoomFittings ReadBoss(string text) => RoomFittingsParser.Parse(
        text, "boss/trial.fittings", RoomTemplateParser.Parse(BossRoom, RoomKind.Boss, "boss/trial.txt"), _ => true);

    [Fact]
    public void Stairs_names_the_corner_the_staircase_of_a_boss_room_rises_at()
    {
        Assert.Equal(new Vector2(4f, 8f), ReadBoss("stairs 4 8").Stairs);
        Assert.Null(ReadBoss("model coffin 3 0 3 0").Stairs);
    }

    [Theory]
    [InlineData("stairs 5 9", 1, "corner of four open cells")]
    [InlineData("stairs 6 6", 1, "corner of four open cells")]
    [InlineData("stairs 2 8", 1, "corner of four open cells")]
    [InlineData("stairs 40 8", 1, "outside the room")]
    [InlineData("stairs 4", 1, "stairs")]
    [InlineData("stairs 4 8\nstairs 6 8", 2, "Second 'stairs'")]
    public void A_place_no_staircase_can_rise_at_is_refused_with_its_line(string text, int line, string part)
    {
        var problem = Assert.Throws<LevelFormatException>(() => ReadBoss(text));

        Assert.Equal(line, problem.LineNumber);
        Assert.Contains(part, problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_a_boss_room_has_a_staircase()
    {
        var problem = Assert.Throws<LevelFormatException>(() => Read("stairs 4 6"));

        Assert.Contains("Only a boss room", problem.Message, StringComparison.Ordinal);
    }
}
