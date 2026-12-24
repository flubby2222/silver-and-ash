using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Presentation;
using Xunit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// PROBE (issues #1539 and #1547, not for main): measures the gate opening tick by tick with the very transforms the clips
/// are drawn with, against the model of #1547 (design/proben/grafik/gittertuer-angeln-1547) and the frame of the locked
/// door, and writes the report into that folder.
/// </summary>
public sealed class GateOpeningProbeTests
{
    private const string Folder = "design/proben/grafik/gittertuer-angeln-1547";
    private const string NewModel = "../../design/proben/grafik/gittertuer-angeln-1547/modell/gittertuer.glb";
    private const string OldModel = "../../design/proben/grafik/props-paket3-1473/modell/gittertuer.glb";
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

    private sealed record Model(Dictionary<string, Vector3[][]> Parts, Vector3[][] Frame, Vector3 LeafPivot);

    // A pin of the pintles with the eye of the leaf around it (the corner points of each, without doubles).
    private sealed record Hinge(Vector3[] Pin, Vector3[] Eye);

    private sealed record Result(
        float EyeOffPin, int EyeThroughPin, float Stone, string Worst, float Floor, float PlayerSide, int WayFree,
        float WayFreeDegrees, float ClearAtEnd, int LeafThroughPintle, float LockDepth, int FramePairs);

    [Fact]
    public void Report()
    {
        var model = Load(NewModel);
        Assert.Equal(GateOpening.Hinge.X, model.LeafPivot.X, 3);
        Assert.Equal(GateOpening.Hinge.Z, model.LeafPivot.Z, 3);

        var hinges = Hinges(model);
        var report = new StringBuilder();
        foreach (var draft in new[] { GateDraft.A, GateDraft.B })
        {
            var result = Measure(model, hinges, draft, tick => Pose(draft, tick, GateOpening.Hinge), GateOpening.RestTick(draft) + 10);
            report.Append(Line($"Fassung {draft} (neues Modell)", result));
            if (draft == GateDraft.B)
            {
                continue;   // not chosen: its sag turns about one point and lifts the upper eye off its pin (reported above)
            }

            Assert.True(result.EyeOffPin <= 0.001f, $"eye {result.EyeOffPin} m off the pin");
            Assert.Equal(0, result.EyeThroughPin);
            Assert.Equal(0, result.LeafThroughPintle);
            Assert.True(result.Stone <= 0.001f, $"{result.Stone} m into the stone {result.Worst}");
            Assert.True(result.Floor >= -0.001f, $"floor {result.Floor}");
            Assert.True(result.PlayerSide <= 0.17f, $"towards the player {result.PlayerSide}");
            Assert.True(result.LockDepth <= 0.001f, $"padlock in the lock {result.LockDepth}");
            Assert.True(result.WayFreeDegrees <= 66f && result.ClearAtEnd >= 1.3f, $"way free {result.WayFreeDegrees}, end {result.ClearAtEnd}");
        }

        report.Append(Pintles(model, hinges));

        // Counter-proofs: the same measurement with one thing broken has to see it.
        var beside = GateOpening.Hinge - new Vector3(0.03f, 0f, 0f);
        var broken = new (string Name, Vector3 Axis, Func<Result, bool> Seen)[]
        {
            ("Gegenprobe 1: Achse 3 cm neben den Zapfen", beside, r => r.EyeOffPin > 0.02f && r.EyeThroughPin > 0),
            ("Gegenprobe 2: Achse aus #1539 (0,846 / -0,065) mit dem neuen Modell", GateOpening.OldHinge,
                r => r.EyeOffPin > 0.008f),
            ("Gegenprobe 3: Drehpunkt x 0,73 (wie in Runde 1)", new Vector3(0.73f, 0.42f, 0f),
                r => r.EyeOffPin > 0.05f && r.Stone > 0.01f),
        };
        foreach (var (name, axis, seen) in broken)
        {
            var result = Measure(model, hinges, GateDraft.A, tick => Pose(GateDraft.A, tick, axis), GateOpening.RestTick(GateDraft.A));
            report.Append(Line(name, result));
            Assert.True(seen(result), $"{name} is not seen");
        }

        // And the swing towards the player, which round 1's hinge rolls on the front face called for.
        var toPlayer = Measure(model, hinges, GateDraft.A, tick => Pose(GateDraft.A, tick, GateOpening.Hinge, -1f),
            GateOpening.RestTick(GateDraft.A));
        report.Append(Line("Gegenprobe 4: Schwung zum Spieler hin", toPlayer));
        Assert.True(toPlayer.PlayerSide > 1f, "the swing towards the player is not seen");

        report.Append(Before());
        File.WriteAllText(Path.Combine(RepositoryFiles.Find(Folder), "messung.txt"), report.ToString());
    }

    private static string Line(string name, Result r) => string.Create(CultureInfo.InvariantCulture,
        $"""
        {name}
          Zapfen zu Auge (Abstand der Mitten, größter Wert über alle Ticks): {r.EyeOffPin * 100f:0.00} cm; Dreieckspaare Flügel schneidet Zapfen: {r.EyeThroughPin}
          Dreieckspaare Flügel schneidet Kloben/Mauerplatte: {r.LeafThroughPintle}; bewegte Teile schneiden den Rahmen neu: {r.FramePairs}
          in Laibung oder Bogen (bewegte Teile, Flächenpunkte): {r.Stone * 100f:0.0} cm {r.Worst}
          Schloss in Kasten/Führung (neu): {r.LockDepth * 100f:0.0} cm
          tiefster Punkt über dem Boden: {r.Floor * 100f:0.0} cm
          weitester Punkt zur Spielerseite (+z ab Gitterebene): {r.PlayerSide:0.00} m
          Weg frei (lichte Breite ab {PlayerNeeds:0.0} m): Tick {r.WayFree} = {r.WayFree / 60f:0.00} s bei {r.WayFreeDegrees:0} Grad; am Ende {r.ClearAtEnd:0.00} m


        """);

    // The static pintles: the pins stand in the open; only the arm and the plate reach into the stone, on purpose.
    private static string Pintles(Model model, Hinge[] hinges)
    {
        var all = model.Parts["pintle"].SelectMany(Points).Max(InStone);
        var pins = hinges.Max(h => h.Pin.Max(InStone));
        Assert.True(pins <= 0f, $"a pin is {pins} m in the stone");
        Assert.True(all is > 0.01f and <= 0.04f, $"arm and plate reach {all} m into the stone");
        return string.Create(CultureInfo.InvariantCulture,
            $"Kloben (fest): Zapfen {pins * 100f:0.0} cm im Stein, Arm und Mauerplatte absichtlich {all * 100f:0.0} cm in der Laibung verankert\n\n");
    }

    // The model of round 1 about the axis of #1539: how far its hinge rolls leave their place at the wall.
    private static string Before()
    {
        var leaf = WeaponPoseTests.Triangles(OldModel).Single(p => p.Name == "leaf");
        var rolls = Components(Soup(leaf.Pivot, leaf.Corners, leaf.Triangles))
            .Where(c => c.Max(p => p.X) > 0.9f).ToArray();
        Assert.Equal(2, rolls.Length);
        var inStone = rolls.Max(r => r.Max(InStone));
        var wander = 0f;
        for (var tick = 0; tick <= GateOpening.RestTick(GateDraft.A); tick++)
        {
            var turn = GateOpening.Turned(GateOpening.AngleDegrees(GateDraft.A, tick), 0f, GateOpening.OldHinge);
            foreach (var roll in rolls)
            {
                var middle = Middle(roll);
                var moved = Vector3.Transform(middle, turn);
                wander = MathF.Max(wander, Vector2.Distance(new(moved.X, moved.Z), new(middle.X, middle.Z)));
            }
        }

        Assert.True(wander > 0.08f, $"the old rolls wander {wander} m");
        return string.Create(CultureInfo.InvariantCulture,
            $"Vorher (Runde 1, Achse #1539): die Angelrollen wandern {wander * 100f:0.0} cm und stecken in Ruhe {inStone * 100f:0.0} cm in der Laibung\n");
    }

    // way -1: the leaf swings towards the player.
    private static Dictionary<string, Matrix4x4> Pose(GateDraft draft, int tick, Vector3 axis, float way = 1f)
    {
        var leaf = GateOpening.Turned(way * GateOpening.AngleDegrees(draft, tick), GateOpening.SagAt(draft, tick), axis);
        var u = Math.Clamp((tick - GateOpening.BoltTick) / (float)(GateOpening.BoltEndTick - GateOpening.BoltTick), 0f, 1f);
        return new()
        {
            ["leaf"] = leaf,
            ["lockcase"] = leaf,
            ["bolt"] = Matrix4x4.CreateTranslation(GateOpening.BoltTravel * u * u, 0f, 0f) * leaf,
            ["bail"] = GateOpening.Bail(tick),
            ["padlock"] = GateOpening.Padlock(tick),
        };
    }

    private static Model Load(string file)
    {
        var read = WeaponPoseTests.Triangles(file).ToArray();
        var parts = read.ToDictionary(p => p.Name, p => Soup(p.Pivot, p.Corners, p.Triangles));
        var frame = WeaponPoseTests.Triangles("door_frame_locked_a.glb")
            .SelectMany(p => Soup(p.Pivot, p.Corners, p.Triangles)).ToArray();
        return new Model(parts, frame, read.Single(p => p.Name == "leaf").Pivot);
    }

    // The two pins (the tall bodies of the static pintles) and the eye of the leaf at the height of each.
    private static Hinge[] Hinges(Model model)
    {
        var pins = Components(model.Parts["pintle"]).Where(c => Size(c) is { X: < 0.07f, Y: > 0.15f }).ToArray();
        var eyes = Components(model.Parts["leaf"])
            .Where(c => Size(c) is { X: > 0.045f and < 0.07f, Y: > 0.08f and < 0.11f, Z: > 0.045f and < 0.07f }).ToArray();
        Assert.Equal(2, pins.Length);
        Assert.Equal(2, eyes.Length);
        return [.. pins.Select(pin => new Hinge(pin, eyes.Single(e => MathF.Abs(Middle(e).Y - Middle(pin).Y) < 0.1f)))];
    }

    // The bodies of a triangle soup: triangles that share a corner position, as its corner points without doubles.
    private static Vector3[][] Components(Vector3[][] triangles)
    {
        static Vector3 Key(Vector3 p) => new(MathF.Round(p.X, 4), MathF.Round(p.Y, 4), MathF.Round(p.Z, 4));
        var parent = new Dictionary<Vector3, Vector3>();
        Vector3 Root(Vector3 p)
        {
            while (parent[p] != p)
            {
                p = parent[p];
            }

            return p;
        }

        foreach (var triangle in triangles)
        {
            foreach (var corner in triangle)
            {
                parent.TryAdd(Key(corner), Key(corner));
            }

            foreach (var corner in triangle.Skip(1))
            {
                parent[Root(Key(corner))] = Root(Key(triangle[0]));
            }
        }

        return [.. parent.Keys.GroupBy(Root).Select(g => g.ToArray())];
    }

    private static Vector3 Middle(Vector3[] points) =>
        (points.Aggregate(Vector3.Min) + points.Aggregate(Vector3.Max)) / 2f;

    private static Vector3 Size(Vector3[] points) => points.Aggregate(Vector3.Max) - points.Aggregate(Vector3.Min);

    private static Vector3[][] Soup(Vector3 pivot, Vector3[] corners, int[] triangles) =>
        [.. Enumerable.Range(0, triangles.Length / 3).Select(i => new[]
        {
            corners[triangles[3 * i]] + pivot, corners[triangles[(3 * i) + 1]] + pivot, corners[triangles[(3 * i) + 2]] + pivot,
        })];

    private static IEnumerable<Vector3> Points(Vector3[] triangle) =>
        Samples.Select(s => triangle[0] + ((triangle[1] - triangle[0]) * s.U) + ((triangle[2] - triangle[0]) * s.V));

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

    private static Result Measure(Model model, Hinge[] hinges, GateDraft draft, Func<int, Dictionary<string, Matrix4x4>> pose,
        int until)
    {
        var pinTriangles = model.Parts["pintle"]
            .Where(t => t.All(c => hinges.Any(h => h.Pin.Any(p => Vector3.Distance(p, c) < 1e-3f)))).ToArray();
        var armTriangles = model.Parts["pintle"].Except(pinTriangles).ToArray();
        var frameBoxes = model.Frame.Select(Box).ToArray();
        float off = 0f, stone = 0f, floor = float.MaxValue, player = float.MinValue, clear = 0f, locked = 0f;
        var worst = string.Empty;
        var throughPin = new HashSet<(int, int)>();
        var throughArm = new HashSet<(int, int)>();
        var rest = new HashSet<(string, int, int)>();
        var pairs = new HashSet<(string, int, int)>();
        var wayFree = -1;
        for (var tick = 0; tick <= until; tick++)
        {
            var turns = pose(tick);
            var freeEnd = float.MaxValue;
            foreach (var hinge in hinges)
            {
                var eye = Middle([.. hinge.Eye.Select(c => Vector3.Transform(c, turns["leaf"]))]);
                var pin = Middle(hinge.Pin);
                off = MathF.Max(off, Vector2.Distance(new(eye.X, eye.Z), new(pin.X, pin.Z)));
            }

            foreach (var name in Moving)
            {
                var triangles = model.Parts[name];
                for (var i = 0; i < triangles.Length; i++)
                {
                    var moved = triangles[i].Select(c => Vector3.Transform(c, turns[name])).ToArray();

                    // The bolt sits in the jamb as long as the gate is locked: it counts once it is drawn back.
                    if (name != "bolt" || tick >= GateOpening.BoltEndTick)
                    {
                        foreach (var point in Points(moved))
                        {
                            var into = InStone(point);
                            if (into > stone)
                            {
                                stone = into;
                                worst = string.Create(CultureInfo.InvariantCulture,
                                    $"({name}, Tick {tick}, x {point.X:0.00} y {point.Y:0.00} z {point.Z:0.00})");
                            }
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
                            pairs.Add((name, i, j));
                        }
                    }

                    if (name != "leaf")
                    {
                        continue;
                    }

                    for (var j = 0; j < pinTriangles.Length; j++)
                    {
                        if (!Apart(box, Box(pinTriangles[j])) && Cross(moved, pinTriangles[j]))
                        {
                            throughPin.Add((i, j));
                        }
                    }

                    for (var j = 0; j < armTriangles.Length; j++)
                    {
                        if (!Apart(box, Box(armTriangles[j])) && Cross(moved, armTriangles[j]))
                        {
                            throughArm.Add((i, j));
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

        return new Result(off, throughPin.Count, stone, worst, floor, player, wayFree,
            wayFree < 0 ? 0f : GateOpening.AngleDegrees(draft, wayFree), clear, throughArm.Count, locked, pairs.Count);
    }

    // The lock case and the bolt's guide, as boxes: how deep a point is.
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
