using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The teleporter model "circle of mirrors" (issue #1575, replaces the horn crystal of issue #436) as
/// tools/models/teleporter.py builds it: three silver mirrors round a plate, a fire bowl on each. The expected numbers come
/// from the script (design/proben/grafik/teleporter-1575/spiegelkreis.py), not from the files.
/// </summary>
public class TeleporterLookTests
{
    private const float Tolerance = 0.001f;

    private const string Body = "body";
    private const string Crystal = "crystal";

    // spiegelkreis.py: the plate is a twelve-sided disc, radius 0.985 up to 0.035 m, chamfered to 0.945 at 0.065 m.
    private const float PlateRadius = 0.945f;
    private const float PlateHeight = 0.065f;

    public static TheoryData<string> AllFiles() => new("teleporter_locked.glb", "teleporter_unlocked.glb", "teleporter_in_use.glb");

    [Theory]
    [MemberData(nameof(AllFiles))]
    public void Every_file_has_the_body_and_the_crystal_in_this_order(string file)
    {
        var parts = GlbScene.Read(File.ReadAllBytes(Model(file)));

        Assert.Equal([Body, Crystal], parts.Select(part => part.Name));
        Assert.All(parts, part => Assert.Equal(Vector3.Zero, part.Pivot));
    }

    // The top is the rim of the bowl on the tall mirror (2.82 m); in the dormant one the heap of ash stands higher (2.85 m).
    [Theory]
    [InlineData("teleporter_locked.glb", 2.851f)]
    [InlineData("teleporter_unlocked.glb", 2.821f)]
    [InlineData("teleporter_in_use.glb", 2.821f)]
    public void The_body_stands_on_the_floor_within_its_own_cell(string file, float height)
    {
        var body = GlbScene.Read(File.ReadAllBytes(Model(file))).Single(part => part.Name == Body);

        Assert.Equal(0f, body.PositionMin.Y, Tolerance);
        Assert.Equal(height, body.PositionMax.Y, 0.005f);
        Assert.Equal(1.93f, body.PositionMax.X - body.PositionMin.X, 0.01f);
        Assert.Equal(1.90f, body.PositionMax.Z - body.PositionMin.Z, 0.01f);
        Assert.All(
            new[] { -body.PositionMin.X, body.PositionMax.X, -body.PositionMin.Z, body.PositionMax.Z },
            reach => Assert.True(reach < 1f, $"{reach} m: out of the cell of 2 m"));
    }

    [Theory]
    [MemberData(nameof(AllFiles))]
    public void The_plate_is_flat_enough_to_step_on(string file)
    {
        var corners = GlbVertices.Read(File.ReadAllBytes(Model(file)))[Body];

        var top = corners.Where(corner => MathF.Abs(new Vector2(corner.X, corner.Z).Length() - PlateRadius) < Tolerance).ToList();
        Assert.Equal(12, top.Select(corner => (MathF.Round(corner.X, 3), MathF.Round(corner.Z, 3))).Distinct().Count());
        Assert.Equal(PlateHeight, top.Max(corner => corner.Y), Tolerance);
    }

    // 698: the trial piece had 872, its still flames are left out (the game draws moving ones).
    [Theory]
    [MemberData(nameof(AllFiles))]
    public void Every_file_has_698_triangles_and_every_part_is_closed_all_round(string file)
    {
        var bytes = File.ReadAllBytes(Model(file));
        var triangles = Triangles(bytes);
        var corners = GlbVertices.Read(bytes);

        Assert.Equal(614, triangles[Body].Length / 3);
        Assert.Equal(84, triangles[Crystal].Length / 3);
        foreach (var (name, indices) in triangles)
        {
            // Corners at the same place count as one (flat faces split them); then every edge has exactly two faces.
            var places = corners[name].Select(corner => (MathF.Round(corner.X * 1e4f), MathF.Round(corner.Y * 1e4f), MathF.Round(corner.Z * 1e4f))).ToArray();
            var edges = new Dictionary<((float, float, float), (float, float, float)), int>();
            for (var i = 0; i < indices.Length; i += 3)
            {
                for (var k = 0; k < 3; k++)
                {
                    var a = places[indices[i + k]];
                    var b = places[indices[i + ((k + 1) % 3)]];
                    var edge = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                    edges[edge] = edges.GetValueOrDefault(edge) + 1;
                }
            }

            Assert.All(edges, edge => Assert.True(edge.Value == 2, $"{name}: edge {edge.Key} has {edge.Value} faces."));
        }
    }

    // Active and in use are the same shape (only the textures differ); dormant differs in the ash in its bowls alone, so the
    // mirrors are the same in all three.
    [Fact]
    public void The_three_states_share_their_mirrors()
    {
        var dormant = GlbVertices.Read(File.ReadAllBytes(Model("teleporter_locked.glb")));
        var active = GlbVertices.Read(File.ReadAllBytes(Model("teleporter_unlocked.glb")));
        var inUse = GlbVertices.Read(File.ReadAllBytes(Model("teleporter_in_use.glb")));

        Assert.Equal(active[Body], inUse[Body]);
        Assert.Equal(active[Crystal], inUse[Crystal]);
        Assert.Equal(active[Crystal], dormant[Crystal]);
        Assert.NotEqual(active[Body], dormant[Body]);
    }

    // spiegelkreis.py: the glass is 2.4 cm thick and 0.524 m wide, in mirrors 0.80 m from the middle that lean 3 degrees
    // towards it; from 0.386 to 2.239 m, in the tall mirror opposite the front (stretched 1.16 times above 0.30 m) from
    // 0.400 to 2.550 m. Leaning, its foot lies 0.791 m out and its top nearer to the middle.
    [Theory]
    [InlineData(180f, 0.400f, 2.550f, 0.654f)]
    [InlineData(60f, 0.386f, 2.239f, 0.671f)]
    [InlineData(300f, 0.386f, 2.239f, 0.671f)]
    public void The_glass_of_every_mirror_sits_in_its_frame(float degrees, float bottom, float top, float nearest)
    {
        const float Millimetres = 0.002f;
        var radians = degrees * MathF.PI / 180f;
        var outwards = new Vector2(MathF.Sin(radians), MathF.Cos(radians));
        var across = new Vector2(MathF.Cos(radians), -MathF.Sin(radians));
        var glass = GlbVertices.Read(File.ReadAllBytes(Model("teleporter_unlocked.glb")))[Crystal];

        // The other two mirrors stand a third of the circle away: none of their corners lies this far out this way.
        var own = glass.Where(corner => Vector2.Dot(new Vector2(corner.X, corner.Z), outwards) > 0.5f).ToList();

        Assert.NotEmpty(own);
        Assert.Equal(bottom, own.Min(corner => corner.Y), Millimetres);
        Assert.Equal(top, own.Max(corner => corner.Y), Millimetres);
        Assert.Equal(-0.262f, own.Min(corner => Vector2.Dot(new Vector2(corner.X, corner.Z), across)), Millimetres);
        Assert.Equal(0.262f, own.Max(corner => Vector2.Dot(new Vector2(corner.X, corner.Z), across)), Millimetres);
        Assert.Equal(nearest, own.Min(corner => Vector2.Dot(new Vector2(corner.X, corner.Z), outwards)), Millimetres);
        Assert.Equal(0.791f, own.Max(corner => Vector2.Dot(new Vector2(corner.X, corner.Z), outwards)), Millimetres);
    }

    // Issue #480: what the game draws and how.
    [Fact]
    public void The_look_names_the_parts_of_the_files_and_a_file_of_its_own_for_every_state()
    {
        Assert.Equal([Body, Crystal], TeleporterLook.Parts.Select(part => part.Name));
        Assert.All(TeleporterLook.Parts, part => Assert.Null(part.Parent));

        var files = Enum.GetValues<TeleporterState>().Select(TeleporterLook.FileName).ToList();

        Assert.Equal(["teleporter_locked.glb", "teleporter_unlocked.glb", "teleporter_in_use.glb"], files);
        Assert.Equal(3, files.Select(file => Convert.ToHexString(File.ReadAllBytes(Model(file)))).Distinct().Count());
    }

    [Theory]
    [InlineData(Crystal, TeleporterState.Dormant, false)]
    [InlineData(Crystal, TeleporterState.Active, true)]
    [InlineData(Crystal, TeleporterState.InUse, true)]
    [InlineData(Body, TeleporterState.Dormant, false)]
    [InlineData(Body, TeleporterState.Active, false)]
    [InlineData(Body, TeleporterState.InUse, false)]
    public void Only_the_mirror_glass_of_a_found_teleporter_glows(string part, TeleporterState state, bool glows)
    {
        Assert.Equal(glows, TeleporterLook.Glows(part, state));
    }

    // The view cone tests one sphere: nothing of the teleporter may stick out of it, or it vanishes at the edge of the picture
    // while a part of it should still be seen. Flames and sparks included, from near and far (far flames are drawn in whole
    // pixels and grow a little).
    [Theory]
    [MemberData(nameof(AllFiles))]
    public void Every_corner_of_the_model_fits_into_the_sphere_of_the_view_test(string file)
    {
        var middle = new Vector3(0f, TeleporterLook.HalfHeight, 0f);

        var corners = GlbVertices.Read(File.ReadAllBytes(Model(file))).Values.SelectMany(part => part);

        Assert.All(corners, corner => Assert.True(
            Vector3.Distance(middle, corner) <= TeleporterLook.BoundingRadius, $"{corner} sticks out"));
        Assert.All(corners, corner => Assert.True(corner.Y <= 2f * TeleporterLook.HalfHeight, $"{corner} is too high"));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(6f)]
    [InlineData(15f)]
    public void Every_flame_and_spark_fits_into_the_sphere_of_the_view_test(float distance)
    {
        var middle = new Vector3(0f, TeleporterLook.HalfHeight, 0f);
        var eye = new Vector3(0f, 1.6f, distance);

        for (var ticks = 0; ticks < 120; ticks++)
        {
            var boxes = TeleporterFlames.Of(Vector3.Zero, Vector3.Zero, TeleporterState.InUse, ticks, eye);
            Assert.All(boxes, box =>
            {
                var top = box.Centre + new Vector3(0f, box.HeightOrTexel / 2f, 0f);
                Assert.True(Vector3.Distance(middle, top) <= TeleporterLook.BoundingRadius, $"tick {ticks}: {top} sticks out");
                Assert.True(top.Y <= 2f * TeleporterLook.HalfHeight, $"tick {ticks}: {top} is too high");
            });
        }
    }

    [Fact]
    public void Every_place_has_its_own_english_name()
    {
        var names = Enum.GetValues<SilverAndAsh.Core.World.TeleporterSite>().Select(TeleporterLook.PlaceName).ToList();

        Assert.Equal(["Start Hall", "Boss Gate", "Midway Hall", "Far Hall"], names);
    }

    private static string Model(string file)
    {
        var path = RepositoryFiles.Find($"assets/models/{file}");
        Assert.True(File.Exists(path), $"{path} is missing.");
        return path;
    }

    // The corner indices of each part, three per triangle.
    private static Dictionary<string, int[]> Triangles(byte[] file)
    {
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(12));
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(file, 20, jsonLength));
        var root = json.RootElement;
        var binary = 20 + jsonLength + 8;
        var parts = new Dictionary<string, int[]>();
        foreach (var node in root.GetProperty("nodes").EnumerateArray())
        {
            var mesh = root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()];
            var accessor = root.GetProperty("accessors")[mesh.GetProperty("primitives")[0].GetProperty("indices").GetInt32()];
            var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
            var start = binary + Offset(view) + Offset(accessor);
            var wide = accessor.GetProperty("componentType").GetInt32() == 5125;
            var indices = new int[accessor.GetProperty("count").GetInt32()];
            for (var i = 0; i < indices.Length; i++)
            {
                indices[i] = wide
                    ? (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(start + (4 * i)))
                    : BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(start + (2 * i)));
            }

            parts[node.GetProperty("name").GetString()!] = indices;
        }

        return parts;
    }

    private static int Offset(JsonElement element) => element.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
}
