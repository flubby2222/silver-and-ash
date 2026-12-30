// PROBE #438: does any piece of the loot cut into the stone of Sirius' Relief on its way out of the water?
// Every piece, every tick from coming up to resting on all four diagonals; the resting piece through a whole turn.
// Needs the probe in src (spiel/einsetzen.py). From the repository root:
//   dotnet run design/proben/animation/brunnen-438/pruefen.cs -- [--kaputt]
// --kaputt is the control: the piece comes up 0.2 m nearer the pillar and must be found.
#:project ../../../../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false
#:property RunAnalyzers=false
#:property EnforceCodeStyleInBuild=false
#:property TreatWarningsAsErrors=false

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var broken = args.Contains("--kaputt");

static (List<Vector3> Corners, List<int> Indices) Read(string file, string part)
{
    var data = File.ReadAllBytes(Path.Combine("assets", "models", file));
    var n = BitConverter.ToInt32(data, 12);
    using var doc = JsonDocument.Parse(data.AsMemory(20, n));
    var bin = 20 + n + 8;
    var root = doc.RootElement;
    var corners = new List<Vector3>();
    var indices = new List<int>();
    int Start(int accessor, out int stride, out int count, out int type, int size)
    {
        var a = root.GetProperty("accessors")[accessor];
        var view = root.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
        count = a.GetProperty("count").GetInt32();
        type = a.GetProperty("componentType").GetInt32();
        stride = view.TryGetProperty("byteStride", out var s) ? s.GetInt32() : size;
        return bin + (view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
    }

    foreach (var node in root.GetProperty("nodes").EnumerateArray())
    {
        if (node.GetProperty("name").GetString() != part)
        {
            continue;
        }

        foreach (var p in root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray())
        {
            var first = corners.Count;
            var at = Start(p.GetProperty("attributes").GetProperty("POSITION").GetInt32(), out var stride, out var count, out _, 12);
            for (var i = 0; i < count; i++)
            {
                var o = at + (i * stride);
                corners.Add(new Vector3(BitConverter.ToSingle(data, o), BitConverter.ToSingle(data, o + 4), BitConverter.ToSingle(data, o + 8)));
            }

            at = Start(p.GetProperty("indices").GetInt32(), out _, out var many, out var kind, 2);
            for (var i = 0; i < many; i++)
            {
                indices.Add(first + (kind == 5125 ? BitConverter.ToInt32(data, at + (i * 4)) : BitConverter.ToUInt16(data, at + (i * 2))));
            }
        }

        return (corners, indices);
    }

    throw new InvalidOperationException($"{file}: no part {part}");
}

var stone = new List<(Vector3 A, Vector3 B, Vector3 C, Vector3 Min, Vector3 Max)>();
foreach (var part in new[] { "body", "column" })
{
    var (c, ix) = Read("well_of_sirius_bereit.glb", part);
    for (var i = 0; i < ix.Count; i += 3)
    {
        var (a, b, d) = (c[ix[i]], c[ix[i + 1]], c[ix[i + 2]]);
        stone.Add((a, b, d, Vector3.Min(a, Vector3.Min(b, d)), Vector3.Max(a, Vector3.Max(b, d))));
    }
}

static bool Segment(Vector3 from, Vector3 to, Vector3 a, Vector3 b, Vector3 c, out Vector3 hit)
{
    hit = default;
    var d = to - from;
    var e1 = b - a;
    var e2 = c - a;
    var p = Vector3.Cross(d, e2);
    var det = Vector3.Dot(e1, p);
    if (MathF.Abs(det) < 1e-9f)
    {
        return false;
    }

    var s = from - a;
    var u = Vector3.Dot(s, p) / det;
    var q = Vector3.Cross(s, e1);
    var v = Vector3.Dot(d, q) / det;
    var t = Vector3.Dot(e2, q) / det;
    if (u < 0f || v < 0f || u + v > 1f || t < 0f || t > 1f)
    {
        return false;
    }

    hit = from + (d * t);
    return true;
}

// A cut that can be seen: above the water, or outside the stone basin altogether.
bool Cuts(Vector3[] corners, int[] indices, out Vector3 where)
{
    where = default;
    var min = corners.Aggregate(Vector3.Min);
    var max = corners.Aggregate(Vector3.Max);
    foreach (var tri in stone)
    {
        if (tri.Max.X < min.X || tri.Min.X > max.X || tri.Max.Y < min.Y || tri.Min.Y > max.Y || tri.Max.Z < min.Z || tri.Min.Z > max.Z)
        {
            continue;
        }

        for (var i = 0; i < indices.Length; i += 3)
        {
            var (a, b, c) = (corners[indices[i]], corners[indices[i + 1]], corners[indices[i + 2]]);
            var lo = Vector3.Min(a, Vector3.Min(b, c));
            var hi = Vector3.Max(a, Vector3.Max(b, c));
            if (tri.Max.X < lo.X || tri.Min.X > hi.X || tri.Max.Y < lo.Y || tri.Min.Y > hi.Y || tri.Max.Z < lo.Z || tri.Min.Z > hi.Z)
            {
                continue;
            }

            if ((Segment(a, b, tri.A, tri.B, tri.C, out var hit) || Segment(b, c, tri.A, tri.B, tri.C, out hit)
                    || Segment(c, a, tri.A, tri.B, tri.C, out hit) || Segment(tri.A, tri.B, a, b, c, out hit)
                    || Segment(tri.B, tri.C, a, b, c, out hit) || Segment(tri.C, tri.A, a, b, c, out hit))
                && hit.Y > WellRise.Surface + 0.002f)
            {
                where = hit;
                return true;
            }
        }
    }

    return false;
}

var total = 0;
var checkedAll = 0;
foreach (var piece in Equipment.All)
{
    List<(Vector3[] Corners, int[] Indices)> meshes = [];
    if (piece.Weapon is { } w)
    {
        var table = WeaponLoot.ModelOf(w);
        if (table is null)
        {
            Console.WriteLine($"{piece.Name}: no model");
            continue;
        }

        var parts = table.Parts.Where(p => !table.Hidden.Contains(p.Name)).Select(p => Read(table.File, p.Name)).ToList();
        var corners = parts.SelectMany(p => p.Corners).ToList();
        foreach (var frame in WeaponLoot.Placed(w, corners))
        {
            meshes.AddRange(parts.Select(p => (p.Corners.Select(c => Vector3.Transform(c, frame)).ToArray(), p.Indices.ToArray())));
        }
    }
    else
    {
        var lie = ItemLoot.LieOf(piece.Item!.Value)!.Value;
        var (c, ix) = Read(lie.File, lie.Part);
        var frame = ItemLoot.Frame(piece.Item!.Value, c);
        meshes.Add((c.Select(corner => Vector3.Transform(corner, frame)).ToArray(), ix.ToArray()));
    }

    var every = meshes.SelectMany(m => m.Corners).ToList();
    var shape = WellRise.ShapeOf(every);
    var all = every.ToArray();
    var index = new List<int>();
    var offset = 0;
    foreach (var m in meshes)
    {
        index.AddRange(m.Indices.Select(i => i + offset));
        offset += m.Corners.Length;
    }

    var indices = index.ToArray();
    var tier = piece.Tier;
    var bad = new int[3];
    var tried = 0;
    var first = "";
    var buffer = new Vector3[all.Length];

    // Four spouts, so four diagonals; a few throwers per diagonal make no difference, the angle snaps.
    for (var quarter = 0; quarter < 4; quarter++)
    {
        var angle = WellRise.EmergeAngle(quarter * MathF.PI / 2f);
        var surface = WellRise.SurfaceTick(tier);
        var settle = WellRise.SettleTick(tier);

        void Try(float t, float bob, int phase)
        {
            var (place, _) = WellRise.PiecePlace(shape, tier, t, Vector3.Zero, angle, bob);
            if (broken)
            {
                place *= Matrix4x4.CreateTranslation(-0.2f * MathF.Cos(angle), 0f, -0.2f * MathF.Sin(angle));
            }

            for (var i = 0; i < all.Length; i++)
            {
                buffer[i] = Vector3.Transform(all[i], place);
            }

            tried++;
            if (Cuts(buffer, indices, out var where))
            {
                bad[phase]++;
                if (first.Length == 0)
                {
                    first = $"first: tick {t}, angle {angle * 180f / MathF.PI:0}, at {where}";
                }
            }
        }

        for (var t = surface - 3; t <= settle; t++)
        {
            Try(t, 0f, t < surface + WellRise.GlideStart ? 0 : 1);
        }

        // Resting: a whole turn of the loot (312 ticks), bobbing.
        for (var k = 0; k < 40; k++)
        {
            Try(settle + (k * 8), k % 2 == 0 ? -LootShimmer.Bob : LootShimmer.Bob, 2);
        }
    }

    total += bad.Sum();
    checkedAll += tried;
    Console.WriteLine($"{piece.Name,-20} {tier,-9} tip z {shape.TipZ * 180f / MathF.PI,4:0} x {shape.TipX * 180f / MathF.PI,4:0} upright {shape.Upright:0.00} foot {shape.Depth:0.00}x{shape.Width:0.00} rises at {shape.Scale:0.00} reach {shape.Radius:0.00}: of {tried} poses cut: rise {bad[0]}, glide {bad[1]}, rest {bad[2]} {first}");
}

Console.WriteLine($"total: {total} of {checkedAll} poses cut into the stone{(broken ? " (control, must be above 0)" : "")}");
return 0;
