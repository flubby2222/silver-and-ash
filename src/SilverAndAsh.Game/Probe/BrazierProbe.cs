#if DEBUG
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE CODE, NOT FOR MAIN (issue #1524): the coal brazier of props packet 2 with glowing coals, flames, sparks, smoke
/// and light in the real renderer (level shader, lantern, fog, 15-bit dithering), next to a candelabrum, silver and a key.
/// Runs only with a hidden window and the environment variable SILVERANDASH_BRAZIERPROBE set to the folder written by
/// design/proben/effekte/kohlebecken-1524/kohlebecken_texturen.py; writes numbered pictures into the --out folder.
/// The flames are the flipbook of the torch (fackel.py), the candle flames and their light those of issue #1419.
/// Round 2: with SILVERANDASH_BRAZIERPROBE_OLD set to the textures of round 1, it records the old calm glow ("alt") next
/// to the new one ("neu", model and textures of runde2/kohlen.py, flames and sparks from the coals), also from the side
/// and with a ghoul in front.
/// </summary>
internal static class BrazierProbe
{
    public const string Variable = "SILVERANDASH_BRAZIERPROBE";
    public const string CandleVariable = "SILVERANDASH_BRAZIERPROBE_CANDLE";
    public const string OldVariable = "SILVERANDASH_BRAZIERPROBE_OLD";

    private const int Fps = 20;
    private const int Frames = 120;                 // 6 s: three loops of 2 s
    private const float Loop = 2f;
    private const float FovY = 70f;
    private const int EmberFrames = 16;             // 8 per second
    private const float LightHeight = 1.45f;        // middle of the flames
    private const float RimRatio = 1.19f;           // rim radius 0.46 m over 0.385 m below the light

    private sealed record Fire(
        string Name, float Strength, float Reach, float Flicker, int NoiseSteps, float Side, float Up, Tongue[] Tongues,
        int Sparks, float SparkLife, float SparkRise, int Burst, int Puffs, float SmokeFrom, float SmokeRise, float SmokeSize)
    {
        /// <summary>Round 2: the sparks leave these points of the glowing coals.</summary>
        public Vector3[]? SparkFrom { get; init; }

        /// <summary>Round 2: ember colours of the sparks, young to old.</summary>
        public Color[]? SparkColours { get; init; }
    }

    // Foot of the tongue relative to the foot of the brazier, texel in metres; Gate: two seconds in ten steps, 0 = out,
    // else the size in tenths (the calm glow has only one or two tongues at a time).
    private sealed record Tongue(Vector3 Foot, float Texel, int Phase, int[] Gate, float Nearer = 0f);

    private static readonly int[] Always = [10, 10, 9, 10, 11, 10, 9, 10, 10, 11];

    private static readonly Fire Calm = new(
        "a", 0.55f, 3.6f, 0.12f, 10, 0.015f, 0.012f,
        [
            new(new Vector3(-0.09f, 1.20f, 0.12f), 0.018f, 0, [10, 10, 9, 8, 6, 0, 0, 0, 6, 8]),
            new(new Vector3(0.11f, 1.21f, 0.00f), 0.020f, 2, [0, 0, 6, 8, 10, 10, 9, 10, 8, 6]),
            new(new Vector3(-0.01f, 1.22f, -0.12f), 0.017f, 4, [6, 0, 0, 0, 0, 6, 8, 10, 10, 8]),
        ],
        3, 1f, 0.55f, 0, 5, 1.45f, 0.85f, 0.15f);

    private static readonly Fire Open = new(
        "b", 0.95f, 4.5f, 0.25f, 20, 0.035f, 0.027f,
        [
            new(new Vector3(0.00f, 1.15f, -0.02f), 0.033f, 0, Always, 0.18f),   // licks in front of the top coals
            new(new Vector3(-0.20f, 1.14f, 0.05f), 0.022f, 2, Always),
            new(new Vector3(0.19f, 1.14f, 0.09f), 0.020f, 4, [10, 9, 8, 9, 10, 11, 10, 9, 10, 10]),
            new(new Vector3(0.10f, 1.16f, -0.18f), 0.025f, 1, [9, 10, 11, 10, 9, 10, 10, 9, 8, 9]),
            new(new Vector3(-0.04f, 1.20f, 0.22f), 0.015f, 3, [10, 8, 0, 6, 10, 10, 8, 0, 6, 9]),
        ],
        9, 0.667f, 0.95f, 7, 7, 1.70f, 1.0f, 0.19f);

    // Candle of issue #1419 (accepted): foot of each flame on the stand turned 20 degrees.
    private static readonly Vector3[] Wicks = [new(-0.165f, 0.942f, 0.060f), new(0f, 1.035f, 0f), new(0.165f, 0.975f, -0.060f)];
    private static readonly string[] Sequence = ["ruhe", "ruhe", "hoch", "ruhe", "links", "ruhe", "breit", "ruhe", "hoch", "rechts"];
    private static readonly int[] Offsets = [0, 3, 7];
    private static readonly float[] DraftStart = [1.2f, 1.35f, 1.5f];
    private static readonly Dictionary<string, string[]> Poses = BuildPoses();

    public static bool Requested => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable));

    public static void Run(GameStart start, LookVariant look, string folder)
    {
        Directory.CreateDirectory(folder);
        var source = Environment.GetEnvironmentVariable(Variable)!;
        var old = Environment.GetEnvironmentVariable(OldVariable);
        var second = !string.IsNullOrEmpty(old);
        var world = start.Session.GameWorld;
        var shader = start.LevelShader;
        var picture = start.Picture;
        picture.FitToWindow(look.RenderHeight);
        using var level = new LevelRenderer(world.LevelAsBuilt, world.Surfaces, shader.Shader, start.Textures);

        var embers = new List<string>();
        foreach (var name in second ? ["a"] : new[] { "a", "b" })
        {
            for (var i = 0; i < EmberFrames; i++)
            {
                embers.Add($"glut_{name}_{i:00}.png");
            }
        }

        RigPart[] brazierParts = [new RigPart("bowl", null), new RigPart("coals", null), new RigPart("stand", null)];
        using var brazier = Load(Path.Combine(source, "kohlebecken.glb"), brazierParts, embers);
        using var brazierOld = second ? Load(Path.Combine(old!, "kohlebecken.glb"), brazierParts, embers) : null;
        var calmNew = second ? Renewed(Path.Combine(source, "punkte.txt")) : Calm;
        using var stand = LoadStand(Environment.GetEnvironmentVariable(CandleVariable)!, folder);
        var models = Path.Combine(AppContext.BaseDirectory, "assets", "models");
        using var silver = Load(Path.Combine(models, PickupLook.Of(PickupPiece.Silver).File), PickupLook.PartsOf(PickupPiece.Silver), null);
        using var key = Load(Path.Combine(models, PickupLook.Of(PickupPiece.Key).File), PickupLook.PartsOf(PickupPiece.Key), null);
        var images = File.ReadAllText(Path.Combine(source, "flammen.txt")).Replace("\r", string.Empty)
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(block => block.Split('\n', StringSplitOptions.RemoveEmptyEntries)).ToArray();
        var palette = LoadPalette(Path.Combine(AppContext.BaseDirectory, "assets", "palette", "hauptpalette.json"));
        var lights = new Lights(shader.Shader);

        // The room: walls at z = 2 m and 14 m, x = 2 m and 16 m.
        var at = new Vector3(9f, 0f, 4.4f);
        var candleAt = at + new Vector3(-1.35f, 0f, 0.05f);
        var views = new (string Name, Camera3D Camera)[]
        {
            ("2m", new Camera3D(at + new Vector3(0f, 1.6f, 2f), at + new Vector3(0f, 0.92f, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective)),
            ("8m", new Camera3D(at + new Vector3(0f, 1.6f, 8f), at + new Vector3(0f, 1.15f, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective)),
            ("nah", new Camera3D(at + new Vector3(0.45f, 1.75f, 1.05f), at + new Vector3(0f, 1.22f, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective)),
        };
        var variants = new (string Name, Fire? Fire, TexturedModel Model)[] { ("ohne", null, brazier), ("a", Calm, brazier), ("b", Open, brazier) };
        var ghoul = new Core.Gameplay.Ghoul(0, at + new Vector3(-0.12f, 0f, 0.95f), Vector3.UnitZ);
        if (second)
        {
            views =
            [
                .. views,
                ("seite", new Camera3D(at + new Vector3(1.20f, 1.42f, 0.30f), at + new Vector3(0f, 1.10f, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective)),
                ("ghul", new Camera3D(at + new Vector3(0.10f, 1.6f, 2.7f), at + new Vector3(-0.10f, 0.95f, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective)),
            ];
            variants = [("alt", Calm, brazierOld!), ("neu", calmNew, brazier)];
        }

        var shown = brazier;
        var withGhoul = false;
        var sizes = new SortedDictionary<string, (float Min, float Max)>();
        var triangles = new Dictionary<string, int>();
        var counting = string.Empty;
        var drawn = 0;

        foreach (var view in views)
        {
            foreach (var variant in variants)
            {
                var target = Path.Combine(folder, $"{view.Name}-{variant.Name}");
                Directory.CreateDirectory(target);
                var factors = new List<string>();
                shown = variant.Model;
                withGhoul = view.Name == "ghul";
                var count = view.Name is "seite" or "ghul" ? Frames / 3 : Frames;
                for (var frame = 0; frame < count; frame++)
                {
                    counting = $"{view.Name} {variant.Name}";
                    drawn = 0;
                    var factor = Draw(frame / (float)Fps, view.Camera, variant.Fire, [at]);
                    triangles[counting] = Math.Max(drawn, triangles.GetValueOrDefault(counting));
                    picture.SaveAs(Path.Combine(target, $"{frame:000}.png"));
                    factors.Add(factor.ToString("0.0000", CultureInfo.InvariantCulture));
                }

                File.WriteAllLines(Path.Combine(target, "licht.csv"), factors);
            }
        }

        foreach (var (name, range) in sizes)
        {
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "PROBE size {0}: {1:0.0}..{2:0.0} px", name, range.Min, range.Max));
        }

        foreach (var (name, count) in triangles)
        {
            Console.WriteLine($"PROBE effect triangles {name}: up to {count} per picture (flames, sparks, smoke, candle flames)");
        }

        Console.WriteLine($"PROBE triangles brazier {brazier.TriangleCount}");

        // Timing at three times the height (nine times the pixels), so the cost per pixel is not lost in the noise.
        picture.FitToWindow(3 * look.RenderHeight);
        counting = "time";
        shown = brazier;
        withGhoul = false;
        if (!second)
        {
            Measure(views[0].Camera);
        }

        picture.FitToWindow(look.RenderHeight);

        float Draw(float t, Camera3D camera, Fire? fire, Vector3[] braziers)
        {
            var forward = Vector3.Normalize(camera.Target - camera.Position);
            var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
            var up = Vector3.Cross(right, forward);
            var focal = picture.Height / 2f / MathF.Tan(FovY * MathF.PI / 360f);      // pixels per metre at 1 m depth

            var (candleFactor, candleCentre) = CandleLight(t, candleAt, right);
            var candle = (Where: new Vector4(candleCentre, 0.8f * candleFactor), Shape: new Vector4(3.2f, 0f, 0f, 0f));
            var noise = fire is null ? 0f : Noise(t, fire.NoiseSteps, 1);
            var fireLights = fire is null
                ? []
                : braziers.Select(b => (
                    Where: new Vector4(
                        b + new Vector3(0f, LightHeight, 0f) + (right * (fire.Side * Noise(t, fire.NoiseSteps / 2, 2))) + (up * (fire.Up * Noise(t, fire.NoiseSteps / 2, 3))),
                        fire.Strength * (1f + (fire.Flicker * noise))),
                    Shape: new Vector4(fire.Reach, RimRatio, 0f, 0f))).ToArray();
            (Vector4, Vector4)[] all = [candle, .. fireLights];

            shader.SetCameraPosition(camera.Position);
            picture.BeginDrawing();
            Raylib.ClearBackground(look.BackgroundColor);
            Raylib.BeginMode3D(camera);
            lights.Set(all, 0f);
            level.Draw();
            shader.BeginFigures();

            // Candelabrum as in the accepted probe: less of its own light, facing counts less.
            lights.Set([(candle.Where with { W = candle.Where.W * 0.4f }, candle.Shape), .. fireLights], 0.7f);
            DrawModel(stand, Matrix4x4.CreateRotationY(20f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(candleAt));

            // Silver and key as PickupView draws them.
            lights.Set(all, 0.4f);
            var glint = MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.Tau * t / Loop)), 2f);
            DrawPickup(silver, PickupPiece.Silver, Matrix4x4.CreateScale(PickupLook.SilverScale(5)) * Matrix4x4.CreateRotationY(0.6f) * Matrix4x4.CreateTranslation(at + new Vector3(0.95f, 0f, 0.35f)), glint);
            var hover = PickupLook.Of(PickupPiece.Key).Hover + (MathF.Sin(MathF.Tau * t / Loop) * 0.04f);
            DrawPickup(key, PickupPiece.Key, Matrix4x4.CreateScale(PickupLook.Of(PickupPiece.Key).Scale) * Matrix4x4.CreateRotationY(MathF.Tau * t / 6f) * Matrix4x4.CreateTranslation(at + new Vector3(1.55f, hover, 0.15f)), 0.5f + (0.5f * MathF.Sin(MathF.Tau * t)));

            foreach (var foot in braziers)
            {
                // The brazier itself takes no light of its own fire (it would turn the rim into brass).
                lights.Set([candle], 0f);
                var place = Matrix4x4.CreateTranslation(foot);
                var ember = fire is null ? (int?)null : (fire == Open ? EmberFrames : 0) + ((int)(t * 8f) % EmberFrames);
                for (var p = 0; p < 3; p++)
                {
                    var coals = p == 1 && fire is not null;
                    if (coals)
                    {
                        shader.SetGlow(1f);                 // the glow is never darkened by the lantern, only by fog
                        lights.Set([], 0f);
                    }

                    shown.DrawPart(p, Matrix4x4.CreateTranslation(shown.Rig.Pivots[p]) * place, 1f, ember, default, coals);
                    if (coals)
                    {
                        shader.SetGlow(0f);
                        lights.Set([candle], 0f);
                    }
                }
            }

            if (withGhoul)
            {
                Rlgl.DrawRenderBatchActive();
                lights.Set(all, 0.4f);
                start.Session.GhoulView.Draw(ghoul, ghoul.Position, world.LevelAsBuilt);
            }

            // Flames and sparks shine themselves.
            Rlgl.DrawRenderBatchActive();
            lights.Set([], 0f);
            shader.SetGlow(1f);
            Rlgl.DisableBackfaceCulling();
            for (var k = 0; k < Wicks.Length; k++)
            {
                DrawCandleFlame(PoseAt(k, t), candleAt + Wicks[k]);
            }

            if (fire is not null)
            {
                foreach (var foot in braziers)
                {
                    foreach (var tongue in fire.Tongues)
                    {
                        DrawTongue(tongue, foot, t, noise);
                    }

                    DrawSparks(fire, foot, t);
                }
            }

            Rlgl.DrawRenderBatchActive();
            shader.SetGlow(0.55f);
            if (fire is not null)
            {
                foreach (var foot in braziers)
                {
                    DrawSmoke(fire, foot, t);
                }
            }

            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableBackfaceCulling();
            shader.SetGlow(0f);
            shader.EndFigures();
            Raylib.EndMode3D();
            picture.EndDrawing();
            return fire is null ? 0f : 1f + (fire.Flicker * noise);

            void DrawModel(TexturedModel model, Matrix4x4 place)
            {
                Span<Matrix4x4> frames = stackalloc Matrix4x4[model.Rig.Count];
                for (var p = 0; p < frames.Length; p++)
                {
                    frames[p] = Matrix4x4.CreateTranslation(model.Rig.Pivots[p]) * place;
                }

                model.Draw(frames);
            }

            void DrawPickup(TexturedModel model, PickupPiece piece, Matrix4x4 place, float pulse)
            {
                var (r, g, b) = PickupLook.Of(piece).ShineColour;
                shader.SetFlash(new Color(r, g, b, (byte)255), PickupLook.Flash(piece, pulse));
                shader.SetGlow(PickupLook.Glow(piece, pulse));
                DrawModel(model, place);
                shader.SetGlow(0f);
                shader.SetFlash(Color.White, 0f);
            }

            // A flipbook tongue of the torch, facing the camera: 9 x 15 texels, 10 pictures per second.
            void DrawTongue(Tongue tongue, Vector3 origin, float time, float flicker)
            {
                var gate = tongue.Gate[(int)((time * 5f) + 1e-4f) % tongue.Gate.Length];
                if (gate == 0)
                {
                    return;
                }

                var foot = origin + tongue.Foot;
                var depth = Vector3.Dot(foot - camera.Position, forward);
                var stretch = gate / 10f;
                if (tongue.Texel > 0.03f && flicker > 0.35f)
                {
                    stretch *= 1.08f;                        // flame and light brighten together
                }

                var texel = MathF.Max(tongue.Texel * stretch, depth / focal);     // never below one picture pixel
                var rows = images[((int)((time * 10f) + 1e-4f) + tongue.Phase) % images.Length];
                Note($"flame texel {tongue.Texel * 1000:00} mm, width of 9 texels", 9 * texel * focal / depth);
                Note($"flame texel {tongue.Texel * 1000:00} mm, height of 15 texels", 15 * texel * focal / depth);
                for (var row = 0; row < rows.Length; row++)
                {
                    var y = rows.Length - 1 - row;
                    for (var x = 0; x < rows[row].Length; x++)
                    {
                        var c = rows[row][x];
                        if (c == '.')
                        {
                            continue;
                        }

                        var a = foot + (right * ((x - 4.5f) * texel)) + (up * (y * texel));
                        Quad(a, a + (right * texel), a + (right * texel) + (up * texel), a + (up * texel), palette[c - '0'], tongue.Nearer);
                    }
                }
            }

            // Sparks: hard upright slivers that rise, sway and cool from pale gold to dark amber. Never cubes or rings
            // round the foot - that is how loot sparkles.
            void DrawSparks(Fire f, Vector3 origin, float time)
            {
                var cycles = (int)MathF.Round(Loop / f.SparkLife);
                for (var i = 0; i < f.Sparks; i++)
                {
                    var local = (time / f.SparkLife) + Hash(i, 0, 7);
                    var age = local - MathF.Floor(local);
                    var cycle = (int)MathF.Floor(local) % cycles;
                    if (age > 0.55f)
                    {
                        continue;
                    }

                    Spark(f, origin, i, cycle, age / 0.55f, f.SparkRise * 0.8f, 0.08f);
                }

                // A crackle: a few sparks at once, once per loop, faster and wider.
                var pop = ((time % Loop) - 1.15f) / 0.45f;
                if (f.Burst > 0 && pop >= 0f && pop < 1f)
                {
                    for (var i = 0; i < f.Burst; i++)
                    {
                        Spark(f, origin, 20 + i, 0, pop, f.SparkRise * (0.45f + (0.4f * Hash(i, 1, 9))), 0.30f);
                    }
                }
            }

            void Spark(Fire f, Vector3 origin, int i, int cycle, float age, float rise, float spread)
            {
                var angle = MathF.Tau * Hash(i, cycle, 1);
                var from = f.SparkFrom is { } points
                    ? points[((i * 5) + (cycle * 3)) % points.Length]
                    : new Vector3(MathF.Cos(angle) * 0.17f * Hash(i, cycle, 2), 1.28f, MathF.Sin(angle) * 0.17f * Hash(i, cycle, 2));
                var out2 = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * (spread * age);
                var sway = right * (0.04f * MathF.Sin((age * 9f) + i));
                var height = rise * (0.6f + (0.4f * Hash(i, cycle, 3))) * (age * (1.7f - (0.7f * age)));
                var p = origin + from + out2 + sway + (Vector3.UnitY * height);
                var depth = Vector3.Dot(p - camera.Position, forward);
                var pixel = depth / focal;
                var wide = MathF.Max(2f * pixel, 0.012f);
                var tall = MathF.Max(age < 0.55f ? 4f * pixel : 2f * pixel, age < 0.55f ? 0.026f : 0.012f);
                var heat = f.SparkColours ?? palette;
                var colour = age < 0.35f ? heat[0] : age < 0.7f ? heat[1] : heat[2];
                Note($"spark width {f.Name}", wide / pixel);
                Note($"spark height {f.Name}", tall / pixel);
                var a = p - (right * (wide / 2f));
                Quad(a, a + (right * wide), a + (right * wide) + (up * tall), a + (up * tall), colour, 0f);
            }

            // Smoke: a thin trail of dotted puffs (the pattern stands for transparency), three densities.
            void DrawSmoke(Fire f, Vector3 origin, float time)
            {
                shader.SetPatternOnly(true);
                for (var band = 0; band < 3; band++)
                {
                    var share = band == 0 ? 0.45f : band == 1 ? 0.30f : 0.17f;
                    var colour = band == 0 ? palette[6] : palette[5];
                    shader.SetPattern(colour, f == Open ? share : share * 0.85f);
                    for (var i = 0; i < f.Puffs; i++)
                    {
                        var u = (time / Loop) + (i / (float)f.Puffs);
                        u -= MathF.Floor(u);
                        var mine = u < 0.3f ? 0 : u < 0.65f ? 1 : 2;
                        if (mine != band)
                        {
                            continue;
                        }

                        var drift = (0.10f * u * MathF.Sin((u * 5f) + (i * 2.1f))) + (0.16f * u * u);
                        var size = f.SmokeSize * (0.35f + (0.75f * u)) * (u < 0.08f ? u / 0.08f : 1f);
                        var centre = origin + new Vector3(drift, f.SmokeFrom + (f.SmokeRise * u), 0f);
                        Note($"smoke puff {f.Name}", size * focal / Vector3.Dot(centre - camera.Position, forward));
                        for (var blob = 0; blob < 3; blob++)
                        {
                            var offset = (right * (size * (Hash(i, blob, 4) - 0.5f) * 0.9f)) + (up * (size * (Hash(i, blob, 5) - 0.5f) * 0.9f));
                            var half = size * (blob == 0 ? 0.38f : 0.25f);
                            var c = centre + offset;
                            Disc(c, half * 1.1f, colour, blob * 0.004f);
                        }
                    }

                    Rlgl.DrawRenderBatchActive();
                }

                shader.SetPattern(palette[5], 0f);
                shader.SetPatternOnly(false);
            }

            // An octagon facing the camera (six triangles).
            void Disc(Vector3 c, float radius, Color colour, float nearer)
            {
                var away = c - camera.Position;
                c = camera.Position + (away * (1f - (nearer / away.Length())));
                var x = right * radius;
                var y = up * radius;
                const float Cut = 0.41f;
                Span<Vector3> corners =
                [
                    c + x - (y * Cut), c + x + (y * Cut), c + (x * Cut) + y, c - (x * Cut) + y,
                    c - x + (y * Cut), c - x - (y * Cut), c - (x * Cut) - y, c + (x * Cut) - y,
                ];
                for (var i = 1; i < corners.Length - 1; i++)
                {
                    drawn++;
                    Raylib.DrawTriangle3D(corners[0], corners[i], corners[i + 1], colour);
                }
            }

            void DrawCandleFlame(string name, Vector3 foot)
            {
                const float Texel = 0.011f;
                var depth = Vector3.Dot(foot - camera.Position, forward);
                var pixels = Texel * focal / depth;
                var rows = 11 * pixels < 8f ? Far(11 * pixels, name) : Poses[name];
                var size = 11 * pixels < 8f ? depth / focal : Texel;

                // Snap the foot to the pixel grid so the flame stays symmetrical.
                var sx = (picture.Width / 2f) + (focal * Vector3.Dot(foot - camera.Position, right) / depth);
                var sy = (picture.Height / 2f) - (focal * Vector3.Dot(foot - camera.Position, up) / depth);
                var snapX = MathF.Floor(sx) + 0.5f;
                var snapY = picture.Height - MathF.Floor(picture.Height - sy);
                var from = foot + (right * ((snapX - sx) * depth / focal)) - (up * ((snapY - sy) * depth / focal));
                var width = rows[0].Length;
                for (var row = 0; row < rows.Length; row++)
                {
                    var y = rows.Length - 1 - row;
                    for (var x = 0; x < width; x++)
                    {
                        var c = rows[row][x];
                        if (c == '.')
                        {
                            continue;
                        }

                        var a = from + (right * ((x - (width / 2f)) * size)) + (up * (y * size));
                        Quad(a, a + (right * size), a + (right * size) + (up * size), a + (up * size), palette[c == '4' ? 7 : c - '0'], 0.05f);
                    }
                }
            }

            // A quad, moved towards the eye by `nearer` metres along its sight line: it stays on the same pixels.
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour, float nearer)
            {
                Vector3 Pull(Vector3 p)
                {
                    var away = p - camera.Position;
                    return camera.Position + (away * (1f - (nearer / away.Length())));
                }

                drawn += 2;
                Raylib.DrawTriangle3D(Pull(a), Pull(b), Pull(c), colour);
                Raylib.DrawTriangle3D(Pull(a), Pull(c), Pull(d), colour);
            }

            void Note(string what, float pixels)
            {
                var name = $"{counting} {what}";
                var (min, max) = sizes.TryGetValue(name, out var range) ? range : (pixels, pixels);
                sizes[name] = (MathF.Min(min, pixels), MathF.Max(max, pixels));
            }
        }

        // Median of five rounds of 100 pictures each; the cases take turns, so a drift of the machine hits all alike.
        void Measure(Camera3D camera)
        {
            const int Passes = 100;
            var four = new[] { at, at + new Vector3(-0.9f, 0f, -1.4f), at + new Vector3(0.9f, 0f, -1.4f), at + new Vector3(2.4f, 0f, -0.6f) };
            var cases = new (string Name, Fire? Fire, Vector3[] Where)[]
            {
                ("1 brazier without effect", null, [at]), ("1 brazier a", Calm, [at]), ("1 brazier b", Open, [at]),
                ("4 braziers without effect", null, four), ("4 braziers b", Open, four),
            };
            var times = cases.ToDictionary(c => c.Name, _ => new List<double>());
            for (var round = 0; round < 6; round++)
            {
                foreach (var one in cases)
                {
                    Draw(0f, camera, one.Fire, one.Where);
                    picture.Pixels();
                    var began = System.Diagnostics.Stopwatch.GetTimestamp();
                    for (var i = 0; i < Passes; i++)
                    {
                        Draw(i / 20f, camera, one.Fire, one.Where);
                    }

                    picture.Pixels();               // waits for the graphics card
                    if (round > 0)                  // the first round warms up
                    {
                        times[one.Name].Add(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds / Passes);
                    }
                }
            }

            foreach (var one in cases)
            {
                var sorted = times[one.Name].Order().ToList();
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture, "PROBE time {0} at {1} x {2}: {3:0.000} ms per picture ({4:0.000}..{5:0.000})",
                    one.Name, picture.Width, picture.Height, sorted[sorted.Count / 2], sorted[0], sorted[^1]));
            }
        }
    }

    // Round 2: the calm glow with the feet of its flames and the starts of its sparks on the new coals (punkte.txt of
    // runde2/kohlen.py), a fifth larger because the flames now start in the gaps, ember sparks, a slower and deeper flicker.
    private static Fire Renewed(string file)
    {
        var points = File.ReadAllLines(file).Select(line => line.Split(' ')).ToArray();
        static Vector3 At(string[] p) => new(
            float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture), float.Parse(p[3], CultureInfo.InvariantCulture));
        var feet = points.Where(p => p[0] == "flame").Select(At).ToArray();
        return Calm with
        {
            Name = "neu",
            Flicker = 0.24f,
            NoiseSteps = 8,
            Tongues = [.. Calm.Tongues.Select((tongue, i) => tongue with { Foot = feet[i], Texel = tongue.Texel * 1.2f })],
            SparkRise = 0.28f,
            SparkFrom = points.Where(p => p[0] == "spark").Select(At).ToArray(),
            SparkColours = [new Color(255, 190, 92, 255), new Color(242, 124, 30, 255), new Color(214, 80, 16, 255)],
        };
    }

    // Seamless value noise over the loop, smooth between its steps, -1..1.
    private static float Noise(float t, int steps, int seed)
    {
        var x = (t % Loop) / Loop * steps;
        var i = (int)MathF.Floor(x);
        var f = x - i;
        f = f * f * (3f - (2f * f));
        var a = (Hash(i % steps, seed, 11) * 2f) - 1f;
        var b = (Hash((i + 1) % steps, seed, 11) * 2f) - 1f;
        return a + ((b - a) * f);
    }

    private static float Hash(int a, int b, int c)
    {
        var h = unchecked((uint)((a * 374761393) + (b * 668265263) + (c * 1442695041)));
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xffffff) / (float)0x1000000;
    }

    private static Dictionary<string, string[]> BuildPoses()
    {
        string[] foot = [".31013.", ".21012.", ".21012.", ".31413.", "..343.."];
        string[] middle = ["..212..", "..212..", ".31113.", .. foot];
        return new()
        {
            ["ruhe"] = ["...3...", "...2...", "..323..", .. middle],
            ["hoch"] = ["...3...", "...3...", "...2...", "..323..", "..212..", "..212..", "..212..", .. foot],
            ["breit"] = ["...3...", "..323..", "..212..", ".31113.", ".31013.", .. foot],
            ["links"] = ["..3....", "..2....", "..32...", .. middle],
            ["rechts"] = ["....3..", "....2..", "...23..", .. middle],
            ["zug"] = [".....3.", "....23.", "...323.", "...212.", "..3113.", ".31113.", .. foot],
        };
    }

    private static string PoseAt(int candle, float t)
    {
        t = (t % Loop + Loop) % Loop;
        if (t >= DraftStart[candle] && t < DraftStart[candle] + 0.2f)
        {
            return "zug";
        }

        return Sequence[((int)((t * 5f) + 1e-4f) + Offsets[candle]) % Sequence.Length];
    }

    private static (float Factor, Vector3 Centre) CandleLight(float t, Vector3 stand, Vector3 right)
    {
        var factor = 0f;
        var centre = Vector3.Zero;
        const int Samples = 8;
        for (var k = 0; k < Wicks.Length; k++)
        {
            for (var j = 0; j < Samples; j++)
            {
                var (light, side, up) = PoseAt(k, t - (j / 60f)) switch
                {
                    "hoch" => (1.07f, 0f, 0.015f),
                    "breit" => (1.04f, 0f, 0f),
                    "links" => (0.96f, -0.02f, 0f),
                    "rechts" => (0.96f, 0.02f, 0f),
                    "zug" => (0.86f, 0.02f, -0.01f),
                    _ => (1.00f, 0f, 0f),
                };
                factor += light;
                centre += stand + Wicks[k] + new Vector3(0f, 0.06f + up, 0f) + (right * side);
            }
        }

        var n = Wicks.Length * Samples;
        return (factor / n, centre / n);
    }

    private static string[] Far(float height, string name)
    {
        var h = Math.Max(4, (int)MathF.Round(height));
        var bottomUp = new List<string> { ".2.", "202", "202" };
        for (var i = 3; i < h; i++)
        {
            bottomUp.Add(".2.");
        }

        bottomUp[h - 1] = name switch { "links" => "3..", "rechts" or "zug" => "..3", _ => ".3." };
        if (name == "hoch")
        {
            bottomUp.Add(".3.");
        }

        bottomUp.Reverse();
        return [.. bottomUp];
    }

    // 0..3: flame colours as in the torch and candle (Messing 7, 6, 5, 3); 4 = Messing 2;
    // 5, 6 = smoke (Stein 9 and 12); 7 = Eisen 0 (the candle wick).
    private static Color[] LoadPalette(string path)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var rows = json.RootElement.GetProperty("grund").EnumerateArray().Concat(json.RootElement.GetProperty("akzent").EnumerateArray())
            .ToDictionary(row => row.GetProperty("name").GetString()!, row => row.GetProperty("farben"));
        Color Pick(string row, int step)
        {
            var value = rows[row][step];
            if (value.ValueKind == JsonValueKind.String)
            {
                var hex = value.GetString()!.TrimStart('#');
                return new Color((int)Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..6], 16), 255);
            }

            return new Color(value[0].GetInt32(), value[1].GetInt32(), value[2].GetInt32(), 255);
        }

        return
        [
            Pick("Messing/Gold", 7), Pick("Messing/Gold", 6), Pick("Messing/Gold", 5), Pick("Messing/Gold", 3),
            Pick("Messing/Gold", 2), Pick("Stein", 9), Pick("Stein", 12), Pick("Eisen", 0),
        ];
    }

    private static TexturedModel Load(string path, IReadOnlyList<RigPart> parts, IReadOnlyList<string>? alternates) =>
        TexturedModel.TryLoad(path, parts, null, alternates) ?? throw new InvalidOperationException($"PROBE: {path} did not load.");

    // The candelabrum of the props probe wants a checksum list next to it, so a copy and the list go into the output folder.
    private static TexturedModel LoadStand(string source, string folder)
    {
        var directory = Path.Combine(folder, "modell");
        Directory.CreateDirectory(directory);
        var copy = Path.Combine(directory, "kerzenstaender.glb");
        File.Copy(source, copy, overwrite: true);
        var bytes = File.ReadAllBytes(copy);
        File.WriteAllText(
            Path.Combine(directory, "models.sha256"),
            $"{Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()} {bytes.Length} kerzenstaender.glb\n");
        return Load(copy, [new RigPart("candles", null), new RigPart("stand", null)], null);
    }

    private sealed class Lights(Shader shader)
    {
        private const int Most = 16;

        private readonly int _where = Raylib.GetShaderLocation(shader, "probeLight");
        private readonly int _shape = Raylib.GetShaderLocation(shader, "probeShape");
        private readonly int _count = Raylib.GetShaderLocation(shader, "probeCount");
        private readonly int _wrap = Raylib.GetShaderLocation(shader, "probeWrap");
        private readonly Vector4[] _wheres = new Vector4[Most];
        private readonly Vector4[] _shapes = new Vector4[Most];

        public void Set((Vector4 Where, Vector4 Shape)[] lights, float wrap)
        {
            Rlgl.DrawRenderBatchActive();
            for (var i = 0; i < Most; i++)
            {
                _wheres[i] = i < lights.Length ? lights[i].Where : Vector4.Zero;
                _shapes[i] = i < lights.Length ? lights[i].Shape : Vector4.One;
            }

            Raylib.SetShaderValueV(shader, _where, _wheres, ShaderUniformDataType.Vec4, Most);
            Raylib.SetShaderValueV(shader, _shape, _shapes, ShaderUniformDataType.Vec4, Most);
            Raylib.SetShaderValue(shader, _count, lights.Length, ShaderUniformDataType.Int);
            Raylib.SetShaderValue(shader, _wrap, wrap, ShaderUniformDataType.Float);
        }
    }
}
#endif
