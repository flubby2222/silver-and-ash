using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE issue #1103, NOT FOR MAIN: the swing of the upright axe with the gloved fist (accepted rest pose of #1064).
/// Sleeve, fist and axe are one rigid unit; a swing is that unit turned about a point near the elbow and moved, so the
/// forearm never bends against the cuff. On only if AXT_MODELL names the composed axe-and-fist model. AXT_SCHWUNG=heute
/// draws the old swing with the same rest pose (the comparison), AXT_KEYS overrides poses for tuning, AXT_LOG writes the
/// drawn matrices (camera space) per picture.
/// </summary>
internal static class AxeSwingProbe
{
    /// <summary>
    /// A pose as a move away from the pose of #1064: degrees about the elbow (pitch, roll, yaw), metres, scale about the
    /// eye, and the twist of the forearm: degrees about the haft of the resting axe (pronation). The twist keeps the haft
    /// where it is and turns cuff and wrist round it.
    /// </summary>
    internal readonly record struct Key(float Pitch, float Roll, float Yaw, float X, float Y, float Z, float Scale, float Twist = 0f)
    {
        public static Key None => new(0f, 0f, 0f, 0f, 0f, 0f, 1f);

        public static Key Lerp(Key a, Key b, float t) => new(
            float.Lerp(a.Pitch, b.Pitch, t), float.Lerp(a.Roll, b.Roll, t), float.Lerp(a.Yaw, b.Yaw, t),
            float.Lerp(a.X, b.X, t), float.Lerp(a.Y, b.Y, t), float.Lerp(a.Z, b.Z, t), float.Lerp(a.Scale, b.Scale, t),
            float.Lerp(a.Twist, b.Twist, t));
    }

    private static readonly string? ModelFile = Environment.GetEnvironmentVariable("AXT_MODELL");
    private static readonly bool Today = Environment.GetEnvironmentVariable("AXT_SCHWUNG") == "heute";
    private static readonly string? LogFile = Environment.GetEnvironmentVariable("AXT_LOG");

    public static string? ModelPath => ModelFile;

    public static bool Active => ModelFile is not null;

    public static bool Logs => LogFile is not null;

    // The unit of the accepted rest pose (#1064): whole pose shifted, the axe with the fist fixed in the sleeve.
    private static readonly Vector3 Shift = new(-0.10f, -0.04f, 0f);

    private static readonly Matrix4x4 FistInSleeve = new(
        0.07391530796264974f, 0.20308063957941427f, -0.8065480649513718f, 0f,
        -0.7846433383562336f, 0.2855868196769334f, 0f, 0f,
        0.27585568477370914f, 0.7579072649439581f, 0.21611390266060487f, 0f,
        -0.047770106716494884f, 0.026638148080299434f, 0.1337293714059227f, 1f);

    private static readonly Vector3 Elbow = new(-0.24f, -0.14f, 0.05f);

    // The poses of round 2 (see the delivery folder, runde2/skripte, for how they were found: head position and haft
    // angle on screen as targets, the edge leading, the cuff and the fist above the HUD bar, the forearm rising from the
    // lower left, clear of the pistol, within reach). "rest" raises the accepted grip of #1064 into the first-person rules of the art bible.
    private static readonly Dictionary<string, Key> Keys = ReadKeys(new()
    {
        ["rest"] = new(0f, 13f, 0f, 0f, 0.04f, 0f, 1f),
        ["cock"] = new(-2.271f, 37.069f, 12.527f, -0.014f, 0.046f, 0.014f, 1.003f, 4.663f),
        ["wind"] = new(-9.73f, 50.995f, 14.768f, -0.021f, 0.014f, 0.007f, 0.995f, 1.901f),
        ["hit"] = new(-22.465f, -22.161f, -13.742f, 0.091f, -0.071f, 0.083f, 0.977f, 20.598f),
        ["chit"] = new(-20.697f, -25.484f, -8.377f, 0.058f, -0.058f, 0.068f, 0.989f, 12.777f),
    });

    private static float _lastSwing = 1f;
    private static float _lastWindUp;
    private static float _latch;
    private static Key _last = Keys["rest"];
    private static Key _from = Keys["rest"];

    // The haft of the resting axe in camera space (file (0,0,0) and (0,0,0.28)): the twist turns round this line.
    private static readonly Vector3 HaftFoot = OnHaft(0f);
    private static readonly Vector3 HaftAxis = Vector3.Normalize(OnHaft(0.28f) - OnHaft(0f));
    private static int _picture;

    /// <summary>The sleeve's pose (file -> camera space, unshrunk) and the turn of its forearm in this picture.</summary>
    public static (Matrix4x4 Sleeve, Matrix4x4 Forearm) Sleeve(float swing, float windUp, float tremble, Vector3 forearmPivot)
    {
        if (Today)
        {
            var t = WeaponPose.SwingCurve(swing);
            var pose = WeaponPose.Blade(t, windUp, tremble) * Matrix4x4.CreateTranslation(Shift);
            var rest = WeaponPose.Blade(0f, 0f, 0f) * Matrix4x4.CreateTranslation(Shift);
            return (pose, WeaponPose.ForearmTurn(pose, rest, forearmPivot, WeaponPose.BladeShoulder));
        }

        var unit = WeaponPose.Blade(0f, 0f, tremble) * Matrix4x4.CreateTranslation(Shift) * Motion(Step(swing, windUp));
        return (unit, Matrix4x4.Identity);
    }

    /// <summary>The axe with the fist, from its file into camera space: rigid on the sleeve.</summary>
    public static Matrix4x4 Weapon(Matrix4x4 sleeve) => FistInSleeve * sleeve;

    private static Vector3 OnHaft(float z) => Vector3.Transform(
        new Vector3(0f, 0f, z), FistInSleeve * WeaponPose.Blade(0f, 0f, 0f) * Matrix4x4.CreateTranslation(Shift));

    private static Matrix4x4 Motion(Key k)
    {
        const float Deg = MathF.PI / 180f;
        return Matrix4x4.CreateTranslation(-HaftFoot) *
            Matrix4x4.CreateFromAxisAngle(HaftAxis, k.Twist * Deg) *
            Matrix4x4.CreateTranslation(HaftFoot) *
            Matrix4x4.CreateTranslation(-Elbow) *
            Matrix4x4.CreateRotationZ(k.Roll * Deg) *
            Matrix4x4.CreateRotationX(k.Pitch * Deg) *
            Matrix4x4.CreateRotationY(k.Yaw * Deg) *
            Matrix4x4.CreateTranslation(Elbow) *
            Matrix4x4.CreateTranslation(k.X, k.Y, k.Z) *
            Matrix4x4.CreateScale(k.Scale);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - ((1f - t) * (1f - t));
    }

    // Shares of the swing's time (0.56 s = 33.6 ticks; the hit is at StrikeEnd = tick 8.4).
    private const float CockEnd = 0.09f;       // ticks 0..3: gather
    private const float BiteEnd = 0.34f;       // ticks 8.4..11.4: the head carries on through, down
    private const float HeldEnd = 0.41f;       // ticks 11.4..14: it hangs there, heavy
    private const float SettleAt = 0.78f;      // ticks 14..26: hauled back, past rest ...
                                               // ticks 26..34: ... and settling into the hand

    private static Key Step(float swing, float windUp)
    {
        if (swing < _lastSwing)
        {
            _latch = _lastWindUp;
            _from = _last;
        }

        _lastSwing = swing;
        _lastWindUp = windUp;

        var rest = Key.Lerp(Keys["rest"], Keys["wind"], windUp);
        if (swing >= 1f)
        {
            return _last = rest;
        }

        var charged = Smooth((_latch - 0.3f) / 0.6f);
        var wind = Keys["wind"];
        // A charged swing gathers a little further back than it was held: the last heave before it falls.
        var cocked = Key.Lerp(Keys["cock"], Key.Lerp(Keys["rest"], wind, 1.1f), charged);
        var hit = Key.Lerp(Keys["hit"], Keys["chit"], charged);
        var bite = hit with
        {
            Pitch = hit.Pitch + float.Lerp(7f, 5f, charged),
            Roll = hit.Roll - float.Lerp(12f, 15f, charged),
            Y = hit.Y - float.Lerp(0.008f, 0.003f, charged),
        };
        var held = bite with { Pitch = bite.Pitch + 1.5f, Y = bite.Y - 0.004f };
        var past = Key.Lerp(Keys["rest"], Keys["cock"], float.Lerp(0.22f, 0.3f, charged));

        Key key;
        if (swing < CockEnd)
        {
            key = Key.Lerp(_from, cocked, EaseOut(swing / CockEnd));
        }
        else if (swing < WeaponPose.StrikeEnd)
        {
            var u = (swing - CockEnd) / (WeaponPose.StrikeEnd - CockEnd);
            key = Key.Lerp(cocked, hit, MathF.Pow(u, 1.7f));
        }
        else if (swing < BiteEnd)
        {
            key = Key.Lerp(hit, bite, EaseOut((swing - WeaponPose.StrikeEnd) / (BiteEnd - WeaponPose.StrikeEnd)));
        }
        else if (swing < HeldEnd)
        {
            key = Key.Lerp(bite, held, Smooth((swing - BiteEnd) / (HeldEnd - BiteEnd)));
        }
        else if (swing < SettleAt)
        {
            // Hauled back with weight: slow off the mark, the path sagging under it.
            var u = (swing - HeldEnd) / (SettleAt - HeldEnd);
            var back = Smooth(u);
            key = Key.Lerp(held, past, back);
            key = key with { Y = key.Y - (0.006f * MathF.Sin(MathF.PI * back)) };
        }
        else
        {
            key = Key.Lerp(past, rest, Smooth((swing - SettleAt) / (1f - SettleAt)));
        }

        return _last = key;
    }

    private static Dictionary<string, Key> ReadKeys(Dictionary<string, Key> keys)
    {
        foreach (var entry in (Environment.GetEnvironmentVariable("AXT_KEYS") ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split('=');
            var v = parts[1].Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            keys[parts[0]] = new Key(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v.Length > 7 ? v[7] : 0f);
        }

        return keys;
    }

    /// <summary>One line per picture: the values of the clock and every drawn matrix in camera space (bob and shrinking included).</summary>
    public static void Log(float swing, float windUp, ReadOnlySpan<Matrix4x4> frames)
    {
        var line = new StringBuilder();
        line.Append(CultureInfo.InvariantCulture, $"{_picture++} {swing} {windUp}");
        foreach (var m in frames)
        {
            line.Append(CultureInfo.InvariantCulture, $" {m.M11} {m.M12} {m.M13} {m.M14} {m.M21} {m.M22} {m.M23} {m.M24} {m.M31} {m.M32} {m.M33} {m.M34} {m.M41} {m.M42} {m.M43} {m.M44}");
        }

        File.AppendAllText(LogFile!, line.Append('\n').ToString());
    }
}
