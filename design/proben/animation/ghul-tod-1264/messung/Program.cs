// Misst die Todesfassungen des Ghuls (#1264) je Tick und malt auf Wunsch eine Vorschau.
//   dotnet run -c Release --project design/proben/animation/ghul-tod-1264/messung -- [Optionen]
//   ohne Option          misst den Loeser: alle Fassungen, beide Ghule, 8 Starthaltungen; Rueckgabewert = Zahl der Laeufe mit Befund
//   --nur A|B|Astra      nur eine Fassung;  --start <Namen mit Komma>  nur diese Haltungen (auch Schluessel k0..k44)
//   --astra              dazu Astras Bildfolge aus Runde 1;  --gegenprobe  dazu sechs verdorbene Bildfolgen, alle muessen Befund haben
//   --tabelle <Datei>    rechnet die Tabelle vor (mit --roh <Datei>: Bildfolgen behalten und wiederverwenden;
//                        dazu --nur A|B|Astra: nur diese Fassung neu rechnen)
//   --abspielen <Datei>  misst die Tabelle statt des Loesers;  dazu --abweichung  Abstand der Tabelle zum Loeser
//   --dazwischen         statt der 8 Starthaltungen 44, die zwischen den Schluesseln der Tabelle liegen
//   --daneben            54 weitere Zwischenhaltungen (Runde 4): Gegenprobe zu --dazwischen, an ihnen wurde nichts eingestellt
//   --echt <von..bis>    echte Laeufe mit dem Kampf-Bot (Seeds): wo Ghule wirklich sterben und wie tief sie dabei im Stein liegen
//   --stufe              Tod vor und auf einer Stufe von 0,25 m
//   --wand <Orte>        Tod dicht am Stein (nur mit --abspielen): wand,ecke,aussenecke,saeule;  --lang  dazu die schlimmsten Laeufe
//   --auswahl            prueft, wie oft welcher Tod kommt
//   --csv <Datei>        Werte je Tick;  --blatt <Ordner> [--nur-blatt]  Vorschaubilder
// Aufruf aus dem Repository-Wurzelverzeichnis. Laengen in den Massen des Modells (starker Ghul im Spiel mal 1,3).
using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Presentation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string? Wert(string name) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
var (zeiten, bildZeiten) = (new List<double>(), new List<double>());
StreamWriter? csv = null;
var modelle = new[] { Modell.Lade("assets/models/ghoul.glb"), Modell.Lade("assets/models/ghoul_strong.glb") };
var faelle = new List<(string Name, GhoulMotion Motion)>
{
    ("ruhe", new(0, 0, 0, 0)), ("kriechen-0", new(0, 0, 0, 1)), ("kriechen-1", new(0, 0, MathF.PI / 2, 1)),
    ("kriechen-2", new(0, 0, MathF.PI, 1)), ("kriechen-3", new(0, 0, 3 * MathF.PI / 2, 1)),
    ("ausholen-halb", new(.5f, 0, 0, 0)), ("ausholen", new(1, 0, 0, 0)), ("schlag", new(0, 1, 0, 0)),
};
faelle.AddRange(Schluessel().Select((m, i) => ($"k{i}", m)).Where(f => (Wert("--start") ?? "").Split(',').Contains(f.Item1)));
if (args.Contains("--daneben")) faelle = [.. Daneben().Select((m, i) => ($"daneben-{i}", m))];
if (args.Contains("--dazwischen")) faelle = [.. Dazwischen().Select((m, i) => ($"zwischen-{i}", m))];
if (Wert("--start") is { } nurStart) faelle.RemoveAll(f => !nurStart.Split(',').Contains(f.Name));

// Tabellen: --tabelle <Datei> rechnet sie mit dem Loeser vor (mit --roh <Datei> bleiben die Bildfolgen liegen, ein zweiter Lauf
// rechnet dann nicht neu), --abspielen <Datei> misst die Tabelle statt des Loesers. Schluessel mit Befund bleiben draussen.
if (Wert("--tabelle") is { } neu)
{
    var schluessel = Schluessel();
    var saetze = (from stil in Enum.GetValues<GhoulDeathStyle>() from stark in new[] { false, true } select (stil, stark)).ToArray();
    var vorher = Wert("--roh") is { } roh && File.Exists(roh) ? LiesRoh(roh) : null;
    var folgen = (from satz in saetze from x in schluessel select (satz, x)).Select((y, i) => (y.satz, y.x, i)).ToArray()
        .AsParallel().AsOrdered().WithDegreeOfParallelism(9).Select(y => vorher is not null && Wert("--nur") != y.satz.stil.ToString()
            ? vorher[y.i] : Geloest(y.satz.stil, y.satz.stark, y.x, modelle[y.satz.stark ? 1 : 0])).ToArray();
    if (Wert("--roh") is { } ziel) SchreibRoh(ziel, folgen);
    var tafel = new GhoulDeathTable();
    for (var k = 0; k < saetze.Length; k++)
    {
        var (stil, stark) = saetze[k];
        var gut = folgen.Skip(k * schluessel.Length).Take(schluessel.Length)
            .Where((b, i) => !Miss($"{stil} {(stark ? "stark " : "normal")} Schluessel {i,-2}", b, modelle[stark ? 1 : 0], "", "", "", Davor(schluessel[i], stark, modelle[stark ? 1 : 0]))).ToArray();
        Console.WriteLine($"== {stil} {(stark ? "stark" : "normal")}: {gut.Length} von {schluessel.Length} Schluesseln ohne Befund");
        tafel.Add(stil, stark, gut.Select(b => (Func<int, Matrix4x4[]>)(t => b[t])));
    }
    using (var datei = File.Create(neu)) tafel.Write(datei);
    Console.WriteLine($"{neu}: {new FileInfo(neu).Length / 1000f:0} kB");
    return 0;
}

var tabelle = Wert("--abspielen") is { } alt ? GhoulDeathTable.Read(new MemoryStream(File.ReadAllBytes(alt))) : null;
if (args.Contains("--auswahl")) return Auswahl();
if (Wert("--echt") is { } seeds)
{
    var grenzen = seeds.Split("..").Select(int.Parse).ToArray();
    return Echt.Bericht(tabelle!, modelle, Haltung, grenzen[0], grenzen[^1]);
}
if (args.Contains("--stufe")) return Wand.Stufe(tabelle!, modelle, [.. faelle.Select(f => (f.Name, modelle.Select(m => Haltung(f.Motion, m)).ToArray()))]);
if (Wert("--wand") is { } orte) return Wand.Alles(tabelle!, modelle, [.. faelle.Select(f => (f.Name, modelle.Select(m => Haltung(f.Motion, m)).ToArray()))], orte.Split(','), args.Contains("--lang"));
if (args.Contains("--abweichung")) return Abweichung();

csv = Wert("--csv") is { } c ? new StreamWriter(c) : null;
csv?.WriteLine("fassung,modell,start,tick,tiefster_mm," + string.Join(",", new[] { "arm_nx", "arm_px", "bein_nx", "bein_px" }.SelectMany(x => new[] { "scharnier", "beugung", "spreizung", "drehung" }.Select(y => $"{x}_{y}"))) + ",hals,rutsch_arm_nx,rutsch_arm_px,rutsch_bein_nx,rutsch_bein_px,schritt_mm,durchdringung");

Console.WriteLine("fassung modell start | Boden-mm | Ellbogen Knie | Schulter Beugung Spreizung Drehung | Huefte Beugung Spreizung Drehung | Hals | Rutsch-Summe Hand/Fuss | Stopp Schritt max Ruck | Spalt | Schwebt Fuss Ruhe ab | Weg vor ab Tick 45 | Durchdringung Start/max/Ende | Befund");
var schlecht = 0;
var stile = Enum.GetValues<GhoulDeathStyle>().Where(x => Wert("--nur") is not { } n || n == x.ToString()).ToArray();
var alle = (from stil in args.Contains("--nur-blatt") ? [] : stile from starkIdx in new[] { 0, 1 } from fall in faelle select (stil, starkIdx, fall.Name, fall.Motion)).ToArray();
var laeufe = alle.AsParallel().AsOrdered().WithDegreeOfParallelism(6).Select(x => Lauf(x.stil, x.starkIdx == 1, x.Motion, modelle[x.starkIdx])).ToArray();
foreach (var ((stil, starkIdx, name, motion), bilder) in alle.Zip(laeufe))
        {
            schlecht += Miss($"{stil} {(starkIdx == 1 ? "stark " : "normal")} {name,-13}", bilder, modelle[starkIdx], stil.ToString(), starkIdx == 1 ? "stark" : "normal", name, Davor(motion, starkIdx == 1, modelle[starkIdx])) ? 1 : 0;
        }

if (args.Contains("--astra"))
{
    // Astras Bildfolge auf demselben Modell; danach steht sie still.
    var folge = Enumerable.Range(0, GhoulDeathFall.RestTicks + 1).Select(t => { var f = new Matrix4x4[GhoulPose.Parts.Count]; GhoulDeathAstra.Frames(t, f); return f; }).ToList();
    Miss($"Astra Runde 1 {"ruhe",-12}", folge, modelle[0], "Astra-Runde-1", "normal", "ruhe");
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
    Probe("Koerper 10 cm hoeher", (f, t) => { for (var i = 0; i < f.Length; i++) f[i].M42 += t > 30 ? .1f : 0; });
    Probe("alles gleitet 3 mm je Tick", (f, t) => { for (var i = 0; i < f.Length; i++) f[i].M43 += .003f * t; });
    Probe("Knie 60 Grad ueberstreckt", (f, t) => { if (t > 40) f[8] = Rig.Lift(150) * Matrix4x4.CreateTranslation(m.Pivots[8] - m.Pivots[7]) * f[7]; });
    Probe("Ellbogen seitlich verdreht", (f, t) => { if (t > 40) f[4] = Matrix4x4.CreateRotationZ(.7f) * f[4]; });
    Probe("Sprung um 10 cm in Tick 20", (f, t) => { for (var i = 0; i < f.Length; i++) f[i].M41 += t >= 20 ? .1f : 0; });
    // Mitte des Unterarms in die Mitte des Rumpfs, damit er sicher durch dessen Haut sticht.
    Vector3 Mitte(Matrix4x4[] f, int i) => Vector3.Transform(m.Ecken[i].Aggregate(Vector3.Add) / m.Ecken[i].Length, f[i]);
    Probe("Unterarm im Rumpf", (f, t) => { if (t > 40) f[4].Translation += Mitte(f, 0) - Mitte(f, 4); });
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
    Console.WriteLine($"\nRechenzeit je Tod (einmal beim Sterben): im Mittel {zeiten.Average() * 1000:0.00} ms, hoechstens {zeiten.Max() * 1000:0.00} ms");
if (bildZeiten.Count > 0)
    Console.WriteLine($"Rechenzeit je Bild beim Abspielen: im Mittel {bildZeiten.Average() * 1000:0.000} ms");

return schlecht;

List<Matrix4x4[]> Lauf(GhoulDeathStyle stil, bool stark, GhoulMotion motion, Modell m) =>
    tabelle is null ? Geloest(stil, stark, motion, m) : Abgespielt(stil, stark, motion, m);

List<Matrix4x4[]> Geloest(GhoulDeathStyle stil, bool stark, GhoulMotion motion, Modell m)
{
    var start = Haltung(motion, m);
    var uhr = System.Diagnostics.Stopwatch.StartNew();
    var fall = new GhoulDeathFall(GhoulDeathPlan.Of(stil), stark, start, stark ? 1.3f : 1f, Tempo(motion, stark));
    lock (zeiten) zeiten.Add(uhr.Elapsed.TotalSeconds);
    return Bilder(start, f => { fall.Step(); fall.Frames(f); });
}

List<Matrix4x4[]> Abgespielt(GhoulDeathStyle stil, bool stark, GhoulMotion motion, Modell m)
{
    var start = Haltung(motion, m);
    var uhr = System.Diagnostics.Stopwatch.StartNew();
    var fall = new GhoulDeathPlay(tabelle!, stil, stark, start);
    lock (zeiten) zeiten.Add(uhr.Elapsed.TotalSeconds);
    uhr.Restart();
    var bilder = Bilder(start, f => { fall.Step(); fall.Frames(f); });
    lock (zeiten) bildZeiten.Add(uhr.Elapsed.TotalSeconds / (bilder.Count - 1));
    return bilder;
}

static List<Matrix4x4[]> Bilder(Matrix4x4[] start, Action<Matrix4x4[]> weiter)
{
    var bilder = new List<Matrix4x4[]> { start };
    for (var t = 0; t < GhoulDeathFall.RestTicks + 6; t++)
    {
        var f = new Matrix4x4[start.Length];
        weiter(f);
        bilder.Add(f);
    }
    return bilder;
}

static void SchreibRoh(string pfad, List<Matrix4x4[]>[] folgen)
{
    using var w = new BinaryWriter(File.Create(pfad));
    w.Write(folgen.Length);
    foreach (var f in folgen)
    {
        w.Write(f.Count);
        foreach (var m in f.SelectMany(x => x)) w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes([m]));
    }
}

static List<Matrix4x4[]>[] LiesRoh(string pfad)
{
    using var r = new BinaryReader(File.OpenRead(pfad));
    return [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => Enumerable.Range(0, r.ReadInt32()).Select(_ =>
        System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Matrix4x4>(r.ReadBytes(11 * 64)).ToArray()).ToList())];
}

// Die Starthaltungen der Tabelle: Kriechen voll und halb, Ruhe, Ausholen und Schlag in Stufen.
static GhoulMotion[] Schluessel() =>
[
    .. Enumerable.Range(0, 24).Select(i => new GhoulMotion(0, 0, i * MathF.Tau / 24, 1)),
    .. Enumerable.Range(0, 12).Select(i => new GhoulMotion(0, 0, (i + .5f) * MathF.Tau / 12, .5f)),
    new(0, 0, 0, 0),
    .. new[] { .2f, .4f, .6f, .8f, 1f }.Select(x => new GhoulMotion(x, 0, 0, 0)),
    .. new[] { 1f, .7f, .4f }.Select(x => new GhoulMotion(0, x, 0, 0)),
];

// Haltungen, die zwischen den Schluesseln liegen; sie kommen in der Tabelle nicht vor.
static GhoulMotion[] Dazwischen() =>
[
    .. Enumerable.Range(0, 24).Select(i => new GhoulMotion(0, 0, (i + .5f) * MathF.Tau / 24, 1)),
    .. Enumerable.Range(0, 12).Select(i => new GhoulMotion(0, 0, (i + .25f) * MathF.Tau / 12, .75f)),
    .. new[] { .1f, .3f, .5f, .7f, .9f }.Select(x => new GhoulMotion(x, 0, 0, 0)),
    .. new[] { .85f, .55f, .2f }.Select(x => new GhoulMotion(0, x, 0, 0)),
];

// Weitere Haltungen zwischen den Schluesseln, mit anderen Phasen und Gewichten des Kriechens.
static GhoulMotion[] Daneben() =>
[
    .. Enumerable.Range(0, 24).Select(i => new GhoulMotion(0, 0, (i + .25f) * MathF.Tau / 24, 1)),
    .. Enumerable.Range(0, 12).Select(i => new GhoulMotion(0, 0, (i + .6f) * MathF.Tau / 12, .85f)),
    .. Enumerable.Range(0, 12).Select(i => new GhoulMotion(0, 0, (i + .4f) * MathF.Tau / 12, .3f)),
    .. new[] { .15f, .45f, .75f }.Select(x => new GhoulMotion(x, 0, 0, 0)),
    .. new[] { .95f, .6f, .1f }.Select(x => new GhoulMotion(0, x, 0, 0)),
];

// Wie weit die Tabelle vom Loeser weg ist, wenn die Haltung zwischen den Schluesseln liegt (groesster und mittlerer Abstand der Ecken).
int Abweichung()
{
    Console.WriteLine("fassung modell haltung | Abstand der Ecken zum Loeser in mm: Mittel, groesster in Tick 1-12, groesster danach");
    GhoulMotion[] haltungen = [new(0, 0, 0, 0), new(0, 0, MathF.Tau / 4, 1), new(0, 0, MathF.Tau * 5.5f / 24, 1), new(0, 0, MathF.Tau * 17.4f / 24, 1), new(0, 0, 2f, .75f), new(.5f, 0, 0, 0), new(.9f, 0, 0, 0), new(0, .85f, 0, 0)];
    foreach (var x in from stil in Enum.GetValues<GhoulDeathStyle>() from stark in new[] { false, true } select (stil, stark))
    {
        var m = modelle[x.stark ? 1 : 0];
        foreach (var zeile in haltungen.AsParallel().AsOrdered().WithDegreeOfParallelism(6).Select(h =>
        {
            var (a, b) = (Geloest(x.stil, x.stark, h, m), Abgespielt(x.stil, x.stark, h, m));
            var je = a.Zip(b).Select(z => Enumerable.Range(0, z.First.Length).SelectMany(i => m.Ecken[i].Select(p => Vector3.Distance(Vector3.Transform(p, z.First[i]), Vector3.Transform(p, z.Second[i])) * 1000f)).ToArray()).ToArray();
            return $"{x.stil,-5} {(x.stark ? "stark " : "normal")} ausholen {h.WindUp:0.0} schlag {h.Lunge:0.00} phase {h.CrawlPhase * 180 / MathF.PI,3:0} kriechen {h.Crawl:0.00} | {je.SelectMany(q => q).Average(),4:0} {je[1..13].Max(q => q.Max()),4:0} {je[13..].Max(q => q.Max()),4:0}";
        }))
            Console.WriteLine(zeile);
    }
    return 0;
}

// Zieht viele Tode: nie dreimal derselbe, alle gleich oft, gleicher Seed gleiche Folge.
int Auswahl()
{
    var (falsch, zahl) = (0, new int[3]);
    for (var seed = 0; seed < 2000; seed++)
    {
        var (a, b) = (new GhoulDeathChoice(seed), new GhoulDeathChoice(seed));
        var folge = Enumerable.Range(0, 60).Select(_ => a.Next()).ToArray();
        falsch += folge.SequenceEqual(Enumerable.Range(0, 60).Select(_ => b.Next())) ? 0 : 1;
        falsch += Enumerable.Range(2, 58).Count(i => folge[i] == folge[i - 1] && folge[i] == folge[i - 2]);
        foreach (var stil in folge) zahl[(int)stil]++;
        if (seed < 3) Console.WriteLine($"Seed {seed}: {string.Join(" ", folge.Take(20))}");
    }
    Console.WriteLine($"120000 Tode: A {zahl[0] / 1200f:0.0} %, B {zahl[1] / 1200f:0.0} %, Astra {zahl[2] / 1200f:0.0} %; Verstoesse (dreimal derselbe oder andere Folge bei gleichem Seed): {falsch}");
    var frei = new Random(1);
    var ohne = Enumerable.Range(0, 120000).Select(_ => frei.Next(3)).ToArray();
    Console.WriteLine($"Gegenprobe ohne die Regel: {Enumerable.Range(2, 119998).Count(i => ohne[i] == ohne[i - 1] && ohne[i] == ohne[i - 2])} mal dreimal derselbe");
    return falsch;
}

// Wie weit der kriechende Ghul je Tick vorankommt (5 m/s aus balance.json, in den Massen des Modells). Beim Anlaufen und Auslaufen
// des Kriechens (Gewicht unter 1) springt das Tempo im Spiel; der Schluessel nimmt den Anteil.
static float Tempo(GhoulMotion motion, bool stark) => 5f / 60f / (stark ? 1.3f : 1f) * motion.Crawl;

// Der lebende Ghul einen Tick vor dem Tod: Kriechtakt und Ort einen Tick zurueck.
static Matrix4x4[] Davor(GhoulMotion motion, bool stark, Modell m)
{
    var tempo = Tempo(motion, stark);
    var phase = motion.CrawlPhase - (motion.Crawl > 0 ? GhoulGait.Advance(0, 1, 5f, 1f / 60f).Phase : 0f);
    return [.. Haltung(motion with { CrawlPhase = phase }, m).Select(f => f * Matrix4x4.CreateTranslation(0, 0, -tempo))];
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

bool Miss(string titel, List<Matrix4x4[]> bilder, Modell m, string fassung, string modell, string start, Matrix4x4[]? davor = null)
{
    davor ??= bilder[0];
    var punkte = bilder.Select(f => f.Select((x, i) => m.Ecken[i].Select(p => Vector3.Transform(p, x)).ToArray()).ToArray()).ToList();
    var w = new Werte();
    int startDurch = 0, maxDurch = 0, durch = 0, ruheAb = 0;
    float maxSchritt = 0;
    // Der lebende Ghul war schon in Bewegung: Von diesem Schritt aus zaehlen Ruck und Anfang (steht er, ist er 0).
    var letzterSchritt = Enumerable.Range(0, davor.Length).Max(i => m.Ecken[i].Max(p => Vector3.Distance(Vector3.Transform(p, bilder[0][i]), Vector3.Transform(p, davor[i])))) * 1000f;
    var tempo = bilder[0][0].Translation - davor[0].Translation;
    var stopp = ((bilder[1][0].Translation - bilder[0][0].Translation - tempo) with { Y = 0 }).Length() * 1000f;
    w.Nimm("anfang", stopp, 15, 1, "torso", 0);
    Vector3 Rumpf(int t) => Vector3.Transform((m.Pivots[1] - m.Pivots[0]) / 2f, bilder[t][0]);
    var (weg, wegAb45) = ((Rumpf(bilder.Count - 1) - Rumpf(0)).Z * 1000f, ((Rumpf(bilder.Count - 1) - Rumpf(45)) with { Y = 0 }).Length() * 1000f);
    var summe = new float[4];
    var (wo, woMax) = ("", "");
    for (var t = 0; t < bilder.Count; t++)
    {
        var (f, p) = (bilder[t], punkte[t]);
        var g = Gelenke.Miss(f, m);
        for (var i = 0; i < f.Length; i++) w.Nimm("tief", -p[i].Min(v => v.Y) * 1000f, 5, t, GhoulPose.Parts[i].Name, 15);
        if (t % 4 == 0 || t == bilder.Count - 1) (durch, wo) = Durchdringung(p, m);
        if (t == 0) startDurch = durch;
        if (durch > maxDurch) (maxDurch, woMax) = (durch, $" ({wo}@{t})");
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
    var fuss = 0f;
    // Wer tot liegt, haelt nichts mehr in der Luft: Kopf, Rumpf, Haende und Fuesse liegen am Ende auf dem Boden oder auf einem anderen Teil
    // (Hand und Fuss: ihr fernes Drittel, also Finger und Fussspitze; eine aufliegende Ferse zaehlt nicht).
    foreach (var i in new[] { 0, 1, 4, 6, 8, 10 })
    {
        var ecken = Enumerable.Range(0, m.Ecken[i].Length);
        if (i > 1) ecken = ecken.OrderByDescending(k => m.Ecken[i][k].Length()).Take(m.Ecken[i].Length / 3);
        var luft = ecken.Min(k => Luft(punkte[^1], m, i, punkte[^1][i][k])) * 1000f;
        w.Nimm("schwebt", luft, 20, bilder.Count - 1, GhoulPose.Parts[i].Name, 0);
        if (i > 6) fuss = MathF.Max(fuss, luft);
    }
    var befund = w.Befund() + (durch > startDurch + 12 ? $" DURCHDRINGUNG({wo})" : "");
    Console.WriteLine($"{titel} | {w["tief"],4:0.0} | {w.B("ellbogen")} {w.B("knie")} | {w.B("schulter")} {w.B("armab")} {w.B("armdreh")} | {w.B("huefte")} {w.B("beinab")} {w.B("beindreh")} | {w["hals"],2:0} | {Math.Max(summe[0], summe[1]),3:0}/{Math.Max(summe[2], summe[3]),3:0} | {stopp,3:0} {maxSchritt,3:0} {w["ruck"],3:0} | {w["spalt"],3:0.0} | {w["schwebt"],3:0} {fuss,3:0} {ruheAb,2} | {weg,4:0} {wegAb45,3:0} | {startDurch}/{maxDurch}/{durch}{woMax} | {(befund == "" ? "ok" : befund)}");
    return befund != "";
}

// Wie weit es von einem Punkt des Teils nach unten bis zum Boden oder zur naechsten Flaeche eines anderen Teils ist (der Kiefer gehoert zum Kopf).
float Luft(Vector3[][] p, Modell m, int teil, Vector3 von)
{
    var hoch = 0f;
    for (var a = 0; a < p.Length; a++)
    {
        if (a == teil || (teil, a) is (1, 2)) continue;
        for (var i = 0; i < m.Dreiecke[a].Length; i += 3)
        {
            var (u, v, w) = (p[a][m.Dreiecke[a][i]], p[a][m.Dreiecke[a][i + 1]], p[a][m.Dreiecke[a][i + 2]]);
            var flaeche = ((v.X - u.X) * (w.Z - u.Z)) - ((w.X - u.X) * (v.Z - u.Z));
            if (MathF.Abs(flaeche) < 1e-9f) continue;
            var s = (((von.X - u.X) * (w.Z - u.Z)) - ((w.X - u.X) * (von.Z - u.Z))) / flaeche;
            var t = (((v.X - u.X) * (von.Z - u.Z)) - ((von.X - u.X) * (v.Z - u.Z))) / flaeche;
            var y = u.Y + (s * (v.Y - u.Y)) + (t * (w.Y - u.Y));
            if (s >= 0 && t >= 0 && s + t <= 1 && y <= von.Y + .003f) hoch = MathF.Max(hoch, y);
        }
    }
    return von.Y - hoch;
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
