using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

// Probe of issue #1379, round 8 (not for main): the club and the whip held like the axe with the closed fist of probe
// #1064 (branch probe/axt-faust-ingame-1064). Sleeve pose, forearm and fist are exactly that probe's; the haft of the
// weapon runs where the axe's haft runs. Drawing only: timing, reach and damage stay in Core.
internal static class AxeHoldProbe
{
    /// <summary>The fist of the #1064 axe alone (design/proben/grafik/axthand-keule-peitsche-1379/faust_r8.py).</summary>
    public const string FistFile = "melee_fist.glb";

    public static IReadOnlyList<RigPart> FistParts { get; } = [new("fist", null)];

    // From #1064: the axe file (scale 0.835 included) into its sleeve, and where that sleeve sits against the blade's pose.
    public static Matrix4x4 AxeFistInSleeve { get; } = new(
        0.07391530796264974f, 0.20308063957941427f, -0.8065480649513718f, 0f,
        -0.7846433383562336f, 0.2855868196769334f, 0f, 0f,
        0.27585568477370914f, 0.7579072649439581f, 0.21611390266060487f, 0f,
        -0.047770106716494884f, 0.026638148080299434f, 0.1337293714059227f, 1f);

    private static readonly Vector3 AxeFistShift = new(-0.10f, -0.04f, 0f);
    private const float AxeScale = 0.835f;
    private const float FistOnAxe = 0.008f;      // middle of the fingers on the axe's haft (axe file z)
    private const float GripOnWeapon = -0.025f;  // where the fist sits on the club and the whip, as in round 7

    public static Matrix4x4 Sleeve(float swing, float windUp, float tremble) =>
        WeaponPose.Blade(swing, windUp, tremble) * Matrix4x4.CreateTranslation(AxeFistShift);

    /// <summary>A weapon file (haft along z) scaled by <paramref name="scale"/> into the sleeve's space, in the fist.</summary>
    public static Matrix4x4 Haft(float scale) =>
        Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(0f, 0f, (AxeScale * FistOnAxe) - GripOnWeapon) *
        Matrix4x4.CreateScale(1f / AxeScale) * AxeFistInSleeve;
}

// Port of the whip's charge probe of issue #983 (WhipProbe.cs.txt, probe-code.patch) into the drawing: A "Spannen" (the
// loop swings and curls tighter as the charge builds), B "Kreisen" (the loop circles). SA_WHIP=B picks B.
internal sealed class WhipChargeProbe
{
    public static readonly bool Circle = Environment.GetEnvironmentVariable("SA_WHIP") == "B";

    private const float SpinMax = 1.4f;       // B: turns per second at full charge
    private const float TightDeg = 14f;       // A: extra curl per joint at full charge (degrees)
    private const float SwayDeg = 13f;        // A: pendulum swing (degrees)
    private const float LiftAdj = -24f;       // the loop hangs as if the handle were less steep while charging
    private const float YawAdj = 14f;
    private const float RestScale = 0.156f;
    private const float RestCurl = 29.6f;
    private const float RestFirstPitch = 38.2f;
    private const float RestFirstYaw = -7.9f;

    private float _spin;
    private float _spinSpeed;
    private float _sway;
    private float _swayVel;
    private float _tension;
    private float _lastWindUp;
    private float _lastSwing = 1f;
    private float _latchSpin;
    private float _latchSway;
    private float _latchTension;

    public void Step(float frameSeconds, float swing, float windUp, bool charging, float fraction)
    {
        // A new swing: freeze the loop as it was.
        if (swing < _lastSwing)
        {
            (_latchSpin, _latchSway, _latchTension) = (_spin, _sway, _tension);
            (_spin, _spinSpeed, _sway, _swayVel) = (0f, 0f, 0f, 0f);
        }

        _lastSwing = swing;
        var target = charging ? SpinMax * (0.35f + (0.65f * fraction)) : 0f;
        _spinSpeed += (target - _spinSpeed) * MathF.Min(1f, 3f * frameSeconds);
        _spin = (_spin + (_spinSpeed * frameSeconds)) % 1f;
        var drive = (windUp - _lastWindUp) / MathF.Max(frameSeconds, 1e-4f);
        _lastWindUp = windUp;
        const float omega = 9f;
        const float zeta = 0.22f;
        var accel = (-omega * omega * _sway) - (2f * zeta * omega * _swayVel) + (SwayDeg * 7f * drive);
        _swayVel += accel * frameSeconds;
        _sway += _swayVel * frameSeconds;
        _tension = charging ? fraction : 0f;
    }

    /// <summary>The handle of the in-game pose (camera space), against which the loop and the lash of the probe turn.</summary>
    public static Matrix4x4 LoopReference(float t, float windUp, float tremble)
    {
        var files = WeaponPose.MeleeModel(WeaponKind.Whip)!;
        var hold = WeaponPose.GripHold(t);
        var lift = (files.GripLiftDegrees * hold) + (LiftAdj * windUp);
        var yaw = (files.GripYawDegrees * hold) + (YawAdj * windUp);

        // WeaponPose.Blade with its lift and yaw (private there).
        var grip = WeaponPose.FileToCamera *
            Matrix4x4.CreateRotationZ(Rad(-(WeaponPose.BladeRestRollDegrees + (WeaponPose.SwingRollDegrees * t)))) *
            Matrix4x4.CreateRotationX(Rad((-WeaponPose.WindUpLiftDegrees * windUp) + (WeaponPose.SwingDipDegrees * t) - lift)) *
            Matrix4x4.CreateRotationY(Rad((WeaponPose.SwingYawDegrees * t) - (WeaponPose.WindUpYawDegrees * windUp) + yaw)) *
            Matrix4x4.CreateTranslation(WeaponPose.BladeGrip + (WeaponPose.WindUpShift * windUp) + new Vector3(tremble, 0f, 0f) + (WeaponPose.SwingShift * t));
        return WeaponPose.MeleeBend(WeaponKind.Whip, t, windUp) * grip;
    }

    /// <summary>The turns of the rest file: A (tension and sway), B (spin).</summary>
    public void RestTurns(Span<Matrix4x4> turns)
    {
        turns.Fill(Matrix4x4.Identity);
        if (Circle)
        {
            turns[1] = Matrix4x4.CreateRotationZ(_spin * 2f * MathF.PI);
            return;
        }

        turns[1] = Matrix4x4.CreateRotationX(Rad(_sway));
        for (var link = 2; link <= WhipPose.SegmentCount; link++)
        {
            turns[link] = Rig.Lift(-(TightDeg * _tension));
        }
    }

    /// <summary>
    /// The turns of the strike file in a swing that comes out of the loop of the rest file and goes back into it.
    /// Returns how far the lash is aimed at its target (0 in the loop, 1 stretched out).
    /// </summary>
    public float LashTurns(float progress, Span<Matrix4x4> turns)
    {
        progress = Math.Clamp(progress, 0f, 1f);
        var hold = WeaponPose.HoldEnd;
        var rolled = progress / hold;
        var retract = Smooth((progress - 0.45f) / 0.5f);
        var grow = Smooth(progress / 0.25f) * (1f - retract);
        var scale = RestScale + ((WhipPose.LashScale - RestScale) * grow);
        var aim = Smooth(progress / 0.30f) * (1f - retract);
        var extra = Circle ? 0f : TightDeg * _latchTension;
        var phi0 = _latchSpin - MathF.Floor(_latchSpin);
        var phi = Circle ? (phi0 + ((1f - phi0) * (1f - MathF.Pow(1f - Smooth(progress / 0.30f), 2f)))) * 2f * MathF.PI : 0f;
        phi *= 1f - retract;
        turns[0] = Matrix4x4.Identity;
        for (var link = 1; link <= WhipPose.SegmentCount; link++)
        {
            var along = (link - 1f) / (WhipPose.SegmentCount - 1f);
            var left = 1f - Smooth((rolled * (1f + WhipPose.RollLag)) - (WhipPose.RollLag * along));
            var curled = Smooth(((progress - 0.45f) / 0.5f * 1.4f) - (0.4f * (1f - along)));
            var curl = MathF.Max(left, progress > hold ? curled : 0f);
            var pitch = (link == 1 ? RestFirstPitch : RestCurl + extra) * curl;
            var yaw = link == 1 ? RestFirstYaw * curl : 0f;
            var turn = Matrix4x4.CreateRotationY(Rad(yaw)) * Rig.Lift(-pitch);
            if (link == 1)
            {
                var aimTurn = Matrix4x4.CreateRotationY(Rad(WhipPose.AimYawDegrees * aim)) * Rig.Lift(WhipPose.AimLiftDegrees * aim);
                turn = Matrix4x4.CreateScale(scale) * turn * Matrix4x4.CreateRotationZ(phi) *
                    Matrix4x4.CreateRotationX(Rad(_latchSway * (1f - Smooth(progress / 0.25f)))) * aimTurn;
            }

            turns[link] = turn;
        }

        return aim;
    }

    private static float Smooth(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
