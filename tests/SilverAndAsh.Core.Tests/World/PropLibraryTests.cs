using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1007: the table of props - every line complete and true to the accepted model.</summary>
public class PropLibraryTests
{
    // Parts of a model that are deliberately no body: one sees and shoots past them.
    private static readonly Dictionary<string, string> LeftOut = new() { ["bucket"] = "handle", ["table"] = "clutter" };

    public static TheoryData<string> Names => [.. PropLibrary.Kinds.Select(kind => kind.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void Every_body_has_the_measures_of_its_model(string name)
    {
        var kind = Kind(name);

        var (min, max) = Outline(kind);

        // Coarse, but at most 3 cm off: what one sees is what stands in the way.
        var half = Vector3.Max(Vector3.Abs(min), Vector3.Abs(max));
        Assert.Equal(half.X, kind.Body.HalfSize.X, 0.03f);
        Assert.Equal(half.Z, kind.Body.HalfSize.Y, 0.03f);
        Assert.Equal(max.Y, kind.Body.Height, 0.03f);
        Assert.Equal(0f, min.Y, 0.03f);
    }

    [Fact]
    public void Every_line_is_complete_and_no_name_comes_twice()
    {
        Assert.Equal(PropLibrary.Kinds.Count, PropLibrary.Kinds.Select(kind => kind.Name).Distinct().Count());
        Assert.All(PropLibrary.Kinds, kind =>
        {
            Assert.NotEmpty(kind.Model);
            Assert.True(kind.Body.HalfSize is { X: > 0f, Y: > 0f } && kind.Body.Height > 0f, $"{kind.Name} has no body");
            Assert.True(kind.Body.HalfSize.X * 2f <= kind.Zone.X && kind.Body.HalfSize.Y * 2f <= kind.Zone.Y, $"{kind.Name} is larger than its zone");
        });
    }

    [Fact]
    public void Wood_clay_and_plants_break_and_stone_and_iron_never()
    {
        Assert.All(PropLibrary.Kinds, kind =>
            Assert.Equal(kind.Material is PropMaterial.Wood or PropMaterial.Clay or PropMaterial.Plant, kind.Breaks));
    }

    [Fact]
    public void Every_prop_can_be_placed_by_a_small_letter_of_its_own()
    {
        Assert.Equal(PropLibrary.Sets.Count, PropLibrary.Sets.Select(set => set.Symbol).Distinct().Count());
        Assert.All(PropLibrary.Sets, set => Assert.True(char.IsAsciiLetterLower(set.Symbol), $"'{set.Symbol}'"));
        Assert.Equal(PropLibrary.Kinds.ToHashSet(), PropLibrary.Sets.SelectMany(set => set.Parts).Select(part => part.Kind).ToHashSet());
        Assert.Null(PropLibrary.SetFor('#'));
    }

    [Fact]
    public void The_crates_of_the_stack_stand_where_they_do_in_its_model()
    {
        var parts = PropLibrary.SetFor('c')!.Parts;

        Assert.All(parts, part =>
        {
            var node = Nodes(part.Kind.Model).Single(node => node.Name == part.Kind.Node);
            Assert.True(Vector3.Distance(node.Place, new Vector3(part.X, part.Up, part.Z)) < 0.001f, $"{part.Kind.Name}: {node.Place}");
        });
        Assert.Equal(parts[0].Kind.Body.Height, parts[2].Up); // the small crate stands on the large one
    }

    internal static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // The box around the model of a kind (around its node alone, seen from the node's foot).
    private static (Vector3 Min, Vector3 Max) Outline(PropKind kind)
    {
        var nodes = Nodes(kind.Model)
            .Where(node => kind.Node is null ? node.Name != LeftOut.GetValueOrDefault(kind.Name) : node.Name == kind.Node)
            .Select(node => kind.Node is null ? node : node with { Place = Vector3.Zero })
            .ToList();
        Assert.NotEmpty(nodes);
        return (nodes.Select(node => node.Min + node.Place).Aggregate(Vector3.Min), nodes.Select(node => node.Max + node.Place).Aggregate(Vector3.Max));
    }

    // The nodes of the accepted model, from the JSON part of its .glb file: name, place and box.
    private static List<(string Name, Vector3 Place, Vector3 Min, Vector3 Max)> Nodes(string model)
    {
        var file = File.ReadAllBytes(RepositoryFiles.Find($"design/proben/grafik/props-paket1-1399/modell/{model}.glb"));
        using var json = JsonDocument.Parse(file.AsMemory(20, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(12))));
        var root = json.RootElement;
        return root.GetProperty("nodes").EnumerateArray().Select(node =>
        {
            var boxes = root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray()
                .Select(part => root.GetProperty("accessors")[part.GetProperty("attributes").GetProperty("POSITION").GetInt32()]).ToList();
            return (node.GetProperty("name").GetString()!,
                node.TryGetProperty("translation", out var place) ? Vector(place) : Vector3.Zero,
                boxes.Select(box => Vector(box.GetProperty("min"))).Aggregate(Vector3.Min),
                boxes.Select(box => Vector(box.GetProperty("max"))).Aggregate(Vector3.Max));
        }).ToList();
    }

    private static Vector3 Vector(JsonElement numbers) =>
        new(numbers[0].GetSingle(), numbers[1].GetSingle(), numbers[2].GetSingle());
}
