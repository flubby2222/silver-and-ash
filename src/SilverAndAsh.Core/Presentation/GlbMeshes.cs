using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The corners and triangles of one part of a model file (issue #1135): corners where they stand in the file, pivot added.</summary>
/// <param name="Corners">Each corner once, in the order of the file (the order raylib loads them in).</param>
/// <param name="Triangles">Three corner numbers per triangle.</param>
public sealed record GlbMesh(IReadOnlyList<Vector3> Corners, IReadOnlyList<int> Triangles);

/// <summary>
/// Reads the corners and triangles of every part of a .glb file - for what the game computes from a model's shape, like
/// the swing of the hunter's coat (issue #1135). The file is checked by <see cref="GlbScene.Read"/> first, so only what
/// the game understands gets this far.
/// </summary>
public static class GlbMeshes
{
    private const int FloatType = 5126;
    private const int ShortType = 5123;
    private const int IntType = 5125;

    /// <summary>The parts of <paramref name="file"/> by name.</summary>
    /// <exception cref="InvalidDataException">Not a .glb file the game understands, or corners not stored as three floats.</exception>
    public static IReadOnlyDictionary<string, GlbMesh> Read(ReadOnlySpan<byte> file)
    {
        var parts = GlbScene.Read(file);
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[12..]);
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(file.Slice(20, jsonLength)));
        try
        {
            return Meshes(json.RootElement, file[(20 + jsonLength + 8)..], parts);
        }
        // What GlbScene.Read does not look at: the triangles' accessor (only that there is one) - a number out of the list
        // (IndexOutOfRange), no number (InvalidOperation) or no whole number (Format).
        catch (Exception exception) when (exception is IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"The .glb description is broken: {exception.Message}", exception);
        }
    }

    // Nodes without a mesh (a camera, an empty) are no part: the parts follow the nodes with a mesh, in file order.
    private static Dictionary<string, GlbMesh> Meshes(JsonElement root, ReadOnlySpan<byte> binary, IReadOnlyList<GlbPart> parts)
    {
        var meshes = new Dictionary<string, GlbMesh>();
        var part = 0;
        foreach (var node in root.GetProperty("nodes").EnumerateArray())
        {
            if (!node.TryGetProperty("mesh", out var mesh))
            {
                continue;
            }

            var primitive = root.GetProperty("meshes")[mesh.GetInt32()].GetProperty("primitives")[0];
            var corners = Corners(root, binary, primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32(), parts[part].Pivot);
            meshes[parts[part].Name] = new GlbMesh(corners, Indices(root, binary, primitive.GetProperty("indices").GetInt32(), corners.Length));
            part++;
        }

        return meshes;
    }

    private static Vector3[] Corners(JsonElement root, ReadOnlySpan<byte> binary, int accessorIndex, Vector3 pivot)
    {
        var accessor = root.GetProperty("accessors")[accessorIndex];
        if (accessor.GetProperty("componentType").GetInt32() != FloatType || accessor.GetProperty("type").GetString() != "VEC3")
        {
            throw new InvalidDataException("The corners of a part are not stored as three floats each.");
        }

        var (start, stride) = Place(root, accessor, 12);
        var corners = new Vector3[accessor.GetProperty("count").GetInt32()];
        for (var i = 0; i < corners.Length; i++)
        {
            var at = binary[(start + (i * stride))..];
            corners[i] = pivot + new Vector3(
                BinaryPrimitives.ReadSingleLittleEndian(at),
                BinaryPrimitives.ReadSingleLittleEndian(at[4..]),
                BinaryPrimitives.ReadSingleLittleEndian(at[8..]));
        }

        return corners;
    }

    private static int[] Indices(JsonElement root, ReadOnlySpan<byte> binary, int accessorIndex, int cornerCount)
    {
        var accessor = root.GetProperty("accessors")[accessorIndex];
        var type = accessor.GetProperty("componentType").GetInt32();
        if (type is not (ShortType or IntType))
        {
            throw new InvalidDataException("The triangles of a part are not stored as 16- or 32-bit numbers.");
        }

        var size = type == IntType ? 4 : 2;
        var (start, stride) = Place(root, accessor, size);
        var indices = new int[accessor.GetProperty("count").GetInt32()];
        for (var i = 0; i < indices.Length; i++)
        {
            var at = binary[(start + (i * stride))..];
            var index = size == 4 ? (long)BinaryPrimitives.ReadUInt32LittleEndian(at) : BinaryPrimitives.ReadUInt16LittleEndian(at);
            if (index >= cornerCount)
            {
                throw new InvalidDataException($"A triangle names corner {index}, the part has {cornerCount}.");
            }

            indices[i] = (int)index;
        }

        return indices;
    }

    private static (int Start, int Stride) Place(JsonElement root, JsonElement accessor, int size)
    {
        var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        var start = Offset(view) + Offset(accessor);
        var stride = view.TryGetProperty("byteStride", out var s) ? s.GetInt32() : size;
        return (start, stride);
    }

    private static int Offset(JsonElement element) => element.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
}
