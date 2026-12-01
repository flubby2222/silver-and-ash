using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Leech on an enemy (issue #890), as version b1 of round 3 of the effects trial piece draws it (issue #616,
/// design/proben/grafik/statuseffekte-616/r3/effekte_r3.py, <c>leech_r3(c, 2, 3, 5, 3)</c>; chosen on 2026-11-24): the body tinted
/// violet, a dotted ring of two violet steps round the figure (<see cref="Outline"/>), five short streaks running down the body,
/// a broken thread leaving the chest downward with two beads travelling along it and three drops falling beside it. Every
/// colour a step of the new ramp "Violett" of the main palette (a provisional row, issue #890).
/// <para>
/// The streaks, thread, beads and drops are flat pictures facing the eye like the flames (<see cref="FlameBox"/>), sized in
/// whole pixels of the picture at the enemy's distance, as the trial piece sizes them in pixels of its picture. The same
/// world tick gives the same boxes; no randomness is used. Not drawn: the half-and-half tint that pulses (see
/// <see cref="Tint"/>) and the inner rim of the figure.
/// </para>
/// </summary>
public static class LeechLook
{
    /// <summary>Violett 2: the dark border of beads and drops.</summary>
    public static (byte R, byte G, byte B) Dark { get; } = (58, 30, 88);

    /// <summary>Violett 3: the tint of the body and the second colour of the dotted ring.</summary>
    public static (byte R, byte G, byte B) Deep { get; } = (82, 44, 120);

    /// <summary>Violett 5: streaks, thread and the body of the drops.</summary>
    public static (byte R, byte G, byte B) Mid { get; } = (150, 92, 190);

    /// <summary>Violett 6: the dotted ring and the body of the beads (also the colour of the look).</summary>
    public static (byte R, byte G, byte B) Bright { get; } = (190, 140, 220);

    /// <summary>Violett 7: the glints on beads and drops and the tip of every streak.</summary>
    public static (byte R, byte G, byte B) Glint { get; } = (226, 200, 240);

    /// <summary>
    /// The body blended 45 % toward <see cref="Deep"/>: the trial piece pulses between 40 and 50 % (lower half) and 46 and
    /// 56 % (upper half, one step lighter) twice a second; the game tints the whole body at once and does not pulse, because
    /// the tint is a fixed value per effect (see <see cref="StatusLook"/>) - the mean of the lower half's two values.
    /// </summary>
    public static StatusTint Tint { get; } = new(Deep, 0.45f);

    /// <summary>The dotted ring: one pixel at 8 m, two at 4 m (<c>ceil(S / 50)</c>), a checker of <see cref="Bright"/> and <see cref="Deep"/>.</summary>
    public static StatusOutline Outline { get; } = new(Bright, Deep, OutlinePattern.Checker, 1, 50);

    /// <summary>Streaks running down the body, as the trial piece sets 5.</summary>
    public const int StreakCount = 5;

    /// <summary>Beads travelling along the thread, as the trial piece sets 2.</summary>
    public const int BeadCount = 2;

    /// <summary>Drops falling beside the thread, as the trial piece sets 3.</summary>
    public const int DropCount = 3;

    /// <summary>Segments the thread is cut into, of which <see cref="ThreadKept"/> of every <see cref="ThreadPeriod"/> are drawn.</summary>
    public const int ThreadSegments = 44;

    /// <summary>Of every six segments of the thread the first three are drawn.</summary>
    public const int ThreadKept = 3;

    /// <summary>The thread's pattern repeats after this many segments.</summary>
    public const int ThreadPeriod = 6;

    /// <summary>Where the thread starts, as a share of the figure's height above its feet (measured against the trial piece at 4 m).</summary>
    public const float ChestShare = 0.56f;

    /// <summary>
    /// How far down the thread (and the drops) reach, as a share of the figure's height: the trial piece's thread ends level
    /// with the tips of the feet, which in the game lie a little below the feet's position.
    /// </summary>
    public const float ReachShare = 0.64f;

    /// <summary>Ticks of one round of beads and drops: one second, as the trial piece's loop.</summary>
    public const int TicksPerRound = 60;

    /// <summary>How many boxes <see cref="PartsOf"/> gives: thread, streaks (body and tip), beads and drops (border, body, glint).</summary>
    public static int PartCount { get; } =
        CountThread() + (StreakCount * 2) + (BeadCount * 3) + (DropCount * 3);

    /// <summary>
    /// Streaks, thread, beads and drops of the enemy of <paramref name="readout"/> at <paramref name="ticks"/>, seen from
    /// <paramref name="eye"/>, as boxes facing the eye. Overlapping boxes lie a little apart in depth, the one drawn on top
    /// nearer to the eye, so none of them fights for a pixel.
    /// </summary>
    public static IReadOnlyList<FlameBox> PartsOf(EnemyStatusReadout readout, long ticks, Vector3 eye)
    {
        ArgumentNullException.ThrowIfNull(readout);
        var middle = readout.Feet + new Vector3(0f, readout.Height / 2f, 0f);
        var (across, _) = OutlineLook.ViewPlane(eye, middle);
        var toEye = Vector3.Normalize(eye - middle);
        var flat = Vector3.Normalize(new Vector3(toEye.X, 0f, toEye.Z));
        var distance = Vector3.Distance(eye, middle);
        var pixel = FlameLook.PixelAt(distance);
        var perMetre = OutlineLook.PixelsPerMetre(distance);
        var turn = (float)(ticks % TicksPerRound) / TicksPerRound;
        var parts = new List<FlameBox>(PartCount);

        // Everything in the plane across the view: x to the right, y up, in pixels, from the chest.
        var chest = readout.Feet + new Vector3(0f, readout.Height * ChestShare, 0f) + (flat * readout.Radius);
        Vector3 At(float x, float y, int layer) =>
            chest + (across * (x * pixel)) + new Vector3(0f, y * pixel, 0f) + (toEye * (layer * pixel));

        AddStreaks(parts, readout, eye, across, pixel, perMetre);
        var reach = ReachShare * readout.Height * perMetre;
        var p2 = new Vector2(0f, -reach);
        var p1 = new Vector2(0f, (p2.Y / 2f) + (0.18f * reach));
        AddThread(parts, At, p1, p2, pixel, perMetre, across);
        AddBeads(parts, At, p1, p2, pixel, perMetre, across, turn);
        AddDrops(parts, At, pixel, perMetre, across, turn, reach);
        return parts;
    }

    // Five short streaks starting on the body (where the frost sets its flecks) and running down: 3 to 3 + 0.22 S pixels
    // long, Violett 5 with a Violett 7 tip at the lower end.
    private static void AddStreaks(List<FlameBox> parts, EnemyStatusReadout readout, Vector3 eye, Vector3 across, float pixel, float perMetre)
    {
        var span = Math.Max(1, (int)(0.22f * perMetre));
        for (var i = 0; i < StreakCount; i++)
        {
            var top = FrostLook.FleckAt(FrostLook.Flecks[i], readout, eye);
            var length = 3 + (((i * 5) + 2) % span);
            parts.Add(new FlameBox(top - new Vector3(0f, (length - 1) * 0.5f * pixel, 0f), across, pixel, pixel, Mid, (length - 1) * pixel));
            parts.Add(new FlameBox(top - new Vector3(0f, (length - 0.5f) * pixel, 0f), across, pixel, pixel, Glint));
        }
    }

    // The thread, a bent line of squares with every second three missing (segments 0, 1, 2, 6, 7, 8 ... of 44).
    private static void AddThread(
        List<FlameBox> parts, Func<float, float, int, Vector3> at, Vector2 p1, Vector2 p2, float pixel, float perMetre, Vector3 across)
    {
        var width = Math.Max(2, (int)MathF.Round(perMetre / 30f));
        for (var i = 0; i < ThreadSegments; i++)
        {
            if (i % ThreadPeriod >= ThreadKept)
            {
                continue;
            }

            var point = Bezier(Vector2.Zero, p1, p2, i / (float)ThreadSegments);
            parts.Add(new FlameBox(at(point.X, point.Y, 0), across, width * pixel, pixel, Mid, width * pixel));
        }
    }

    // Two beads travelling along the thread once a second, each a dark border, a bright body and a glint.
    private static void AddBeads(
        List<FlameBox> parts, Func<float, float, int, Vector3> at, Vector2 p1, Vector2 p2, float pixel, float perMetre,
        Vector3 across, float turn)
    {
        var size = Math.Max(3, (int)MathF.Round(0.055f * perMetre));
        for (var k = 0; k < BeadCount; k++)
        {
            var u = (turn + ((float)k / BeadCount)) % 1f;
            var point = Bezier(Vector2.Zero, p1, p2, u);
            AddBlob(parts, at, point, size, pixel, across, Bright);
        }
    }

    // Three drops falling beside the thread, each a dark border, a mid body and a glint.
    private static void AddDrops(
        List<FlameBox> parts, Func<float, float, int, Vector3> at, float pixel, float perMetre, Vector3 across, float turn, float reach)
    {
        var size = Math.Max(3, (int)MathF.Round(0.055f * perMetre));
        for (var k = 0; k < DropCount; k++)
        {
            var u = (turn + ((float)k / DropCount)) % 1f;
            var x = MathF.Sin(k * 2.1f) * 0.06f * perMetre;
            var y = -((reach * u) + (0.08f * perMetre));
            AddBlob(parts, at, new Vector2(x, y), size, pixel, across, Mid);
        }
    }

    // A bead or a drop: a dark border one pixel wider on every side, the body, a glint of a third of its size in the middle.
    private static void AddBlob(
        List<FlameBox> parts, Func<float, float, int, Vector3> at, Vector2 point, int size, float pixel, Vector3 across,
        (byte R, byte G, byte B) body)
    {
        var glint = Math.Max(1, size / 3);
        parts.Add(new FlameBox(at(point.X, point.Y, 1), across, (size + 2) * pixel, pixel, Dark, (size + 2) * pixel));
        parts.Add(new FlameBox(at(point.X, point.Y, 2), across, size * pixel, pixel, body, size * pixel));
        parts.Add(new FlameBox(at(point.X, point.Y, 3), across, glint * pixel, pixel, Glint, glint * pixel));
    }

    private static Vector2 Bezier(Vector2 p0, Vector2 p1, Vector2 p2, float u)
    {
        var a = 1f - u;
        return (a * a * p0) + (2f * a * u * p1) + (u * u * p2);
    }

    private static int CountThread()
    {
        var count = 0;
        for (var i = 0; i < ThreadSegments; i++)
        {
            count += i % ThreadPeriod < ThreadKept ? 1 : 0;
        }

        return count;
    }
}
