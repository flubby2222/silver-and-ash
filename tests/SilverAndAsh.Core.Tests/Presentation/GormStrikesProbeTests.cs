// PROBE ZU #982 - NICHT FÜR MAIN. Misst die Probe Tick für Tick im echten Ablauf und schreibt messung.txt.
using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using Xunit;

namespace SilverAndAsh.Core.Tests.Presentation;

public class GormStrikesProbeTests
{
    private static readonly string[] Movers = [GormPose.Club, GormPose.ClubForearm, GormPose.ChainForearm];

    private static readonly string[] Solids =
        [GormPose.Torso, GormPose.Head, GormPose.ThighClubSide, GormPose.ShinClubSide, GormPose.ThighChainSide, GormPose.ShinChainSide];

    private sealed record Sample(
        int Tick, GormState State, float Progress, float SoleClub, float SoleChain, Vector2 FootClub, Vector2 FootChain,
        Vector3 Mask, float ClubLow, float ClubHigh, Vector3 Fist, Vector3 ClubHead, float Hips,
        Dictionary<string, float> Depth, Vector3[] Joints);

    [Fact]
    public void Misst_die_Probe_und_schreibt_messung_txt()
    {
        var file = File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb"));
        var scene = GlbScene.Read(file);
        var triangles = PartTriangles(file);
        var rig = new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => scene.Single(p => p.Name == part.Name).Pivot)]);
        var studio = new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default);

        var text = new StringBuilder();
        text.AppendLine("Messung zur Probe #982, Tick für Tick im echten Ablauf (GameWorld), 60 Ticks = 1 s. Längen in Metern.");
        text.AppendLine("Sohle = tiefster Punkt je Stiefel über dem Boden. Rutschen = größte Verschiebung der Sohlenmitte je Tick.");
        text.AppendLine("Eindringen = größte Tiefe, mit der Keule oder Unterarme in Rumpf, Kopf oder Beine reichen (heute | neu).");
        text.AppendLine("Sprung = größte Bewegung eines Drehpunkts oder Griffs je Tick.");

        foreach (var name in new[] { "p-hammer", "p-hammer-stuck", "p-swing", "p-throw" })
        {
            var clip = MotionScenes.Find(name)!;
            var runs = new[] { Run(clip.Build(studio), rig, triangles, scene, old: true), Run(clip.Build(studio), rig, triangles, scene, old: false) };
            text.AppendLine();
            text.AppendLine($"== {name} ==");
            Phases(text, runs[1]);
            for (var i = 0; i < 2; i++)
            {
                Summary(text, i == 0 ? "heute" : "neu  ", runs[i]);
            }

            Summary(text, "neu, Ruhe aus Phase 2 (Zeiten wie Phase 1)", Run(clip.Build(studio), rig, triangles, scene, old: false, second: true));
            Trace(text, runs[1]);
        }

        File.WriteAllText(Path.Combine(Path.GetDirectoryName(RepositoryFiles.Find("design/proben/animation/gorm-angriffe-982/modell_masse.py"))!, "messung.txt"), text.ToString());
    }

    private static List<Sample> Run(
        PhotoSetup setup, Rig rig, IReadOnlyDictionary<string, Vector3[]> triangles, IReadOnlyList<GlbPart> scene, bool old, bool second = false)
    {
        var samples = new List<Sample>();
        var joints = new GormJoint[GormPose.Parts.Count];
        var turns = new Matrix4x4[GormPose.Parts.Count];
        var frames = new Matrix4x4[GormPose.Parts.Count];
        var state = GormState.Walking;
        var fromStuck = false;
        var since = 0f;
        var begun = false;
        setup.Film(1, tick =>
        {
            var gorm = setup.World.Gorm!;
            var motion = GormMotion.Of(gorm, 0f, 0f);
            if (second)
            {
                motion = motion with { Phase2 = true };
            }

            GormPose.Joints(motion, joints);
            GormPose.Turns(joints, turns);
            if (gorm.State != state)
            {
                fromStuck = gorm.State == GormState.Recovering && state == GormState.Stuck;
                state = gorm.State;
                since = 0f;
            }
            else
            {
                since += SimulationClock.SecondsPerTick;
            }

            if (!old && GormStrikes.Handles(motion))
            {
                GormStrikes.Turns(rig, motion, since, fromStuck, turns);
            }

            // In the figure's own space: he stands at the origin, facing +z.
            rig.Pose(turns, Matrix4x4.CreateTranslation(0f, GormPose.FigureLift(rig, motion), 0f), frames);
            begun |= gorm.Attack is not null;
            if (!begun)
            {
                return;
            }

            samples.Add(Measure(tick, gorm, rig, frames, triangles, scene));
        });

        return samples;
    }

    private static Sample Measure(
        int tick, Gorm gorm, Rig rig, Matrix4x4[] frames, IReadOnlyDictionary<string, Vector3[]> triangles, IReadOnlyList<GlbPart> scene)
    {
        (float Low, Vector2 Middle) Sole(string shin, float side)
        {
            var frame = frames[GormPose.IndexOf(shin)];
            var low = GormRoar.SoleCorners.Min(c => Vector3.Transform(new Vector3(c.X * side, c.Y, c.Z), frame).Y);
            var middle = Vector3.Transform(new Vector3(-0.02f * side, -0.59f, 0f), frame);
            return (low, new Vector2(middle.X, middle.Z));
        }

        var clubFrame = frames[GormPose.IndexOf(GormPose.Club)];
        var club = triangles[GormPose.Club].Select(v => Vector3.Transform(v, clubFrame)).ToArray();
        var head = scene.Single(p => p.Name == GormPose.Head);
        var mask = Vector3.Transform((head.PositionMin + head.PositionMax) / 2f, frames[GormPose.IndexOf(GormPose.Head)]);
        var fist = Vector3.Transform(GormPose.Fist, frames[GormPose.IndexOf(GormPose.ChainForearm)]);
        var clubHead = Vector3.Transform(new Vector3(0.04f, -0.25f, 0.95f), clubFrame);

        var depth = new Dictionary<string, float>();
        foreach (var mover in Movers)
        {
            var frame = frames[GormPose.IndexOf(mover)];
            var points = Samples(triangles[mover]).Select(v => Vector3.Transform(v, frame)).ToArray();
            foreach (var solid in Solids)
            {
                Matrix4x4.Invert(frames[GormPose.IndexOf(solid)], out var into);
                var deepest = 0f;
                var mesh = triangles[solid];
                var min = mesh.Aggregate(Vector3.Min);
                var max = mesh.Aggregate(Vector3.Max);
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

                depth[$"{mover}>{solid}"] = deepest;
            }
        }

        var (lowClub, footClub) = Sole(GormPose.ShinClubSide, 1f);
        var (lowChain, footChain) = Sole(GormPose.ShinChainSide, -1f);
        var torso = GormPose.IndexOf(GormPose.Torso);
        var points2 = new List<Vector3> { fist, clubHead, mask };
        points2.AddRange(frames.Take(GormPose.BodyPartCount).Select(f => f.Translation));
        return new Sample(
            tick, gorm.State, gorm.StateProgress, lowClub, lowChain, footClub, footChain, mask, club.Min(v => v.Y), club.Max(v => v.Y),
            fist, clubHead, Vector3.Transform(Vector3.Zero, frames[torso]).Y, depth, [.. points2]);
    }

    private static void Phases(StringBuilder text, List<Sample> run)
    {
        var start = 0;
        for (var i = 1; i <= run.Count; i++)
        {
            if (i == run.Count || run[i].State != run[start].State)
            {
                text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"Phase {run[start].State,-10} Tick {run[start].Tick,4} bis {run[i - 1].Tick,4} ({i - start} Ticks)"));
                if (i < run.Count && run[start].State == GormState.WindingUp)
                {
                    text.AppendLine($"Auslösen (Core: {run[i].State}) zum Tick {run[i].Tick} = Treffer-/Starttick.");
                }

                start = i;
            }
        }
    }

    private static void Summary(StringBuilder text, string label, List<Sample> run)
    {
        // From the wind-up of the attack in question (the scene starts at the end of the one before).
        var active = run.SkipWhile(s => s.State != GormState.WindingUp).TakeWhile(s => s.State != GormState.Walking).ToList();
        float Jump(out int at)
        {
            var worst = 0f;
            at = 0;
            for (var i = 1; i < run.Count; i++)
            {
                for (var j = 0; j < run[i].Joints.Length; j++)
                {
                    var d = Vector3.Distance(run[i].Joints[j], run[i - 1].Joints[j]);
                    if (d > worst)
                    {
                        worst = d;
                        at = run[i].Tick;
                    }
                }
            }

            return worst;
        }

        var slide = 0f;
        var slideAt = 0;
        var high = active.MaxBy(s => MathF.Max(s.SoleClub, s.SoleChain))!;
        for (var i = 1; i < active.Count; i++)
        {
            var d = MathF.Max(
                Vector2.Distance(active[i].FootClub, active[i - 1].FootClub), Vector2.Distance(active[i].FootChain, active[i - 1].FootChain));
            if (d > slide)
            {
                (slide, slideAt) = (d, active[i].Tick);
            }
        }

        var deepest = active.SelectMany(s => s.Depth.Select(d => (s.Tick, s.State, Pair: d.Key, Depth: d.Value)))
            .GroupBy(d => d.Pair).Select(g => g.MaxBy(d => d.Depth)).Where(d => d.Depth > 0.02f).OrderByDescending(d => d.Depth).ToList();
        var jump = Jump(out var jumpAt);
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"{label}: Sohle {active.Min(s => MathF.Min(s.SoleClub, s.SoleChain)):0.000} bis {active.Max(s => MathF.Max(s.SoleClub, s.SoleChain)):0.000} (Tick {high.Tick}); Rutschen {slide:0.000} (Tick {slideAt}); Becken {active.Min(s => s.Hips):0.00} bis {active.Max(s => s.Hips):0.00}; Keule Höhe {active.Min(s => s.ClubLow):0.00} bis {active.Max(s => s.ClubHigh):0.00}; Sprung {jump:0.00} (Tick {jumpAt})"));
        text.AppendLine($"{label}: Eindringen > 2 cm: " + (deepest.Count == 0
            ? "keines"
            : string.Join("; ", deepest.Select(d => string.Create(CultureInfo.InvariantCulture, $"{d.Pair} {d.Depth:0.00} (Tick {d.Tick}, {d.State})")))));
    }

    private static void Trace(StringBuilder text, List<Sample> run)
    {
        text.AppendLine("Verlauf neu (alle 3 Ticks; Maske x/y/z; Faust x/y/z; Keulenkopf y; Becken; Sohlen):");
        var from = run.SkipWhile(s => s.State != GormState.WindingUp).First().Tick;
        foreach (var s in run.Where(s => s.Tick >= from && (s.Tick - from) % 3 == 0))
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"  {s.Tick,4} {s.State,-10} {s.Progress:0.00}  M {s.Mask.X,5:0.00} {s.Mask.Y,4:0.00} {s.Mask.Z,5:0.00}  F {s.Fist.X,5:0.00} {s.Fist.Y,4:0.00} {s.Fist.Z,5:0.00}  K {s.ClubHead.Y,4:0.00} ({s.ClubLow,5:0.00})  B {s.Hips,4:0.00}  S {s.SoleClub,5:0.00} {s.SoleChain,5:0.00}"));
        }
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

    // Distance to the nearest point of the surface, sampled finely enough for centimetres.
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

    // The triangles of every part by name, corners around the part's pivot.
    private static IReadOnlyDictionary<string, Vector3[]> PartTriangles(byte[] file)
    {
        var all = GlbVertices.Triangles(file);
        var counts = GlbScene.Read(file);
        var result = new Dictionary<string, Vector3[]>();
        var json = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(file, 20, (int)BitConverter.ToUInt32(file, 12)));
        var root = json.RootElement;
        var at = 0;
        foreach (var node in root.GetProperty("nodes").EnumerateArray())
        {
            var primitive = root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()].GetProperty("primitives")[0];
            var count = root.GetProperty("accessors")[primitive.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32();
            result[node.GetProperty("name").GetString()!] = [.. all.Skip(at).Take(count)];
            at += count;
        }

        Assert.Equal(counts.Count, result.Count);
        return result;
    }
}
