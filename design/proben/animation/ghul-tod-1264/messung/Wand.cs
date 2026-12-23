using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

/// <summary>
/// Der Tod dicht am Stein (Runde 4): Wie tief stecken Teile in Wand, Ecke oder Saeule, Tick fuer Tick mit allen Ecken des Modells und dem
/// Raster des Spiels, einmal wie in Runde 3 und einmal mit GhoulDeathRoom. Die Messung benutzt GhoulDeathRoom nicht zum Pruefen.
/// </summary>
static class Wand
{
    public static readonly float[] Abstaende = [0, .1f, .25f, .5f, .75f, 1];
    public static readonly int[] Winkel = [0, 45, 90, 135, 180, 225, 270, 315];

    public sealed record Ergebnis(GhoulDeathStyle Stil, bool Stark, string Ort, float Abstand, int Winkel, string Start, float Lebend, float Vorher, float VorherEnde, string VorherTeil, float VorherRumpf, float Nachher, float NachherEnde, string NachherTeil, float NachherRumpf, float Schub, float SchubTempo);

    /// <summary>Halle mit Saeule in der Mitte; Ort des Ghuls je Fall: Abstand = Luft zwischen seinem Laufkoerper und dem Stein.</summary>
    public static (Level Level, Vector3 Ort, float Drehung) Platz(string ort, bool stark, float abstand, int winkel)
    {
        const int N = 11;
        var text = string.Join('\n', Enumerable.Range(0, N).Select(z => new string([.. Enumerable.Range(0, N).Select(x =>
            x == 0 || z == 0 || x == N - 1 || z == N - 1 ? '#' : (x, z) == (1, 1) ? 'P' : ort == "aussenecke" && x >= 5 && z >= 5 ? '#' : '.')])));
        var level = LevelParser.Parse(text);
        if (ort == "saeule") level = level.WithColumns([Column.AtCell(5, 5)]);
        if (ort == "treppe") level = level.WithStairs([new StairsBody(11, 11)]);
        var (rand, frei) = ((N - 1) * Level.CellSize, (BodySizes.Ghoul.Radius * (stark ? 1.3f : 1f)) + abstand);
        var stelle = ort switch
        {
            "wand" => new Vector3(9f, 0, rand - frei),
            "ecke" => new Vector3(rand - frei, 0, rand - frei),
            "aussenecke" => new Vector3(10f, 0, 10f) - (Vector3.Normalize(new(1, 0, 1)) * frei),
            "saeule" => new Vector3(11f, 0, 11f - Column.Radius - frei),
            "treppe" => new Vector3(11f, 0, 11f - StairsBody.Radius - frei),
            _ => throw new ArgumentException(ort),
        };
        // Winkel 0: Blick zum Stein; 90: Stein zur Rechten des Bildes (linke Seite des Ghuls hat x < 0).
        var hin = ort is "ecke" or "aussenecke" ? 45 : 0;
        return (level, stelle, (hin + winkel) * MathF.PI / 180f);
    }

    /// <summary>Wie tief ein Punkt im Stein steckt: Weg bis zur naechsten Zelle, die frei ist, oder bis zum Rand der Saeule.</summary>
    public static float Tiefe(Level level, Vector3 p)
    {
        foreach (var s in level.Columns)
            if (Vector2.Distance(new(p.X, p.Z), s.Centre) is var d && d < Column.Radius) return Column.Radius - d;
        foreach (var s in level.Stairs)
            if (Vector2.Distance(new(p.X, p.Z), s.Centre) is var d && d < StairsBody.Radius) return StairsBody.Radius - d;
        var (x, z) = Level.ToGrid(p.X, p.Z);
        if (!level[x, z].IsSolid) return 0;
        var tiefe = float.MaxValue;
        for (var a = x - 1; a <= x + 1; a++)
            for (var b = z - 1; b <= z + 1; b++)
                if (!level[a, b].IsSolid)
                    tiefe = MathF.Min(tiefe, Vector2.Distance(new(p.X, p.Z), new(Math.Clamp(p.X, a * Level.CellSize, (a + 1) * Level.CellSize), Math.Clamp(p.Z, b * Level.CellSize, (b + 1) * Level.CellSize))));
        return tiefe;
    }

    /// <summary>Tiefste Stelle je Tick (mm) mit Teil; zweiter Wert nur Rumpf, Kopf und Kiefer.</summary>
    public static (float Tief, int Teil, float Rumpf) Tief(Level level, Modell m, Matrix4x4[] f, Matrix4x4 ort)
    {
        var (tief, teil, rumpf) = (0f, 0, 0f);
        for (var i = 0; i < f.Length; i++)
        {
            var x = f[i] * ort;
            // An runden und vorspringenden Steinen auch die Mitten der Kanten: Dort sticht der Stein zwischen zwei Ecken hinein.
            var kanten = level.Columns.Count + level.Stairs.Count > 0 || level[5, 5].IsSolid;
            var d = m.Dreiecke[i];
            for (var k = 0; k < m.Ecken[i].Length + (kanten ? d.Length : 0); k++)
            {
                var n = k - m.Ecken[i].Length;
                var e = n < 0 ? m.Ecken[i][k] : (m.Ecken[i][d[n]] + m.Ecken[i][d[n % 3 == 2 ? n - 2 : n + 1]]) / 2f;
                var t = Tiefe(level, Vector3.Transform(e, x)) * 1000f;
                if (t > tief) (tief, teil) = (t, i);
                if (i < 3) rumpf = MathF.Max(rumpf, t);
            }
        }
        return (tief, teil, rumpf);
    }

    public static Ergebnis Miss(GhoulDeathTable tabelle, GhoulDeathStyle stil, bool stark, string ort, float abstand, int winkel, string start, Matrix4x4[] haltung, Modell m)
    {
        var (level, stelle, dreh) = Platz(ort, stark, abstand, winkel);
        return Fall(tabelle, stil, stark, level, Matrix4x4.CreateScale(stark ? 1.3f : 1f) * Matrix4x4.CreateRotationY(dreh) * Matrix4x4.CreateTranslation(stelle), haltung, m) with { Ort = ort, Abstand = abstand, Winkel = winkel, Start = start };
    }

    public static Ergebnis Fall(GhoulDeathTable tabelle, GhoulDeathStyle stil, bool stark, Level level, Matrix4x4 platz, Matrix4x4[] haltung, Modell m, Vector3? schritt = null)
    {
        var lebend = Tief(level, m, haltung, platz).Tief;
        var fall = new GhoulDeathPlay(tabelle, stil, stark, haltung);
        // Ohne echten Lauf: ein Schritt so gross, wie der Fall beginnt; dann gleitet nichts aus.
        var eins = new Matrix4x4[haltung.Length];
        fall.Step();
        fall.Frames(eins);
        var weg = new GhoulDeathWay(level, fall, platz, schritt ?? Vector3.TransformNormal(eins[0].Translation - haltung[0].Translation, platz));
        fall = new GhoulDeathPlay(tabelle, stil, stark, haltung);
        var f = new Matrix4x4[haltung.Length];
        var (vor, nach) = ((Max: 0f, Teil: "", Rumpf: 0f, Ende: 0f), (Max: 0f, Teil: "", Rumpf: 0f, Ende: 0f));
        for (var t = 1; t <= GhoulDeathTable.Samples; t++)
        {
            fall.Step();
            fall.Frames(f);
            vor = Dazu(vor, Tief(level, m, f, platz), t);
            nach = Dazu(nach, Tief(level, m, f, platz * Matrix4x4.CreateTranslation(weg.At(t))), t);
        }
        var tempo = Enumerable.Range(1, (int)GhoulDeathRoom.PushTicks).Max(t => (weg.At(t) - weg.At(t - 1)).Length()) * 1000f;
        return new(stil, stark, "", 0, 0, "", lebend, vor.Max, vor.Ende, vor.Teil, vor.Rumpf, nach.Max, nach.Ende, nach.Teil, nach.Rumpf, weg.At(99).Length() * 1000f, tempo);

        static (float, string, float, float) Dazu((float Max, string Teil, float Rumpf, float Ende) bisher, (float Tief, int Teil, float Rumpf) jetzt, int t) =>
            (MathF.Max(bisher.Max, jetzt.Tief), jetzt.Tief > bisher.Max ? $"{GhoulPose.Parts[jetzt.Teil].Name}@{t}" : bisher.Teil, MathF.Max(bisher.Rumpf, jetzt.Rumpf), jetzt.Tief);
    }

    /// <summary>
    /// Stufe von 0,25 m quer durch die Halle. unten: Der Ghul steht davor, Teile stecken in der Stufe (Tiefe unter ihrer Oberkante oder bis zu
    /// ihrem Rand, das Kleinere). oben: Er steht auf der Kante, Haende und Fuesse, die in Ruhe aufliegen sollten, liegen ueber dem tieferen Boden.
    /// </summary>
    public static int Stufe(GhoulDeathTable tabelle, Modell[] modelle, (string Name, Matrix4x4[][] JeModell)[] starts)
    {
        const float Hoch = .25f, Rand = 10f;
        Console.WriteLine("Stufe 0,25 m; Abstand = Luft zwischen Laufkoerper und Kante; unten = steckt in der Stufe (mm, im Fall / Ende), oben = Rumpf und Glieder ueber dem tieferen Boden (Anteil der Laeufe, in denen der Rumpf am Ende ganz ueber die Kante hinaus liegt)");
        foreach (var stil in Enum.GetValues<GhoulDeathStyle>())
            foreach (var stark in new[] { false, true })
                foreach (var abstand in new[] { 0f, .25f, .5f, 1f })
                {
                    var (fall, ende, laeufe, drueber) = (0f, 0f, 0, 0);
                    foreach (var w in Winkel)
                        foreach (var s in starts)
                        {
                            var (haltung, m) = (s.JeModell[stark ? 1 : 0], modelle[stark ? 1 : 0]);
                            var lauf = new GhoulDeathPlay(tabelle, stil, stark, haltung);
                            var f = new Matrix4x4[haltung.Length];
                            var platz = Matrix4x4.CreateScale(stark ? 1.3f : 1f) * Matrix4x4.CreateRotationY(w * MathF.PI / 180f) * Matrix4x4.CreateTranslation(0, 0, Rand - (BodySizes.Ghoul.Radius * (stark ? 1.3f : 1f)) - abstand);
                            for (var t = 1; t <= GhoulDeathTable.Samples; t++)
                            {
                                lauf.Step();
                                lauf.Frames(f);
                                var tief = f.SelectMany((x, i) => m.Ecken[i].Select(e => Vector3.Transform(e, x * platz))).Max(p => MathF.Min(Hoch - p.Y, p.Z - Rand)) * 1000f;
                                (fall, ende) = (MathF.Max(fall, tief), t == GhoulDeathTable.Samples ? MathF.Max(ende, tief) : ende);
                            }
                            laeufe++;
                            drueber += m.Ecken[0].Min(e => Vector3.Transform(e, f[0] * platz).Z) > Rand ? 1 : 0;
                        }
                    Console.WriteLine($"{stil,-5} {(stark ? "stark " : "normal")} {abstand:0.00} | unten {MathF.Max(0, fall),4:0} / {MathF.Max(0, ende),4:0} | oben {100f * drueber / laeufe,3:0} %");
                }
        return 0;
    }

    /// <summary>Alle Orte, Abstaende und Winkel; je Zeile das Schlimmste ueber die Starthaltungen.</summary>
    public static int Alles(GhoulDeathTable tabelle, Modell[] modelle, (string Name, Matrix4x4[][] JeModell)[] starts, string[] orte, bool lang)
    {
        // Mit den Mitten der Kanten dauert es dreimal so lange: dort nur jede zweite Starthaltung.
        if (orte.Any(o => o is not ("wand" or "ecke"))) starts = [.. starts.Where((_, i) => i % 2 == 1)];
        var faelle = (from stil in Enum.GetValues<GhoulDeathStyle>() from stark in new[] { false, true } from ort in orte from a in Abstaende from w in Winkel from s in starts select (stil, stark, ort, a, w, s)).ToArray();
        var alle = faelle.AsParallel().AsOrdered().WithDegreeOfParallelism(5)
            .Select(x => Miss(tabelle, x.stil, x.stark, x.ort, x.a, x.w, x.s.Name, x.s.JeModell[x.stark ? 1 : 0], modelle[x.stark ? 1 : 0])).ToArray();
        Console.WriteLine($"{alle.Length} Laeufe; mm im Stein. lebend = Haltung im Augenblick des Todes; vorher = Runde 3, nachher = mit GhoulDeathRoom; Fall = groesster Wert in Tick 1 bis {GhoulDeathTable.Samples}, Ende = in Ruhe; Kopf = nur Rumpf, Kopf, Kiefer");
        Console.WriteLine("fassung modell ort abstand | lebend | vorher Fall Ende Kopf | nachher Fall Ende Kopf | Schub Mittel max, je Tick max | Teil nachher");
        foreach (var g in alle.GroupBy(e => (e.Stil, e.Stark, e.Ort, e.Abstand)))
            Zeile($"{g.Key.Stil,-5} {(g.Key.Stark ? "stark " : "normal")} {g.Key.Ort,-10} {g.Key.Abstand:0.00}", g);
        Console.WriteLine("\nnach Blickrichtung (0 = Kopf zum Stein, 180 = Fuesse zum Stein), Abstand 0 bis 0,25 m, Ort wand");
        foreach (var g in alle.Where(e => e.Ort == "wand" && e.Abstand <= .25f).GroupBy(e => (e.Stil, e.Stark, e.Winkel)))
            Zeile($"{g.Key.Stil,-5} {(g.Key.Stark ? "stark " : "normal")} Winkel {g.Key.Winkel,3}   ", g);
        Console.WriteLine("\nWahl nach Platz (Seeds 0 bis 29, je erster Zug): mittlerer Schub in mm frei gezogen | nach Platz gezogen, Abstand 0 bis 0,25 m");
        foreach (var ort in orte)
            foreach (var stark in new[] { false, true })
            {
                var nah = alle.Where(e => e.Ort == ort && e.Stark == stark && e.Abstand <= .25f).ToArray();
                var schub = nah.GroupBy(e => (e.Abstand, e.Winkel, e.Stil)).ToDictionary(g => g.Key, g => g.Average(e => e.Schub));
                var gezogen = (from a in Abstaende where a <= .25f from w in Winkel from seed in Enumerable.Range(0, 30) select (a, w, seed)).Average(x =>
                {
                    var (level, stelle, dreh) = Platz(ort, stark, x.a, x.w);
                    return schub[(x.a, x.w, new GhoulDeathChoice(x.seed).Next(tabelle, stark, level, Matrix4x4.CreateScale(stark ? 1.3f : 1f) * Matrix4x4.CreateRotationY(dreh) * Matrix4x4.CreateTranslation(stelle)))];
                });
                Console.WriteLine($"{ort,-10} {(stark ? "stark " : "normal")} | {nah.Average(e => e.Schub),4:0} | {gezogen,4:0}");
            }
        List<double> Zeiten = [];
        foreach (var x in faelle.Where((_, i) => i % 7 == 0))
        {
            var (level, stelle, dreh) = Platz(x.ort, x.stark, x.a, x.w);
            var fall = new GhoulDeathPlay(tabelle, x.stil, x.stark, x.s.JeModell[x.stark ? 1 : 0]);
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            _ = new GhoulDeathWay(level, fall, Matrix4x4.CreateRotationY(dreh) * Matrix4x4.CreateTranslation(stelle), default);
            Zeiten.Add(uhr.Elapsed.TotalMilliseconds);
        }
        Zeiten.Sort();
        Console.WriteLine($"Rechenzeit von GhoulDeathWay je Tod (einzeln): Mitte {Zeiten[Zeiten.Count / 2]:0.00} ms, 99 % bis {Zeiten[(int)(Zeiten.Count * .99)]:0.00} ms");
        if (lang)
            foreach (var e in alle.OrderByDescending(e => e.Nachher).Take(12)) Console.WriteLine(e);
        return 0;

        static void Zeile(string titel, IEnumerable<Ergebnis> g)
        {
            var schlimm = g.MaxBy(e => e.Nachher)!;
            Console.WriteLine($"{titel} | {g.Max(e => e.Lebend),4:0} | {g.Max(e => e.Vorher),4:0} {g.Max(e => e.VorherEnde),4:0} {g.Max(e => e.VorherRumpf),4:0} | {g.Max(e => e.Nachher),4:0} {g.Max(e => e.NachherEnde),4:0} {g.Max(e => e.NachherRumpf),4:0} | {g.Average(e => e.Schub),4:0} {g.Max(e => e.Schub),4:0} {g.Max(e => e.SchubTempo),3:0} | {(schlimm.Nachher > 0 ? $"{schlimm.NachherTeil} {schlimm.Start} {schlimm.Winkel}" : "-")}");
        }
    }
}
