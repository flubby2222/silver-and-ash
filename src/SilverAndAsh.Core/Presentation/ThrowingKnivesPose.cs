using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The throwing knives out of the hand: in flight and stuck (issue #821). The hand that holds and throws them is
/// <see cref="KnifeHandPose"/>; it holds the same model.
/// </summary>
public static class ThrowingKnivesPose
{
    /// <summary>The knife, in the hand, in flight and in what it sticks in.</summary>
    public const string KnifeFile = "throwing_knife.glb";

    /// <summary>The one part of the file; its origin is the base of the blade, the tip points to +z.</summary>
    public const string Knife = "knife";

    /// <summary>The file is 1.8 times as large as the knife is in the world (the scale of all weapons in the hand).</summary>
    public const float FileScale = 1.8f;

    /// <summary>How many knives the hand holds at most.</summary>
    public const int Count = 3;

    /// <summary>
    /// Out of the hand - in flight and stuck - the knife is drawn this many times its size (issue #831: at its real size
    /// it was hard to find in the picture). Only the drawing: the knife hits as a line, as before. The knives in the hand
    /// keep their size.
    /// </summary>
    public const float ThrownScale = 1.5f;

    /// <summary>A knife in flight turns this far around its cross axis per metre (degrees; 40 per tick at the 0.5 m a tick of balance.json).</summary>
    public const float SpinDegreesPerMetre = 80f;

    /// <summary>This much of the blade is in what the knife sticks in, at its real size (metres; drawn: <see cref="ThrownStuckDepth"/>).</summary>
    public const float StuckDepth = 0.055f;

    /// <summary>A stuck knife's handle hangs this far up from the way it flew (degrees) ...</summary>
    public const float StuckDroopDegrees = 24f;

    /// <summary>... and this far to one side (degrees).</summary>
    public const float StuckYawDegrees = 20f;

    /// <summary>From the base of the blade to the tip (metres in the world; the file's 0.2108 by <see cref="FileScale"/>, tested).</summary>
    public const float BladeLength = 0.1171f;

    /// <summary>From the base of the blade to the tip as the knife is drawn out of the hand (<see cref="ThrownScale"/>).</summary>
    public const float ThrownBladeLength = BladeLength * ThrownScale;

    /// <summary>This much of the blade is in what the knife sticks in, as it is drawn (<see cref="ThrownScale"/>): the same share of the blade as at its real size.</summary>
    public const float ThrownStuckDepth = StuckDepth * ThrownScale;

    /// <summary>The file has the one part.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } = [new(Knife, null)];

    /// <summary>
    /// The whole knife from its file into the world in flight: flying along <paramref name="direction"/> (length 1), its
    /// tip at <paramref name="point"/> whenever it points ahead, and tumbling around the base of its blade, tip over
    /// handle: the less <paramref name="rangeLeft"/> (the metres it may still fly), the further
    /// (<see cref="SpinDegreesPerMetre"/>).
    /// </summary>
    public static Matrix4x4 Flying(Vector3 point, Vector3 direction, float rangeLeft) =>
        Matrix4x4.CreateScale(ThrownScale / FileScale) *
        Flat *
        Matrix4x4.CreateRotationX(Radians(-rangeLeft * SpinDegreesPerMetre)) *
        Matrix4x4.CreateTranslation(0f, 0f, -ThrownBladeLength) *
        Along(direction) *
        Matrix4x4.CreateTranslation(point);

    /// <summary>
    /// The whole knife from its file into the world where it sticks: <see cref="ThrownStuckDepth"/> of the blade beyond
    /// <paramref name="point"/> (where it hit) along <paramref name="direction"/> (the way it flew, length 1), the handle
    /// hanging up and to one side - to which side follows <paramref name="id"/>, so knives side by side differ.
    /// </summary>
    public static Matrix4x4 Stuck(Vector3 point, Vector3 direction, int id)
    {
        var side = (id & 1) == 0 ? 1f : -1f;
        return Matrix4x4.CreateTranslation(0f, 0f, -BladeLength * FileScale) *
            Matrix4x4.CreateScale(ThrownScale / FileScale) *
            Flat *
            Matrix4x4.CreateRotationX(Radians(StuckDroopDegrees)) *
            Matrix4x4.CreateRotationY(Radians(StuckYawDegrees * side)) *
            Matrix4x4.CreateTranslation(0f, 0f, ThrownStuckDepth) *
            Along(direction) *
            Matrix4x4.CreateTranslation(point);
    }

    // ---- waits for the decision in issue #1459 ----------------------------------------------------------------------
    // The fan of cut-off knives in the sleeve, replaced by the hand of KnifeHandPose. The game does not use it any more.
    // Four tests still check it and have no counterpart in the new hand; whether they may go is for the human to decide.
    // Until then this is what they need, unchanged (the whole fan: design/archiv/code/wurfmesser-1459).

    /// <summary>Waits for the decision in issue #1459, not used by the game: the knife cut off behind the cuff's lid.</summary>
    public const string HandFile = "throwing_knife_hand.glb";

    /// <summary>Waits for the decision in issue #1459, not used by the game: the sleeve the fan stood in.</summary>
    public const string SleeveFile = WeaponPose.OldHandFile;

    /// <summary>Waits for the decision in issue #1459, not used by the game: the fan at rest (degrees).</summary>
    public const float FanRestDegrees = 17f;

    /// <summary>Waits for the decision in issue #1459, not used by the game: the fan freshly drawn in a reload (degrees).</summary>
    public const float FanClosedDegrees = 16f;

    private const float FanPitchDegrees = 44f;
    private const float FanRollDegrees = 6f;
    private const float FanDepth = 0.012f * FileScale;
    private const float FanPivot = 0.062f * FileScale;
    private const float FanOffset = 0.008f * FileScale;
    private const float FanStagger = 0.006f * FileScale;

    /// <summary>
    /// Waits for the decision in issue #1459, not used by the game: knife <paramref name="index"/> of the fan (0 right,
    /// 1 middle, 2 left) from its file into the sleeve's file space, the fan open by <paramref name="fanDegrees"/>, the
    /// knife drawn <paramref name="scale"/> of its size.
    /// </summary>
    public static Matrix4x4 InSleeve(int index, float fanDegrees, float scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return Matrix4x4.CreateTranslation(0f, 0f, FanDepth) * Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(0f, 0f, -FanDepth) *
            Matrix4x4.CreateTranslation(FanStagger * index, 0f, 0f) *
            Matrix4x4.CreateRotationZ(Radians(-90f)) *
            Matrix4x4.CreateTranslation(0f, 0f, FanPivot) *
            Matrix4x4.CreateRotationY(Radians(fanDegrees * (index - 1))) *
            Matrix4x4.CreateTranslation(0f, 0f, FanDepth - FanPivot) *
            Matrix4x4.CreateRotationX(Radians(-FanPitchDegrees)) *
            Matrix4x4.CreateRotationZ(Radians(-FanRollDegrees)) *
            Matrix4x4.CreateTranslation(FanOffset, 0f, 0f);
    }

    // ---- end of what waits for the decision in issue #1459 ------------------------------------------------------------

    // Out of the hand the knife lies flat: its broad side up and down (in the file it stands on edge). So the thrower,
    // who looks along the flight, sees the broad side whenever the knife tumbles or hangs - on edge it would be a line
    // 4 mm thin.
    private static readonly Matrix4x4 Flat = Matrix4x4.CreateRotationZ(Radians(90f));

    // A turn that brings +z onto `direction` and keeps +y as far up as it goes (straight up or down: any side will do).
    private static Matrix4x4 Along(Vector3 direction)
    {
        var forward = Vector3.Normalize(direction);
        var across = Vector3.Cross(Vector3.UnitY, forward);
        var right = across.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(across);
        var up = Vector3.Cross(forward, right);
        return new Matrix4x4(
            right.X, right.Y, right.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            forward.X, forward.Y, forward.Z, 0f,
            0f, 0f, 0f, 1f);
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
