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
/// PROBE CODE, NOT FOR MAIN (issue #1419, round 2): the candle flames of round 1 and their light in the real renderer
/// (level shader, lantern, fog, 15-bit dithering). Runs only with a hidden window and the environment variable
/// SILVERANDASH_LIGHTPROBE set to the candelabrum model; writes numbered pictures into the --out folder.
/// The flame pictures are those of design/proben/effekte/kerzenflammen-1419/kerzenflammen.py.
/// </summary>
internal static class CandleLightProbe
{
    public const string Variable = "SILVERANDASH_LIGHTPROBE";

    private const int Fps = 20;
    private const int Frames = 120;                 // 6 s: three loops of 2 s
    private const float Loop = 2f;
    private const float Texel = 0.011f;             // variant B, 12.1 cm
    private const float FovY = 70f;
    private const float Reach = 3.2f;
    private const float Subtle = 0.45f;
    private const float Strong = 0.8f;
    private static readonly Color HaloColour = new(44, 30, 8, 255);
    private const float StandWrap = 0.7f;           // wax and metal right under the flames: facing counts less
    private const float StandShare = 0.4f;          // and less of the light, or the wax turns white and swallows the flames

    // Game coordinates, stand turned 20 degrees: the foot of each flame, 1 cm above the foot of its wick.
    private static readonly Vector3[] Wicks = [new(-0.165f, 0.942f, 0.060f), new(0f, 1.035f, 0f), new(0.165f, 0.975f, -0.060f)];
    private static readonly string[] Sequence = ["ruhe", "ruhe", "hoch", "ruhe", "links", "ruhe", "breit", "ruhe", "hoch", "rechts"];
    private static readonly int[] Offsets = [0, 3, 7];
    private static readonly float[] DraftStart = [1.2f, 1.35f, 1.5f];

    private static readonly Dictionary<string, (float Light, float Side, float Up)> Motion = new()
    {
        ["ruhe"] = (1.00f, 0f, 0f),
        ["hoch"] = (1.07f, 0f, 0.015f),
        ["breit"] = (1.04f, 0f, 0f),
        ["links"] = (0.96f, -0.02f, 0f),
        ["rechts"] = (0.96f, 0.02f, 0f),
        ["zug"] = (0.86f, 0.02f, -0.01f),
    };

    private static readonly Dictionary<string, string[]> Poses = BuildPoses();

    public static bool Requested => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable));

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

    // The light follows the flames, smoothed over 8 ticks so it never jumps. Returns the mean of the three candles.
    private static (float Factor, Vector3 Centre) LightAt(float t, Vector3 stand, Vector3 right)
    {
        var factor = 0f;
        var centre = Vector3.Zero;
        const int Samples = 8;
        for (var k = 0; k < Wicks.Length; k++)
        {
            for (var j = 0; j < Samples; j++)
            {
                var (light, side, up) = Motion[PoseAt(k, t - (j / 60f))];
                factor += light;
                centre += stand + Wicks[k] + new Vector3(0f, 0.06f + up, 0f) + (right * side);
            }
        }

        var n = Wicks.Length * Samples;
        return (factor / n, centre / n);
    }

    public static void Run(GameStart start, LookVariant look, string folder)
    {
        Directory.CreateDirectory(folder);
        var world = start.Session.GameWorld;
        var shader = start.LevelShader;
        var picture = start.Picture;
        picture.FitToWindow(look.RenderHeight);
        using var level = new LevelRenderer(world.LevelAsBuilt, world.Surfaces, shader.Shader, start.Textures);
        var stand = LoadStand(Environment.GetEnvironmentVariable(Variable)!, folder, start);
        var palette = LoadPalette(Path.Combine(AppContext.BaseDirectory, "assets", "palette", "hauptpalette.json"));
        var light = new LightUniforms(shader.Shader);

        // The room of the probe: the far wall starts at z = 4 m, the middle of the room is x = 9 m.
        var at = new Vector3(9f, 0f, 4.4f);
        var views = new (string Name, float Distance, float Target)[] { ("3m", 3f, 0.78f), ("10m", 10f, 1.2f) };
        var variants = new (string Name, float Strength, bool Halo)[]
        {
            ("ohne", 0f, false), ("dezent", Subtle, true), ("kraeftig", Strong, true),
            ("dezent-ohne-schein", Subtle, false), ("kraeftig-ohne-schein", Strong, false),
        };

        foreach (var view in views)
        {
            var camera = new Camera3D(at + new Vector3(0f, 1.6f, view.Distance), at + new Vector3(0f, view.Target, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective);
            foreach (var variant in variants)
            {
                var still = variant.Name.EndsWith("ohne-schein", StringComparison.Ordinal);
                var target = Path.Combine(folder, $"{view.Name}-{variant.Name}");
                Directory.CreateDirectory(target);
                var factors = new List<float>();
                var means = new List<double>();
                for (var frame = 0; frame < (still ? 1 : Frames); frame++)
                {
                    var t = frame / (float)Fps;
                    var factor = Draw(t, camera, variant.Strength, variant.Halo, at);
                    picture.SaveAs(Path.Combine(target, $"{frame:000}.png"));
                    factors.Add(factor);
                    means.Add(MeanLuma(picture.Pixels()));
                }

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "PROBE {0} {1}: light factor {2:0.000}..{3:0.000}, mean picture luma {4:0.00}..{5:0.00} of 255 (mean {6:0.00})",
                    view.Name, variant.Name, factors.Min(), factors.Max(), means.Min(), means.Max(), means.Average()));
                File.WriteAllLines(Path.Combine(target, "werte.csv"), factors.Zip(means, (f, m) => string.Format(CultureInfo.InvariantCulture, "{0:0.0000};{1:0.000}", f, m)));
            }
        }

        // Timing at three times the height (nine times the pixels), so the cost per pixel is not lost in the noise.
        picture.FitToWindow(3 * look.RenderHeight);
        Measure(new Camera3D(at + new Vector3(0f, 1.6f, 3f), at + new Vector3(0f, 0.78f, 0f), Vector3.UnitY, FovY, CameraProjection.Perspective), at);
        picture.FitToWindow(look.RenderHeight);
        stand?.Dispose();

        float Draw(float t, Camera3D camera, float strength, bool halo, Vector3 position, int extraLights = 0)
        {
            var forward = Vector3.Normalize(camera.Target - camera.Position);
            var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
            var up = Vector3.Cross(right, forward);
            var (factor, centre) = LightAt(t, position, right);

            var lights = new Vector4[LightUniforms.Most];
            var count = 0;
            if (strength > 0f)
            {
                lights[count++] = new Vector4(centre, strength * factor);
                for (var i = 0; i < extraLights; i++)
                {
                    // Further lights for the timing only, spread through the room.
                    lights[count++] = new Vector4(5f + (i % 4 * 2.6f), 1.2f, 4.6f + (i / 4 * 2.6f), strength);
                }
            }

            shader.SetCameraPosition(camera.Position);
            picture.BeginDrawing();
            Raylib.ClearBackground(look.BackgroundColor);
            Raylib.BeginMode3D(camera);
            light.Set(lights, count, 0f);
            level.Draw();
            shader.BeginFigures();
            var near = lights.Select(l => new Vector4(l.X, l.Y, l.Z, l.W * StandShare)).ToArray();
            light.Set(near, count, StandWrap);
            if (stand is not null)
            {
                var turned = Matrix4x4.CreateRotationY(20f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(position);
                Span<Matrix4x4> frames = stackalloc Matrix4x4[2];
                for (var p = 0; p < 2; p++)
                {
                    frames[p] = Matrix4x4.CreateTranslation(stand.Rig.Pivots[p]) * turned;
                }

                stand.Draw(frames);
            }

            // Flames and the dots around them shine themselves: no candle light on them, never darkened by the lantern.
            Rlgl.DrawRenderBatchActive();
            light.Set(lights, 0, 0f);
            shader.SetGlow(1f);
            Rlgl.DisableBackfaceCulling();
            for (var k = 0; k < Wicks.Length; k++)
            {
                if (halo && strength > 0f)
                {
                    DrawHalo(camera.Position, position + Wicks[k], right, up, HaloColour);
                }

                DrawFlame(PoseAt(k, t), camera.Position, position + Wicks[k], forward, right, up, palette);
            }

            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableBackfaceCulling();
            shader.SetGlow(0f);
            shader.EndFigures();
            Raylib.EndMode3D();
            picture.EndDrawing();
            return strength > 0f ? factor : 0f;
        }

        void DrawHalo(Vector3 eye, Vector3 foot, Vector3 right, Vector3 up, Color colour)
        {
            // Hard dots pinned to the pixels, like the loot glow: two rings, nothing soft. The dots ADD a dim warm tone,
            // so they stay brighter than whatever lies behind (PS1 additive sprites), also on a wall the candle lights.
            Raylib.BeginBlendMode(BlendMode.Additive);
            var middle = foot + (up * 0.055f);
            shader.SetPatternOnly(true);
            foreach (var (inner, outer, share) in new[] { (0f, 0.06f, 0.38f), (0.06f, 0.095f, 0.14f) })
            {
                shader.SetPattern(colour, share);
                const int Sides = 12;
                for (var i = 0; i < Sides; i++)
                {
                    var a = MathF.Tau * i / Sides;
                    var b = MathF.Tau * (i + 1) / Sides;
                    var da = (right * MathF.Cos(a)) + (up * MathF.Sin(a));
                    var db = (right * MathF.Cos(b)) + (up * MathF.Sin(b));
                    Quad(eye, middle + (da * inner), middle + (da * outer), middle + (db * outer), middle + (db * inner), Color.White, 0.02f);
                }

                Rlgl.DrawRenderBatchActive();
            }

            shader.SetPattern(colour, 0f);
            shader.SetPatternOnly(false);
            Raylib.EndBlendMode();
        }

        void DrawFlame(string name, Vector3 eye, Vector3 foot, Vector3 forward, Vector3 right, Vector3 up, Color[] colours)
        {
            var depth = Vector3.Dot(foot - eye, forward);
            var focal = picture.Height / 2f / MathF.Tan(FovY * MathF.PI / 360f);      // pixels per metre at 1 m depth
            var pixels = Texel * focal / depth;
            var rows = 11 * pixels < 8f ? Far(11 * pixels, name) : Poses[name];
            var size = 11 * pixels < 8f ? depth / focal : Texel;

            // Snap the foot to the pixel grid so the flame stays symmetrical, as in round 1.
            var sx = (picture.Width / 2f) + (focal * Vector3.Dot(foot - eye, right) / depth);
            var sy = (picture.Height / 2f) - (focal * Vector3.Dot(foot - eye, up) / depth);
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
                    Quad(eye, a, a + (right * size), a + (right * size) + (up * size), a + (up * size), colours[c - '0'], 0.05f);
                }
            }
        }

        // Median of five rounds of 100 pictures each; the counts take turns, so a drift of the machine hits all alike.
        void Measure(Camera3D camera, Vector3 position)
        {
            const int Passes = 100;
            int[] counts = [0, 1, 4, 8, 16];
            var times = counts.ToDictionary(c => c, _ => new List<double>());
            for (var round = 0; round < 6; round++)
            {
                foreach (var count in counts)
                {
                    var strength = count == 0 ? 0f : Subtle;
                    Draw(0f, camera, strength, false, position, Math.Max(0, count - 1));
                    picture.Pixels();
                    var began = System.Diagnostics.Stopwatch.GetTimestamp();
                    for (var i = 0; i < Passes; i++)
                    {
                        Draw(i / 20f, camera, strength, false, position, Math.Max(0, count - 1));
                    }

                    picture.Pixels();               // waits for the graphics card
                    if (round > 0)                  // the first round warms up
                    {
                        times[count].Add(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds / Passes);
                    }
                }
            }

            foreach (var count in counts)
            {
                var sorted = times[count].Order().ToList();
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture, "PROBE time {0} lights at {1} x {2}: {3:0.000} ms per picture ({4:0.000}..{5:0.000})",
                    count, picture.Width, picture.Height, sorted[sorted.Count / 2], sorted[0], sorted[^1]));
            }
        }
    }

    // From far away: 3 pixels wide, at least 4 high (fern_flamme of round 1); rows top-down.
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

    // A quad, moved towards the eye by `nearer` along its sight line: it stays on the same pixels but the candle's own
    // wax does not cut it off.
    private static void Quad(Vector3 eye, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour, float nearer)
    {
        Vector3 Pull(Vector3 p)
        {
            var away = p - eye;
            return eye + (away * (1f - (nearer / away.Length())));
        }

        Raylib.DrawTriangle3D(Pull(a), Pull(b), Pull(c), colour);
        Raylib.DrawTriangle3D(Pull(a), Pull(c), Pull(d), colour);
    }

    private static double MeanLuma(byte[] rgba)
    {
        var sum = 0.0;
        for (var i = 0; i < rgba.Length; i += 4)
        {
            sum += (0.2126 * rgba[i]) + (0.7152 * rgba[i + 1]) + (0.0722 * rgba[i + 2]);
        }

        return sum / (rgba.Length / 4);
    }

    // Flame colours: 0 = Messing 7 (core), 1 = 6, 2 = 5, 3 = 3 (rim and the dots), 4 = Eisen 0 (the wick).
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

        return [Pick("Messing/Gold", 7), Pick("Messing/Gold", 6), Pick("Messing/Gold", 5), Pick("Messing/Gold", 3), Pick("Eisen", 0)];
    }

    // The candelabrum of the props probe, drawn like any model of the game: it wants a checksum list next to it, so a
    // copy and the list go into the output folder.
    private static TexturedModel? LoadStand(string source, string folder, GameStart start)
    {
        var directory = Path.Combine(folder, "modell");
        Directory.CreateDirectory(directory);
        var copy = Path.Combine(directory, "kerzenstaender.glb");
        File.Copy(source, copy, overwrite: true);
        var bytes = File.ReadAllBytes(copy);
        File.WriteAllText(
            Path.Combine(directory, "models.sha256"),
            $"{Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()} {bytes.Length} kerzenstaender.glb\n");
        var model = TexturedModel.TryLoad(copy, [new RigPart("candles", null), new RigPart("stand", null)], null);
        Console.WriteLine($"PROBE stand loaded: {model is not null}");
        return model;
    }

    private sealed class LightUniforms(Shader shader)
    {
        public const int Most = 16;

        private readonly int _lights = Raylib.GetShaderLocation(shader, "candleLight");
        private readonly int _count = Raylib.GetShaderLocation(shader, "candleCount");
        private readonly int _reach = Raylib.GetShaderLocation(shader, "candleReach");
        private readonly int _wrap = Raylib.GetShaderLocation(shader, "candleWrap");

        public void Set(Vector4[] lights, int count, float wrap)
        {
            Rlgl.DrawRenderBatchActive();
            Raylib.SetShaderValueV(shader, _lights, lights, ShaderUniformDataType.Vec4, Most);
            Raylib.SetShaderValue(shader, _count, count, ShaderUniformDataType.Int);
            Raylib.SetShaderValue(shader, _reach, Reach, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, _wrap, wrap, ShaderUniformDataType.Float);
        }
    }
}
#endif
