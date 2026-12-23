using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SilverAndAsh.Core.Presentation;

/// <summary>Ein Ghul-Modell: je Teil Drehpunkt, alle Ecken und Dreiecke (direkt aus der .glb).</summary>
sealed class Modell
{
    public required Vector3[] Pivots;
    public required Vector3[][] Ecken;
    public required int[][] Dreiecke;

    public static Modell Lade(string pfad)
    {
        var b = File.ReadAllBytes(pfad);
        var n = BitConverter.ToInt32(b, 12);
        var j = JsonDocument.Parse(b.AsMemory(20, n)).RootElement;
        var bin = b.AsSpan(20 + n + 8).ToArray();
        var teile = GhoulPose.Parts.Select(p => p.Name).ToList();
        var (piv, eck, dre) = (new Vector3[teile.Count], new Vector3[teile.Count][], new int[teile.Count][]);
        foreach (var node in j.GetProperty("nodes").EnumerateArray())
        {
            var i = node.TryGetProperty("mesh", out var mesh) ? teile.IndexOf(node.GetProperty("name").GetString()!) : -1;
            if (i < 0) continue;
            var t = node.GetProperty("translation").EnumerateArray().Select(x => x.GetSingle()).ToArray();
            piv[i] = new(t[0], t[1], t[2]);
            var (v, d) = (new List<Vector3>(), new List<int>());
            foreach (var pr in j.GetProperty("meshes")[mesh.GetInt32()].GetProperty("primitives").EnumerateArray())
            {
                var basis = v.Count;
                var (o, s, c, _) = Zugriff(pr.GetProperty("attributes").GetProperty("POSITION").GetInt32(), 12);
                for (var k = 0; k < c; k++) v.Add(MemoryMarshal.Read<Vector3>(bin.AsSpan(o + k * s)));
                var (io, _, ic, typ) = Zugriff(pr.GetProperty("indices").GetInt32(), 0);
                for (var k = 0; k < ic; k++) d.Add(basis + (typ == 5123 ? BitConverter.ToUInt16(bin, io + 2 * k) : typ == 5125 ? BitConverter.ToInt32(bin, io + 4 * k) : bin[io + k]));
            }
            (eck[i], dre[i]) = ([.. v], [.. d]);
        }
        return new() { Pivots = piv, Ecken = eck, Dreiecke = dre };

        (int, int, int, int) Zugriff(int acc, int schritt)
        {
            var a = j.GetProperty("accessors")[acc];
            var v = j.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            int G(JsonElement e, string k, int d) => e.TryGetProperty(k, out var x) ? x.GetInt32() : d;
            return (G(v, "byteOffset", 0) + G(a, "byteOffset", 0), G(v, "byteStride", schritt), a.GetProperty("count").GetInt32(), a.GetProperty("componentType").GetInt32());
        }
    }
}

/// <summary>Kleine Vorschau: flach schattierte Bilder als Blatt (PPM), fuer die schnelle Durchsicht vor dem Spielbild.</summary>
sealed class Blatt(int spalten, int zeilen, int b, int h)
{
    private readonly byte[] _bild = Enumerable.Repeat((byte)40, spalten * b * zeilen * h * 3).ToArray();

    public void Male(int spalte, int zeile, Modell m, Matrix4x4[] f, Vector3 auge, Vector3 ziel, float brenn)
    {
        var tiefe = new float[b * h];
        Array.Fill(tiefe, 1e9f);
        var vor = Vector3.Normalize(ziel - auge);
        var rechts = Vector3.Normalize(Vector3.Cross(vor, Vector3.UnitY));
        var hoch = Vector3.Cross(rechts, vor);
        for (var g = -6; g <= 6; g++)
            for (var q = -6; q <= 6; q++)
            {
                var hell = ((g + q) & 1) == 0 ? 62 : 72;
                Vector3 E(int x, int z) => new(x * .25f, 0, z * .25f);
                Dreieck(E(g, q), E(g + 1, q), E(g + 1, q + 1), new(hell, hell, hell + 6));
                Dreieck(E(g, q), E(g + 1, q + 1), E(g, q + 1), new(hell, hell, hell + 6));
            }
        for (var i = 0; i < f.Length; i++)
            for (var k = 0; k < m.Dreiecke[i].Length; k += 3)
            {
                var (p0, p1, p2) = (P(k), P(k + 1), P(k + 2));
                var norm = Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0));
                var licht = .35f + .65f * Math.Max(0, Vector3.Dot(norm, Vector3.Normalize(new(.4f, 1, -.3f))));
                var farbe = i switch { 0 => new Vector3(150, 140, 125), 1 or 2 => new(215, 200, 170), 3 or 4 or 7 or 8 => new(120, 160, 190), _ => new(190, 140, 115) };
                Dreieck(p0, p1, p2, farbe * licht);
                Vector3 P(int q) => Vector3.Transform(m.Ecken[i][m.Dreiecke[i][q]], f[i]);
            }

        void Dreieck(Vector3 a, Vector3 c, Vector3 d, Vector3 farbe)
        {
            var (x, y, z) = (S(a), S(c), S(d));
            if (x.Z < .05f || y.Z < .05f || z.Z < .05f) return;
            var fl = (y.X - x.X) * (z.Y - x.Y) - (y.Y - x.Y) * (z.X - x.X);
            if (MathF.Abs(fl) < 1e-6f) return;
            var (x0, x1) = ((int)MathF.Max(0, Min(x.X, y.X, z.X)), (int)MathF.Min(b - 1, Max(x.X, y.X, z.X)));
            var (y0, y1) = ((int)MathF.Max(0, Min(x.Y, y.Y, z.Y)), (int)MathF.Min(h - 1, Max(x.Y, y.Y, z.Y)));
            for (var py = y0; py <= y1; py++)
                for (var px = x0; px <= x1; px++)
                {
                    var u = ((y.X - px) * (z.Y - py) - (y.Y - py) * (z.X - px)) / fl;
                    var v = ((z.X - px) * (x.Y - py) - (z.Y - py) * (x.X - px)) / fl;
                    var w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    var t = 1 / (u / x.Z + v / y.Z + w / z.Z);
                    if (t >= tiefe[py * b + px]) continue;
                    tiefe[py * b + px] = t;
                    var o = ((zeile * h + py) * spalten * b + spalte * b + px) * 3;
                    (_bild[o], _bild[o + 1], _bild[o + 2]) = ((byte)farbe.X, (byte)farbe.Y, (byte)farbe.Z);
                }
        }

        Vector3 S(Vector3 p)
        {
            var r = p - auge;
            var t = Vector3.Dot(r, vor);
            return new(b / 2f + Vector3.Dot(r, rechts) / t * brenn * h, h / 2f - Vector3.Dot(r, hoch) / t * brenn * h, t);
        }
        static float Min(float a, float c, float d) => MathF.Min(a, MathF.Min(c, d));
        static float Max(float a, float c, float d) => MathF.Max(a, MathF.Max(c, d));
    }

    public void Speichere(string pfad)
    {
        using var f = File.Create(pfad);
        f.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {spalten * b} {zeilen * h} 255\n"));
        f.Write(_bild);
    }
}
