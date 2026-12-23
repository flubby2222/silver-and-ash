// Misst die Todesfassungen des Ghuls (#1264) je Tick und malt auf Wunsch eine Vorschau.
//   dotnet run --project design/proben/animation/ghul-tod-1264/messung -- [--nur A|B] [--blatt <Ordner> [--nur-blatt]] [--astra] [--gegenprobe] [--csv <Datei>]
// Aufruf aus dem Repository-Wurzelverzeichnis. Laengen in den Massen des Modells (starker Ghul im Spiel mal 1,3).
using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Presentation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string? Wert(string name) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
var zeiten = new List<double>();
var modelle = new[] { Modell.Lade("assets/models/ghoul.glb"), Modell.Lade("assets/models/ghoul_strong.glb") };
var faelle = new List<(string Name, GhoulMotion Motion)>
{
    ("ruhe", new(0, 0, 0, 0)), ("kriechen-0", new(0, 0, 0, 1)), ("kriechen-1", new(0, 0, MathF.PI / 2, 1)),
    ("kriechen-2", new(0, 0, MathF.PI, 1)), ("kriechen-3", new(0, 0, 3 * MathF.PI / 2, 1)),
    ("ausholen-halb", new(.5f, 0, 0, 0)), ("ausholen", new(1, 0, 0, 0)), ("schlag", new(0, 1, 0, 0)),
};
var csv = Wert("--csv") is { } c ? new StreamWriter(c) : null;
csv?.WriteLine("fassung,modell,start,tick,tiefster_mm," + string.Join(",", new[] { "arm_nx", "arm_px", "bein_nx", "bein_px" }.SelectMany(x => new[] { "scharnier", "beugung", "spreizung", "drehung" }.Select(y => $"{x}_{y}"))) + ",hals,rutsch_arm_nx,rutsch_arm_px,rutsch_bein_nx,rutsch_bein_px,schritt_mm,durchdringung");

var plaene = Enum.GetValues<GhoulDeathStyle>().ToDictionary(x => x, GhoulDeathPlan.Of);
Console.WriteLine("fassung modell start | Boden-mm | Ellbogen Knie | Schulter Beugung Spreizung Drehung | Huefte Beugung Spreizung Drehung | Hals | Rutsch-Summe Hand/Fuss | Schritt erster max Ruck | Spalt | Ruhe ab | Durchdringung Start/max/Ende | Befund");
var schlecht = 0;
var stile = Enum.GetValues<GhoulDeathStyle>().Where(x => Wert("--nur") is not { } n || n == x.ToString()).ToArray();
foreach (var stil in args.Contains("--nur-blatt") ? [] : stile)
    for (var starkIdx = 0; starkIdx < 2; starkIdx++)
        foreach (var (name, motion) in faelle)
        {
            var bilder = Lauf(stil, starkIdx == 1, motion, modelle[starkIdx]);
            schlecht += Miss($"{stil} {(starkIdx == 1 ? "stark " : "normal")} {name,-13}", bilder, modelle[starkIdx], stil.ToString(), starkIdx == 1 ? "stark" : "normal", name) ? 1 : 0;
        }

if (args.Contains("--astra"))
{
    // Astras Bildfolge auf demselben Modell; danach steht sie still.
    var folge = Enumerable.Range(0, GhoulDeathFall.RestTicks + 1).Select(t => { var f = new Matrix4x4[GhoulPose.Parts.Count]; GhoulDeathAstra.Frames(t, f); return f; }).ToList();
    Miss($"Astra normal {"ruhe",-13}", folge, modelle[0], "Astra", "normal", "ruhe");
}

if (args.Contains("--gegenprobe"))
{
    Console.WriteLine("\nGegenprobe: dieselbe Messung an absichtlich verdorbenen Bildfolgen (A, normal, Ruhe)");
    var m = modelle[0];
    var gut = Lauf(GhoulDeathStyle.A, false, faelle[0].Motion, m);
    void Probe(string was, Action<Matrix4x4[], int> verdirb)
    {
        var f = gut.Select(x => (Matrix4x4[])x.Clone()).ToList();
        for (var t = 0; t < f.Count; t++) verdirb(f[t], t);
        Miss($"{was,-28}", f, m, "gegenprobe", "normal", was);
    }
    Probe("Koerper 2 cm tiefer", (f, t) => { for (var i = 0; i < f.Length; i++) f[i].M42 -= t > 30 ? .02f : 0; });
    Probe("alles gleitet 3 mm je Tick", (f, t) => { for (var i = 0; i < f.Length; i++) f[i].M43 += .003f * t; });
    Probe("Knie 60 Grad ueberstreckt", (f, t) => { if (t > 40) f[8] = Rig.Lift(150) * Matrix4x4.CreateTranslation(m.Pivots[8] - m.Pivots[7]) * f[7]; });
    Probe("Ellbogen seitlich verdreht", (f, t) => { if (t > 40) f[4] = Matrix4x4.CreateRotationZ(.7f) * f[4]; });
    Probe("Sprung um 10 cm in Tick 20", (f, t) => { for (var i = 0; i < f.Length; i++) f[i].M41 += t >= 20 ? .1f : 0; });
    Probe("Unterarm im Rumpf", (f, t) => { if (t > 40) { var d = f[0].Translation - f[4].Translation; f[4].Translation += d + new Vector3(0, .1f, .1f); } });
}

csv?.Dispose();
if (Wert("--blatt") is { } ordner)
{
    Directory.CreateDirectory(ordner);
    int[] ticks = [0, 4, 8, 12, 16, 20, 25, 30, 36, 44, 56, 84];
    foreach (var stil in stile)
        foreach (var (stark, name) in new[] { (false, "ruhe"), (false, "kriechen-0"), (false, "kriechen-2"), (false, "ausholen"), (true, "kriechen-1") })
        {
            var m = modelle[stark ? 1 : 0];
            var bilder = Lauf(stil, stark, faelle.First(f => f.Name == name).Motion, m);
            var blatt = new Blatt(ticks.Length, 3, 200, 200);
            for (var s = 0; s < ticks.Length; s++)
            {
                blatt.Male(s, 0, m, bilder[ticks[s]], new(2.2f, .7f, .2f), new(0, .25f, .2f), 1.6f);
                blatt.Male(s, 1, m, bilder[ticks[s]], new(0, 1.6f, 2.4f), new(0, .2f, .2f), 1.6f);
                blatt.Male(s, 2, m, bilder[ticks[s]], new(0, 2.8f, .21f), new(0, 0, .2f), 1.6f);
            }
            blatt.Speichere(Path.Combine(ordner, $"{stil}-{(stark ? "stark" : "normal")}-{name}.ppm"));
        }
}

if (zeiten.Count > 0)
    Console.WriteLine($"\nRechenzeit je Tod (einmal beim Sterben): im Mittel {zeiten.Average():0.0} s, hoechstens {zeiten.Max():0.0} s");

return schlecht;

List<Matrix4x4[]> Lauf(GhoulDeathStyle stil, bool stark, GhoulMotion motion, Modell m)
{
    var start = Haltung(motion, m);
    var uhr = System.Diagnostics.Stopwatch.StartNew();
    var fall = new GhoulDeathFall(plaene[stil], stark, start, stark ? 1.3f : 1f);
    zeiten.Add(uhr.Elapsed.TotalSeconds);
    var bilder = new List<Matrix4x4[]> { start };
    for (var t = 0; t < GhoulDeathFall.RestTicks + 6; t++)
    {
        fall.Step();
        var f = new Matrix4x4[start.Length];
        fall.Frames(f);
        bilder.Add(f);
    }
    return bilder;
}

// Die Haltung, wie GhoulViews sie zeichnet (ohne Zucken, Groesse, Blickrichtung und Ort).
static Matrix4x4[] Haltung(GhoulMotion motion, Modell m)
{
    var (turns, frames) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
    GhoulPose.Turns(motion, turns);
    var sway = GhoulPose.Sway(motion);
    var figur = Matrix4x4.CreateRotationY(sway.RootYaw * MathF.PI / 180f) * Matrix4x4.CreateTranslation(0, sway.RootLift, .25f * motion.Lunge);
    new Rig(GhoulPose.Parts, m.Pivots).Pose(turns, figur, frames);
    return frames;
}

bool Miss(string titel, List<Matrix4x4[]> bilder, Modell m, string fassung, string modell, string start)
{
    var punkte = bilder.Select(f => f.Select((x, i) => m.Ecken[i].Select(p => Vector3.Transform(p, x)).ToArray()).ToArray()).ToList();
    var w = new Werte();
    int startDurch = 0, maxDurch = 0, durch = 0, ruheAb = 0;
    float letzterSchritt = 0, ersterSchritt = 0, maxSchritt = 0;
    var summe = new float[4];
    var wo = "";
    for (var t = 0; t < bilder.Count; t++)
    {
        var (f, p) = (bilder[t], punkte[t]);
        var g = Gelenke.Miss(f, m);
        for (var i = 0; i < f.Length; i++) w.Nimm("tief", -p[i].Min(v => v.Y) * 1000f, 5, t, GhoulPose.Parts[i].Name, 15);
        if (t % 4 == 0 || t == bilder.Count - 1) (durch, wo) = Durchdringung(p, m);
        if (t == 0) startDurch = durch;
        maxDurch = Math.Max(maxDurch, durch);
        var rutsch = new float[4];
        float schritt = 0;
        if (t > 0)
        {
            for (var i = 0; i < 4; i++)
            {
                rutsch[i] = Rutsch(4 + (2 * i));
                summe[i] += rutsch[i];
                w.Nimm("rutsch/Tick", rutsch[i], 8, t, GhoulPose.Parts[4 + (2 * i)].Name, 0);
                w.Nimm("rutsch/Summe", summe[i], 60, t, GhoulPose.Parts[4 + (2 * i)].Name, 0);
            }
            var weiteste = Enumerable.Range(0, f.Length).MaxBy(i => Weg(i));
            schritt = Weg(weiteste);
            maxSchritt = Math.Max(maxSchritt, schritt);
            if (t == 1) ersterSchritt = schritt;
            // Aus dem Stand darf ein Teil schnell werden, aber nicht springen: Zuwachs je Tick. Ein Aufschlag darf bremsen.
            w.Nimm("ruck", schritt - letzterSchritt, 45, t, GhoulPose.Parts[weiteste].Name, 0);
            letzterSchritt = schritt;
            if (schritt > .5f) ruheAb = t;
        }
        for (var i = 1; i < f.Length; i++)
        {
            var e = GhoulPose.Parts[i].Parent is { } name ? GhoulPose.Parts.ToList().FindIndex(x => x.Name == name) : 0;
            w.Nimm("spalt", Vector3.Distance(f[i].Translation, Vector3.Transform(m.Pivots[i] - m.Pivots[e], f[e])) * 1000f, 6, t, GhoulPose.Parts[i].Name, 15);
        }
        // Gelenke zaehlen ab Tick 15; vorher schliesst sich, was die Kriech- und Ausholhaltung schon mitbringt.
        for (var i = 0; i < 4; i++)
        {
            var (arm, teil) = (i < 2, GhoulPose.Parts[3 + (2 * i)].Name);
            w.Bereich(arm ? "ellbogen" : "knie", g.Glied[i].Scharnier, -3, 150, t, teil);
            w.Nimm("quer", g.Glied[i].Quer, 12, t, teil, 15);
            w.Bereich(arm ? "schulter" : "huefte", g.Glied[i].Beugung, arm ? -60 : -30, arm ? 180 : 130, t, teil);
            w.Bereich(arm ? "armab" : "beinab", g.Glied[i].Ab, arm ? -50 : -35, arm ? 91 : 75, t, teil);
            w.Bereich(arm ? "armdreh" : "beindreh", g.Glied[i].Dreh, arm ? -95 : -85, arm ? 95 : 85, t, teil);
        }
        w.Nimm("hals", g.Hals, 60, t, "head", 15);
        csv?.WriteLine(string.Join(",", new object[] { fassung, modell, start, t }
            .Concat(new[] { p.Min(q => q.Min(v => v.Y)) * 1000f }.Concat(g.Glied.SelectMany(x => new[] { x.Scharnier, x.Beugung, x.Ab, x.Dreh })).Append(g.Hals).Concat(rutsch).Append(schritt).Select(x => (object)x.ToString("0.0")))
            .Append(durch)));

        float Weg(int i) => p[i].Select((v, k) => Vector3.Distance(v, punkte[t - 1][i][k])).Max() * 1000f;

        // Kleinster Weg unter allen Ecken, die in beiden Ticks aufliegen: Beim Abrollen steht immer eine Ecke still.
        float Rutsch(int i)
        {
            var min = float.MaxValue;
            for (var k = 0; k < p[i].Length; k++)
                if (p[i][k].Y < .002f && punkte[t - 1][i][k].Y < .002f)
                    min = Math.Min(min, ((p[i][k] - punkte[t - 1][i][k]) with { Y = 0 }).Length() * 1000f);
            return min == float.MaxValue ? 0 : min;
        }
    }
    var befund = w.Befund() + (durch > startDurch + 12 ? $" DURCHDRINGUNG({wo})" : "");
    Console.WriteLine($"{titel} | {w["tief"],4:0.0} | {w.B("ellbogen")} {w.B("knie")} | {w.B("schulter")} {w.B("armab")} {w.B("armdreh")} | {w.B("huefte")} {w.B("beinab")} {w.B("beindreh")} | {w["hals"],2:0} | {Math.Max(summe[0], summe[1]),3:0}/{Math.Max(summe[2], summe[3]),3:0} | {ersterSchritt,3:0} {maxSchritt,3:0} {w["ruck"],3:0} | {w["spalt"],3:0.0} | {ruheAb,2} | {startDurch}/{maxDurch}/{durch} | {(befund == "" ? "ok" : befund)}");
    return befund != "";
}

// Zahl der Dreieckspaare aus Teilen, die nicht am selben Gelenk haengen und sich trotzdem schneiden.
(int, string) Durchdringung(Vector3[][] p, Modell m)
{
    var (summe, orte) = (0, new List<string>());
    var eltern = new[] { -1, 0, 1, 0, 3, 0, 5, 0, 7, 0, 9 };
    for (var a = 0; a < p.Length; a++)
        for (var b = a + 1; b < p.Length; b++)
        {
            if (eltern[b] == a || (eltern[a] == 0 && eltern[b] == 0 && (a, b) is (7, 9)) || (a, b) is (0, 2)) continue;
            var n = 0;
            for (var i = 0; i < m.Dreiecke[a].Length; i += 3)
                for (var k = 0; k < m.Dreiecke[b].Length; k += 3)
                    if (Schnitt.Dreiecke(p[a][m.Dreiecke[a][i]], p[a][m.Dreiecke[a][i + 1]], p[a][m.Dreiecke[a][i + 2]], p[b][m.Dreiecke[b][k]], p[b][m.Dreiecke[b][k + 1]], p[b][m.Dreiecke[b][k + 2]])) n++;
            if (n > 0) orte.Add($"{GhoulPose.Parts[a].Name}/{GhoulPose.Parts[b].Name}:{n}");
            summe += n;
        }
    return (summe, string.Join(" ", orte));
}

/// <summary>Ein Arm oder Bein: Beugung des Scharniers, Verdrehung quer dazu, und an Schulter oder Huefte Beugung, Spreizung und Drehung um die eigene Achse.</summary>
readonly record struct Glied(float Scharnier, float Quer, float Beugung, float Ab, float Dreh);

/// <summary>Anatomische Winkel aus den Knochenrichtungen, unabhaengig vom Loeser gerechnet.</summary>
static class Gelenke
{
    public static (Glied[] Glied, float Hals) Miss(Matrix4x4[] f, Modell m)
    {
        // Koerperachsen im Rumpf: hinab (zu den Fuessen) und bauchwaerts.
        var hinab = Vector3.Normalize((m.Pivots[0] - m.Pivots[1]) with { X = 0 });
        var bauch = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, hinab));
        if (bauch.Y > 0) bauch = -bauch;
        var zumRumpf = Invers(f[0]);
        var glieder = new Glied[4];
        for (var i = 0; i < 4; i++)
        {
            var (oben, unten, seite, arm) = (3 + (2 * i), 4 + (2 * i), i % 2 == 0 ? -1f : 1f, i < 2);
            var knochen = m.Pivots[unten] - m.Pivots[oben];
            var ende = arm ? new Vector3(.05f * -seite, -.37f, .33f) : new Vector3(0, 0, -.38f);

            var rel = f[unten] * Invers(f[oben]);
            var quer = Grad(MathF.Acos(Math.Clamp(Vector3.TransformNormal(Vector3.UnitX, rel).X, -1, 1)));
            var d = Vector3.TransformNormal(ende, rel);
            var scharnier = Rund((arm ? 1 : -1) * (Grad(MathF.Atan2(d.Z, -d.Y)) - Grad(MathF.Atan2(knochen.Z, -knochen.Y))));

            var kugel = f[oben] * zumRumpf;
            var achse = Vector3.Normalize(knochen);
            var r = Vector3.TransformNormal(achse, kugel);
            var ab = Grad(MathF.Asin(Math.Clamp(r.X * seite, -1, 1)));
            // Beugung: Winkel zum hinab zeigenden Koerper, solange das Glied vor dem Koerper ist; hinter ihm negativ (so weit hinter der Ebene).
            var hinten = Grad(MathF.Asin(Math.Clamp(-Vector3.Dot(r, bauch), -1, 1)));
            var beugung = hinten > 5 ? -hinten : Grad(MathF.Acos(Math.Clamp(Vector3.Dot(r, hinab), -1, 1)));
            // Drehung um den Knochen: der Anteil der Kugeldrehung, der den Knochen nicht bewegt. Positiv = nach aussen.
            var q = Quaternion.CreateFromRotationMatrix(kugel);
            var dreh = Rund(Grad(2 * MathF.Atan2(Vector3.Dot(new(q.X, q.Y, q.Z), achse), q.W)) * seite);
            glieder[i] = new(scharnier, quer, beugung, ab, dreh);
        }
        var hals = Vector3.Abs(GhoulDeathFall.AnglesOf(Quaternion.CreateFromRotationMatrix(f[1] * zumRumpf)));
        return (glieder, Math.Max(hals.X, Math.Max(hals.Y, hals.Z)));
    }

    private static Matrix4x4 Invers(Matrix4x4 m) => Matrix4x4.Invert(m, out var i) ? i : throw new InvalidOperationException();
    private static float Grad(float r) => r * 180f / MathF.PI;
    private static float Rund(float w) => w < -180 ? w + 360 : w > 180 ? w - 360 : w;
}

/// <summary>Das Schlimmste je Lauf, mit Teil und Tick.</summary>
sealed class Werte
{
    private readonly Dictionary<string, (float Wert, float Grenze, int Tick, string Teil)> _max = [];

    public float this[string name] => _max.TryGetValue(name, out var x) ? x.Wert : 0;

    public string B(string name) => $"{-this[name + "-"],4:0}..{this[name + "+"],3:0}";

    public void Nimm(string name, float wert, float grenze, int tick, string teil, int ab)
    {
        if (tick >= ab && (!_max.TryGetValue(name, out var x) || wert > x.Wert)) _max[name] = (wert, grenze, tick, teil);
    }

    public void Bereich(string name, float wert, float min, float max, int tick, string teil)
    {
        Nimm(name + "-", -wert, -min, tick, teil, 15);
        Nimm(name + "+", wert, max, tick, teil, 15);
    }

    public string Befund() => string.Join(" ", _max.Where(x => x.Value.Wert > x.Value.Grenze).Select(x => $"{x.Key}:{x.Value.Teil}@{x.Value.Tick}={x.Value.Wert:0}"));
}

static class Schnitt
{
    public static bool Dreiecke(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e, Vector3 f)
    {
        var (lo, hi) = (Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
        var (lo2, hi2) = (Vector3.Min(d, Vector3.Min(e, f)), Vector3.Max(d, Vector3.Max(e, f)));
        if (lo.X > hi2.X || lo2.X > hi.X || lo.Y > hi2.Y || lo2.Y > hi.Y || lo.Z > hi2.Z || lo2.Z > hi.Z) return false;
        return K(a, b, d, e, f) || K(b, c, d, e, f) || K(c, a, d, e, f) || K(d, e, a, b, c) || K(e, f, a, b, c) || K(f, d, a, b, c);
    }

    private static bool K(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
    {
        var (r, u, v) = (q - p, b - a, c - a);
        var h = Vector3.Cross(r, v);
        var det = Vector3.Dot(u, h);
        if (MathF.Abs(det) < 1e-10f) return false;
        var s = (p - a) / det;
        var x = Vector3.Dot(s, h);
        if (x < 0 || x > 1) return false;
        var n = Vector3.Cross(s, u);
        var y = Vector3.Dot(r, n);
        var t = Vector3.Dot(v, n);
        return y >= 0 && x + y <= 1 && t >= 0 && t <= 1;
    }
}
