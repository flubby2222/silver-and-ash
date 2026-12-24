using System.Globalization;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE issue #1103 round 4, NOT FOR MAIN: the blow of the axe, described by its movement. A pose says where the fist
/// is, where the haft points and where the arm comes from; the numbers and the times come from the file AXT_HALTUNGEN
/// (design/proben/animation/axt-schwung-1103/runde4/skripte/haltungen.json, explained in hieb.py beside it), the
/// strike by the name in AXT_SCHWUNG. Fist and axe stay one rigid unit, the rest pose is the accepted one of #1064.
/// </summary>
internal sealed class AxeStrikeProbe
{
    private const float SwingTicks = 33.6f;
    private const int Fields = 12;
    private static readonly string[] Names = ["x", "y", "z", "nick", "neig", "gier", "drall", "ex", "ey", "ez", "k", "roll"];
    private static readonly bool[] Place = [true, true, true, false, false, false, false, true, true, true, true, false];

    // The accepted rest pose as the same twelve numbers (printed by hieb.py).
    private static readonly float[] Rest = [-0.156f, -0.12630667f, 0.32372937f, 15f, 0f, 0f, 29.8231f, -0.21f, -0.135f, -0.125f, 1f, 0f];

    // File, from the forearm's pivot to its end: the bent sleeve of club_hand.glb, or the straight one of round 5 (AXT_AERMEL).
    private static readonly Vector3 ForearmAxis = AxeSwingProbe.SleevePath is null
        ? Vector3.Normalize(new(-0.01960491f, -0.91123341f, -0.41142353f))
        : -Vector3.UnitZ;

    // Where the long part of the sleeve points, and how far cuff and long part bend (free, stop; degrees). Round 5 has them in the file ("gelenk").
    private readonly Vector3 _shoulder = new(-0.40f, -0.65f, -0.20f);
    private readonly (float Free, float Stop) _wristBend = (25f, 50f);
    private readonly (float Free, float Stop) _armBend = (10f, 25f);
    private static readonly Vector3 WristInCuff = new(0f, 0f, -0.015f);

    private readonly record struct Step(float Until, string Travel, string Turn, float[] Pose);

    private readonly float[] _drawn;
    private readonly Step[] _quick;
    private readonly Step[] _charged;
    private readonly Step[] _quickMiss;     // round 6: nothing holds the axe up ("leer_schnell", "leer_geladen")
    private readonly Step[] _chargedMiss;
    private readonly Matrix4x4 _restSleeve;
    private float _lastSwing = 1f;
    private float _lastWindUp;
    private float _latch;
    private float[] _last = Rest;
    private float[] _from = Rest;

    public AxeStrikeProbe(string file, string name, Matrix4x4 restSleeve)
    {
        _restSleeve = restSleeve;
        using var json = JsonDocument.Parse(File.ReadAllText(file));
        var strike = json.RootElement.GetProperty(name);
        if (strike.TryGetProperty("gelenk", out var joints))
        {
            var numbers = (string key) => joints.GetProperty(key).EnumerateArray().Select(v => v.GetSingle()).ToArray();
            _wristBend = (numbers("knick")[0], numbers("knick")[1]);
            _armBend = (numbers("arm")[0], numbers("arm")[1]);
            _shoulder = new Vector3(numbers("schulter"));
        }

        _drawn = Pose(strike.GetProperty("halten"));
        _quick = Steps(strike.GetProperty("schnell"));
        _charged = Steps(strike.GetProperty("geladen"));
        _quickMiss = strike.TryGetProperty("leer_schnell", out var miss) ? Steps(miss) : _quick;
        _chargedMiss = strike.TryGetProperty("leer_geladen", out miss) ? Steps(miss) : _charged;
    }

    /// <summary>The unit (sleeve file to camera, straight wrist), the sleeve with the bent wrist, and the turn of its long part.</summary>
    public (Matrix4x4 Unit, Matrix4x4 Sleeve, Matrix4x4 Forearm) Draw(float swing, float windUp, float tremble, Vector3 forearmPivot)
    {
        var p = At(swing, windUp);
        var fist = new Vector3(Rest[0], Rest[1], Rest[2]);
        Matrix4x4.Invert(Frame(Rest), out var back);
        var unit = _restSleeve *
            Matrix4x4.CreateTranslation(-fist) * back * Frame(p) *
            Matrix4x4.CreateTranslation(p[0] + tremble, p[1], p[2]);

        var wrist = Vector3.Transform(WristInCuff, unit);
        var straight = Vector3.Transform(WristInCuff - Vector3.UnitZ, unit) - wrist;
        // The sleeve model bends 66 degrees behind the cuff; the roll turns it about the cuff so the arm comes from the shoulder.
        var sleeve = Matrix4x4.CreateRotationZ(Radians(p[11])) * unit *
            Matrix4x4.CreateTranslation(-wrist) *
            Turn(straight, new Vector3(p[7], p[8], p[9]) - wrist, _wristBend.Free, _wristBend.Stop) *
            Matrix4x4.CreateTranslation(wrist);

        Matrix4x4.Invert(sleeve, out var toFile);
        var forearm = Turn(ForearmAxis, Vector3.Transform(_shoulder, toFile) - forearmPivot, _armBend.Free, _armBend.Stop);
        var nearer = Matrix4x4.CreateScale(p[10]);
        return (unit * nearer, sleeve * nearer, forearm);
    }

    private static Matrix4x4 Frame(float[] p) =>
        Matrix4x4.CreateRotationY(Radians(p[6])) *
        Matrix4x4.CreateRotationX(Radians(p[3])) *
        Matrix4x4.CreateRotationZ(Radians(-p[4])) *
        Matrix4x4.CreateRotationY(Radians(p[5]));

    // The shortest turn from one direction to another; free up to `free` degrees, then easing against `stop`.
    private static Matrix4x4 Turn(Vector3 from, Vector3 to, float free, float stop)
    {
        from = Vector3.Normalize(from);
        to = Vector3.Normalize(to);
        var axis = Vector3.Cross(from, to);
        var sine = axis.Length();
        if (sine < 1e-6f)
        {
            return Matrix4x4.Identity;
        }

        var angle = MathF.Atan2(sine, Vector3.Dot(from, to)) * 180f / MathF.PI;
        if (angle > free)
        {
            angle = free + ((stop - free) * MathF.Tanh((angle - free) / (stop - free)));
        }

        return Matrix4x4.CreateFromAxisAngle(axis / sine, Radians(angle));
    }

    private float[] At(float swing, float windUp)
    {
        if (swing < _lastSwing)
        {
            _latch = _lastWindUp;
            _from = _last;
            AxeSwingProbe.Landed = false;
        }

        _lastSwing = swing;
        _lastWindUp = windUp;
        var rest = Lerp(Rest, _drawn, windUp, windUp);
        return _last = swing >= 1f ? rest : Strike(swing * SwingTicks, Ease("weich", (_latch - 0.3f) / 0.6f), rest);
    }

    private float[] Strike(float tick, float charged, float[] rest)
    {
        var before = _from;
        var begin = 0f;
        // Both ways are the same up to the hit (tick 8.4).
        var (quick, full) = AxeSwingProbe.Landed ? (_quick, _charged) : (_quickMiss, _chargedMiss);
        for (var i = 0; i < quick.Length; i++)
        {
            var step = quick[i];
            var pose = Lerp(step.Pose, full[i].Pose, charged, charged);
            if (tick < step.Until)
            {
                var u = (tick - begin) / (step.Until - begin);
                return Lerp(before, pose, Ease(step.Travel, u), Ease(step.Turn, u));
            }

            before = pose;
            begin = step.Until;
        }

        var back = Ease("weich", (tick - begin) / (SwingTicks - begin));
        return Lerp(before, rest, back, back);
    }

    private static float[] Lerp(float[] a, float[] b, float place, float turn)
    {
        var result = new float[Fields];
        for (var i = 0; i < Fields; i++)
        {
            result[i] = float.Lerp(a[i], b[i], Place[i] ? place : turn);
        }

        return result;
    }

    private static float Ease(string name, float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return name switch
        {
            "linear" => u,
            "aus" => 1f - ((1f - u) * (1f - u)),
            "aus3" => 1f - ((1f - u) * (1f - u) * (1f - u)),
            "weich" => u * u * (3f - (2f * u)),
            _ => MathF.Pow(u, float.Parse(name, CultureInfo.InvariantCulture)),
        };
    }

    private static Step[] Steps(JsonElement list) =>
    [
        .. list.EnumerateArray().Select(step =>
        {
            var travel = step.TryGetProperty("ort", out var t) ? t.GetString()! : "weich";
            var turn = step.TryGetProperty("winkel", out var w) ? w.GetString()! : travel;
            return new Step(step.GetProperty("bis").GetSingle(), travel, turn, Pose(step));
        }),
    ];

    private static float[] Pose(JsonElement pose) =>
        [.. Names.Select((name, i) => pose.TryGetProperty(name, out var value) ? value.GetSingle() : Rest[i])];

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
