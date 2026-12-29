using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The form of the flash in one eye (issue #1087): a small core with four thin rays. The long one runs outwards along the
/// line of the eyes and rises a little, so that the pair looks angry; the one towards the nose ends before it, the one
/// downwards before the mouth. Near by the flash grows with the enemy; from a few metres on it keeps its size in the
/// picture (a picture line at one metre is <see cref="LinePerMetre"/> metres high), or it would be lost at 8 m.
/// All lengths in metres in the plane of the eye, x to the right and y up in the picture. No window needed.
/// </summary>
public static class CounterStarShape
{
    /// <summary>The number of corners of an outline: tip and notch in turn.</summary>
    public const int Corners = 8;

    /// <summary>How high one line of the picture is per metre of distance.</summary>
    public static float LinePerMetre { get; } = 2f * MathF.Tan(CameraFrame.FieldOfViewDegrees * MathF.PI / 360f) / CameraFrame.PictureHeight;

    // How far each ray reaches near by, as a part of the face, and in lines of the picture far away.
    private static readonly (float Metres, float Lines) Outwards = (0.085f, 8f);
    private static readonly (float Metres, float Lines) Upwards = (0.065f, 5f);
    private static readonly (float Metres, float Lines) Downwards = (0.034f, 2.5f);

    // The core, to the notches between the rays; the rim lies round it.
    private static readonly (float Metres, float Lines) Core = (0.008f, 1.1f);
    private static readonly (float Metres, float Lines) Rim = (0.004f, 0.7f);

    // The ray towards the nose takes up at most this share of the way to the middle between the eyes.
    private const float TowardsNose = 0.6f;
    private const float RiseRadians = 0.26f;

    /// <summary>
    /// The outlines of the flash in the eye at <paramref name="eye"/> whose neighbour is at <paramref name="other"/> (the
    /// same point for an enemy with one eye), both as seen in the picture, <paramref name="distance"/> metres away, the rays
    /// at <paramref name="size"/> (<see cref="CounterStar.Size"/>): <paramref name="heart"/> bright, <paramref name="rim"/>
    /// round it, each <see cref="Corners"/> corners round the eye.
    /// </summary>
    public static void Outline(Vector2 eye, Vector2 other, float distance, float scale, float size, Span<Vector2> heart, Span<Vector2> rim)
    {
        float Length((float Metres, float Lines) of) => MathF.Max(of.Metres * scale, of.Lines * LinePerMetre * distance);

        // Outwards is away from the other eye; one eye alone, or two behind each other, flash straight to both sides.
        var apart = eye - other;
        var gap = apart.Length();
        var pair = gap > 0.01f * scale;
        var side = !pair || apart.X >= 0f ? 1f : -1f;
        var outwards = pair ? apart / gap : Vector2.UnitX;
        var upwards = new Vector2(-outwards.Y, outwards.X) * side;

        var core = Length(Core);
        var edge = Length(Rim);
        var outer = Length(Outwards);
        var inner = pair ? MathF.Min(gap / 2f * TowardsNose, outer) : outer;
        var (sin, cos) = pair ? MathF.SinCos(RiseRadians) : (0f, 1f);
        var rising = (outwards * cos) + (upwards * sin);

        ReadOnlySpan<Vector2> ways = [rising, upwards, -outwards, -upwards];
        ReadOnlySpan<float> reaches = [outer, Length(Upwards), inner, Length(Downwards)];
        for (var ray = 0; ray < ways.Length; ray++)
        {
            var tip = core + (MathF.Max(0f, reaches[ray] - core) * size);
            var notch = Vector2.Normalize(ways[ray] + ways[(ray + 1) % ways.Length]);
            heart[ray * 2] = eye + (ways[ray] * tip);
            heart[(ray * 2) + 1] = eye + (notch * core);
            rim[ray * 2] = eye + (ways[ray] * (tip + (edge * 1.6f)));
            rim[(ray * 2) + 1] = eye + (notch * (core + edge));
        }
    }
}
