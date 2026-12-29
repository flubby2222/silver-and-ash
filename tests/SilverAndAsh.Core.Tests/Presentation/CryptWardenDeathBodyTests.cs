using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1633: the way out of the stone for a dying crypt warden is worked out looking only at the points that lie at
/// stone. It is held against the reckoning over every point, to the last bit, and the points it had to look at are counted -
/// a measure that does not depend on the speed of the machine.
/// </summary>
public class CryptWardenDeathBodyTests
{
    private static readonly IReadOnlyList<IReadOnlyList<Vector3>> Triangles = ReadTriangles();

    private static readonly CryptWardenDeathTable Table =
        CryptWardenDeathTable.TryLoad(RepositoryFiles.Find("assets/models/" + CryptWardenDeathTable.FileName), null)
        ?? throw new InvalidOperationException("The table of the warden's death is missing.");

    private static readonly CryptWardenDeathBody Body = new(Table, Triangles);

    // Walls, a niche, a pillar of wall; columns, a portal and props are set into it.
    private static readonly Level Room = Furnished();

    private static IReadOnlyList<IReadOnlyList<Vector3>> ReadTriangles()
    {
        var parts = GlbVertices.TrianglesOfParts(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenLook.FileName)));
        return [.. CryptWardenLook.Parts.Select(part => (IReadOnlyList<Vector3>)parts[part.Name])];
    }

    private static Level Furnished()
    {
        var level = LevelParser.Parse(string.Join('\n',
            "##########",
            "#........#",
            "#........#",
            "#...##...#",
            "#...P....#",
            "#......#.#",
            "#........#",
            "##########"));
        var (column, other, portal) = (level.CellCenter(2, 2), level.CellCenter(7, 2), level.CellCenter(2, 5));
        var (crate, table) = (level.CellCenter(6, 4), level.CellCenter(5, 6));
        return level
            .WithColumns([new Column(column.X, column.Z), new Column(other.X + 0.4f, other.Z + 0.3f)])
            .WithPortals([new BossPortal(portal.X, portal.Z, portal.Y, true)])
            .WithProps([
                new Prop(PropLibrary.LargeCrate, crate.X, crate.Z, crate.Y),
                new Prop(PropLibrary.Table, table.X, table.Z, table.Y),
            ]);
    }

    // The way as it was reckoned before: every point of every part at every fourth tick from 16 on, put into one list.
    private static Vector3 PointByPoint(Level level, Matrix4x4 place)
    {
        var each = Triangles.Select(triangles =>
        {
            var points = new HashSet<Vector3>();
            for (var i = 0; i < triangles.Count; i++)
            {
                points.Add(triangles[i]);
                points.Add((triangles[i] + triangles[i % 3 == 2 ? i - 2 : i + 1]) / 2f);
            }

            return points.ToArray();
        }).ToArray();
        var all = new List<Vector3>();
        var frames = new Matrix4x4[CryptWardenLook.Parts.Count];
        for (var tick = 16; tick < Table.Samples + 3; tick += 4)
        {
            Table.Frames(tick, frames);
            for (var part = 0; part < frames.Length; part++)
            {
                var toWorld = frames[part] * place;
                all.AddRange(each[part].Select(point => Vector3.Transform(point, toWorld)));
            }
        }

        var way = GhoulDeathRoom.WayOut(level, place.Translation, all);
        return new(way.X, 0f, way.Y);
    }

    // Places all over the floor of the room, seeded: beside walls, columns, the portal and the props, and in the open.
    private static IEnumerable<Matrix4x4> Deaths(int seed, int count)
    {
        var random = new Random(seed);
        while (count > 0)
        {
            var at = new Vector2(random.NextSingle() * Room.Width, random.NextSingle() * Room.Depth) * Level.CellSize;
            var (x, z) = Level.ToGrid(at.X, at.Y);
            if (Room[x, z].IsSolid)
            {
                continue;
            }

            count--;
            yield return Matrix4x4.CreateRotationY(random.NextSingle() * MathF.Tau)
                * Matrix4x4.CreateTranslation(at.X, Room.CellCenter(x, z).Y, at.Y);
        }
    }

    [Fact]
    public void At_many_places_the_way_is_the_one_of_the_reckoning_over_every_point()
    {
        var moved = 0;
        foreach (var (place, number) in Deaths(1633, 160).Select((place, number) => (place, number)))
        {
            var expected = PointByPoint(Room, place);

            var way = Body.WayOut(Room, place);

            Assert.True(way == expected, $"death {number} at {place.Translation}: {way}, point by point {expected}");
            moved += way == Vector3.Zero ? 0 : 1;
        }

        Assert.InRange(moved, 60, 159);
    }

    [Fact]
    public void In_the_open_not_one_point_is_looked_at()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "....P...." : ".........")));

        var way = Body.WayOut(level, Matrix4x4.CreateTranslation(9f, 0f, 9f), out var workedOut);

        Assert.Equal(Vector3.Zero, way);
        Assert.Equal(0, workedOut);
        Assert.True(Body.Points > 100_000, $"{Body.Points} points");
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.6f, 2.5f)]
    [InlineData(-0.7f, 4f)]
    public void At_a_wall_only_a_small_share_of_the_points_is_looked_at(float aside, float turn)
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "#...P...." : "#........")));
        var place = Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(2.5f, 0f, 9f + aside);

        var way = Body.WayOut(level, place, out var workedOut);

        Assert.Equal(PointByPoint(level, place), way);
        Assert.NotEqual(Vector3.Zero, way);
        Assert.InRange(workedOut, 1, Body.Points / 5);
    }

    [Fact]
    public void Rehearsing_changes_nothing()
    {
        var place = Deaths(7, 1).Single();
        var before = Body.WayOut(Room, place);

        Body.Rehearse();

        Assert.Equal(before, Body.WayOut(Room, place));
    }
}
