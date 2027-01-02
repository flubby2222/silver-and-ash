// Auszug aus src/SilverAndAsh.Core/Presentation/ThrowingKnivesPose.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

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
