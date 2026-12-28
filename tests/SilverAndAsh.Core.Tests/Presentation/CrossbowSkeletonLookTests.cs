using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The crossbow skeleton (issue #497, model reworked in issue #1377, one node per bone since issue #1537) as
/// tools/models/crossbow_skeleton.py builds it: one model, closed all round, standing at rest in the file; the announce
/// pose is the same mesh, turned by <see cref="CrossbowSkeletonLook.Pose"/>. Red only in the eyes and only while it
/// announces a shot. Everything that held for the two files of before is checked on the model as the game poses it.
/// </summary>
public class CrossbowSkeletonLookTests
{
    // The table of issue #1537: design/proben/grafik/skelett-knoten-1537/knoten.md. Every part hangs on the one after the slash.
    private static readonly string[] PartsAndParents =
    [
        "becken/", "brust/becken", "hals/brust", "schaedel/hals", "kiefer/schaedel",
        "oberarm_r/brust", "unterarm_r/oberarm_r", "hand_r/unterarm_r", "oberarm_l/brust", "unterarm_l/oberarm_l", "hand_l/unterarm_l",
        "armbrust/hand_l", "sehne_r/armbrust", "sehne_l/armbrust", "bolzen/armbrust", "bolzenspitze/armbrust",
        "koecher/brust", "schulterstueck/brust", "schurz/becken", "lappen_r/becken", "lappen_l/becken",
        "oberschenkel_r/becken", "schienbein_r/oberschenkel_r", "fuss_r/schienbein_r",
        "oberschenkel_l/becken", "schienbein_l/oberschenkel_l", "fuss_l/schienbein_l",
    ];

    // tools/models/crossbow_skeleton.py: MAX_TRIANGLES. The model approved in issue #1377 ("Ja, übernehmen") has 1286; since
    // issue #1537 the string is two halves that swing at the tips of the bow, and each half closes with one triangle in the middle.
    private const int Triangles = 1286 + 2;

    // tools/models/crossbow_skeleton.py: RECTS_PX["skull"] = (0, 80, 64, 128) in the 128 x 128 picture, y counted from
    // the bottom (psx.rects_from_pixels). Rows of the PNG count from the top: rows 0 to 47.
    private const int SkullX0 = 0;
    private const int SkullY0 = 128 - 128;
    private const int SkullX1 = 64;
    private const int SkullY1 = 128 - 80;

    public static TheoryData<CrossbowSkeletonStance> BothStances() => new(Enum.GetValues<CrossbowSkeletonStance>());

    [Fact]
    public void The_file_has_one_part_per_bone_and_the_look_hangs_them_on_each_other()
    {
        var parts = GlbScene.Read(File.ReadAllBytes(Model(CrossbowSkeletonLook.FileName)));

        // The file keeps the parts sorted by name; the game finds them by name (TexturedModel.TryLoad).
        Assert.Equal(PartsAndParents, CrossbowSkeletonLook.Parts.Select(part => $"{part.Name}/{part.Parent}"));
        Assert.Equal(CrossbowSkeletonLook.Parts.Select(part => part.Name).Order(), parts.Select(part => part.Name).Order());
    }

    // The joints of the limbs, the neck and the jaw: the pivot lies at the end of the bone and at the end of the one it hangs on.
    [Theory]
    [InlineData("hals")]
    [InlineData("schaedel")]
    [InlineData("kiefer")]
    [InlineData("oberarm_r")]
    [InlineData("unterarm_r")]
    [InlineData("hand_r")]
    [InlineData("oberarm_l")]
    [InlineData("unterarm_l")]
    [InlineData("hand_l")]
    [InlineData("armbrust")]
    [InlineData("sehne_r")]
    [InlineData("sehne_l")]
    [InlineData("oberschenkel_r")]
    [InlineData("schienbein_r")]
    [InlineData("fuss_r")]
    [InlineData("oberschenkel_l")]
    [InlineData("schienbein_l")]
    [InlineData("fuss_l")]
    public void Every_joint_lies_where_the_two_bones_meet(string name)
    {
        var pivot = GlbScene.Read(File.ReadAllBytes(Model(CrossbowSkeletonLook.FileName))).Single(part => part.Name == name).Pivot;
        var corners = Posed(CrossbowSkeletonStance.Rest);
        var parent = CrossbowSkeletonLook.Parts.Single(part => part.Name == name).Parent!;

        Assert.InRange(corners[name].Min(corner => Vector3.Distance(corner, pivot)), 0f, 0.06f);
        Assert.InRange(corners[parent].Min(corner => Vector3.Distance(corner, pivot)), 0f, 0.06f);
    }

    [Fact]
    public void Each_pose_has_its_own_picture_and_the_model_is_there()
    {
        var files = Enum.GetValues<CrossbowSkeletonStance>().Select(CrossbowSkeletonLook.PictureFile).ToList();

        Assert.Equal(files.Count, files.Distinct().Count());
        Assert.All(files, file => Assert.True(File.Exists(Model(file))));
        Assert.True(File.Exists(Model(CrossbowSkeletonLook.FileName)));
    }

    [Theory]
    [MemberData(nameof(BothStances))]
    public void The_figure_stands_on_the_floor_about_as_high_as_the_look_says(CrossbowSkeletonStance stance)
    {
        var corners = Posed(stance).Values.SelectMany(part => part).ToList();

        // The feet: never below the floor, at most 3 cm above it (the approved model's lowest corner lies 0.6 cm up).
        Assert.InRange(corners.Min(corner => corner.Y), 0f, 0.03f);
        Assert.Equal(CrossbowSkeletonLook.Height, corners.Max(corner => corner.Y), 0.05f);
    }

    [Fact]
    public void The_file_has_the_approved_triangle_count_and_every_part_is_closed_all_round()
    {
        var bytes = File.ReadAllBytes(Model(CrossbowSkeletonLook.FileName));
        var triangles = TrianglesOf(bytes);
        var corners = GlbVertices.Read(bytes);

        Assert.Equal(Triangles, triangles.Values.Sum(indices => indices.Length / 3));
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
    public void The_pose_changes_where_the_crossbow_is()
    {
        var rest = Posed(CrossbowSkeletonStance.Rest);
        var announce = Posed(CrossbowSkeletonStance.Announce);

        // Raised to the shoulder when it announces a shot: the crossbow's middle is higher than at rest.
        static float Middle(IEnumerable<Vector3> corners) => corners.Average(corner => corner.Y);
        Assert.True(Middle(announce["armbrust"]) > Middle(rest["armbrust"]) + 0.2f);
    }

    // The front hand is not a child of the crossbow: only the numbers of the pose keep it on the shaft. It may slide along it, nothing else.
    [Fact]
    public void The_front_hand_stays_on_the_shaft_when_the_crossbow_is_raised()
    {
        static Vector3 HandInTheBow(CrossbowSkeletonStance stance)
        {
            Matrix4x4.Invert(Frames(stance)[IndexOf(CrossbowSkeletonLook.Crossbow)], out var toBow);
            return Vector3.Transform(Posed(stance)["hand_r"].Aggregate(Vector3.Add) / Posed(stance)["hand_r"].Length, toBow);
        }

        var moved = HandInTheBow(CrossbowSkeletonStance.Announce) - HandInTheBow(CrossbowSkeletonStance.Rest);

        Assert.InRange(new Vector2(moved.X, moved.Y).Length(), 0f, 0.005f);
        Assert.InRange(moved.Z, -0.05f, 0.05f);
    }

    // The string is drawn: both halves end at the same place, and that place is nearer to the shoulder than at rest.
    [Fact]
    public void The_two_halves_of_the_string_meet_in_both_poses_and_are_drawn_while_it_announces()
    {
        static float NockInTheBow(CrossbowSkeletonStance stance)
        {
            var corners = Posed(stance);
            Matrix4x4.Invert(Frames(stance)[IndexOf(CrossbowSkeletonLook.Crossbow)], out var toBow);
            var right = corners["sehne_r"].Select(corner => Vector3.Transform(corner, toBow)).OrderByDescending(corner => corner.X).Take(3).ToList();
            var left = corners["sehne_l"].Select(corner => Vector3.Transform(corner, toBow)).OrderBy(corner => corner.X).Take(3).ToList();
            var (a, b) = (right.Aggregate(Vector3.Add) / 3f, left.Aggregate(Vector3.Add) / 3f);
            Assert.InRange(Vector3.Distance(a, b), 0f, 0.012f);
            return (a.Z + b.Z) / 2f;
        }

        Assert.True(NockInTheBow(CrossbowSkeletonStance.Announce) < NockInTheBow(CrossbowSkeletonStance.Rest) - 0.1f);
    }

    [Fact]
    public void Posing_refuses_a_list_of_the_wrong_length() =>
        Assert.Throws<ArgumentException>(() => CrossbowSkeletonLook.Pose(CrossbowSkeletonStance.Rest, new Matrix4x4[3]));

    [Theory]
    [InlineData(CrossbowSkeletonStance.Rest, false)]
    [InlineData(CrossbowSkeletonStance.Announce, true)]
    public void Blood_red_is_only_in_the_skull_and_only_while_it_announces(CrossbowSkeletonStance stance, bool red)
    {
        var blood = BloodRed();
        var (width, height, rgba) = TestPng.Read(Model(CrossbowSkeletonLook.PictureFile(stance)));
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
            pixel.X >= SkullX0 && pixel.X < SkullX1 && pixel.Y >= SkullY0 && pixel.Y < SkullY1,
            $"Blood red at ({pixel.X}, {pixel.Y}) lies outside the skull."));
    }

    [Fact]
    public void Rest_and_announce_pictures_differ_only_in_the_skull()
    {
        var rest = TestPng.Read(Model(CrossbowSkeletonLook.PictureFile(CrossbowSkeletonStance.Rest)));
        var announce = TestPng.Read(Model(CrossbowSkeletonLook.PictureFile(CrossbowSkeletonStance.Announce)));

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
            Assert.True(x >= SkullX0 && x < SkullX1 && y >= SkullY0 && y < SkullY1, $"The pictures differ at ({x}, {y}), outside the skull.");
        }

        Assert.True(differ > 0);
    }

    private static int IndexOf(string name) => CrossbowSkeletonLook.Parts.ToList().FindIndex(part => part.Name == name);

    // Per part: corner relative to the pivot -> the figure's own space, as the game draws the stance.
    private static Matrix4x4[] Frames(CrossbowSkeletonStance stance)
    {
        var pivots = GlbScene.Read(File.ReadAllBytes(Model(CrossbowSkeletonLook.FileName))).ToDictionary(part => part.Name, part => part.Pivot);
        var rig = new Rig(CrossbowSkeletonLook.Parts, [.. CrossbowSkeletonLook.Parts.Select(part => pivots[part.Name])]);
        var turns = new Matrix4x4[rig.Count];
        var frames = new Matrix4x4[rig.Count];
        CrossbowSkeletonLook.Pose(stance, turns);
        rig.Pose(turns, Matrix4x4.Identity, frames);
        return frames;
    }

    // The corners of every part where they stand in the stance.
    private static Dictionary<string, Vector3[]> Posed(CrossbowSkeletonStance stance)
    {
        var corners = GlbVertices.Read(File.ReadAllBytes(Model(CrossbowSkeletonLook.FileName)));
        var frames = Frames(stance);
        return CrossbowSkeletonLook.Parts.Select((part, i) => (part.Name, Corners: corners[part.Name].Select(corner => Vector3.Transform(corner, frames[i])).ToArray()))
            .ToDictionary(part => part.Name, part => part.Corners);
    }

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

    private static string Model(string file)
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
