using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1531: the pew, the grave cross and the rug of Props Paket 4.</summary>
public class PropsPaket4Tests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // The player starts at (9, 9) looking along +Z.
    private static readonly Level Hall = LevelParser.Parse(
        "#########\n#.......#\n#.......#\n#.......#\n#...P...#\n#.......#\n#.......#\n#.......#\n#########");

    [Fact]
    public void The_pew_stands_damaged_after_one_blow_and_breaks_with_the_second()
    {
        var pew = new Prop(PropLibrary.Pew, 9f, 10.6f);
        var world = new GameWorld(Hall.WithProps([pew]));

        var first = Swing(world, new Vector3(9f, 0.7f, 10.6f));

        Assert.Equal(1, Assert.Single(first.OfType<PropDamaged>()).Hits);
        Assert.Empty(first.OfType<PropBroken>());
        Assert.Equal(PropCondition.Damaged, world.Props[0].Condition);
        Assert.Equal([pew], world.Level.Props);

        var second = Swing(world, new Vector3(9f, 0.7f, 10.6f));

        var broken = Assert.Single(second.OfType<PropBroken>());
        Assert.Equal(pew, broken.Prop);
        Assert.Empty(world.Level.Props);
        Assert.Equal(SoundKind.PropBreakLargeWood, SoundBoard.KindFor(broken));
    }

    [Fact]
    public void A_shot_ends_at_the_grave_cross_and_passes_over_the_mound_in_front_of_it()
    {
        // The mound is no body: one walks across it and shoots over it. The cross behind it stops both.
        var cross = new Prop(PropLibrary.GraveCross, 9f, 13f);

        Assert.True(cross.Contains(new Vector3(9f, 1.2f, 13f)));
        Assert.False(cross.Contains(new Vector3(9f, 0.1f, 13.6f)));

        var world = new GameWorld(Hall.WithProps([cross]));
        world.Player.TeleportTo(new Vector3(7f, 0f, 13.6f));
        RunTicks(world, PlayerInput.None with { Move = new Vector2(-1f, 0f) }, 2 * Second);
        var across = world.Player.Position.X;

        var bare = new GameWorld(Hall);
        bare.Player.TeleportTo(new Vector3(7f, 0f, 13.6f));
        RunTicks(bare, PlayerInput.None with { Move = new Vector2(-1f, 0f) }, 2 * Second);

        Assert.Equal(bare.Player.Position.X, across, 0.001f);
        Assert.True(across > 10f, $"the player only got to {across}");
    }

    [Fact]
    public void One_walks_over_the_rug_as_over_the_bare_floor()
    {
        static List<Vector3> Way(Level level)
        {
            var world = new GameWorld(level);
            var way = new List<Vector3>();
            for (var tick = 0; tick < Second; tick++)
            {
                world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
                way.Add(world.Player.Position);
            }

            return way;
        }

        var bare = Way(Hall);

        Assert.Equal(bare, Way(Hall.WithProps([new Prop(PropLibrary.Rug, 9f, 11f)])));
        Assert.True(bare[^1].Z > 12f, $"the way ends before it is over the rug: {bare[^1]}");
    }

    // Wider than a cell: beside a wall its edge runs under it. What stands in the way may not, and neither may the rug's middle.
    [Fact]
    public void The_rug_may_lie_with_its_edge_under_a_wall()
    {
        var level = LevelParser.Parse("#####\n#mP.#\n#####");

        Assert.Equal(PropLibrary.Rug, Assert.Single(level.Props).Kind);
        Assert.Contains((0, 1), PropWays.CellsUnder(level.Props[0]));

        var standing = PropLibrary.Rug with { LiesFlat = false };
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(standing, 3f, 3f)]));
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(PropLibrary.Rug, 1f, 3f)]));
    }

    [Theory]
    [InlineData("betbank", 364)]
    [InlineData("grabkreuz", 360)]
    [InlineData("teppich", 192)]
    public void Every_piece_keeps_the_guide_value_and_the_accepted_triangles(string model, int accepted)
    {
        Assert.Equal(accepted, Triangles(PropModels.FileName(model, broken: false)));
        Assert.InRange(accepted, 100, 400);
        if (PropModels.HasDamaged(model))
        {
            Assert.InRange(Triangles(PropModels.DamagedFileName(model)), 100, 600);
        }

        if (PropModels.HasBroken(model))
        {
            Assert.InRange(Triangles(PropModels.FileName(model, broken: true)), 100, 600);
        }
    }

    [Fact]
    public void The_pew_alone_has_a_damaged_model()
    {
        Assert.Equal([PropLibrary.Pew.Model], PropModels.Models.Where(PropModels.HasDamaged));
    }

    private static List<GameEvent> Swing(GameWorld world, Vector3 at)
    {
        PhotoStudio.Face(world.Player, at);
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, Second));
        return events;
    }

    private static int Triangles(string file)
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + file));
        using var json = JsonDocument.Parse(bytes.AsMemory(20, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12))));
        var root = json.RootElement;
        return root.GetProperty("meshes").EnumerateArray()
            .SelectMany(mesh => mesh.GetProperty("primitives").EnumerateArray())
            .Sum(part => root.GetProperty("accessors")[part.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3);
    }
}
