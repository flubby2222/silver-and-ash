using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Probe;

/// <summary>PROBE ONLY (issue #1449): one corner of a triangle soup.</summary>
internal readonly record struct Corner(Vector3 P, Vector3 N, Vector2 Uv);

/// <summary>Triangles (three corners each) with one texture.</summary>
internal sealed record Shape(List<Corner> Corners, Texture2D Texture)
{
    public int Triangles => Corners.Count / 3;

    public Vector3 Centre
    {
        get
        {
            var sum = Vector3.Zero;
            foreach (var corner in Corners)
            {
                sum += corner.P;
            }

            return sum / Math.Max(1, Corners.Count);
        }
    }

    public Shape Relative(Vector3 centre) => this with { Corners = [.. Corners.Select(c => c with { P = c.P - centre })] };

    public Shape Transformed(Matrix4x4 m) =>
        this with { Corners = [.. Corners.Select(c => c with { P = Vector3.Transform(c.P, m), N = Vector3.TransformNormal(c.N, m) })] };

    /// <summary>Keeps what lies where <paramref name="side"/> (affine in the position) is not negative.</summary>
    public Shape Clip(Func<Vector3, float> side)
    {
        var result = new List<Corner>();
        var polygon = new List<Corner>(4);
        for (var t = 0; t < Corners.Count; t += 3)
        {
            polygon.Clear();
            for (var i = 0; i < 3; i++)
            {
                var a = Corners[t + i];
                var b = Corners[t + ((i + 1) % 3)];
                var fa = side(a.P);
                var fb = side(b.P);
                if (fa >= 0f)
                {
                    polygon.Add(a);
                }

                if ((fa >= 0f) != (fb >= 0f))
                {
                    var k = fa / (fa - fb);
                    polygon.Add(new Corner(Vector3.Lerp(a.P, b.P, k), Vector3.Lerp(a.N, b.N, k), Vector2.Lerp(a.Uv, b.Uv, k)));
                }
            }

            for (var i = 2; i < polygon.Count; i++)
            {
                result.Add(polygon[0]);
                result.Add(polygon[i - 1]);
                result.Add(polygon[i]);
            }
        }

        return this with { Corners = result };
    }

    /// <summary>The connected pieces (triangles that share a corner position), the biggest first.</summary>
    public List<Shape> Components()
    {
        var ids = new Dictionary<(int, int, int), int>();
        var parent = new List<int>();
        var corner = new int[Corners.Count];
        for (var i = 0; i < Corners.Count; i++)
        {
            var p = Corners[i].P * 10000f;
            var key = ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z));
            if (!ids.TryGetValue(key, out var id))
            {
                id = parent.Count;
                ids[key] = id;
                parent.Add(id);
            }

            corner[i] = id;
        }

        int Find(int x)
        {
            while (parent[x] != x)
            {
                x = parent[x] = parent[parent[x]];
            }

            return x;
        }

        for (var t = 0; t < Corners.Count; t += 3)
        {
            var root = Find(corner[t]);
            parent[Find(corner[t + 1])] = root;
            parent[Find(corner[t + 2])] = root;
        }

        return [.. Enumerable.Range(0, Corners.Count / 3)
            .GroupBy(t => Find(corner[t * 3]))
            .Select(group => this with { Corners = [.. group.SelectMany(t => Corners.Skip(t * 3).Take(3))] })
            .OrderByDescending(shape => shape.Triangles)];
    }

    /// <summary>The axes of the corners around their centre: longest, middle, shortest (right-handed).</summary>
    public (Vector3 Long, Vector3 Mid, Vector3 Thin) Axes()
    {
        var centre = Centre;
        var cov = new float[3, 3];
        foreach (var corner in Corners)
        {
            var d = corner.P - centre;
            float[] v = [d.X, d.Y, d.Z];
            for (var i = 0; i < 3; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    cov[i, j] += v[i] * v[j];
                }
            }
        }

        var major = Power(cov, new Vector3(0.3f, 1f, 0.2f), null);
        var middle = Power(cov, new Vector3(1f, 0.2f, 0.4f), major);
        var minor = Vector3.Normalize(Vector3.Cross(major, middle));
        return (major, middle, minor);
    }

    private static Vector3 Power(float[,] m, Vector3 start, Vector3? without)
    {
        var v = start;
        for (var step = 0; step < 60; step++)
        {
            if (without is { } axis)
            {
                v -= axis * Vector3.Dot(v, axis);
            }

            v = new Vector3(
                (m[0, 0] * v.X) + (m[0, 1] * v.Y) + (m[0, 2] * v.Z),
                (m[1, 0] * v.X) + (m[1, 1] * v.Y) + (m[1, 2] * v.Z),
                (m[2, 0] * v.X) + (m[2, 1] * v.Y) + (m[2, 2] * v.Z));
            if (without is { } other)
            {
                v -= other * Vector3.Dot(v, other);
            }

            if (v.LengthSquared() < 1e-20f)
            {
                return without is null ? Vector3.UnitY : Vector3.Normalize(Vector3.Cross(without.Value, Vector3.UnitZ));
            }

            v = Vector3.Normalize(v);
        }

        return v;
    }
}

/// <summary>Loads the parts of a probe model: one shape per node, in model space.</summary>
internal static class ProbeModels
{
    private static readonly Dictionary<string, Dictionary<string, Shape>> Cache = [];

    public static Dictionary<string, Shape> Load(string relative)
    {
        if (Cache.TryGetValue(relative, out var known))
        {
            return known;
        }

        var path = Path.Combine(Root(), relative);
        var names = GlbScene.Read(File.ReadAllBytes(path)).Select(part => part.Name).ToList();
        var model = Raylib.LoadModel(path);
        var parts = new Dictionary<string, Shape>();
        for (var i = 0; i < model.MeshCount; i++)
        {
            parts[names[i]] = Copy(model, i);
        }

        Cache[relative] = parts;
        return parts;
    }

    private static unsafe Shape Copy(Model model, int index)
    {
        var mesh = model.MeshesAsSpan()[index];
        var texture = model.MaterialsAsSpan()[model.MeshMaterialAsSpan()[index]].Maps[(int)MaterialMapIndex.Albedo].Texture;
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        var positions = mesh.VerticesAs<Vector3>();
        var normals = mesh.NormalsAs<Vector3>();
        var uvs = mesh.TexCoordsAs<Vector2>();
        var corners = new List<Corner>();
        foreach (var i in mesh.IndicesAs<ushort>())
        {
            corners.Add(new Corner(positions[i], normals[i], uvs[i]));
        }

        return new Shape(corners, texture);
    }

    // The design folder of the repository, found upwards from the program's folder.
    private static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "design", "proben", "grafik");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("design/proben/grafik not found above " + AppContext.BaseDirectory);
    }
}
