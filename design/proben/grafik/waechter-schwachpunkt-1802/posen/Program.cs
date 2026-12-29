// Verdeckungs- und Trefferkoerper-Pruefung zur Probe #1802, ohne Fenster.
// Stellt den Waechter in jede Haltung (Schlag, Ruf von #1567, Treffer-Reaktion), legt das Zeichen an den Rumpf und prueft
// von Augenpunkten hinter ihm, wie viel vom leuchtenden Teil frei zu sehen ist. Gibt ausserdem an, wo die Mitte des
// Zeichens in jeder Haltung liegt (Trefferkoerper, relativ zum Drehpunkt der Figur = Fussmitte).
//   Posen <ordner mit teile_<v>.json> [v ...]     ohne Angabe a b c; Runde 2: d
// Gebaut gegen SilverAndAsh.Core des Zweigs feat/waechter-ruf-haltung-1567 (dort gibt es die Ruf-Haltung).
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Presentation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var names = CryptWardenLook.Parts.Select(part => part.Name).ToArray();
var folder = args[0];

foreach (var variant in args.Length > 1 ? args[1..] : ["a", "b", "c"])
{
    using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, $"teile_{variant}.json")));
    var parts = doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (
        Pivot: Read(p.Value.GetProperty("pivot")),
        Tris: p.Value.GetProperty("tris").EnumerateArray().Select(t => t.EnumerateArray().Select(Read).ToArray()).ToArray()));
    var pivots = names.Select(name => parts[name].Pivot).ToArray();
    var torso = Array.IndexOf(names, CryptWardenLook.Torso);

    // Messpunkte: Mitten der leuchtenden Dreiecke, nach Flaeche gewichtet (relativ zum Drehpunkt des Rumpfes).
    var glow = parts["core"].Tris.Select(t =>
    {
        var n = Vector3.Cross(t[1] - t[0], t[2] - t[0]);
        return (Centre: ((t[0] + t[1] + t[2]) / 3f) - parts["core"].Pivot, Normal: Vector3.Normalize(n), Area: n.Length() / 2f);
    }).Where(s => s.Area > 1e-6f).ToArray();
    var back = glow.Where(s => s.Normal.Z < -0.2f).ToArray();
    var min = new Vector3(back.Min(s => s.Centre.X), back.Min(s => s.Centre.Y), back.Min(s => s.Centre.Z)) + parts["core"].Pivot;
    var max = new Vector3(back.Max(s => s.Centre.X), back.Max(s => s.Centre.Y), back.Max(s => s.Centre.Z)) + parts["core"].Pivot;
    var all = parts["core"].Tris.SelectMany(t => t).ToArray();
    Console.WriteLine($"== Fassung {variant}");
    Console.WriteLine($"Leuchtteil in Ruhe: x {all.Min(p => p.X):0.00}..{all.Max(p => p.X):0.00}, y {all.Min(p => p.Y):0.00}..{all.Max(p => p.Y):0.00}, z {all.Min(p => p.Z):0.00}..{all.Max(p => p.Z):0.00}; Mitten hinten y {min.Y:0.00}..{max.Y:0.00}");
    var centre = new Vector3((min.X + max.X) / 2f, (min.Y + max.Y) / 2f, (min.Z + max.Z) / 2f) - parts["core"].Pivot;

    var poses = new List<(string Group, string Name, WardenFilm Film, WardenRecoil Recoil)> { ("Wache", "0", new WardenFilm(0f), default) };
    for (var tick = 2; tick <= (int)CryptWardenSwing.EndTick; tick += 4)
    {
        poses.Add((tick <= CryptWardenSwing.WindUpTicks ? "Ausholen" : "Schlag und Erholung", $"{tick}", new WardenFilm(tick), default));
    }

    for (var tick = 0; tick <= (int)CryptWardenSwing.CallEndTick; tick += 4)
    {
        poses.Add(("Ruf (#1567)", $"{tick}", new WardenFilm(0f, tick, 1f), default));
    }

    foreach (var (push, label) in new[] { (new Vector3(0f, 0f, 1f), "von hinten"), (new Vector3(0f, 0f, -1f), "von vorn"), (new Vector3(1f, 0f, 0f), "von der Seite") })
    {
        foreach (var side in new[] { -1f, 1f })
        {
            var frame = new RecoilFrame(true, 0f, 1f, 1f, 1f, side, 0f, push, true);
            poses.Add(("Treffer-Reaktion", $"{label} {side}", new WardenFilm(0f), new WardenRecoil(frame, side, CryptWardenReactions.HeavyStrength, true)));
        }
    }

    // Augenpunkte: hinter ihm (180 Grad) und schraeg (150, 210, 135, 225), 2, 5 und 8 m, Augenhoehe 1,6 m.
    var eyes = (from metres in new[] { 2f, 5f, 8f }
                from degrees in new[] { 180f, 150f, 210f, 135f, 225f }
                select (Degrees: degrees, Eye: new Vector3(MathF.Sin(degrees * MathF.PI / 180f) * metres, 1.6f, MathF.Cos(degrees * MathF.PI / 180f) * metres))).ToArray();

    var rows = new Dictionary<string, (float WorstBehind, string Where, float SumBehind, int Count, Vector3 Lo, Vector3 Hi, float AreaBehind, float AreaSlant, float AreaSum)>();
    var frames = new Matrix4x4[names.Length];
    foreach (var pose in poses)
    {
        CryptWardenSwing.Pose(pose.Film, pivots, frames);
        WardenRecoilPose.Apply(pose.Recoil, pivots, frames);
        var solid = new List<(Vector3 A, Vector3 B, Vector3 C)>();
        for (var i = 0; i < names.Length; i++)
        {
            var part = parts[names[i]];
            foreach (var t in part.Tris)
            {
                solid.Add((Vector3.Transform(t[0] - part.Pivot, frames[i]), Vector3.Transform(t[1] - part.Pivot, frames[i]), Vector3.Transform(t[2] - part.Pivot, frames[i])));
            }
        }

        foreach (var name in new[] { "mark", "core" })
        {
            foreach (var t in parts[name].Tris)
            {
                solid.Add((Vector3.Transform(t[0] - parts[name].Pivot, frames[torso]), Vector3.Transform(t[1] - parts[name].Pivot, frames[torso]), Vector3.Transform(t[2] - parts[name].Pivot, frames[torso])));
            }
        }

        var samples = glow.Select(s => (Point: Vector3.Transform(s.Centre, frames[torso]), Normal: Vector3.Normalize(Vector3.TransformNormal(s.Normal, frames[torso])), s.Area)).ToArray();
        // Die Flaeche, die man im Stand direkt von hinten saehe, als Mass: 100 % heisst "so viel wie in Ruhe".
        var shares = eyes.Select(view =>
        {
            float seen = 0f, facing = 0f;
            foreach (var (point, normal, area) in samples)
            {
                var toEye = Vector3.Normalize(view.Eye - point);
                var cosine = Vector3.Dot(normal, toEye);
                if (cosine <= 0.05f)
                {
                    continue;
                }

                facing += area * cosine;
                var from = point + (toEye * 0.006f);
                var length = Vector3.Distance(view.Eye, from);
                if (!solid.Any(t => Hits(from, toEye, length, t.A, t.B, t.C)))
                {
                    seen += area * cosine;
                }
            }

            return (view.Degrees, Share: facing <= 0f ? 0f : seen / facing, Seen: seen);
        }).ToArray();

        var behind = shares.Where(s => s.Degrees == 180f).Min(s => s.Share);
        var mid = Vector3.Transform(centre, frames[torso]);
        var row = rows.TryGetValue(pose.Group, out var known) ? known : (WorstBehind: 2f, Where: "", SumBehind: 0f, Count: 0, Lo: mid, Hi: mid, AreaBehind: float.MaxValue, AreaSlant: float.MaxValue, AreaSum: 0f);
        if (behind < row.WorstBehind)
        {
            row.WorstBehind = behind;
            row.Where = pose.Name;
        }

        row.SumBehind += shares.Where(s => s.Degrees is 150f or 210f or 180f).Average(s => s.Share);
        // Sichtbare Leuchtflaeche in cm2 (zum Auge hin gerechnet): so sind verschieden geformte Fassungen vergleichbar.
        row.AreaBehind = MathF.Min(row.AreaBehind, shares.Where(s => s.Degrees == 180f).Min(s => s.Seen) * 1e4f);
        row.AreaSlant = MathF.Min(row.AreaSlant, shares.Where(s => s.Degrees is 150f or 210f).Average(s => s.Seen) * 1e4f);
        row.AreaSum += shares.Where(s => s.Degrees == 180f).Average(s => s.Seen) * 1e4f;
        row.Count++;
        row.Lo = Vector3.Min(row.Lo, mid);
        row.Hi = Vector3.Max(row.Hi, mid);
        rows[pose.Group] = row;
    }

    foreach (var (group, row) in rows)
    {
        Console.WriteLine($"{group,-20} frei von hinten mindestens {row.WorstBehind * 100f,3:0} % (bei {row.Where}), Mittel 150-210 Grad {row.SumBehind / row.Count * 100f,3:0} %, "
            + $"Mitte x {row.Lo.X:0.00}..{row.Hi.X:0.00} y {row.Lo.Y:0.00}..{row.Hi.Y:0.00} z {row.Lo.Z:0.00}..{row.Hi.Z:0.00}; "
            + $"Leuchtflaeche cm2 von hinten mind. {row.AreaBehind:0}, Mittel {row.AreaSum / row.Count:0}, schraeg mind. {row.AreaSlant:0}");
    }
}

static Vector3 Read(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

static bool Hits(Vector3 origin, Vector3 direction, float length, Vector3 a, Vector3 b, Vector3 c)
{
    var ab = b - a;
    var ac = c - a;
    var p = Vector3.Cross(direction, ac);
    var det = Vector3.Dot(ab, p);
    if (MathF.Abs(det) < 1e-9f)
    {
        return false;
    }

    var t = origin - a;
    var u = Vector3.Dot(t, p) / det;
    if (u < 0f || u > 1f)
    {
        return false;
    }

    var q = Vector3.Cross(t, ab);
    var v = Vector3.Dot(direction, q) / det;
    if (v < 0f || u + v > 1f)
    {
        return false;
    }

    var distance = Vector3.Dot(ac, q) / det;
    return distance > 0f && distance < length;
}
