using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The crypt warden (issue #1331, model "R6" of issue #1325): one model of 18 parts with their pivots, closed all round,
/// under 3200 triangles, under 4000 with the wound in its back (issue #1802); red only in the eye of the second picture, which differs from the first in the eye alone.
/// The old two-model format of issue #530 is replaced on purpose: the figure now moves in one model (see CryptWardenSwingTests).
/// </summary>
public class CryptWardenLookTests
{
    private static readonly string[] PartNames =
    [
        "torso", "head", "eyes", "tabard", "thigh_l", "shin_l", "foot_l", "thigh_r", "shin_r", "foot_r",
        "upper_arm_l", "forearm_l", "hand_l", "upper_arm_r", "forearm_r", "hand_r", "pole", "lantern",
    ];

    // Limits of issue #1802: the figure with the open wound (before: 3000, since the probe of issue #1026), and with the add-on in it.
    private const int MaxTriangles = 3200;
    private const int MaxTrianglesWithTheWound = 4000;

    // The eye's island in the 128 x 128 picture: x 96 to 108, rows 54 to 64 of the PNG (FIELD in tools/models/warden_r6_auge.py).
    // Narrowed with the atlas of issue #1455: the rest of the earlier field now holds the shoulder plate and metal fittings.
    private const int EyeX0 = 96;
    private const int EyeY0 = 54;
    private const int EyeX1 = 108;
    private const int EyeY1 = 64;

    [Fact]
    public void The_file_has_the_eighteen_parts_of_the_look_with_a_pivot_each()
    {
        var parts = GlbScene.Read(File.ReadAllBytes(Model(CryptWardenLook.FileName)));

        // The game finds the parts by name (TexturedModel.TryLoad); the order of the look is the order of the rig.
        Assert.Equal(PartNames.Order(), parts.Select(part => part.Name).Order());
        Assert.Equal(PartNames, CryptWardenLook.Parts.Select(part => part.Name));
        Assert.Equal(CryptWardenLook.Parts.Count, new Rig(CryptWardenLook.Parts, CryptWardenLook.Parts.Select(part => parts.Single(p => p.Name == part.Name).Pivot).ToList()).Count);
    }

    [Fact]
    public void The_figure_at_rest_stands_on_the_floor_and_is_as_high_as_the_look_says()
    {
        var corners = Corners(0f);

        // The soles lie on the floor (the pose lowers the model by the lift of its lowest point), the top is the lantern.
        Assert.InRange(corners.Min(corner => corner.Y), -0.001f, 0.001f);
        Assert.InRange(corners.Max(corner => corner.Y), CryptWardenLook.Height - 0.01f, CryptWardenLook.Height + 0.01f);
    }

    [Fact]
    public void Figure_and_wound_stay_within_their_triangles_and_every_part_is_closed_all_round()
    {
        var bytes = File.ReadAllBytes(Model(CryptWardenLook.FileName));
        var triangles = TrianglesOf(bytes);
        var corners = new Dictionary<string, Vector3[]>(GlbVertices.Read(bytes));
        var wound = File.ReadAllBytes(Model(CryptWardenWoundLook.FileName));

        var ofTheFigure = triangles.Values.Sum(indices => indices.Length / 3);
        Assert.InRange(ofTheFigure, 1, MaxTriangles - 1);
        Assert.InRange(ofTheFigure + TrianglesOf(wound).Values.Sum(indices => indices.Length / 3), ofTheFigure + 1, MaxTrianglesWithTheWound - 1);

        foreach (var (name, places) in GlbVertices.Read(wound))
        {
            triangles.Add(name, TrianglesOf(wound)[name]);
            corners.Add(name, places);
        }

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

    [Fact]
    public void Every_point_of_the_model_in_every_pose_of_the_blow_lies_inside_the_bounding_radius()
    {
        // The view cone culls the figure by a sphere around its middle at half height: a point outside would pop out of view.
        var middle = new Vector3(0f, CryptWardenLook.Height / 2f, 0f);
        var farthest = AllTicks().SelectMany(Corners).MaxBy(corner => Vector3.Distance(corner, middle));

        Assert.True(
            Vector3.Distance(farthest, middle) <= CryptWardenLook.BoundingRadius,
            $"The point {farthest} is {Vector3.Distance(farthest, middle):0.00} m from the middle, outside the radius {CryptWardenLook.BoundingRadius} m.");
    }

    [Fact]
    public void The_bounding_radius_is_not_much_wider_than_the_swing_needs()
    {
        // The counter-proof for the test above: the swung lantern reaches beyond 2 m, so a radius of 2 m would be red - and
        // the radius is no more than 0.3 m wider than the farthest point, so it culls close to the figure.
        var middle = new Vector3(0f, CryptWardenLook.Height / 2f, 0f);
        var reach = AllTicks().SelectMany(Corners).Max(corner => Vector3.Distance(corner, middle));

        Assert.True(reach > 2f);
        Assert.InRange(CryptWardenLook.BoundingRadius - reach, 0f, 0.3f);
    }

    [Fact]
    public void The_pose_changes_where_the_pole_is()
    {
        // Raised for the blow when it announces: the pole's middle is higher than propped up at rest.
        static float Middle(float tick)
        {
            var bytes = File.ReadAllBytes(Model(CryptWardenLook.FileName));
            var scene = GlbScene.Read(bytes);
            var pivots = CryptWardenLook.Parts.Select(part => scene.Single(p => p.Name == part.Name).Pivot).ToList();
            var frames = new Matrix4x4[pivots.Count];
            CryptWardenSwing.Pose(tick, pivots, frames);
            var pole = CryptWardenLook.Parts.ToList().FindIndex(part => part.Name == "pole");
            return GlbVertices.Read(bytes)["pole"].Average(corner => Vector3.Transform(corner, frames[pole]).Y);
        }

        Assert.True(Middle(CryptWardenLook.SwingTickOf(CryptWardenStance.Announce)) > Middle(CryptWardenLook.SwingTickOf(CryptWardenStance.Rest)) + 0.2f);
    }

    [Fact]
    public void Blood_red_is_only_in_the_eye_and_only_in_the_announce_picture()
    {
        var blood = BloodRed();
        foreach (var (file, red) in new[] { (CryptWardenLook.PictureFile, false), (CryptWardenLook.AnnouncePictureFile, true) })
        {
            var (width, height, rgba) = TestPng.Read(Model(file));
            var found = new List<(int X, int Y)>();
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var at = ((y * width) + x) * 4;
                    if (blood.Contains((rgba[at], rgba[at + 1], rgba[at + 2])))
                    {
                        found.Add((x, y));
                    }
                }
            }

            Assert.Equal((128, 128), (width, height));
            Assert.Equal(red, found.Count > 0);
            Assert.All(found, pixel => Assert.True(
                pixel.X >= EyeX0 && pixel.X < EyeX1 && pixel.Y >= EyeY0 && pixel.Y < EyeY1,
                $"{file}: blood red at ({pixel.X}, {pixel.Y}) lies outside the eye."));
        }
    }

    [Fact]
    public void The_model_carries_the_picture_beside_it()
    {
        // The figure got its wound and a new file (issue #1802), its picture stayed: the one in the model is the one beside it.
        var model = File.ReadAllBytes(Model(CryptWardenLook.FileName));
        var from = model.AsSpan().IndexOf("PNG"u8) - 1;
        var inside = TestPng.Read(model[from..(model.AsSpan().IndexOf("IEND"u8) + 8)]);
        var beside = TestPng.Read(Model(CryptWardenLook.PictureFile));

        Assert.Equal((beside.Width, beside.Height), (inside.Width, inside.Height));
        Assert.Equal(beside.Rgba, inside.Rgba);
    }

    [Fact]
    public void The_two_pictures_differ_only_in_the_eye()
    {
        var rest = TestPng.Read(Model(CryptWardenLook.PictureFile));
        var announce = TestPng.Read(Model(CryptWardenLook.AnnouncePictureFile));

        Assert.Equal((rest.Width, rest.Height), (announce.Width, announce.Height));
        var differ = 0;
        for (var i = 0; i < rest.Rgba.Length; i += 4)
        {
            if (rest.Rgba.AsSpan(i, 4).SequenceEqual(announce.Rgba.AsSpan(i, 4)))
            {
                continue;
            }

            differ++;
            var (x, y) = ((i / 4) % rest.Width, (i / 4) / rest.Width);
            Assert.True(x >= EyeX0 && x < EyeX1 && y >= EyeY0 && y < EyeY1, $"The pictures differ at ({x}, {y}), outside the eye.");
        }

        Assert.True(differ > 0);
    }

    /// <summary>Every corner of the model in the figure's space at the film tick <paramref name="tick"/> of the blow.</summary>
    internal static List<Vector3> Corners(float tick)
    {
        var bytes = File.ReadAllBytes(Model(CryptWardenLook.FileName));
        var scene = GlbScene.Read(bytes);
        var vertices = GlbVertices.Read(bytes);
        var pivots = CryptWardenLook.Parts.Select(part => scene.Single(p => p.Name == part.Name).Pivot).ToList();
        var frames = new Matrix4x4[pivots.Count];
        CryptWardenSwing.Pose(tick, pivots, frames);
        return CryptWardenLook.Parts
            .SelectMany((part, index) => vertices[part.Name].Select(corner => Vector3.Transform(corner, frames[index])))
            .ToList();
    }

    /// <summary>All film ticks of the blow, one by one, with the idle breathing before and after.</summary>
    internal static IEnumerable<float> AllTicks() => Enumerable.Range(-24, 193).Select(tick => (float)tick);

    // The colours of "Blutrot" in the main palette (assets/palette/hauptpalette.json).
    private static HashSet<(byte, byte, byte)> BloodRed()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var ramp = new[] { "grund", "akzent" }
            .SelectMany(group => json.RootElement.GetProperty(group).EnumerateArray())
            .Single(entry => entry.GetProperty("name").GetString() == "Blutrot");
        return ramp.GetProperty("farben").EnumerateArray()
            .Select(colour => colour.EnumerateArray().Select(channel => (byte)Math.Round(channel.GetDouble())).ToArray())
            .Select(channels => (channels[0], channels[1], channels[2]))
            .ToHashSet();
    }

    internal static string Model(string file)
    {
        var path = RepositoryFiles.Find($"assets/models/{file}");
        Assert.True(File.Exists(path), $"{path} is missing.");
        return path;
    }

    // The corner indices of each part, three per triangle.
    private static Dictionary<string, int[]> TrianglesOf(byte[] file)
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
