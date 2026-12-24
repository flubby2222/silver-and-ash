using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Presentation;
using Xunit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// PROBE (issue #1539, not for main): measures the gate opening tick by tick with the very transforms the clips are
/// drawn with, and writes the report and the time curve into the probe folder. It needs the split probe model
/// (teilen.py, into tmp/gitter/teile).
/// </summary>
public sealed class GateOpeningProbeTests
{
    private const string Folder = "design/proben/animation/gittertuer-1539";
    private const float Jamb = 0.865f;          // half width of the frame at the door plane (measured in door_frame_locked_a)
    private const float Recess = 0.875f;        // ... and from 15 cm off it
    private const float PlayerNeeds = 0.8f;     // the player's body (2 x 0.35 m) and 10 cm
    private static readonly string[] Moving = ["leaf", "lockcase", "bolt", "bail", "padlock"];

    // The pointed arch at the door plane: (half width, height), from the springing to the apex.
    private static readonly (float X, float Y)[] Arch =
        [(0.865f, 2f), (0.848f, 2.278f), (0.767f, 2.546f), (0.636f, 2.793f), (0.46f, 3.01f), (0.245f, 3.189f), (0f, 3.323f)];

    // Points spread over a triangle (barycentric): the corners, the edges and the face, 12 steps a side.
    private static readonly (float U, float V)[] Samples =
        [.. from i in Enumerable.Range(0, 13) from j in Enumerable.Range(0, 13 - i) select (i / 12f, j / 12f)];

    private sealed record Model(Dictionary<string, Vector3[][]> Parts, Vector3[][] Frame);

    private sealed record Result(float FrameDepth, int NewCrossings, string Worst, float Floor, float PlayerSide, int WayFree,
        float WayFreeDegrees, float LockDepth, float ClearAtRest, float InnermostCrossing);

    [Fact]
    public void Report()
    {
        var model = Load();
        var report = new StringBuilder();
        foreach (var draft in new[] { GateDraft.A, GateDraft.B })
        {
            var result = Measure(model, draft, tick => Pose(draft, tick), GateOpening.RestTick(draft) + 10);
            report.Append(Line($"Fassung {draft}", result));
            Assert.True(result.FrameDepth <= 0.011f, $"{draft}: {result.FrameDepth} m into the stone ({result.Worst})");
            Assert.True(result.Floor >= -0.001f, $"{draft}: floor {result.Floor}");
            Assert.True(result.PlayerSide <= 0.17f, $"{draft}: towards the player {result.PlayerSide}");
            Assert.True(result.LockDepth <= 0.001f, $"{draft}: padlock in the lock {result.LockDepth}");
        }

        // Counter-proofs: the same measurement with one thing broken has to see it.
        var front = new Vector3(0.858f, GateOpening.Hinge.Y, 0.052f);
        var pivot = new Vector3(0.73f, 0f, 0f);
        var broken = new (string Name, Func<int, Dictionary<string, Matrix4x4>> Pose)[]
        {
            ("Gegenprobe 1: Achse auf den Angelrollen (Vorderseite), Schwung vom Spieler weg", tick => With(GateDraft.A, tick, front, 1f)),
            ("Gegenprobe 2: Drehpunkt des Knotens `leaf` (x 0,73) wie im Modell", tick => With(GateDraft.A, tick, pivot, 1f)),
            ("Gegenprobe 3: Schwung zum Spieler hin (wie die Angelrollen es vorgeben)", tick => With(GateDraft.A, tick, front, -1f)),
        };
        foreach (var (name, pose) in broken)
        {
            var result = Measure(model, GateDraft.A, pose, GateOpening.RestTick(GateDraft.A));
            report.Append(Line(name, result));
            Assert.True(result.FrameDepth > 0.02f || result.PlayerSide > 1f, $"{name} is not seen");
        }

        File.WriteAllText(Path.Combine(RepositoryFiles.Find(Folder), "messung.txt"), report.ToString());
        Curve();
    }

    private static string Line(string name, Result r) => string.Create(CultureInfo.InvariantCulture,
        $"""
        {name}
          in den Stein (tiefer als in Ruhe): {r.FrameDepth * 100f:0.0} cm {r.Worst}; neue Dreieckspaare Teil/Rahmen: {r.NewCrossings}, davon der innerste Schnittpunkt bei |x| {r.InnermostCrossing:0.000} m (Laibung 0,865)
          tiefste Ecke über dem Boden: {r.Floor * 100f:0.0} cm
          weitester Punkt zur Spielerseite (+z ab Gitterebene): {r.PlayerSide:0.00} m
          Schloss in Kasten/Riegel (neu): {r.LockDepth * 100f:0.0} cm
          Weg frei (lichte Breite ab {PlayerNeeds:0.0} m): Tick {r.WayFree} = {r.WayFree / 60f:0.00} s bei {r.WayFreeDegrees:0} Grad; am Ende {r.ClearAtRest:0.00} m

        """);

    private static void Curve()
    {
        var text = new StringBuilder("tick;sekunden;A_grad;A_grad_je_s;B_grad;B_grad_je_s;B_haengen_grad\n");
        for (var tick = 0; tick <= GateOpening.RestTick(GateDraft.B); tick++)
        {
            float Degrees(GateDraft d, int t) => GateOpening.AngleDegrees(d, t);
            float Rate(GateDraft d) => (Degrees(d, tick) - Degrees(d, tick - 1)) * 60f;
            text.Append(CultureInfo.InvariantCulture,
                $"{tick};{tick / 60f:0.000};{Degrees(GateDraft.A, tick):0.00};{Rate(GateDraft.A):0.0};{Degrees(GateDraft.B, tick):0.00};{Rate(GateDraft.B):0.0};{GateOpening.SagAt(GateDraft.B, tick):0.00}\n");
        }

        File.WriteAllText(Path.Combine(RepositoryFiles.Find(Folder), "zeitverlauf.csv"), text.ToString());
    }

    private static Dictionary<string, Matrix4x4> Pose(GateDraft draft, int tick) => new()
    {
        ["leaf"] = GateOpening.Leaf(draft, tick),
        ["lockcase"] = GateOpening.Leaf(draft, tick),
        ["bolt"] = GateOpening.Bolt(draft, tick),
        ["bail"] = GateOpening.Bail(tick),
        ["padlock"] = GateOpening.Padlock(tick),
    };

    // The pose with the leaf about another axis, or the other way round (way -1: towards the player).
    private static Dictionary<string, Matrix4x4> With(GateDraft draft, int tick, Vector3 hinge, float way)
    {
        var pose = Pose(draft, tick);
        pose["leaf"] = pose["lockcase"] = GateOpening.Turned(way * GateOpening.AngleDegrees(draft, tick), 0f, hinge);
        var u = Math.Clamp((tick - GateOpening.BoltTick) / (float)(GateOpening.BoltEndTick - GateOpening.BoltTick), 0f, 1f);
        pose["bolt"] = Matrix4x4.CreateTranslation(GateOpening.BoltTravel * u * u, 0f, 0f) * pose["leaf"];
        return pose;
    }

    private static Model Load()
    {
        var parts = WeaponPoseTests.Triangles("../../tmp/gitter/teile/gittertuer_teile.glb")
            .ToDictionary(p => p.Name, p => Soup(p.Pivot, p.Corners, p.Triangles));
        var frame = WeaponPoseTests.Triangles("door_frame_locked_a.glb")
            .SelectMany(p => Soup(p.Pivot, p.Corners, p.Triangles)).ToArray();
        return new Model(parts, frame);
    }

    private static Vector3[][] Soup(Vector3 pivot, Vector3[] corners, int[] triangles) =>
        [.. Enumerable.Range(0, triangles.Length / 3).Select(i => new[]
        {
            corners[triangles[3 * i]] + pivot, corners[triangles[(3 * i) + 1]] + pivot, corners[triangles[(3 * i) + 2]] + pivot,
        })];

    // How deep a point is in the stone of the doorway (0: in the open).
    private static float InStone(Vector3 p)
    {
        if (MathF.Abs(p.Z) > 1f)
        {
            return 0f;
        }

        var x = MathF.Abs(p.X);
        if (MathF.Abs(p.Z) >= 0.15f)
        {
            return MathF.Max(0f, MathF.Max(x - Recess, p.Y - 3.36f));
        }

        var depth = MathF.Max(0f, x - Jamb);
        if (p.Y <= 2f)
        {
            return depth;
        }

        // Above the springing: the distance outside the arch (its sides are straight pieces).
        for (var i = 0; i + 1 < Arch.Length; i++)
        {
            var (ax, ay) = Arch[i];
            var (bx, by) = Arch[i + 1];
            var normal = Vector2.Normalize(new Vector2(by - ay, ax - bx));
            depth = MathF.Max(depth, Vector2.Dot(new Vector2(x - ax, p.Y - ay), normal));
        }

        return depth;
    }

    private static Result Measure(Model model, GateDraft draft, Func<int, Dictionary<string, Matrix4x4>> pose, int until)
    {
        var rest = new HashSet<(string, int, int)>();
        var crossings = new HashSet<(string, int, int)>();
        var frameBoxes = model.Frame.Select(Box).ToArray();
        float depth = 0f, floor = float.MaxValue, player = float.MinValue, locked = 0f, clear = 0f;
        var worst = string.Empty;
        var innermost = float.MaxValue;
        var wayFree = -1;
        for (var tick = 0; tick <= until; tick++)
        {
            var turns = pose(tick);
            var freeEnd = float.MaxValue;
            foreach (var name in Moving)
            {
                var triangles = model.Parts[name];
                for (var i = 0; i < triangles.Length; i++)
                {
                    var moved = triangles[i].Select(c => Vector3.Transform(c, turns[name])).ToArray();
                    foreach (var (u, v) in Samples)
                    {
                        var point = moved[0] + ((moved[1] - moved[0]) * u) + ((moved[2] - moved[0]) * v);
                        var atRest = triangles[i][0] + ((triangles[i][1] - triangles[i][0]) * u) + ((triangles[i][2] - triangles[i][0]) * v);
                        var into = InStone(point) - InStone(atRest);
                        if (into > depth)
                        {
                            depth = into;
                            worst = string.Create(CultureInfo.InvariantCulture,
                                $"({name}, Tick {tick}, x {point.X:0.00} y {point.Y:0.00} z {point.Z:0.00})");
                        }
                    }

                    for (var k = 0; k < 3; k++)
                    {
                        floor = MathF.Min(floor, moved[k].Y);
                        if (name is "leaf" or "lockcase" or "bolt")
                        {
                            player = MathF.Max(player, moved[k].Z);
                            freeEnd = MathF.Min(freeEnd, moved[k].X);
                        }
                        else if (tick < GateOpening.TwitchTick)
                        {
                            locked = MathF.Max(locked, InLock(moved[k]) - InLock(triangles[i][k]));
                        }
                    }

                    var box = Box(moved);
                    for (var j = 0; j < model.Frame.Length; j++)
                    {
                        if (Apart(box, frameBoxes[j]) || !Cross(moved, model.Frame[j]))
                        {
                            continue;
                        }

                        if (tick == 0)
                        {
                            rest.Add((name, i, j));
                        }
                        else if (!rest.Contains((name, i, j)))
                        {
                            crossings.Add((name, i, j));
                            foreach (var point in Points(moved, model.Frame[j]))
                            {
                                innermost = MathF.Min(innermost, MathF.Abs(point.X));
                            }
                        }
                    }
                }
            }

            clear = freeEnd + Jamb;
            if (wayFree < 0 && clear >= PlayerNeeds)
            {
                wayFree = tick;
            }
        }

        return new Result(depth, crossings.Count, worst, floor, player, wayFree,
            wayFree < 0 ? 0f : GateOpening.AngleDegrees(draft, wayFree), locked, clear, innermost);
    }

    // The lock case (both sides), the bolt before and after its travel and the two guides, as boxes: how deep a point is.
    private static float InLock(Vector3 p)
    {
        var boxes = new (Vector3 Min, Vector3 Max)[]
        {
            (new(-0.62f, 0.92f, 0.038f), new(-0.36f, 1.22f, 0.098f)),
            (new(-0.822f, 1.19f, 0.03f), new(-0.778f, 1.3f, 0.125f)),
        };
        return boxes.Max(b => MathF.Max(0f, new[]
        {
            p.X - b.Min.X, b.Max.X - p.X, p.Y - b.Min.Y, b.Max.Y - p.Y, p.Z - b.Min.Z, b.Max.Z - p.Z,
        }.Min()));
    }

    private static (Vector3 Min, Vector3 Max) Box(Vector3[] t) =>
        (Vector3.Min(t[0], Vector3.Min(t[1], t[2])), Vector3.Max(t[0], Vector3.Max(t[1], t[2])));

    private static bool Apart((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b) =>
        a.Min.X > b.Max.X || b.Min.X > a.Max.X || a.Min.Y > b.Max.Y || b.Min.Y > a.Max.Y || a.Min.Z > b.Max.Z || b.Min.Z > a.Max.Z;

    // Where the edges of one triangle pass through the other.
    private static IEnumerable<Vector3> Points(Vector3[] a, Vector3[] b)
    {
        for (var i = 0; i < 3; i++)
        {
            foreach (var (from, to, other) in new[] { (a[i], a[(i + 1) % 3], b), (b[i], b[(i + 1) % 3], a) })
            {
                if (Through(from, to, other))
                {
                    var normal = Vector3.Cross(other[1] - other[0], other[2] - other[0]);
                    var along = Vector3.Dot(other[0] - from, normal) / Vector3.Dot(to - from, normal);
                    yield return from + ((to - from) * along);
                }
            }
        }
    }

    // Two triangles cross when an edge of one passes through the other.
    private static bool Cross(Vector3[] a, Vector3[] b) =>
        Enumerable.Range(0, 3).Any(i => Through(a[i], a[(i + 1) % 3], b) || Through(b[i], b[(i + 1) % 3], a));

    private static bool Through(Vector3 from, Vector3 to, Vector3[] t)
    {
        var direction = to - from;
        var ab = t[1] - t[0];
        var ac = t[2] - t[0];
        var p = Vector3.Cross(direction, ac);
        var det = Vector3.Dot(ab, p);
        if (MathF.Abs(det) < 1e-9f)
        {
            return false;
        }

        var offset = from - t[0];
        var u = Vector3.Dot(offset, p) / det;
        var q = Vector3.Cross(offset, ab);
        var v = Vector3.Dot(direction, q) / det;
        var along = Vector3.Dot(ac, q) / det;
        const float Skin = 1e-4f;
        return u > Skin && v > Skin && u + v < 1f - Skin && along > Skin && along < 1f - Skin;
    }
}
