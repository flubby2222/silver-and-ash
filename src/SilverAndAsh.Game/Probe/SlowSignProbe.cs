using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// Probe for issue #1795, never for main: what Gorm shows while stunned. The environment variable SA_SLOWSIGN picks it:
/// empty = as today (sparks over his head), "a" = sinking chevrons at his flanks, "b" = the same sparks sagged to his hips,
/// slow and dragging, "off" = nothing (only to measure against),
/// "leer" = nothing, the timer where it stands today (to measure today's sparks against). Every other enemy keeps the sparks.
/// </summary>
internal static class SlowSignProbe
{
    private static readonly string Mode = (Environment.GetEnvironmentVariable("SA_SLOWSIGN") ?? string.Empty).Trim().ToLowerInvariant();

    private static readonly (byte R, byte G, byte B) Iron5 = (126, 144, 165);

    public static bool Replaces(EnemyStatusReadout readout) =>
        Mode is "a" or "b" or "off" or "leer"
        && readout.Radius == BodySizes.Gorm.Radius
        && readout.Lines.Any(line => line.Form == StatusForm.Sparks);

    // Without the sparks over his head the timer goes back to where it stands without a stun.
    public static IReadOnlyList<EnemyStatusReadout> Adjust(IReadOnlyList<EnemyStatusReadout> readouts) =>
        [.. readouts.Select(readout => Mode != "leer" && Replaces(readout)
            ? readout with { TimerLift = FlameLook.TimerLiftFor(readout.Lines, readout.Radius) }
            : readout)];

    public static void Draw(EnemyStatusReadout readout, long ticks, Vector3 eye)
    {
        var toEye = (eye - readout.Feet) with { Y = 0f };
        toEye = toEye.LengthSquared() > 1e-6f ? Vector3.Normalize(toEye) : Vector3.UnitZ;
        var across = new Vector3(-toEye.Z, 0f, toEye.X);
        if (Mode == "a")
        {
            Chevrons(readout.Feet, toEye, across, ticks);
        }
        else if (Mode == "b")
        {
            DraggedSparks(readout.Feet, toEye, across, ticks);
        }
    }

    // A: two columns of chevrons pointing down, left and right of him, each sinking from shoulder to knee.
    private const int SinkTicks = 96;          // one chevron from top to bottom: 1.6 s
    private const float SinkTop = 2.05f;
    private const float SinkBottom = 0.7f;
    private const float SideOffset = 1.7f;     // metres from his middle: outside his arms as he walks
    private const float Forward = 0.3f;        // hardly towards the eye: an arm that reaches out stays in front
    private const float Step = 0.074f;         // one step of the staircase arm
    private const float Rise = 0.055f;

    private static void Chevrons(Vector3 feet, Vector3 toEye, Vector3 across, long ticks)
    {
        var turn = Matrix4x4.CreateRotationY(MathF.Atan2(-across.Z, across.X));
        for (var side = -1; side <= 1; side += 2)
        {
            for (var chevron = 0; chevron < 2; chevron++)
            {
                var phase = (ticks + (chevron * (SinkTicks / 2))) % SinkTicks / (float)SinkTicks;
                var height = SinkTop + ((SinkBottom - SinkTop) * phase);

                // Grows out of nothing at the top and shrinks away at the bottom, in whole steps, never by fading.
                var arms = 1 + (int)MathF.Round(2f * MathF.Min(1f, MathF.Min(phase, 1f - phase) * 7f));
                var tip = feet + (across * (side * SideOffset)) + (toEye * Forward) + new Vector3(0f, height, 0f);
                for (var k = -arms; k <= arms; k++)
                {
                    var at = tip + (across * (k * Step)) + new Vector3(0f, MathF.Abs(k) * Rise, 0f);
                    var colour = k == 0 ? StunLook.Centre : Math.Abs(k) == 3 ? Iron5 : StunLook.Arms;
                    var box = new Vector3(Step + 0.004f, 0.105f, 0.05f);
                    ShadedBox.DrawGlowing(turn * Matrix4x4.CreateTranslation(at), box, StatusView.Colour(colour));
                }
            }
        }
    }

    // B: the three sparks of the stun, sagged to his belly, one slow turn, each with three squares trailing up behind it.
    private const int DragTicks = 216;         // one turn: 3.6 s (the stun over a head turns once a second)
    private const float DragSide = 1.4f;       // wide to the sides, clear of his arms,
    private const float DragFront = 1.0f;      // close to his belly in front, so no spark swells up in the player's face
    private const float DragHeight = 1.45f;
    private const float Sag = 0.16f;           // each heavy drop of a spark
    private const int SagTicks = 36;
    private const float DragScale = 1.7f;      // size of a spark against the one on a ghoul (on Gorm today: 2.25)

    private static void DraggedSparks(Vector3 feet, Vector3 toEye, Vector3 across, long ticks)
    {
        var turnEye = Matrix4x4.CreateRotationY(MathF.Atan2(-across.Z, across.X));
        var arm = StunLook.ArmLength * DragScale;
        var thick = StunLook.Thickness * DragScale;
        var reach = (thick / 2f) + (arm / 2f);
        var turn = (ticks % DragTicks) / (float)DragTicks;
        for (var spark = 0; spark < StunLook.SparkCount; spark++)
        {
            var angle = MathF.Tau * (turn + (spark / (float)StunLook.SparkCount));

            // Falls quickly and hauls itself up again: a heavy limp, not a swing.
            var beat = (ticks + (spark * 12)) % SagTicks / (float)SagTicks;
            var drop = beat < 0.25f ? beat / 0.25f : 1f - ((beat - 0.25f) / 0.75f);
            var centre = Around(feet, toEye, across, angle, DragHeight - (Sag * drop));

            var arms = StatusView.Colour(StunLook.Arms);
            var crosswise = new Vector3(arm, thick, thick);
            var upright = new Vector3(thick, arm, thick);
            ShadedBox.DrawGlowing(turnEye * Matrix4x4.CreateTranslation(centre + (across * reach)), crosswise, arms);
            ShadedBox.DrawGlowing(turnEye * Matrix4x4.CreateTranslation(centre - (across * reach)), crosswise, arms);
            ShadedBox.DrawGlowing(turnEye * Matrix4x4.CreateTranslation(centre + new Vector3(0f, reach, 0f)), upright, arms);
            ShadedBox.DrawGlowing(turnEye * Matrix4x4.CreateTranslation(centre - new Vector3(0f, reach, 0f)), upright, arms);
            ShadedBox.DrawGlowing(turnEye * Matrix4x4.CreateTranslation(centre), new Vector3(thick), StatusView.Colour(StunLook.Centre));

            for (var link = 1; link <= 3; link++)
            {
                var behind = Around(feet, toEye, across, angle - 0.07f - (link * 0.085f), DragHeight - (Sag * drop) + (link * 0.085f));
                var size = 0.14f - (link * 0.025f);
                var colour = StatusView.Colour(link == 1 ? StunLook.Arms : Iron5);
                ShadedBox.DrawGlowing(turnEye * Matrix4x4.CreateTranslation(behind), new Vector3(size), colour);
            }
        }
    }

    private static Vector3 Around(Vector3 feet, Vector3 toEye, Vector3 across, float angle, float height) =>
        feet + (across * (MathF.Cos(angle) * DragSide)) + (toEye * (MathF.Sin(angle) * DragFront)) + new Vector3(0f, height, 0f);
}
