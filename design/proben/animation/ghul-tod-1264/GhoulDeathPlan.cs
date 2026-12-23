using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Which death a ghoul dies in the probe of issue #1264.</summary>
public enum GhoulDeathStyle
{
    /// <summary>The last reach: one arm gives way, the other still grasps ahead, and the ghoul drops onto its belly.</summary>
    A,

    /// <summary>Knocked off its feet: one side folds, the ghoul tips over it and lies on its flank, drawn together.</summary>
    B,

    /// <summary>Astra's version (rounds 1 and 2 of the issue): rears its head, then slumps straight ahead over its feet, both arms spread.</summary>
    Astra,
}

/// <summary>How a value gets to the next key: like falling (ever faster), like a push that dies away, or softly.</summary>
public enum Ease
{
    Fall,
    Fade,
    Soft,
}

/// <summary>A value over time: at each key's tick it has the key's value. Before the first key it comes from the pose at death.</summary>
public sealed class Track(params (float Tick, float Value, Ease Ease)[] keys)
{
    /// <summary>The value at <paramref name="tick"/>, starting at <paramref name="start"/>.</summary>
    public float At(float tick, float start)
    {
        var (from, value) = (0f, start);
        foreach (var (to, next, ease) in keys)
        {
            if (tick < to)
            {
                var u = (tick - from) / (to - from);
                u = ease switch { Ease.Fall => u * u, Ease.Fade => 1f - ((1f - u) * (1f - u)), _ => u * u * (3f - (2f * u)) };
                return value + ((next - value) * u);
            }

            (from, value) = (to, next);
        }

        return value;
    }
}

/// <summary>One arm or leg.</summary>
/// <param name="Bend">Where the elbow or knee ends up, seen from the line between shoulder and hand (figure's space).</param>
/// <param name="BendTicks">How long it takes to get there.</param>
/// <param name="Spot">Where the hand or foot comes down when it lets go - or when it was in the air at death.</param>
/// <param name="From">When it lets go.</param>
/// <param name="To">When it comes down.</param>
/// <param name="Arch">How high it goes over the straight way.</param>
/// <param name="LetsGo">Whether a hand or foot on the floor lets go at all; otherwise it stays where it is.</param>
public sealed record LimbPlan(Vector3 Bend, float BendTicks, Vector3 Spot, float From, float To, float Arch, bool LetsGo);

/// <summary>The course of a death. Ticks are those of the ordinary ghoul; a larger one falls slower.</summary>
public sealed class GhoulDeathPlan
{
    /// <summary>How high the chest still is above the floor: 1 as at death, 0 on the floor.</summary>
    public required Track Chest { get; init; }

    /// <summary>The same for the hips.</summary>
    public required Track Hips { get; init; }

    public required Track Yaw { get; init; }

    /// <summary>The trunk around its long axis in degrees: positive tips onto the side -x.</summary>
    public required Track Roll { get; init; }

    public required Track Side { get; init; }

    public required Track Ahead { get; init; }

    public required Track HeadLift { get; init; }

    public required Track HeadYaw { get; init; }

    public required Track HeadRoll { get; init; }

    public required Track Jaw { get; init; }

    /// <summary>Arm -x, arm +x, leg -x, leg +x.</summary>
    public required LimbPlan[] Limbs { get; init; }

    public static GhoulDeathPlan Of(GhoulDeathStyle style) => style switch
    {
        GhoulDeathStyle.A => LastReach,
        GhoulDeathStyle.B => Tipped,
        _ => Slumped,
    };

    private static GhoulDeathPlan LastReach => new()
    {
        Chest = new((6, 0.96f, Ease.Fade), (21, 0f, Ease.Fall), (24, 0.03f, Ease.Fade), (27, 0f, Ease.Fall), (32, 0.02f, Ease.Soft), (38, 0.012f, Ease.Soft)),
        Hips = new((11, 0.97f, Ease.Soft), (29, 0f, Ease.Fall), (32, 0.012f, Ease.Fade), (35, 0f, Ease.Fall)),
        Yaw = new((21, -10f, Ease.Soft), (32, -14f, Ease.Fade)),
        Roll = new((10, -16f, Ease.Soft), (21, -24f, Ease.Fall), (34, -9f, Ease.Soft)),
        Side = new((24, 0.05f, Ease.Soft)),
        Ahead = new((21, 0.17f, Ease.Soft), (30, 0.22f, Ease.Fade)),
        HeadLift = new((9, 14f, Ease.Fade), (22, 4f, Ease.Soft), (29, -40f, Ease.Fall), (33, -34f, Ease.Fade), (37, -40f, Ease.Fall)),
        HeadYaw = new((14, 0f, Ease.Soft), (30, 52f, Ease.Soft)),
        HeadRoll = new((14, 0f, Ease.Soft), (30, -10f, Ease.Soft)),
        Jaw = new((9, -28f, Ease.Fade), (30, -14f, Ease.Soft)),
        Limbs =
        [
            new(new(-1f, 0.15f, 0f), 24f, new(-0.24f, 0f, 1.0f), 4f, 19f, 0.12f, true),
            new(new(1f, 0.1f, -0.7f), 18f, new(0.42f, 0f, 0.62f), 0f, 14f, 0f, false),
            new(new(-1f, 0f, 0.5f), 28f, new(-0.2f, 0f, -0.5f), 0f, 14f, 0f, false),
            new(new(1f, 0f, 0.2f), 30f, new(0.16f, 0f, -0.55f), 0f, 14f, 0f, false),
        ],
    };

    private static GhoulDeathPlan Tipped => new()
    {
        Chest = new((5, 0.98f, Ease.Fade), (19, 0f, Ease.Fall), (22, 0.05f, Ease.Fade), (25, 0f, Ease.Fall)),
        Hips = new((9, 1.14f, Ease.Soft), (26, 0f, Ease.Fall), (28, 0.05f, Ease.Fade), (31, 0f, Ease.Fall)),
        Yaw = new((25, 12f, Ease.Soft)),
        Roll = new((25, 80f, Ease.Fall), (31, 86f, Ease.Fade), (46, 74f, Ease.Soft)),
        Side = new((25, -0.16f, Ease.Fall), (32, -0.18f, Ease.Fade)),
        Ahead = new((25, 0.02f, Ease.Soft)),
        HeadLift = new((12, -6f, Ease.Soft), (30, -10f, Ease.Soft)),
        HeadYaw = new((14, 20f, Ease.Soft), (32, -50f, Ease.Fall)),
        HeadRoll = new((14, 14f, Ease.Fade), (27, -32f, Ease.Fall), (32, -26f, Ease.Fade), (36, -32f, Ease.Fall)),
        Jaw = new((8, -26f, Ease.Fade), (32, -12f, Ease.Soft)),
        Limbs =
        [
            new(new(-0.2f, -0.4f, 1f), 16f, new(-0.18f, 0f, 0.92f), 3f, 17f, 0.03f, true),
            new(new(1f, -0.6f, 0.1f), 30f, new(0.34f, 0f, 0.55f), 3f, 32f, 0.16f, true),
            new(new(1f, -0.2f, 0.4f), 22f, new(-0.22f, 0f, -0.78f), 5f, 20f, 0.04f, true),
            new(new(0.6f, -0.5f, 1f), 30f, new(0.3f, 0f, -0.42f), 0f, 16f, 0f, false),
        ],
    };

    // Timing, way ahead, head and where hands and feet end up are read from Astra's frames (GhoulDeathAstra), without the 14 ticks
    // it stands still there; both sides are the same.
    private static GhoulDeathPlan Slumped => new()
    {
        Chest = new((9, 1f, Ease.Soft), (25, 0.045f, Ease.Fall), (28, 0.07f, Ease.Fade), (31, 0.045f, Ease.Fall)),
        Hips = new((9, 1.02f, Ease.Soft), (26, 0f, Ease.Fall), (29, 0.03f, Ease.Fade), (32, 0f, Ease.Fall)),
        Yaw = new((14, 0f, Ease.Soft)),
        Roll = new((14, 0f, Ease.Soft)),
        Side = new((14, 0f, Ease.Soft)),
        Ahead = new((25, 0.57f, Ease.Soft), (32, 0.62f, Ease.Fade)),
        HeadLift = new((7, 21f, Ease.Soft), (13, 14f, Ease.Soft), (27, -22f, Ease.Soft), (42, -33f, Ease.Fall)),
        HeadYaw = new((14, 0f, Ease.Soft), (42, 20f, Ease.Soft)),
        HeadRoll = new((14, 0f, Ease.Soft)),
        Jaw = new((6, -36f, Ease.Soft), (14, -34f, Ease.Soft), (42, -16f, Ease.Soft)),
        Limbs =
        [
            new(new(-1f, 0.1f, -0.9f), 22f, new(-0.5f, 0f, 1.12f), 3f, 21f, 0.05f, true),
            new(new(1f, 0.1f, -0.9f), 22f, new(0.5f, 0f, 1.12f), 3f, 21f, 0.05f, true),
            new(new(-0.8f, -0.6f, 0f), 26f, new(-0.22f, 0f, -0.4f), 0f, 14f, 0f, false),
            new(new(0.8f, -0.6f, 0f), 26f, new(0.22f, 0f, -0.4f), 0f, 14f, 0f, false),
        ],
    };
}
