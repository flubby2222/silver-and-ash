using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The cold flames in the three fire bowls of the teleporter (issue #1575): the flame sprite of the Cleansing Flame
/// (<see cref="FlameLook"/>) - harsh pixels, five frames, a tongue tearing off - in the ramp "Stoff" of the palette, one
/// flame per bowl and one spark rising from each. They move with the world's tick, not with the game's randomness. A
/// dormant teleporter has ash in its bowls and no flame; in use the flames stand higher.
/// <para>
/// The places of the bowls follow design/proben/grafik/teleporter-1575/spiegelkreis.py, which builds the models.
/// </para>
/// </summary>
public static class TeleporterFlames
{
    /// <summary>Height of a flame of an active teleporter, in metres.</summary>
    public const float ActiveHeight = 0.36f;

    /// <summary>Height of a flame of a teleporter in use, in metres.</summary>
    public const float InUseHeight = 0.56f;

    /// <summary>"Stoff" 7: the pale heart of a cold flame.</summary>
    public static (byte R, byte G, byte B) Core { get; } = (168, 181, 199);

    /// <summary>"Stoff" 6: its rim.</summary>
    public static (byte R, byte G, byte B) Rim { get; } = (126, 145, 178);

    /// <summary>"Stoff" 5: its tip and the old sparks.</summary>
    public static (byte R, byte G, byte B) Tip { get; } = (86, 107, 154);

    // The mirrors of the model: angle round the middle (0 = show side) and how much taller than the two at the front.
    private static readonly (float Degrees, float Stretch)[] Mirrors = [(180f, 1.16f), (60f, 1f), (300f, 1f)];

    private const float MirrorDistance = 0.80f;    // ABSTAND: from the middle to the foot of a mirror
    private const float Lean = 3f;                 // NEIGUNG: each mirror leans a little to the middle
    private const float FrameFoot = 0.30f;         // the mirrors are stretched from this height on
    private const float BowlHeight = 2.36f;        // foot of the bowl on the unstretched mirror
    private const float FlameFoot = 0.105f;        // the flame starts this far above the foot of the bowl

    /// <summary>
    /// Where the flames stand, one per bowl, relative to a teleporter that is not turned: the middle of the lower edge of
    /// each flame.
    /// </summary>
    public static IReadOnlyList<Vector3> Feet { get; } = Mirrors.Select(mirror => FootOf(mirror.Degrees, mirror.Stretch)).ToArray();

    /// <summary>
    /// The flames and sparks of a teleporter at <paramref name="position"/> that looks along <paramref name="facing"/> (zero:
    /// not turned), in <paramref name="state"/> at <paramref name="ticks"/> of the world, as boxes facing the eye.
    /// </summary>
    public static IReadOnlyList<FlameBox> Of(Vector3 position, Vector3 facing, TeleporterState state, long ticks, Vector3 eye)
    {
        if (state == TeleporterState.Dormant)
        {
            return [];
        }

        var height = state == TeleporterState.InUse ? InUseHeight : ActiveHeight;
        var turn = Matrix4x4.CreateRotationY(MathF.Atan2(facing.X, facing.Z));
        var (_, rows) = FlameLook.TexelsOf(FlameSize.Large);
        var boxes = new List<FlameBox>();
        for (var i = 0; i < Feet.Count; i++)
        {
            var foot = position + Vector3.Transform(Feet[i], turn);
            var toEye = (eye - foot) with { Y = 0f };
            toEye = toEye.LengthSquared() > 1e-6f ? Vector3.Normalize(toEye) : Vector3.UnitZ;
            var across = new Vector3(-toEye.Z, 0f, toEye.X);
            var distance = Vector3.Distance(eye, foot);
            var texel = FlameLook.TexelAt(height / (rows * FlameLook.Texel), distance);

            // Every flame has its own phase (and the third is mirrored), so no two beat together.
            FlameLook.AddSprite(boxes, FlameSize.Large, FlameLook.FrameOf(i * 2, ticks), i == 2, foot, across, texel, ColourOf);
            AddSpark(boxes, foot + new Vector3(0f, rows * texel, 0f), i, across, ticks, distance);
        }

        return boxes;
    }

    // One spark per flame: it rises from the tip for FlameLook.SparkLife ticks of every round, sideways a little.
    private static void AddSpark(List<FlameBox> boxes, Vector3 tip, int flame, Vector3 across, long ticks, float distance)
    {
        var round = (ticks + ((long)flame * FlameLook.TicksPerSparkRound / Mirrors.Length)) % FlameLook.TicksPerSparkRound;
        if (round >= FlameLook.SparkLife)
        {
            return;
        }

        var age = (float)round / FlameLook.SparkLife;
        var side = (0.03f + (0.05f * age)) * (flame % 2 == 1 ? 1f : -1f);
        var size = MathF.Max(FlameLook.SparkSize, 2f * FlameLook.PixelAt(distance));
        var at = tip + (across * side) + new Vector3(0f, 0.02f + (0.16f * age), 0f);
        boxes.Add(new FlameBox(at, across, size, size, age < 0.6f ? Core : Tip));
    }

    // The steps of a flame sprite (0 core .. 3 tip) in the cold ramp.
    private static (byte R, byte G, byte B) ColourOf(int step) => step switch
    {
        0 or 1 => Core,
        2 => Rim,
        _ => Tip,
    };

    private static Vector3 FootOf(float degrees, float stretch)
    {
        var angle = degrees * MathF.PI / 180f;
        var lean = Lean * MathF.PI / 180f;
        var height = FrameFoot + ((BowlHeight - FrameFoot) * stretch);
        var outwards = MirrorDistance - (MathF.Sin(lean) * height);
        return new Vector3(MathF.Sin(angle) * outwards, (MathF.Cos(lean) * height) + FlameFoot, MathF.Cos(angle) * outwards);
    }
}
