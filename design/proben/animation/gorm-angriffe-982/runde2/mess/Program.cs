// PROBE #982, Runde 2: Vorschau und Messung ohne Fenster. Läuft die Probeszenen Tick für Tick (GameWorld) und rechnet
// die Haltungen wie ModelGormView. Aufruf siehe unten in Main.
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;

namespace Lab;

internal enum Version
{
    Heute,
    Runde1,
    Runde2,
}

internal sealed record Frame(
    int Tick, GormState State, GormAttack? Attack, float Progress, int Since, bool Phase2, Matrix4x4[] Parts,
    List<Matrix4x4> Links, Matrix4x4 Hook, bool Glows);

internal sealed record View(Vector3 Eye, Vector3 Target, float Fov, int W, int H);

internal static class Program
{
    internal sealed record ShapeView(string Name, View View);

    private static readonly Dictionary<string, Vector3[]> Mesh = [];
    private static Rig _rig = null!;
    private static PhotoStudio _studio = null!;
    private static Vector3 _maskLocal;
    private static string _root = "";

    private static readonly int Head = GormPose.IndexOf(GormPose.Head);
    private static readonly int Jaw = GormPose.IndexOf(GormPose.Jaw);
    private static readonly int Club = GormPose.IndexOf(GormPose.Club);
    private static readonly int ClubFore = GormPose.IndexOf(GormPose.ClubForearm);
    private static readonly int ClubUpper = GormPose.IndexOf(GormPose.ClubUpperArm);
    private static readonly int ChainFore = GormPose.IndexOf(GormPose.ChainForearm);
    private static readonly int ChainUpper = GormPose.IndexOf(GormPose.ChainUpperArm);

    internal static readonly View Front4 = new(new(0f, 1.6f, 4f), new(0f, 2.1f, 0f), 70f, 640, 360);
    internal static readonly View Front9 = new(new(0f, 1.6f, 9f), new(0f, 2.0f, 0f), 70f, 640, 360);
    internal static readonly View Quarter = new(new(5.0f, 2.1f, 5.57f), new(0f, 1.8f, 0f), 45f, 480, 400);
    internal static readonly View Side = new(new(8f, 2.0f, 0.3f), new(0f, 1.8f, 0.3f), 45f, 480, 400);

    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        _root = args[0];
        var file = File.ReadAllBytes(Path.Combine(_root, "assets/models/gorm.glb"));
        var scene = GlbScene.Read(file);
        _rig = new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => scene.Single(p => p.Name == part.Name).Pivot)]);
        LoadMeshes(file);
        var head = scene.Single(p => p.Name == GormPose.Head);
        _maskLocal = (head.PositionMin + head.PositionMax) / 2f;
        _studio = new PhotoStudio(RoomTemplateParser.LoadAll(Path.Combine(_root, "assets/rooms")), Balance.Default);

        switch (args[1])
        {
            case "sheet":
                // sheet <szene> <version> <aus.png> <ansichten,> <takte,>  (Takte ab Beginn des Ausholens)
                Sheet(args[2], Enum.Parse<Version>(args[3]), args[4], args[5].Split(','), [.. args[6].Split(',').Select(int.Parse)]);
                break;
            case "info":
                foreach (var name in args.Skip(2))
                {
                    var run = Run(name, Version.Runde2);
                    var start = Start(run);
                    Console.Write($"{name}: {run.Count} Bilder, Ausholen ab {start};");
                    for (var i = 1; i < run.Count; i++)
                    {
                        if (run[i].State != run[i - 1].State)
                        {
                            Console.Write($" {run[i].State}@{i - start}(Bild {i})");
                        }
                    }

                    Console.WriteLine();
                }

                break;
            case "spur":
                Measures.Trace(args[2], Enum.Parse<Version>(args[3]), int.Parse(args[4]), int.Parse(args[5]), int.Parse(args[6]));
                break;
            case "kurve":
                Measures.Curve(args[2]);
                break;
            case "messen":
                Measures.Write(args[2]);
                break;
            case "silhouetten":
                Measures.Silhouettes(args[2]);
                break;
        }

        return 0;
    }

    internal static View ViewOf(string name) => name switch
    {
        "f4" => Front4,
        "f9" => Front9,
        "q" => Quarter,
        "s" => Side,
        _ => throw new ArgumentException(name),
    };

    private static void LoadMeshes(byte[] file)
    {
        var all = GlbVertices.Triangles(file);
        var json = JsonDocument.Parse(Encoding.UTF8.GetString(file, 20, (int)BitConverter.ToUInt32(file, 12)));
        var root = json.RootElement;
        var at = 0;
        foreach (var node in root.GetProperty("nodes").EnumerateArray())
        {
            var primitive = root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()].GetProperty("primitives")[0];
            var count = root.GetProperty("accessors")[primitive.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32();
            Mesh[node.GetProperty("name").GetString()!] = [.. all.Skip(at).Take(count)];
            at += count;
        }
    }

    internal static Vector3[] MeshOf(string part) => Mesh[part];

    internal static Rig TheRig => _rig;

    internal static Vector3 Mask(Frame f) => Vector3.Transform(_maskLocal, f.Parts[Head]);

    internal static int Start(List<Frame> run)
    {
        for (var i = 0; i < run.Count; i++)
        {
            if (run[i].State == GormState.WindingUp)
            {
                return i;
            }
        }

        throw new InvalidOperationException("kein Ausholen");
    }

    private static readonly Dictionary<(string, Version), List<Frame>> Cache = [];

    // As ModelGormView draws him, but in his own space (origin between his feet, facing +z).
    internal static List<Frame> Run(string sceneName, Version version)
    {
        if (Cache.TryGetValue((sceneName, version), out var cached))
        {
            return cached;
        }

        var setup = MotionScenes.Find(sceneName)!.Build(_studio);
        var result = new List<Frame>();
        var state = GormState.Walking;
        var fromStuck = false;
        var since = 0f;
        var sinceTicks = 0;
        var hookFall = 1f;
        setup.Film(1, tick =>
        {
            var gorm = setup.World.Gorm!;
            var motion = GormMotion.Of(gorm, 0f, 0f);
            if (gorm.State != state)
            {
                fromStuck = gorm.State == GormState.Recovering && state == GormState.Stuck;
                state = gorm.State;
                since = 0f;
                sinceTicks = 0;
            }
            else
            {
                since += SimulationClock.SecondsPerTick;
                sinceTicks++;
            }

            var joints = new GormJoint[GormPose.Parts.Count];
            var turns = new Matrix4x4[GormPose.Parts.Count];
            GormPose.Joints(motion, joints);
            GormPose.Turns(joints, turns);
            if (version != Version.Heute && GormStrikes.Handles(motion))
            {
                if (version == Version.Runde1)
                {
                    GormStrikes.Turns(_rig, motion, since, fromStuck, turns);
                }
                else
                {
                    GormStrikes2.Turns(_rig, motion, since, fromStuck, turns);
                }
            }

            var figure = Matrix4x4.CreateTranslation(0f, GormPose.FigureLift(_rig, motion), 0f)
                * Matrix4x4.CreateRotationY(MathF.Atan2(gorm.Facing.X, gorm.Facing.Z))
                * Matrix4x4.CreateTranslation(gorm.Position);
            var world = new Matrix4x4[GormPose.Parts.Count];
            _rig.Pose(turns, figure, world);
            var (links, hook, glows) = Chain(gorm, motion, version, world, ref hookFall);
            var space = Matrix4x4.CreateRotationY(MathF.Atan2(gorm.Facing.X, gorm.Facing.Z)) * Matrix4x4.CreateTranslation(gorm.Position);
            Matrix4x4.Invert(space, out var back);
            result.Add(new Frame(
                tick, gorm.State, gorm.Attack, gorm.StateProgress, sinceTicks, gorm.IsInPhase2,
                [.. world.Select(w => w * back)], [.. links.Select(l => l * back)], hook * back, glows));
        });
        Cache[(sceneName, version)] = result;
        return result;
    }

    // ModelGormView.DrawChain without what a living boss in these scenes never shows.
    private static (List<Matrix4x4>, Matrix4x4, bool) Chain(
        Gorm gorm, GormMotion motion, Version version, Matrix4x4[] frames, ref float hookFall)
    {
        var fist = Vector3.Transform(GormPose.Fist, frames[ChainFore]);
        var links = new List<Matrix4x4>();
        var glows = motion is { State: GormState.WindingUp, Attack: GormAttack.Throw };
        hookFall = gorm.LyingHook is null ? 0f : MathF.Min(1f, hookFall + (SimulationClock.SecondsPerTick / 0.3f));
        Matrix4x4 hook;
        if (gorm.SwingDirection is { } sweep)
        {
            var end = GormChain.SwingEnd(gorm.Position, sweep, gorm.SwingArea);
            var along = Vector3.Normalize(end - fist);
            GormChain.Lay(fist, GormChain.HookEye(end, along), links);
            hook = GormChain.HookAt(end, along, Vector3.UnitY);
        }
        else if (motion is { State: GormState.WindingUp, Attack: GormAttack.Swing, Progress: >= GormPose.SwingArmRaised })
        {
            var (done, turns) = version switch
            {
                Version.Heute => (1f, 2f),
                Version.Runde1 => (GormStrikes.DropStart(motion), GormStrikes.WhirlTurns),
                _ => (GormStrikes2.DropStart(motion), GormStrikes2.WhirlTurns(motion)),
            };
            var whirl = MathF.Min(1f, (motion.Progress - GormPose.SwingArmRaised) / (done - GormPose.SwingArmRaised));
            var angle = (-MathF.PI / 2f) - ((1f - whirl) * turns * 2f * MathF.PI);
            var right = new Vector3(-gorm.Facing.Z, 0f, gorm.Facing.X);
            var direction = (gorm.Facing * MathF.Cos(angle)) + (right * MathF.Sin(angle));
            var end = GormChain.WhirlEnd(gorm.Position, fist, direction, gorm.SwingArea.Reach);
            var along = Vector3.Normalize(end - fist);
            GormChain.Lay(fist, GormChain.HookEye(end, along), links);
            hook = GormChain.HookAt(end, along, Vector3.UnitY);
        }
        else if (gorm.Hook is { } flying)
        {
            var along = Vector3.Normalize(flying - fist);
            var tip = flying + (along * (GormChain.HookLength / 2f));
            GormChain.Lay(fist, GormChain.HookEye(tip, along), links);
            hook = GormChain.HookAt(tip, along, Vector3.UnitY);
        }
        else if (glows)
        {
            hook = GormChain.Ready(fist, gorm.Position.Y, gorm.Facing, links);
        }
        else if (gorm.LyingHook is { } lying)
        {
            var flat = (lying - fist) with { Y = 0f };
            var along = flat.LengthSquared() > 0.0001f ? Vector3.Normalize(flat) : Vector3.UnitZ;
            var tip = lying + new Vector3(0f, 0.03f + (1.6f * (1f - (hookFall * hookFall))), 0f);
            var floor = fist with { Y = lying.Y + 0.03f };
            if (fist.Y - floor.Y > GormChain.LinkLength)
            {
                GormChain.Lay(fist, floor, links);
                GormChain.Lay(floor, GormChain.HookEye(tip, along), links, links.Count);
            }
            else
            {
                GormChain.Lay(fist, GormChain.HookEye(tip, along), links);
            }

            hook = GormChain.HookAt(tip, along, Vector3.UnitY);
        }
        else
        {
            var floor = fist with { Y = gorm.Position.Y + 0.03f };
            var drag = Vector3.Normalize(Vector3.TransformNormal(
                Vector3.Normalize(new(-0.5f, 0f, 0.85f)), Matrix4x4.CreateRotationY(MathF.Atan2(gorm.Facing.X, gorm.Facing.Z))));
            var tip = floor + (drag * 1.1f);
            var eye = GormChain.HookEye(tip, drag);
            if (fist.Y - floor.Y > GormChain.LinkLength)
            {
                GormChain.Lay(fist, floor, links);
                GormChain.Lay(floor, eye, links, links.Count);
            }
            else
            {
                GormChain.Lay(fist, eye, links);
            }

            hook = GormChain.HookAt(tip, drag, Vector3.UnitY);
        }

        return (links, hook, glows);
    }

    // ---------------- Picture ----------------

    // Ids: the body parts keep their index; 20 = chain, 21 = hook, 22 = floor line.
    internal static void Draw(Frame f, View view, byte[] id, float[] depth, float[] light, Func<int, bool>? only = null, bool chain = true)
    {
        Array.Fill(id, (byte)255);
        Array.Fill(depth, float.MaxValue);
        var forward = Vector3.Normalize(view.Target - view.Eye);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var up = Vector3.Cross(right, forward);
        var scale = (view.H / 2f) / MathF.Tan(view.Fov * MathF.PI / 360f);
        var lamp = Vector3.Normalize(new Vector3(0.35f, 0.7f, 0.6f));

        void Part(Vector3[] mesh, Matrix4x4 frame, int part)
        {
            Span<Vector3> p = stackalloc Vector3[3];
            Span<Vector3> w = stackalloc Vector3[3];
            for (var i = 0; i < mesh.Length; i += 3)
            {
                var behind = false;
                for (var k = 0; k < 3; k++)
                {
                    w[k] = Vector3.Transform(mesh[i + k], frame);
                    var d = w[k] - view.Eye;
                    var z = Vector3.Dot(d, forward);
                    if (z < 0.1f)
                    {
                        behind = true;
                        break;
                    }

                    p[k] = new(
                        (view.W / 2f) + (Vector3.Dot(d, right) * scale / z), (view.H / 2f) - (Vector3.Dot(d, up) * scale / z), z);
                }

                if (behind)
                {
                    continue;
                }

                var area = ((p[1].X - p[0].X) * (p[2].Y - p[0].Y)) - ((p[2].X - p[0].X) * (p[1].Y - p[0].Y));
                if (MathF.Abs(area) < 1e-6f)
                {
                    continue;
                }

                var normal = Vector3.Normalize(Vector3.Cross(w[1] - w[0], w[2] - w[0]));
                var shade = 0.35f + (0.65f * MathF.Abs(Vector3.Dot(normal, lamp)));
                var x0 = Math.Max(0, (int)MathF.Floor(MathF.Min(p[0].X, MathF.Min(p[1].X, p[2].X))));
                var x1 = Math.Min(view.W - 1, (int)MathF.Ceiling(MathF.Max(p[0].X, MathF.Max(p[1].X, p[2].X))));
                var y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(p[0].Y, MathF.Min(p[1].Y, p[2].Y))));
                var y1 = Math.Min(view.H - 1, (int)MathF.Ceiling(MathF.Max(p[0].Y, MathF.Max(p[1].Y, p[2].Y))));
                for (var y = y0; y <= y1; y++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        var (cx, cy) = (x + 0.5f, y + 0.5f);
                        var a = (((p[1].X - cx) * (p[2].Y - cy)) - ((p[2].X - cx) * (p[1].Y - cy))) / area;
                        var b = (((p[2].X - cx) * (p[0].Y - cy)) - ((p[0].X - cx) * (p[2].Y - cy))) / area;
                        var c = 1f - a - b;
                        if (a < 0f || b < 0f || c < 0f)
                        {
                            continue;
                        }

                        var z = 1f / ((a / p[0].Z) + (b / p[1].Z) + (c / p[2].Z));
                        var at = (y * view.W) + x;
                        if (z < depth[at])
                        {
                            depth[at] = z;
                            id[at] = (byte)part;
                            light[at] = shade;
                        }
                    }
                }
            }
        }

        for (var part = 0; part < GormPose.BodyPartCount; part++)
        {
            if (only is null || only(part))
            {
                Part(Mesh[GormPose.Parts[part].Name], f.Parts[part], part);
            }
        }

        if (chain && only is null)
        {
            foreach (var link in f.Links)
            {
                Part(Mesh[GormPose.ChainLink], link, 20);
            }

            Part(Mesh[GormPose.Hook], f.Hook, 21);
        }
    }

    private static readonly Vector3[] Colours =
    [
        new(105, 92, 120), new(185, 185, 195), new(150, 140, 140), new(130, 100, 110), new(155, 120, 120), new(165, 110, 60),
        new(90, 120, 135), new(110, 145, 160), new(215, 215, 200), new(80, 80, 100), new(95, 95, 118), new(80, 80, 100),
        new(95, 95, 118),
    ];

    internal static void Paint(Frame f, View view, byte[] rgb, int width, int left, int top)
    {
        var id = new byte[view.W * view.H];
        var depth = new float[view.W * view.H];
        var light = new float[view.W * view.H];
        Draw(f, view, id, depth, light);
        for (var y = 0; y < view.H; y++)
        {
            for (var x = 0; x < view.W; x++)
            {
                var at = (y * view.W) + x;
                Vector3 colour;
                if (id[at] == 255)
                {
                    colour = y > view.H * 0.5f ? new(30, 25, 36) : new(22, 18, 28);
                }
                else
                {
                    colour = id[at] switch
                    {
                        20 => new Vector3(225, 225, 215),
                        21 => f.Glows ? new Vector3(230, 50, 40) : new Vector3(180, 180, 180),
                        _ => Colours[id[at]],
                    } * light[at];
                }

                var o = (((top + y) * width) + left + x) * 3;
                (rgb[o], rgb[o + 1], rgb[o + 2]) = ((byte)colour.X, (byte)colour.Y, (byte)colour.Z);
            }
        }
    }

    private static void Sheet(string scene, Version version, string target, string[] views, int[] ticks)
    {
        var run = Run(scene, version);
        var start = Start(run);
        var list = views.Select(ViewOf).ToList();
        var width = ticks.Length * list[0].W;
        var height = list.Sum(v => v.H);
        var rgb = new byte[width * height * 3];
        for (var i = 0; i < ticks.Length; i++)
        {
            var f = run[Math.Clamp(start + ticks[i], 0, run.Count - 1)];
            var top = 0;
            foreach (var view in list)
            {
                Paint(f, view, rgb, width, i * view.W, top);
                top += view.H;
            }

            // Separator line between the columns.
            for (var y = 0; y < height; y++)
            {
                var o = ((y * width) + (i * list[0].W)) * 3;
                (rgb[o], rgb[o + 1], rgb[o + 2]) = (255, 200, 90);
            }
        }

        Png(target, rgb, width, height);
    }

    internal static void Png(string path, byte[] rgb, int width, int height)
    {
        static uint Crc(byte[] type, byte[] data)
        {
            var c = 0xFFFFFFFFu;
            foreach (var b in type.Concat(data))
            {
                c ^= b;
                for (var k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }
            }

            return c ^ 0xFFFFFFFFu;
        }

        using var file = File.Create(path);
        file.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        void Chunk(string name, byte[] data)
        {
            var type = Encoding.ASCII.GetBytes(name);
            var word = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(word, (uint)data.Length);
            file.Write(word);
            file.Write(type);
            file.Write(data);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(word, Crc(type, data));
            file.Write(word);
        }

        var header = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = 8;
        header[9] = 2;
        Chunk("IHDR", header);
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true))
        {
            for (var y = 0; y < height; y++)
            {
                z.WriteByte(0);
                z.Write(rgb, y * width * 3, width * 3);
            }
        }

        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", []);
    }
}
