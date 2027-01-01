using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1007: props in the level format - a small letter puts them into its cell, with their back to the wall.</summary>
public class PropPlacementTests
{
    private const float Gap = PropPlacement.WallGap;

    [Fact]
    public void Every_symbol_puts_its_props_on_the_floor_of_its_cell()
    {
        Assert.All(PropLibrary.Sets, set =>
        {
            var level = LevelParser.Parse($"#####\n#P..#\n#.{set.Symbol}.#\n#...#\n#####");

            Assert.Equal(set.Parts.Select(part => part.Kind), level.Props.Select(prop => prop.Kind));
            Assert.Equal(
                set.Parts.Select(part => part.Kind.Hangs ? Cell.Floor.CeilingHeight - part.Kind.Body.Height : part.Up),
                level.Props.Select(prop => prop.Foot));
            // Issue #1531: the rug alone is wider than a cell; it lies flat and reaches into the cells beside its own.
            Assert.All(level.Props, prop => Assert.Equal(
                prop.Kind.Name == "rug" ? [(1, 2), (2, 2), (3, 2)] : [(2, 2)], PropWays.CellsUnder(prop)));
            Assert.Equal(Cell.Floor, level[2, 2]);
        });
    }

    [Theory]
    [InlineData("#", ".", ".", ".", 0)]   // wall in the north: it faces south
    [InlineData(".", "#", ".", ".", 1)]   // west: faces east
    [InlineData(".", ".", "#", ".", 2)]
    [InlineData(".", ".", ".", "#", 3)]
    [InlineData(".", ".", ".", ".", 0)]
    [InlineData("#", "#", "#", "#", 0)]   // the first one counts
    public void A_table_turns_its_back_to_the_wall_beside_it(string north, string west, string south, string east, int turns)
    {
        var level = LevelParser.Parse($".....\n.P{north}..\n.{west}t{east}.\n..{south}..\n.....");

        var table = Assert.Single(level.Props);

        Assert.Equal(turns, table.Turns);
        // Right at the wall, in the middle of its width; without a wall in the middle of the cell.
        var toWall = (north, west, south, east) == (".", ".", ".", ".") ? 0f : 1f - Gap - (PropLibrary.Table.Body.HalfSize.Y);
        var expected = new Vector2(5f, 5f) + (Prop.Turn(-Vector2.UnitY, turns) * toWall);
        Assert.True(Vector2.Distance(expected, table.Centre) < 0.0001f, $"{table.Centre} instead of {expected}");
    }

    [Theory]
    [InlineData("#####\n#b.P#\n#...#\n#####", 2f + Gap, 2f + Gap)]
    [InlineData("#####\n#P.b#\n#...#\n#####", 8f - Gap, 2f + Gap)]
    [InlineData("#####\n#..P#\n#b..#\n#####", 2f + Gap, 6f - Gap)]
    [InlineData("#####\n#P..#\n#..b#\n#####", 8f - Gap, 6f - Gap)]
    public void A_barrel_stands_in_the_corner(string text, float cornerX, float cornerZ)
    {
        var barrel = Assert.Single(LevelParser.Parse(text).Props);

        var (min, max) = (barrel.Ground.Min, barrel.Ground.Max);
        Assert.Equal(0f, MathF.Min(MathF.Abs(min.X - cornerX), MathF.Abs(max.X - cornerX)), 0.0001f);
        Assert.Equal(0f, MathF.Min(MathF.Abs(min.Y - cornerZ), MathF.Abs(max.Y - cornerZ)), 0.0001f);
    }

    [Fact]
    public void The_stack_moves_into_the_corner_as_a_whole()
    {
        var crates = LevelParser.Parse("####\n#c.#\n#.P#\n####").Props;

        Assert.Equal(2f + Gap, crates.Min(crate => crate.Ground.Min.X), 0.0001f);
        Assert.Equal(2f + Gap, crates.Min(crate => crate.Ground.Min.Y), 0.0001f);
        Assert.Equal(0.7f, crates[1].Centre.X - crates[0].Centre.X, 0.0001f);   // as in its model
        Assert.Equal(crates[0].Top, crates[2].Foot);
    }

    [Fact]
    public void A_free_one_stays_in_the_middle_beside_a_wall_and_makes_way_in_a_corridor()
    {
        var beside = Assert.Single(LevelParser.Parse("####\n#p.#\n#P.#\n####").Props);
        var along = Assert.Single(LevelParser.Parse("####\n#Pp.\n####").Props);
        var down = Assert.Single(LevelParser.Parse("###\n#P#\n#p#\n#.#").Props);

        Assert.Equal(new Vector2(3f, 3f), beside.Centre);
        Assert.Equal(new Vector2(3f, 3f), Assert.Single(LevelParser.Parse("####\n#p.P\n....\n####").Props).Centre);   // walls on two sides that meet
        foreach (var oneWall in (string[])["###\n.p.\n.P.", ".P.\n.p.\n###", "#..\n#pP\n#..", "..#\nPp#\n..#"])
        {
            Assert.Equal(new Vector2(3f, 3f), Assert.Single(LevelParser.Parse(oneWall).Props).Centre);
        }

        Assert.Equal(new Vector2(5f, 2f + Gap + PropLibrary.Pumpkin.Body.HalfSize.Y), along.Centre);
        Assert.Equal(new Vector2(2f + Gap + PropLibrary.Pumpkin.Body.HalfSize.X, 5f), down.Centre);
    }

    // Issue #1475: a grille stands across the passage it shuts, whichever way that leads.
    [Theory]
    [InlineData("#####\n#.P.#\n##g##\n#...#\n#####", 0)]
    [InlineData("#####\n#.#.#\n#Pg.#\n#.#.#\n#####", 1)]
    [InlineData("#####\n#P..#\n#.g.#\n#...#\n#####", 0)]   // no passage: like a free one
    [InlineData("#####\n#.#.#\n#.gP#\n#...#\n#####", 0)]   // a wall on one side alone is none either
    [InlineData("#####\n#...#\n#.gP#\n#.#.#\n#####", 0)]
    public void A_grille_door_stands_across_its_passage(string text, int turns)
    {
        var door = Assert.Single(LevelParser.Parse(text).Props);

        Assert.Equal(new Vector2(5f, 5f), door.Centre);
        Assert.Equal(turns, door.Turns);
        Assert.Equal(turns == 0, door.Ground.Max.X - door.Ground.Min.X > door.Ground.Max.Y - door.Ground.Min.Y);
    }

    [Fact]
    public void A_hanging_chain_hangs_from_the_ceiling_of_its_cell_also_in_the_middle_of_a_corridor()
    {
        var chain = Assert.Single(LevelParser.Parse("####\n#Ph.\n####").Props);

        Assert.Equal(new Vector2(5f, 3f), chain.Centre);   // nobody needs a way past it
        Assert.Equal(Cell.Floor.CeilingHeight, chain.Top, 0.0001f);
        Assert.True(chain.Foot > 1f, $"its hook hangs {chain.Foot} m above the floor");
    }

    // Issue #1475: one part that stops bodies is enough for the whole set to make way in a corridor.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_set_makes_way_in_a_corridor_as_soon_as_one_of_its_parts_stops_a_body(bool withBarrel)
    {
        var ball = new PropPart(PropLibrary.BallAndChain, X: 0.5f);
        var set = new PropSet('x', PropAlignment.Free, withBarrel ? [new(PropLibrary.Barrel), ball] : [ball]);

        var props = PropPlacement.InCell(LevelParser.Parse("####\n#P..\n####"), set, 2, 1).ToList();

        var (middle, atTheWall) = (3f, 2f + Gap + PropLibrary.Barrel.Body.HalfSize.Y);
        Assert.All(props, prop => Assert.Equal(withBarrel ? atTheWall : middle, prop.Centre.Y, 0.0001f));
    }

    [Fact]
    public void An_unknown_symbol_is_answered_with_the_props_too()
    {
        var error = Assert.Throws<LevelFormatException>(() => LevelParser.Parse("P?"));

        Assert.All(PropLibrary.Sets, set => Assert.Contains($"'{set.Symbol}'", error.Message));
        Assert.Contains("'#', ' ', '.', 'P', '1', '2', '3', '_', 'D', 'G', 'B', 'T'", error.Message);
    }

    // Issue #1443, decision of the human of 2026-12-24 (issue text, "Aufstellung"): large props stand fixed in the room
    // templates, small ones only on places set there by hand, the boss room has none. It replaces the rule of #1507 that a
    // template knows no props at all.
    [Fact]
    public void Room_templates_take_every_prop_and_note_its_place_but_a_boss_room_none()
    {
        const string Room = "#####\n#...#\n#.{0}.+\n#...#\n#####";

        // The room itself is fine in both kinds, so what is refused below is refused for the prop.
        var bare = string.Format(System.Globalization.CultureInfo.InvariantCulture, Room, '.');
        Assert.Empty(RoomTemplateParser.Parse(bare, RoomKind.Corridor, "r").PropSlots);
        Assert.Empty(RoomTemplateParser.Parse(bare, RoomKind.Boss, "r").PropSlots);
        Assert.All(PropLibrary.Sets, set =>
        {
            var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Room, set.Symbol);

            var template = RoomTemplateParser.Parse(text, RoomKind.Corridor, "r");

            Assert.Equal(new PropSlot(2, 2, set.Symbol), Assert.Single(template.PropSlots));
            Assert.Throws<LevelFormatException>(() => RoomTemplateParser.Parse(text, RoomKind.Boss, "r"));
        });
    }
}
