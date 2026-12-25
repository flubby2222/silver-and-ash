using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The Cleansing Flame on an enemy (issue #889), as "c2 - 16 kleinere" of the effects trial piece draws it (issue #616,
/// round 4, design/proben/grafik/statuseffekte-616/r4/effekte_r4.py, <c>holy_fire_r4</c>; chosen on 2026-11-23): many
/// small own flames on the upper edges of the body (<see cref="FlamePlacement"/>), the body itself tinted toward glowing
/// brass (<see cref="Tint"/>). The flames borrow from the torch only its nature, no finished picture: a teardrop with a
/// sideways sway, a tongue tearing off every second frame, one frame every 0.1 s, four steps of the ramp "Messing/Gold"
/// (7, 6, 4, 3) and a few sparks. The sprites are the trial piece's own (6x11, 5x8 and 4x6 texels, five frames each), set
/// down as text. Like the frost and the sparks of the stun the flames are not lit by the lantern, only covered by the fog.
/// The trial piece has no course in time: the flames are there as long as the effect lasts and gone with its last tick.
/// <para>
/// The flames are flat pictures facing the eye, built of boxes of one texel: <see cref="FlamesOf"/> gives them as runs of
/// texels of one colour in a row. A texel is 1.5 cm on a ghoul (the trial piece) but never smaller than one pixel of the
/// picture at that distance (<see cref="TexelAt"/>) - the trial piece draws every texel as at least one pixel, too.
/// </para>
/// </summary>
public static class FlameLook
{
    /// <summary>Messing/Gold 7, "white gold": the core of a flame, the glints and the young sparks (also the colour of the timer).</summary>
    public static (byte R, byte G, byte B) Core { get; } = (238, 228, 160);

    /// <summary>Messing/Gold 6: the body of a flame.</summary>
    public static (byte R, byte G, byte B) Body { get; } = (227, 202, 111);

    /// <summary>Messing/Gold 4: the rim of a flame and the old sparks.</summary>
    public static (byte R, byte G, byte B) Rim { get; } = (188, 135, 45);

    /// <summary>Messing/Gold 3: the tip of a flame and the glow the body is tinted with.</summary>
    public static (byte R, byte G, byte B) Tip { get; } = (149, 100, 39);

    /// <summary>
    /// The body blended 30 % toward the glow (Messing/Gold 3): the trial piece tints in three bands from the feet up
    /// (18, 30 and 40 %) and more from 10 m on; the game tints the whole body at once, so the mean of the near bands.
    /// </summary>
    public static StatusTint Tint { get; } = new(Tip, 0.30f);

    /// <summary>Edge of one texel on a ghoul, in metres (trial piece: 0.015 m).</summary>
    public const float Texel = 0.015f;

    /// <summary>Ticks one frame of a flame lasts: 0.1 s as in the trial piece.</summary>
    public const int TicksPerFrame = 6;

    /// <summary>Frames of every flame; the loop is 30 ticks (0.5 s) long.</summary>
    public const int FrameCount = 5;

    /// <summary>How far below the upper edge of the body a flame starts, in metres on a ghoul (trial piece: 0.015 m).</summary>
    public const float Sink = 0.015f;

    /// <summary>How many sparks rise from the highest flames (trial piece: 3).</summary>
    public const int SparkCount = 3;

    /// <summary>Ticks of one round of the sparks: 1 s; each spark rises for 0.6 s of it (36 ticks) and rests the rest.</summary>
    public const int TicksPerSparkRound = 60;

    /// <summary>Ticks a spark rises for (0.6 s).</summary>
    public const int SparkLife = 36;

    /// <summary>How many glints (Core, one pixel of the body) sit on the body, as the trial piece sets 4.</summary>
    public const int GlintCount = 4;

    /// <summary>Edge of a spark on a ghoul, in metres (trial piece: 0.03 m, at least two pixels).</summary>
    public const float SparkSize = 0.03f;

    /// <summary>Edge of a glint on a ghoul, in metres (trial piece: 0.02 m, at least one pixel).</summary>
    public const float GlintSize = 0.02f;

    // A pixel of the picture seen from one metre away, in metres: the picture is PictureHeight high and shows
    // FieldOfViewDegrees of height (CameraFrame).
    private static readonly float PixelPerMetre =
        2f * MathF.Tan(CameraFrame.FieldOfViewDegrees * MathF.PI / 360f) / CameraFrame.PictureHeight;

    // The sprites: rows from the top, '.' empty, '0' core, '1' body, '2' rim, '3' tip - the trial piece's own.
    private static readonly string[][] SpriteL =
    [
        ["....3.", ".....3", "....32", "....22", "...211", "..2111", "..1002", ".21002", ".10012", ".1001.", ".2002."],
        ["...3..", "......", "..22..", "..22..", "..112.", "..111.", ".21012", ".21002", ".20012", ".2001.", ".2002."],
        ["......", ".3....", ".3....", "222...", "2112..", "2111..", "21002.", "21001.", "210012", ".1001.", ".2002."],
        ["..3...", "......", "..2...", ".22...", ".112..", "2112..", "2001..", "10012.", "21001.", ".1002.", ".2002."],
        ["....3.", "....3.", "...23.", "..222.", "..112.", ".2112.", ".1002.", "21002.", "21002.", ".1002.", ".2002."],
    ];

    private static readonly string[][] SpriteM =
    [
        ["....3", "....3", "...22", "..211", "..101", ".1002", ".1012", ".202."],
        ["...3.", ".....", ".222.", ".211.", ".2002", ".2002", ".1002", ".102."],
        ["3....", "3....", "22...", "211..", "2002.", "21012", ".1012", ".201."],
        ["..3..", ".....", ".22..", "211..", "1002.", "2001.", "2001.", ".102."],
        ["...3.", "...3.", "..22.", ".111.", ".102.", "2001.", "2001.", ".102."],
    ];

    private static readonly string[][] SpriteS =
    [
        ["...3", "...2", "..11", ".201", "2002", ".11."],
        ["3...", ".2..", ".11.", ".102", "2101", ".11."],
        ["3...", "3...", "21..", "201.", "2002", ".11."],
        ["..3.", ".2..", "21..", "101.", "2012", ".11."],
        ["..3.", "..3.", ".11.", "201.", "2002", ".11."],
    ];

    // The sprites as runs of one colour per row, once per size, frame and mirrored or not.
    private static readonly FlameRun[][][][] Runs = BuildRuns();

    /// <summary>
    /// How much larger than on a ghoul the texel is on an enemy whose body (for walking and bumping) has
    /// <paramref name="bodyRadius"/>: the body's share of a ghoul's, as for the disc of the frost and the sparks of the stun.
    /// A ghoul keeps exactly the texel of the trial piece.
    /// </summary>
    public static float ScaleFor(float bodyRadius) => bodyRadius / BodySizes.Ghoul.Radius;

    /// <summary>
    /// One pixel of the picture at <paramref name="distance"/> metres from the eye, in metres: 1.2 cm at 4 m, 3.5 cm at 12 m.
    /// </summary>
    public static float PixelAt(float distance) => distance * PixelPerMetre;

    /// <summary>
    /// The edge of a texel at <paramref name="distance"/> metres from the eye on an enemy of <paramref name="scale"/>
    /// (<see cref="ScaleFor"/>), as in the trial piece: a whole number of pixels of the picture (<see cref="Texel"/> times the
    /// scale in pixels, rounded, but at least one), so the flames are drawn as sharp as there. For a ghoul that is one pixel
    /// from 3.4 m on (at 4 m and 8 m exactly as in the trial piece) and two pixels from 1.7 m to 3.4 m.
    /// </summary>
    public static float TexelAt(float scale, float distance)
    {
        var pixel = PixelAt(distance);
        return MathF.Max(1f, MathF.Round(Texel * scale / pixel)) * pixel;
    }

    /// <summary>The colour of step <paramref name="step"/> of a flame sprite (0 core .. 3 tip).</summary>
    public static (byte R, byte G, byte B) ColourOf(int step) => step switch
    {
        0 => Core,
        1 => Body,
        2 => Rim,
        _ => Tip,
    };

    /// <summary>
    /// The sprite of a flame of <paramref name="size"/> at <paramref name="ticks"/>: its frame is the world's tick over
    /// <see cref="TicksPerFrame"/> plus the flame's <paramref name="phase"/>, five in a loop.
    /// </summary>
    public static IReadOnlyList<string> SpriteOf(FlameSize size, int phase, long ticks) =>
        Sprites(size)[FrameOf(phase, ticks)];

    /// <summary>The frame (0..4) a flame with <paramref name="phase"/> shows at <paramref name="ticks"/>.</summary>
    public static int FrameOf(int phase, long ticks) =>
        (int)(((ticks / TicksPerFrame) + phase) % FrameCount);

    /// <summary>Texels across and up of a flame of <paramref name="size"/>.</summary>
    public static (int Width, int Height) TexelsOf(FlameSize size) => (Sprites(size)[0][0].Length, Sprites(size)[0].Length);

    /// <summary>
    /// How far above the top of the head the highest flame and its sparks reach on an enemy whose body has
    /// <paramref name="bodyRadius"/>, in metres, for an eye far enough away that the texel is as in the trial piece: the
    /// largest flame and a fifth of a metre above it (the young sparks). The timers stand above this (issue #889).
    /// </summary>
    public static float ReachFor(float bodyRadius)
    {
        var scale = ScaleFor(bodyRadius);
        return scale * ((TexelsOf(FlameSize.Large).Height * Texel) + 0.20f);
    }

    /// <summary>
    /// How much higher the timers of an enemy with <paramref name="lines"/> stand (issue #889): above the reach of the
    /// flames (<see cref="ReachFor"/>) if one of its effects is a flame, else not at all.
    /// </summary>
    public static float TimerLiftFor(IEnumerable<StatusLine> lines, float bodyRadius)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return lines.Any(line => line.Form == StatusForm.Flame) ? ReachFor(bodyRadius) : 0f;
    }

    /// <summary>
    /// Everything of the flame display of the enemy of <paramref name="readout"/> at <paramref name="ticks"/> of the world,
    /// seen from <paramref name="eye"/>, as boxes facing the eye: the flames (every row of every flame as runs of texels of
    /// one colour), the sparks rising from the three highest flames and the glints on the body. The same world tick gives the
    /// same boxes (a photo of the same tick looks the same); nothing of the game's randomness is used.
    /// </summary>
    public static IReadOnlyList<FlameBox> FlamesOf(EnemyStatusReadout readout, long ticks, Vector3 eye)
    {
        ArgumentNullException.ThrowIfNull(readout);
        var scale = ScaleFor(readout.Radius);
        var middle = readout.Feet + new Vector3(0f, readout.Height / 2f, 0f);
        var toEye = (eye - middle) with { Y = 0f };
        toEye = toEye.LengthSquared() > 1e-6f ? Vector3.Normalize(toEye) : Vector3.UnitZ;
        var across = new Vector3(-toEye.Z, 0f, toEye.X);
        var distance = Vector3.Distance(eye, middle);
        var texel = TexelAt(scale, distance);

        var boxes = new List<FlameBox>();
        var tips = new List<Vector3>();
        foreach (var spot in readout.FlameSpots)
        {
            var frame = FrameOf(spot.Phase, ticks);
            var (_, height) = TexelsOf(spot.Size);
            var foot = spot.Foot + (across * spot.Across) - new Vector3(0f, Sink * scale, 0f);
            AddSprite(boxes, spot.Size, frame, spot.Mirror, foot, across, texel, ColourOf);
            tips.Add(foot + new Vector3(0f, height * texel, 0f));
        }

        AddSparks(boxes, tips, ticks, across, scale, distance);
        AddGlints(boxes, readout, eye, scale, distance);
        return boxes;
    }

    // One flame sprite standing with the middle of its lower edge at <paramref name="foot"/>, every run of texels a box; the
    // cold flames of the teleporter (issue #1575) take the same sprites in other colours.
    internal static void AddSprite(
        List<FlameBox> boxes, FlameSize size, int frame, bool mirror, Vector3 foot, Vector3 across, float texel,
        Func<int, (byte R, byte G, byte B)> colourOf)
    {
        var (width, _) = TexelsOf(size);
        foreach (var run in Runs[(int)size][frame][mirror ? 1 : 0])
        {
            var centre = foot
                + (across * (((run.Start + (run.Length / 2f)) - (width / 2f)) * texel))
                + new Vector3(0f, (run.Row + 0.5f) * texel, 0f);
            boxes.Add(new FlameBox(centre, across, run.Length * texel, texel, colourOf(run.Step)));
        }
    }

    // Three sparks rising from the three highest flames, one after another over one second, each for 0.6 s: sideways a
    // little (alternately left and right), up, the young ones Core, the old ones Rim (trial piece: 0.03 + 0.07 a sideways,
    // 0.04 + 0.25 a up).
    private static void AddSparks(List<FlameBox> boxes, List<Vector3> tips, long ticks, Vector3 across, float scale, float distance)
    {
        var size = MathF.Max(SparkSize * scale, 2f * PixelAt(distance));
        var highest = tips.OrderByDescending(tip => tip.Y).Take(SparkCount).ToList();
        for (var k = 0; k < highest.Count; k++)
        {
            var round = (((ticks % TicksPerSparkRound) + ((long)k * TicksPerSparkRound / SparkCount)) % TicksPerSparkRound);
            if (round >= SparkLife)
            {
                continue;
            }

            var age = (float)round / SparkLife;
            var side = (0.03f + (0.07f * age)) * scale * (k % 2 == 1 ? 1f : -1f);
            var rise = (0.04f + (0.25f * age)) * scale;
            var at = highest[k] + (across * side) + new Vector3(0f, rise, 0f);
            boxes.Add(new FlameBox(at, across, size, size, age < 0.6f ? Core : Rim));
        }
    }

    // A few glints on the body itself, where the frost sets its flecks (the trial piece sets 4 pixels of the silhouette).
    private static void AddGlints(List<FlameBox> boxes, EnemyStatusReadout readout, Vector3 eye, float scale, float distance)
    {
        var size = MathF.Max(GlintSize * scale, PixelAt(distance));
        var middle = readout.Feet + new Vector3(0f, readout.Height / 2f, 0f);
        var toEye = (eye - middle) with { Y = 0f };
        toEye = toEye.LengthSquared() > 1e-6f ? Vector3.Normalize(toEye) : Vector3.UnitZ;
        var across = new Vector3(-toEye.Z, 0f, toEye.X);
        for (var i = 0; i < GlintCount; i++)
        {
            boxes.Add(new FlameBox(FrostLook.FleckAt(FrostLook.Flecks[i], readout, eye), across, size, size, Core));
        }
    }

    private static string[][] Sprites(FlameSize size) => size switch
    {
        FlameSize.Large => SpriteL,
        FlameSize.Medium => SpriteM,
        _ => SpriteS,
    };

    private static FlameRun[][][][] BuildRuns()
    {
        var all = new FlameRun[3][][][];
        for (var size = 0; size < 3; size++)
        {
            var frames = Sprites((FlameSize)size);
            all[size] = new FlameRun[frames.Length][][];
            for (var frame = 0; frame < frames.Length; frame++)
            {
                all[size][frame] = [RunsOf(frames[frame], false), RunsOf(frames[frame], true)];
            }
        }

        return all;
    }

    // The runs of equal colour in every row of a sprite; row 0 is the lowest row, so a box's height is its row's.
    private static FlameRun[] RunsOf(string[] rows, bool mirror)
    {
        var runs = new List<FlameRun>();
        var height = rows.Length;
        for (var top = 0; top < height; top++)
        {
            var row = mirror ? new string(rows[top].Reverse().ToArray()) : rows[top];
            var x = 0;
            while (x < row.Length)
            {
                if (row[x] == '.')
                {
                    x++;
                    continue;
                }

                var start = x;
                while (x < row.Length && row[x] == row[start])
                {
                    x++;
                }

                runs.Add(new FlameRun(height - 1 - top, start, x - start, row[start] - '0'));
            }
        }

        return runs.ToArray();
    }

    private readonly record struct FlameRun(int Row, int Start, int Length, int Step);
}

/// <summary>
/// One box of the flame display (issue #889): its middle, the level direction its long side points along (at right angles
/// to the eye), that length, its height and depth (<paramref name="Texel"/>; the height alone as <paramref name="Height"/> if given) and its colour.
/// </summary>
public readonly record struct FlameBox(
    Vector3 Centre, Vector3 Across, float Length, float Texel, (byte R, byte G, byte B) Colour, float? Height = null)
{
    /// <summary>The height of the box (issue #890: a streak of Leech is taller than it is deep); <see cref="Texel"/> unless given.</summary>
    public float HeightOrTexel => Height ?? Texel;
}
