using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The two drafts of the gate opening (issue #1539): A one heavy pull that hits the stop, B a long one that settles.</summary>
public enum GateDraft
{
    /// <summary>Swing 80 ticks, hits the hinge stop and rebounds.</summary>
    A,

    /// <summary>The rust holds first, swing 132 ticks, runs out without a hit and sags on its hinges.</summary>
    B,
}

/// <summary>
/// PROBE (issue #1539, not for main): the barred gate opening, tick by tick. All transforms are in the space of the gate
/// model (x across the doorway, +x the hinge side, y up, +z the side of the lock and of the player), tick 0 is the key.
/// The leaf swings away from the player, to -z, about an axis at the hinge jamb on its back face.
/// </summary>
public static class GateOpening
{
    public const int JerkTick = 6;          // the shackle springs: "lock opens"
    public const int JerkEndTick = 9;
    public const int FallTick = 10;         // the padlock comes off
    public const int LandTick = 36;         // ... and hits the floor
    public const int LandRestTick = 42;     // ... after one small hop
    public const int BoltTick = 14;         // the bolt starts back
    public const int BoltEndTick = 26;      // ... and clacks against its stop
    public const int TwitchTick = 28;       // the leaf, free of the bolt, gives a little
    public const int TwitchEndTick = 36;
    public const int SwingTick = 42;        // the swing starts (as long as the chest takes to unlatch)
    public const float OpenDegrees = 85f;
    public const float BoltTravel = 0.13f;
    public const float JerkDrop = 0.018f;
    public const float SagDegrees = 0.45f;  // draft B: the weight comes to rest on the hinges

    /// <summary>The hinge axis (vertical), the axis of the pintles of the model (issue #1547): at the outer edge of the leaf,
    /// 2.5 cm behind its back face. The eyes turn on the pins and stay 2 mm clear of the jamb; the pointed top of the leaf
    /// stays clear of the arch (messung.txt in design/proben/grafik/gittertuer-angeln-1547).</summary>
    public static readonly Vector3 Hinge = new(0.835f, 0.42f, -0.07f);

    /// <summary>The axis the probe of issue #1539 turned the old model about (kept for the before/after films).</summary>
    public static readonly Vector3 OldHinge = new(0.846f, 0.42f, -0.065f);

    /// <summary>Middle of the padlock with its shackle, as it hangs.</summary>
    public static readonly Vector3 PadlockMiddle = new(-0.69f, 1.0945f, 0.13f);

    // Where the middle of the fallen padlock lies: a step out towards the player, clear of the jamb, flat on the floor.
    private static readonly Vector3 PadlockRest = new(-0.72f, 0.0395f, 0.31f);

    public static int SwingTicks(GateDraft draft) => draft == GateDraft.A ? 80 : 132;

    /// <summary>The tick the leaf reaches its opening angle: draft A hits the stop here, draft B stands.</summary>
    public static int StopTick(GateDraft draft) => SwingTick + SwingTicks(draft);

    /// <summary>The first tick from which nothing moves any more.</summary>
    public static int RestTick(GateDraft draft) => StopTick(draft) + (draft == GateDraft.A ? 20 : 20);

    /// <summary>
    /// How far the leaf stands open, in degrees. Away from the player is positive.
    /// </summary>
    public static float AngleDegrees(GateDraft draft, int tick)
    {
        if (tick <= TwitchTick)
        {
            return 0f;
        }

        if (tick <= SwingTick)
        {
            // The leaf twitches once when the bolt lets it go, and lies still again before the pull.
            var u = Math.Clamp((tick - TwitchTick) / (float)(TwitchEndTick - TwitchTick), 0f, 1f);
            return 0.6f * MathF.Sin(MathF.PI * u);
        }

        var swing = tick - SwingTick;
        var length = SwingTicks(draft);
        if (swing < length)
        {
            return OpenDegrees * Travelled(draft, swing) / Travelled(draft, length);
        }

        var after = swing - length;
        if (draft == GateDraft.B)
        {
            return OpenDegrees;
        }

        // Iron on iron: back 2.5 degrees, a second small hit, rest.
        if (after < 12)
        {
            return OpenDegrees - (2.5f * MathF.Sin(MathF.PI * after / 12f));
        }

        return after < 20 ? OpenDegrees - (0.6f * MathF.Sin(MathF.PI * (after - 12) / 8f)) : OpenDegrees;
    }

    // The speed of the swing at a moment (in units of the top speed): the shape the squeak follows.
    private static float Speed(GateDraft draft, float t)
    {
        if (draft == GateDraft.A)
        {
            // Heavy start over 0.4 s, then one even pull with a little friction: still 85 % when it hits.
            return t < 24f ? Smooth(t / 24f) : 1f - (0.15f * (t - 24f) / 56f);
        }

        if (t < 4f)
        {
            return 0.55f * MathF.Sin(MathF.PI * t / 4f);   // the rust breaks: one jolt
        }

        if (t < 10f)
        {
            return 0.04f;                                  // ... and holds a moment
        }

        if (t < 46f)
        {
            return 0.04f + (0.96f * Smooth((t - 10f) / 36f));
        }

        return t < 84f ? 1f : 1f - Smooth((t - 84f) / 48f);
    }

    private static float Travelled(GateDraft draft, int ticks)
    {
        var sum = 0f;
        for (var i = 0; i < ticks; i++)
        {
            sum += Speed(draft, i + 0.5f);
        }

        return sum;
    }

    /// <summary>Draft B: how far the free end has sunk on its hinges, in degrees about the leaf's own normal.</summary>
    public static float SagAt(GateDraft draft, int tick)
    {
        if (draft == GateDraft.A)
        {
            return 0f;
        }

        var after = tick - (StopTick(draft) - 10);   // the sag begins while the swing still creeps
        if (after <= 0)
        {
            return 0f;
        }

        if (after < 14)
        {
            var u = after / 14f;
            return SagDegrees * u * u;                       // it drops ...
        }

        return after < 24 ? SagDegrees - (0.1f * MathF.Sin(MathF.PI * (after - 14) / 10f)) : SagDegrees;   // ... and settles
    }

    /// <summary>The leaf and everything fixed to it.</summary>
    public static Matrix4x4 Leaf(GateDraft draft, int tick) => Turned(AngleDegrees(draft, tick), SagAt(draft, tick), Hinge);

    /// <summary>A leaf turned by <paramref name="degrees"/> about the vertical through <paramref name="hinge"/>.</summary>
    public static Matrix4x4 Turned(float degrees, float sagDegrees, Vector3 hinge) =>
        Matrix4x4.CreateTranslation(-hinge)
        * Matrix4x4.CreateRotationZ(Radians(sagDegrees))
        * Matrix4x4.CreateRotationY(-Radians(degrees))
        * Matrix4x4.CreateTranslation(hinge);

    /// <summary>The bolt: slides back towards the hinge side, slow at first, hard at its end.</summary>
    public static Matrix4x4 Bolt(GateDraft draft, int tick)
    {
        var u = Math.Clamp((tick - BoltTick) / (float)(BoltEndTick - BoltTick), 0f, 1f);
        return Matrix4x4.CreateTranslation(BoltTravel * u * u, 0f, 0f) * Leaf(draft, tick);
    }

    /// <summary>The shackle: hangs still, then falls with the padlock.</summary>
    public static Matrix4x4 Bail(int tick) => Fallen(tick);

    /// <summary>The padlock: springs down on its shackle, then falls with it.</summary>
    public static Matrix4x4 Padlock(int tick)
    {
        var u = Math.Clamp((tick - JerkTick) / (float)(JerkEndTick - JerkTick), 0f, 1f);
        return Matrix4x4.CreateTranslation(0f, -JerkDrop * u, 0f) * Fallen(tick);
    }

    // Shackle and padlock as one falling body: it tips forwards onto its face while it falls 1 m, hops once and lies.
    private static Matrix4x4 Fallen(int tick)
    {
        if (tick <= FallTick)
        {
            return Matrix4x4.Identity;
        }

        var u = Math.Clamp((tick - FallTick) / (float)(LandTick - FallTick), 0f, 1f);
        var tip = 90f * Smooth(u);
        var middle = new Vector3(
            float.Lerp(PadlockMiddle.X, PadlockRest.X, u),
            float.Lerp(PadlockMiddle.Y, PadlockRest.Y, u * u),
            float.Lerp(PadlockMiddle.Z, PadlockRest.Z, MathF.Sqrt(u)));
        // Tipping swings its lower end below the fall line near the floor: keep the lowest corner on the floor.
        var tipped = Radians(tip);
        var half = (MathF.Abs(MathF.Cos(tipped)) * 0.1845f) + (MathF.Abs(MathF.Sin(tipped)) * 0.0375f);
        middle.Y = MathF.Max(middle.Y, half + 0.002f);
        if (tick > LandTick)
        {
            var hop = MathF.Sin(MathF.PI * Math.Clamp((tick - LandTick) / (float)(LandRestTick - LandTick), 0f, 1f));
            tip = 90f - (9f * hop);
            tipped = Radians(tip);
            half = (MathF.Abs(MathF.Cos(tipped)) * 0.1845f) + (MathF.Abs(MathF.Sin(tipped)) * 0.0375f);
            middle.Y = MathF.Max(PadlockRest.Y + (0.035f * hop), half + 0.002f);
        }

        return Matrix4x4.CreateTranslation(-PadlockMiddle)
            * Matrix4x4.CreateRotationX(Radians(tip))
            * Matrix4x4.CreateTranslation(middle);
    }

    private static float Smooth(float u) => u * u * (3f - (2f * u));

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
