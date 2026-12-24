using System.Numerics;
using System.Text;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace Lab;

// Zahlen zur Probe #982, Runde 2: heute, Runde 1, Runde 2, Tick für Tick aus dem echten Ablauf.
internal static class Measures
{
    private static readonly Version[] Versions = [Version.Heute, Version.Runde1, Version.Runde2];
    private static readonly string[] Scenes = ["p-hammer", "p-hammer-stuck", "p-swing", "p-throw"];
    private static readonly (string Name, string Scene)[] Attacks = [("Hammer", "hammer"), ("Schwung", "swing"), ("Wurf", "throw")];

    private static int At(string part) => GormPose.IndexOf(part);

    private static string Label(Version v) => v switch { Version.Heute => "heute   ", Version.Runde1 => "Runde 1 ", _ => "Runde 2 " };

    public static void Write(string path)
    {
        var text = new StringBuilder();
        text.AppendLine("Messung zur Probe #982, Runde 2. Tick für Tick im echten Ablauf (GameWorld), 60 Ticks = 1 s, Längen in Metern.");
        text.AppendLine("Gemessen mit einem Nachbau der Darstellung ohne Fenster (mess/), gleiche Haltungen und Kettenlage wie ModelGormView.");
        text.AppendLine("Sprung = größte Bewegung eines Drehpunkts, der Faust, des Keulenkopfs oder der Maske je Tick (wie Runde 1).");
        text.AppendLine("Eindringen = größte Tiefe von Keule, Unterarmen oder Kettengliedern in Rumpf, Kopf oder Beinen (nur über 2 cm).");
        text.AppendLine("Trefferkopf = Ticks in Slamming/Stuck, in denen die Maske im Kopfzylinder von Core liegt.");
        text.AppendLine("Maske verdeckt = größter Anteil der Maske, den der Keulenarm während des Ausholens aus 4 m verdeckt.");
        foreach (var suffix in new[] { "p-", "p2-" })
        {
            foreach (var scene in Scenes)
            {
                var name = suffix + scene[2..];
                text.AppendLine();
                var runs = Versions.Select(v => Program.Run(name, v)).ToArray();
                text.AppendLine($"== {name} == {Phases(runs[2])}");
                for (var i = 0; i < Versions.Length; i++)
                {
                    text.AppendLine($"{Label(Versions[i])}: {Summary(runs[i])}");
                }
            }
        }

        foreach (var phase in new[] { "p-", "p2-" })
        {
            text.AppendLine();
            text.AppendLine(phase == "p-" ? "== Deutbarkeit Phase 1 ==" : "== Deutbarkeit Phase 2 ==");
            Distinct(text, phase);
        }

        File.WriteAllText(path, text.ToString());
        Console.Write(text.ToString());
    }

    public static void Trace(string scene, Version version, int from, int to, int step)
    {
        var run = Program.Run(scene, version);
        var start = Program.Start(run);
        var club = Program.MeshOf(GormPose.Club);
        for (var t = from; t <= to && start + t < run.Count; t += step)
        {
            var f = run[start + t];
            var low = club.Min(v => Vector3.Transform(v, f.Parts[At(GormPose.Club)]).Y);
            var jump = 0f;
            var who = -1;
            if (start + t > 0)
            {
                var a = Points(run[start + t - 1]);
                var b = Points(f);
                for (var j = 0; j < a.Count; j++)
                {
                    if (Vector3.Distance(a[j], b[j]) > jump)
                    {
                        (jump, who) = (Vector3.Distance(a[j], b[j]), j);
                    }
                }
            }

            var mask = Program.Mask(f);
            Console.WriteLine($"{t,4} {f.State,-10} {f.Since,3} Keule {low,5:0.00}  Sprung {jump:0.00}({(who < GormPose.BodyPartCount && who >= 0 ? GormPose.Parts[who].Name : who.ToString())})  Maske {mask.X,5:0.00} {mask.Y,4:0.00} {mask.Z,4:0.00}  verdeckt {MaskCovered(f):0.00}");
        }
    }

    public static void Curve(string prefix)
    {
        foreach (var view in new[] { new Program.ShapeView("4 m", Program.Front4), new Program.ShapeView("9 m", Program.Front9) })
        {
            foreach (var chain in new[] { true, false })
            {
                Console.WriteLine($"-- {view.Name} {(chain ? "Kette" : "Körper")}: je Tick H-S H-W S-W (R1 / R2)");
                var shapes = new[] { Version.Runde1, Version.Runde2 }
                    .Select(v => Attacks.Select(a => WindUp(Program.Run(prefix + a.Scene, v)).Select(f => Shape(f, view, chain)).ToList()).ToList()).ToArray();
                for (var t = 0; t < shapes[0].Min(s => s.Count); t++)
                {
                    var line = $"{t,3}";
                    foreach (var s in shapes)
                    {
                        line += $"   {Difference(s[0][t], s[1][t]):0.00} {Difference(s[0][t], s[2][t]):0.00} {Difference(s[1][t], s[2][t]):0.00}";
                    }

                    Console.WriteLine(line);
                }
            }
        }
    }

    private static List<Frame> WindUp(List<Frame> run)
    {
        var start = Program.Start(run);
        return [.. run.Skip(start).TakeWhile(f => f.State == GormState.WindingUp)];
    }

    private static string Phases(List<Frame> run)
    {
        var start = Program.Start(run);
        var parts = new List<string>();
        var from = start;
        for (var i = start + 1; i <= run.Count; i++)
        {
            if (i == run.Count || run[i].State != run[from].State)
            {
                if (run[from].State != GormState.Walking)
                {
                    parts.Add($"{run[from].State} {from - start}-{i - 1 - start}");
                }

                if (i == run.Count || run[i].State == GormState.Walking)
                {
                    break;
                }

                from = i;
            }
        }

        return "(Ticks ab Beginn des Ausholens: " + string.Join(", ", parts) + ")";
    }

    private static string Summary(List<Frame> run)
    {
        var start = Program.Start(run);
        var active = run.Skip(start).TakeWhile(f => f.State != GormState.Walking).ToList();

        var jump = 0f;
        var jumpAt = 0;
        for (var i = 1; i < run.Count; i++)
        {
            var a = Points(run[i - 1]);
            var b = Points(run[i]);
            for (var j = 0; j < a.Count; j++)
            {
                var d = Vector3.Distance(a[j], b[j]);
                if (d > jump)
                {
                    (jump, jumpAt) = (d, i - start);
                }
            }
        }

        float soleLow = float.MaxValue, soleHigh = float.MinValue, slide = 0f, clubLow = float.MaxValue, clubHigh = float.MinValue;
        var feet = new List<(Vector2, Vector2, float, float)>();
        foreach (var f in active)
        {
            (float, Vector2) Sole(string shin, float side)
            {
                var frame = f.Parts[At(shin)];
                var low = GormRoar.SoleCorners.Min(c => Vector3.Transform(new Vector3(c.X * side, c.Y, c.Z), frame).Y);
                var middle = Vector3.Transform(new Vector3(-0.02f * side, -0.59f, 0f), frame);
                return (low, new Vector2(middle.X, middle.Z));
            }

            var (la, ma) = Sole(GormPose.ShinClubSide, 1f);
            var (lb, mb) = Sole(GormPose.ShinChainSide, -1f);
            soleLow = MathF.Min(soleLow, MathF.Min(la, lb));
            soleHigh = MathF.Max(soleHigh, MathF.Max(la, lb));
            feet.Add((ma, mb, la, lb));
            var club = Program.MeshOf(GormPose.Club);
            foreach (var v in club)
            {
                var y = Vector3.Transform(v, f.Parts[At(GormPose.Club)]).Y;
                clubLow = MathF.Min(clubLow, y);
                clubHigh = MathF.Max(clubHigh, y);
            }
        }

        for (var i = 1; i < feet.Count; i++)
        {
            // A foot slides when it moves while it stands (below 1 cm in both ticks).
            var (a, b) = (feet[i - 1], feet[i]);
            if (a.Item3 < 0.01f && b.Item3 < 0.01f)
            {
                slide = MathF.Max(slide, Vector2.Distance(a.Item1, b.Item1));
            }

            if (a.Item4 < 0.01f && b.Item4 < 0.01f)
            {
                slide = MathF.Max(slide, Vector2.Distance(a.Item2, b.Item2));
            }
        }

        var depth = new Dictionary<string, (float Depth, int Tick, GormState State)>();
        for (var i = 0; i < active.Count; i++)
        {
            foreach (var (pair, d) in Penetration(active[i]))
            {
                if (d > 0.02f && (!depth.TryGetValue(pair, out var old) || d > old.Depth))
                {
                    depth[pair] = (d, i, active[i].State);
                }
            }
        }

        var line = new StringBuilder();
        line.Append($"Sprung {jump:0.00} (Tick {jumpAt}); Sohle {soleLow:0.000} bis {soleHigh:0.000}; Rutschen im Stand {slide:0.000}; Keule Höhe {clubLow:0.00} bis {clubHigh:0.00}");

        var down = active.Where(f => f.State is GormState.Slamming or GormState.Stuck).ToList();
        if (down.Count > 0)
        {
            var inside = 0;
            var side = 0f;
            var high = 0f;
            foreach (var f in down)
            {
                var forward = f.State == GormState.Slamming ? BodySizes.Gorm.SlamHeadForward : BodySizes.Gorm.StuckHeadForward;
                var middle = f.State == GormState.Slamming ? BodySizes.Gorm.SlamHeadMiddle : BodySizes.Gorm.StuckHeadMiddle;
                var mask = Program.Mask(f);
                var off = Vector2.Distance(new(mask.X, mask.Z), new(0f, forward));
                var dy = MathF.Abs(mask.Y - middle);
                side = MathF.Max(side, off);
                high = MathF.Max(high, dy);
                if (off <= BodySizes.Gorm.CrouchHeadRadius && dy <= BodySizes.Gorm.CrouchHeadHeight / 2f)
                {
                    inside++;
                }
            }

            line.Append($"; Trefferkopf {inside}/{down.Count} Ticks (größte Abweichung seitlich {side:0.00}, Höhe {high:0.00})");
        }

        var covered = 0f;
        var coveredTicks = 0;
        foreach (var f in WindUp(run))
        {
            var share = MaskCovered(f);
            covered = MathF.Max(covered, share);
            coveredTicks += share > 0.3f ? 1 : 0;
        }

        line.Append($"; Maske verdeckt höchstens {covered * 100f:0} % ({coveredTicks} Ticks über 30 %)");
        line.Append(Environment.NewLine + "          Eindringen > 2 cm: " + (depth.Count == 0
            ? "keines"
            : string.Join("; ", depth.OrderByDescending(d => d.Value.Depth).Select(d => $"{d.Key} {d.Value.Depth:0.00} (Tick {d.Value.Tick}, {d.Value.State})"))));
        return line.ToString();
    }

    private static List<Vector3> Points(Frame f)
    {
        var points = f.Parts.Take(GormPose.BodyPartCount).Select(m => m.Translation).ToList();
        points.Add(Vector3.Transform(GormPose.Fist, f.Parts[At(GormPose.ChainForearm)]));
        points.Add(Vector3.Transform(new Vector3(0.04f, -0.25f, 0.95f), f.Parts[At(GormPose.Club)]));
        points.Add(Program.Mask(f));
        return points;
    }

    private static readonly string[] Movers = [GormPose.Club, GormPose.ClubForearm, GormPose.ChainForearm];

    private static readonly string[] Solids =
        [GormPose.Torso, GormPose.Head, GormPose.ThighClubSide, GormPose.ShinClubSide, GormPose.ThighChainSide, GormPose.ShinChainSide];

    private static IEnumerable<(string, float)> Penetration(Frame f)
    {
        var movers = Movers.Select(m => (Name: m, Points: Samples(Program.MeshOf(m)).Select(v => Vector3.Transform(v, f.Parts[At(m)])).ToArray())).ToList();
        // The first links sit inside the fist that holds them.
        var links = Program.MeshOf(GormPose.ChainLink);
        movers.Add(("Kette", [.. f.Links.Skip(1).SelectMany(l => links.Select(v => Vector3.Transform(v, l)))]));
        foreach (var solid in Solids)
        {
            var mesh = Program.MeshOf(solid);
            var min = mesh.Aggregate(Vector3.Min);
            var max = mesh.Aggregate(Vector3.Max);
            Matrix4x4.Invert(f.Parts[At(solid)], out var into);
            foreach (var (name, points) in movers)
            {
                var deepest = 0f;
                foreach (var point in points)
                {
                    var local = Vector3.Transform(point, into);
                    if (local.X < min.X || local.Y < min.Y || local.Z < min.Z || local.X > max.X || local.Y > max.Y || local.Z > max.Z)
                    {
                        continue;
                    }

                    if (Inside(mesh, local))
                    {
                        deepest = MathF.Max(deepest, Distance(mesh, local));
                    }
                }

                yield return ($"{name}>{solid}", deepest);
            }
        }
    }

    private static float MaskCovered(Frame f)
    {
        var view = Program.Front4;
        var head = At(GormPose.Head);
        var jaw = At(GormPose.Jaw);
        var arm = new[] { At(GormPose.Club), At(GormPose.ClubForearm), At(GormPose.ClubUpperArm) };
        var all = new byte[view.W * view.H];
        var alone = new byte[view.W * view.H];
        var depth = new float[view.W * view.H];
        var light = new float[view.W * view.H];
        Program.Draw(f, view, all, depth, light);
        Program.Draw(f, view, alone, depth, light, p => p == head || p == jaw);
        var total = 0;
        var covered = 0;
        for (var i = 0; i < alone.Length; i++)
        {
            if (alone[i] != 255)
            {
                total++;
                covered += arm.Contains(all[i]) ? 1 : 0;
            }
        }

        return total == 0 ? 0f : (float)covered / total;
    }

    private static bool[] Shape(Frame f, Program.ShapeView view, bool chain)
    {
        var v = view.View;
        var id = new byte[v.W * v.H];
        var depth = new float[v.W * v.H];
        var light = new float[v.W * v.H];
        Program.Draw(f, v, id, depth, light, null, chain);
        return [.. id.Select(i => i != 255)];
    }

    private static float Difference(bool[] a, bool[] b)
    {
        var both = 0;
        var any = 0;
        for (var i = 0; i < a.Length; i++)
        {
            both += a[i] && b[i] ? 1 : 0;
            any += a[i] || b[i] ? 1 : 0;
        }

        return 1f - ((float)both / Math.Max(1, any));
    }

    private static void Distinct(StringBuilder text, string prefix)
    {
        text.AppendLine("Unterschied zweier Silhouetten zum selben Tick = 1 - Schnitt/Vereinigung. 'ab Tick n' = ab da bleibt der");
        text.AppendLine("Unterschied zu BEIDEN anderen Angriffen mindestens so groß (bis zum Ende des kürzesten Ausholens). Kleiner ist besser.");
        var views = new[] { new Program.ShapeView("4 m", Program.Front4), new Program.ShapeView("9 m", Program.Front9) };
        foreach (var view in views)
        {
            foreach (var chain in new[] { true, false })
            {
                text.AppendLine($"-- {view.Name}, {(chain ? "mit Kette und Haken" : "nur Körper und Keule")} --");
                foreach (var version in Versions)
                {
                    var shapes = Attacks.Select(a => WindUp(Program.Run(prefix + a.Scene, version)).Select(f => Shape(f, view, chain)).ToList()).ToList();
                    var common = shapes.Min(s => s.Count);
                    var cells = new List<string>();
                    for (var a = 0; a < Attacks.Length; a++)
                    {
                        var curve = Enumerable.Range(0, common)
                            .Select(t => Enumerable.Range(0, Attacks.Length).Where(b => b != a).Min(b => Difference(shapes[a][t], shapes[b][t])))
                            .ToArray();
                        var since = new[] { 0.20f, 0.35f, 0.50f }.Select(limit =>
                        {
                            var t = common;
                            while (t > 0 && curve[t - 1] >= limit)
                            {
                                t--;
                            }

                            return t < common ? t.ToString() : "nie";
                        });
                        var mean = curve.Average();
                        cells.Add($"{Attacks[a].Name}: ab {string.Join("/", since)} (Mittel {mean:0.00}, Ende {curve[^1]:0.00})");
                    }

                    text.AppendLine($"{Label(version)} [Schwelle 0,20/0,35/0,50; {common} Ticks] " + string.Join(" | ", cells));
                }
            }
        }

        text.AppendLine("Ausholpose steht: längste Folge von Ticks im Ausholen, deren Körper-Silhouette (9 m) um höchstens 0,15 von einer");
        text.AppendLine("Haltung abweicht (Kette zählt nicht, sie läuft beim Wirbeln weiter). Größer ist besser.");
        var far = new Program.ShapeView("9 m", Program.Front9);
        foreach (var version in Versions)
        {
            var cells = new List<string>();
            foreach (var attack in Attacks)
            {
                var shapes = WindUp(Program.Run(prefix + attack.Scene, version)).Select(f => Shape(f, far, false)).ToList();
                var (length, from) = (0, 0);
                // Only poses that are clearly no longer the walk they start from count.
                for (var r = 0; r < shapes.Count; r++)
                {
                    if (Difference(shapes[r], shapes[0]) < 0.25f)
                    {
                        continue;
                    }

                    var a = r;
                    while (a > 0 && Difference(shapes[a - 1], shapes[r]) <= 0.15f)
                    {
                        a--;
                    }

                    var b = r;
                    while (b < shapes.Count - 1 && Difference(shapes[b + 1], shapes[r]) <= 0.15f)
                    {
                        b++;
                    }

                    if (b - a + 1 > length)
                    {
                        (length, from) = (b - a + 1, a);
                    }
                }

                cells.Add($"{attack.Name}: {length} Ticks (Tick {from}-{from + length - 1} von {shapes.Count})");
            }

            text.AppendLine($"{Label(version)} " + string.Join(" | ", cells));
        }
    }

    public static void Silhouettes(string path)
    {
        var view = new View(Program.Front9.Eye, Program.Front9.Target, 41f, 260, 260);
        var ticks = new[] { 12, 20, 28 };
        var width = ticks.Length * Attacks.Length * view.W;
        var height = Versions.Length * view.H;
        var rgb = new byte[width * height * 3];
        Array.Fill(rgb, (byte)225);
        var id = new byte[view.W * view.H];
        var depth = new float[view.W * view.H];
        var light = new float[view.W * view.H];
        for (var row = 0; row < Versions.Length; row++)
        {
            for (var t = 0; t < ticks.Length; t++)
            {
                for (var a = 0; a < Attacks.Length; a++)
                {
                    var run = Program.Run("p-" + Attacks[a].Scene, Versions[row]);
                    var f = run[Program.Start(run) + ticks[t]];
                    Program.Draw(f, view, id, depth, light);
                    var left = ((t * Attacks.Length) + a) * view.W;
                    for (var y = 0; y < view.H; y++)
                    {
                        for (var x = 0; x < view.W; x++)
                        {
                            var i = (y * view.W) + x;
                            var edge = x == 0 || y == 0;
                            var value = edge ? (byte)(x == 0 && a == 0 ? 60 : 180) : id[i] != 255 ? (byte)20 : (byte)225;
                            var o = ((((row * view.H) + y) * width) + left + x) * 3;
                            (rgb[o], rgb[o + 1], rgb[o + 2]) = (value, value, value);
                        }
                    }
                }
            }
        }

        Program.Png(path, rgb, width, height);
    }

    // Corners, edge middles and triangle middles.
    private static IEnumerable<Vector3> Samples(Vector3[] mesh)
    {
        for (var i = 0; i < mesh.Length; i += 3)
        {
            var (a, b, c) = (mesh[i], mesh[i + 1], mesh[i + 2]);
            yield return a;
            yield return b;
            yield return c;
            yield return (a + b) / 2f;
            yield return (b + c) / 2f;
            yield return (c + a) / 2f;
            yield return (a + b + c) / 3f;
        }
    }

    // Two out of three rays cross the surface an odd number of times (the parts are not all watertight).
    private static bool Inside(Vector3[] mesh, Vector3 point)
    {
        var votes = 0;
        foreach (var direction in new[]
        {
            Vector3.Normalize(new(1f, 0.013f, 0.007f)), Vector3.Normalize(new(0.011f, 1f, 0.017f)), Vector3.Normalize(new(0.009f, 0.015f, 1f)),
        })
        {
            var hits = 0;
            for (var i = 0; i < mesh.Length; i += 3)
            {
                var e1 = mesh[i + 1] - mesh[i];
                var e2 = mesh[i + 2] - mesh[i];
                var p = Vector3.Cross(direction, e2);
                var det = Vector3.Dot(e1, p);
                if (MathF.Abs(det) < 1e-9f)
                {
                    continue;
                }

                var t = point - mesh[i];
                var u = Vector3.Dot(t, p) / det;
                var q = Vector3.Cross(t, e1);
                var v = Vector3.Dot(direction, q) / det;
                if (u >= 0f && v >= 0f && u + v <= 1f && Vector3.Dot(e2, q) / det > 0f)
                {
                    hits++;
                }
            }

            votes += hits % 2;
        }

        return votes >= 2;
    }

    private static float Distance(Vector3[] mesh, Vector3 point)
    {
        var best = float.MaxValue;
        for (var i = 0; i < mesh.Length; i += 3)
        {
            best = MathF.Min(best, Vector3.DistanceSquared(point, Closest(point, mesh[i], mesh[i + 1], mesh[i + 2])));
        }

        return MathF.Sqrt(best);
    }

    private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        var ab = b - a;
        var ac = c - a;
        var n = Vector3.Cross(ab, ac);
        var area = n.LengthSquared();
        if (area > 1e-12f)
        {
            var projected = p - (n * (Vector3.Dot(p - a, n) / area));
            var v = Vector3.Dot(Vector3.Cross(projected - a, ac), n) / area;
            var w = Vector3.Dot(Vector3.Cross(ab, projected - a), n) / area;
            if (v >= 0f && w >= 0f && v + w <= 1f)
            {
                return projected;
            }
        }

        Vector3 OnEdge(Vector3 from, Vector3 to)
        {
            var line = to - from;
            return from + (line * Math.Clamp(Vector3.Dot(p - from, line) / MathF.Max(line.LengthSquared(), 1e-12f), 0f, 1f));
        }

        var best = OnEdge(a, b);
        foreach (var other in new[] { OnEdge(b, c), OnEdge(c, a) })
        {
            if (Vector3.DistanceSquared(p, other) < Vector3.DistanceSquared(p, best))
            {
                best = other;
            }
        }

        return best;
    }
}
