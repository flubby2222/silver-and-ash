using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

// Probe of issue #1379, round 9 (not for main): the club and the whip each with a motion of their own, instead of the
// axe's swing. The rest pose, fist, sleeve and forearm are those of round 8 (AxeHoldProbe); only the movement is new.
// A pose is the rest pose turned about the grip (the wrist) and about a point near the elbow (the arm), moved and
// drawn towards the eye (which keeps the picture and keeps the hand within reach). Drawing only: timing, reach and
// damage stay in Core.
internal sealed class SwingProbe
{
    /// <summary>Degrees about a point near the elbow (pitch: head forward and down; roll: head to the left; yaw), metres, towards the eye.</summary>
    internal readonly record struct Key(float Wp, float Wr, float Wy, float Mx, float My, float Mz, float K)
    {
        public static Key Rest { get; } = new(0, 0, 0, 0, 0, 0, 1);

        public static Key Lerp(Key a, Key b, float u) => new(
            a.Wp + ((b.Wp - a.Wp) * u), a.Wr + ((b.Wr - a.Wr) * u), a.Wy + ((b.Wy - a.Wy) * u),
            a.Mx + ((b.Mx - a.Mx) * u), a.My + ((b.My - a.My) * u), a.Mz + ((b.Mz - a.Mz) * u),
            a.K + ((b.K - a.K) * u));

        // The hand sinks a little further under the weight of the weapon.
        public Key Sunk(float pitch, float drop) => this with { Wp = Wp + pitch, My = My - drop };
    }

    // Where the hand and sleeve turn (camera space): behind the cuff, so the forearm stays low and hand, cuff and forearm
    // keep their line (no kink at the wrist).
    private static readonly Vector3 Elbow = new(-0.24f, -0.14f, 0.05f);

    // Club: heavy. Quick: short cock back, the head tips forward into the hit, sinks with its weight, comes back slowly.
    private static readonly Key ClubCock = new(-12.9f, 6.9f, -6.2f, -0.023f, -0.069f, 0.043f, 0.99f);
    private static readonly Key ClubHit = new(24.6f, -23.3f, 0.8f, 0.053f, 0.067f, 0.06f, 0.978f);
    private static readonly Key ClubWind = new(-19.1f, 15.6f, -16.0f, 0.046f, -0.129f, 0.024f, 1.094f);
    private static readonly Key ClubChargedHit = new(22.3f, -31.1f, -1.7f, 0.083f, 0.078f, 0.037f, 1.028f);

    // Whip: light. The wrist cocks, throws, jerks back at the crack, then hangs after the falling lash.
    private static readonly Key WhipCock = new(-17.8f, 5.3f, -9.3f, -0.016f, -0.104f, 0.107f, 0.968f);
    private static readonly Key WhipThrow = new(19.4f, -8.7f, 7.3f, 0.031f, 0.051f, 0.026f, 1.043f);
    private static readonly Key WhipCrack = new(8.1f, -10.5f, -2.8f, 0.041f, 0.019f, 0.036f, 1.024f);
    private static readonly Key WhipDrop = new(22.4f, -18.3f, -0.5f, -0.005f, 0.009f, 0.135f, 0.839f);
    private static readonly Key WhipWind = new(-12.8f, 15.1f, -19.3f, 0.024f, -0.135f, 0.08f, 0.961f);

    private float _lastSwing = 1f;
    private float _lastWindUp;
    private float _latch;

    /// <summary>Remembers how far the weapon was drawn back when a swing begins.</summary>
    public void Step(float swing, float windUp)
    {
        if (swing < _lastSwing)
        {
            _latch = _lastWindUp;
        }

        _lastSwing = swing;
        _lastWindUp = windUp;
    }

    /// <summary>The pose of the weapon at <paramref name="swing"/> of the swing (1: not swinging).</summary>
    public Key Pose(WeaponKind kind, float swing, float windUp) =>
        kind == WeaponKind.Whip ? Whip(swing, windUp) : Club(swing, windUp);

    private Key Club(float s, float windUp)
    {
        if (s >= 1f)
        {
            return Key.Lerp(Key.Rest, ClubWind, windUp);
        }

        var charged = Smooth((_latch - 0.3f) / 0.6f);
        var start = Key.Lerp(Key.Rest, ClubWind, _latch);
        var cock = Key.Lerp(ClubCock, start, charged);
        var hit = Key.Lerp(ClubHit, ClubChargedHit, charged);
        var sag = hit.Sunk(6f, 0.003f + 0.002f * charged);
        var cocked = 0.11f * (1f - charged);
        if (s < cocked)
        {
            return Key.Lerp(start, cock, Smooth(s / cocked));
        }

        if (s < WeaponPose.StrikeEnd)
        {
            // Speeds up into the hit: the weight falls.
            return Key.Lerp(cock, hit, MathF.Pow((s - cocked) / (WeaponPose.StrikeEnd - cocked), 1.35f));
        }

        if (s < 0.50f)
        {
            // Stands in the hit and sinks under its own weight.
            var u = (s - WeaponPose.StrikeEnd) / (0.50f - WeaponPose.StrikeEnd);
            return Key.Lerp(hit, sag, 1f - ((1f - u) * (1f - u)));
        }

        // Dragged back up: slow to start.
        var back = (s - 0.50f) / 0.50f;
        return Key.Lerp(sag, Key.Lerp(Key.Rest, ClubWind, windUp), Smooth(MathF.Pow(back, 1.3f)));
    }

    private Key Whip(float s, float windUp)
    {
        if (s >= 1f)
        {
            return Key.Lerp(Key.Rest, WhipWind, windUp);
        }

        var charged = Smooth((_latch - 0.3f) / 0.6f);
        var start = Key.Lerp(Key.Rest, WhipWind, _latch);
        var cock = Key.Lerp(WhipCock, start, charged);
        if (s < 0.16f)
        {
            return Key.Lerp(start, cock, Smooth(s / 0.16f));
        }

        if (s < 0.32f)
        {
            var u = (s - 0.16f) / 0.16f;
            return Key.Lerp(cock, WhipThrow, u * u);
        }

        if (s < 0.40f)
        {
            return Key.Lerp(WhipThrow, Key.Lerp(WhipThrow, WhipCrack, 0.25f), Smooth((s - 0.32f) / 0.08f));
        }

        if (s < 0.46f)
        {
            // The crack: the wrist stops dead and jerks back.
            var u = (s - 0.40f) / 0.06f;
            return Key.Lerp(Key.Lerp(WhipThrow, WhipCrack, 0.25f), WhipCrack, 1f - ((1f - u) * (1f - u)));
        }

        if (s < 0.68f)
        {
            return Key.Lerp(WhipCrack, WhipDrop, Smooth((s - 0.46f) / 0.22f));
        }

        return Key.Lerp(WhipDrop, Key.Lerp(Key.Rest, WhipWind, windUp), Smooth((s - 0.68f) / 0.32f));
    }

    /// <summary>The camera-space turn and move of <paramref name="key"/>: hand, sleeve and weapon move as one.</summary>
    public static Matrix4x4 Motion(Key key)
    {
        var turn = Matrix4x4.CreateRotationZ(Rad(key.Wr)) * Matrix4x4.CreateRotationX(Rad(key.Wp)) *
            Matrix4x4.CreateRotationY(Rad(key.Wy));
        return Matrix4x4.CreateTranslation(-Elbow) * turn * Matrix4x4.CreateTranslation(Elbow) *
            Matrix4x4.CreateTranslation(key.Mx, key.My, key.Mz) * Matrix4x4.CreateScale(key.K);
    }

    private static float Smooth(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
