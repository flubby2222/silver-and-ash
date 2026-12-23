using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How the weapons in the player's hands are shown. Behind this interface so the placeholder can later be replaced
/// by real models (v0.10) without touching the game loop.
/// </summary>
internal interface IWeaponView
{
    /// <summary>Reacts to something that happened in the simulation (swing, shot).</summary>
    void OnEvent(GameEvent gameEvent);

    /// <summary>Advances the animations by the real time of the last frame; <paramref name="handsSeconds"/> is the part of it that counts for the hands (issue #1019).</summary>
    void Update(float frameSeconds, Player player, float handsSeconds);

    /// <summary>
    /// Draws the weapons in front of the camera. <paramref name="eye"/> and <paramref name="forward"/> are the camera's
    /// position and looking direction. Call between BeginMode3D and EndMode3D.
    /// </summary>
    void Draw(Vector3 eye, Vector3 forward);

    /// <summary>
    /// Where the light of a shot shines from and how strongly (0 when nothing was fired), for the shader to light the world
    /// before it is drawn (issue #853); <paramref name="eye"/> and <paramref name="forward"/> as for <see cref="Draw"/>.
    /// </summary>
    (Vector3 Position, float Strength) MuzzleLight(Vector3 eye, Vector3 forward);

    /// <summary>
    /// Draws the smoke of shots, which stands in the world where it was left (issue #853), with the depth of the world. After
    /// the world, before <see cref="Draw"/>; <paramref name="eye"/> and <paramref name="forward"/> as for <see cref="Draw"/>.
    /// </summary>
    void DrawSmoke(LevelShader levelShader, Vector3 eye, Vector3 forward);
}

/// <summary>
/// The weapons in the hands: the silver blade in the left hand, the pistol in the right. Both are the designer's models
/// with their hands (<see cref="WeaponModels"/>, issue #249); the club, the hunter's axe and the whip are models held
/// and swung like the blade (issues #403, #776, #786; the whip's lash see <see cref="WhipPose"/>). The rifle and the blunderbuss are models in the pistol's sleeve too (issue #859, posture at rest: <see cref="LongWeaponPose"/>); a weapon whose model is missing is drawn as placeholder boxes without a hand.
/// Movement by code, all of it soft so the player seems to glide through the world: a slow, gentle bob while walking,
/// hands that trail behind when looking around or walking sideways ("weapon sway"), a dip with the landing nod,
/// a swing of the blade, recoil and a muzzle flash for the pistol. Models and boxes move the same way.
/// <para>
/// The models are shrunk towards the eye (<see cref="WeaponPose.ShrinkTowardsEye"/>): the picture stays the same, but
/// everything drawn stays within <see cref="WeaponPose.Reach"/> (30 cm) of the eyes, tested - only the sleeves run on
/// out of the picture. A sleeve has two parts (issue #265): the cuff hangs rigidly on the weapon, the forearm turns so it
/// always points at the shoulder (<see cref="WeaponPose.ForearmTurn"/>). The player keeps at least 35 cm away from
/// every wall (its radius), so the weapons never disappear into a wall. The boxes of a weapon without a model are drawn as they always
/// were.
/// </para>
/// </summary>
internal sealed class WeaponView(int playerId, WeaponModels? models = null, LevelShader? shader = null) : IWeaponView
{
    private const float FlashSeconds = 0.06f;

    private static readonly Color Silver = new(206, 210, 222, 255);
    private static readonly Color DarkSilver = new(132, 136, 150, 255);
    private static readonly Color Wood = new(84, 56, 38, 255);
    private static readonly Color Iron = new(58, 56, 64, 255);
    private static readonly Color MuzzleFlash = new(255, 232, 170, 255);
    private static readonly Color HolyFlash = new(225, 240, 255, 255);
    private static readonly Color HolyGlow = new(235, 245, 255, 255);

    // Resting places in camera space: x = right, y = up, z = forward (metres).
    private static readonly Vector3 BladeHand = new(-0.11f, -0.095f, 0.19f);
    private static readonly Vector3 PistolHand = new(0.095f, -0.08f, 0.18f);

    private readonly HandsMotion _hands = new(playerId);   // the soft movements and the weapons' clocks (Core, issue #881)
    private float _flash;           // 1 = bright, fading to 0
    private bool _holyFlash;        // the last shot was consecrated: white-blue flash
    private readonly MuzzleBlastClock _blast = new();   // the pistol's flash, smoke and light (issue #853)
    private Matrix4x4 _camera = Matrix4x4.Identity;      // camera space to world, of the frame being drawn
    private ShotFired? _pendingShot;     // a pistol shot whose smoke is set into the world when its muzzle is drawn
    private int _pendingDraws;          // the pictures drawn since then: a shot whose muzzle was not drawn in its own picture is dropped
    private readonly MuzzleSmoke _smoke = new();      // the smoke of the shots, standing in the world (issue #853)
    private Vector3 _muzzleCamera = new(0.12f, -0.07f, 0.466f);   // the pistol's muzzle in camera space (unshrunk metres)
    private readonly Matrix4x4[] _pistolTurns = new Matrix4x4[WeaponPose.PistolParts.Count];
    private readonly Matrix4x4[] _pistolFrames = new Matrix4x4[WeaponPose.PistolParts.Count];
    private readonly Matrix4x4[] _oneTurn = [Matrix4x4.Identity];
    private readonly Matrix4x4[] _oneFrame = new Matrix4x4[1];
    private readonly Matrix4x4[] _sleeveTurns = [Matrix4x4.Identity, Matrix4x4.Identity];
    private readonly Matrix4x4[] _sleeveFrames = new Matrix4x4[WeaponPose.HandParts.Count];
    private readonly Matrix4x4[] _longTurns = [Matrix4x4.Identity, Matrix4x4.Identity];
    private readonly Matrix4x4[] _longFrames = new Matrix4x4[LongWeaponPose.Parts.Count];
    private readonly Matrix4x4[] _crossbowTurns = new Matrix4x4[StakeCrossbowPose.Parts.Count];
    private readonly Matrix4x4[] _crossbowFrames = new Matrix4x4[StakeCrossbowPose.Parts.Count];
    private Matrix4x4 _modelMotion = Matrix4x4.Identity;
    private readonly Matrix4x4[] _whipTurns = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Matrix4x4[] _whipFrames = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Matrix4x4[] _lashFrames = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Vector3[] _keptLoop = new Vector3[WhipPose.Parts.Count];
    private readonly WhipChargeProbe _whipProbe = new();
    private readonly SwingProbe _swingProbe = new();   // probe of issue #1379/#983
    private TexturedModel? _lash;   // the whip whose lash is still to be drawn in the world's depth
    private Matrix4x4 _loopMotion;  // the movements for the whip's loop at rest: shrunk a little more (WhipPose.LoopNearer)

    public void OnEvent(GameEvent gameEvent)
    {
        _hands.OnEvent(gameEvent);
        if (gameEvent is ShotFired shot && shot.PlayerId == _hands.PlayerId)
        {
            _flash = 1f;
            _holyFlash = shot.Consecrated;
            if (MuzzleBlast.Has(shot.Weapon))
            {
                _blast.Fire(shot.Consecrated);
                _pendingShot = shot;
                _pendingDraws = 0;
            }
        }
    }

    public void Update(float frameSeconds, Player player, float handsSeconds)
    {
        // The hands' clock holds on a melee hit (issue #1019); flash, blast and smoke are effects and go on.
        _hands.Step(handsSeconds, player);
        var charge = player.MeleeCharge;
        _whipProbe.Step(handsSeconds, _hands.Swing, _hands.WindUp, charge.IsCharging, charge.Fraction);
        _swingProbe.Step(_hands.Swing, _hands.WindUp);
        _flash = MathF.Max(0f, _flash - frameSeconds / FlashSeconds);
        _blast.Step(frameSeconds);
        _smoke.Step(frameSeconds);
    }

    public void Draw(Vector3 eye, Vector3 forward)
    {
        // The shot's smoke is made when the pistol is drawn in the picture of the shot. If that picture did not draw it
        // (another weapon in hand, no weapon shown), the shot is dropped, not set down later at a stale place.
        if (_pendingShot is not null && _pendingDraws++ >= 1)
        {
            _pendingShot = null;
        }

        // All soft movements together (bob, trailing, landing dip), applied to both hands in camera space.
        var soft = _hands.Soft;
        var camera = CameraToWorld(eye, forward);
        _camera = camera;
        var motion = soft * camera;

        // The models: the same movements, then shrunk towards the eye (out of the walls, the picture unchanged).
        var modelMotion = HandsMotion.ModelMotion(soft) * camera;
        _loopMotion = HandsMotion.LoopMotion(soft) * camera;

        _modelMotion = modelMotion;

        // With a depth of their own: their near plane is far closer to the eyes than the world's (issue #624).
        var world = WeaponDepthPass.Begin();
        DrawBlade(motion, modelMotion);
        DrawPistol(motion, modelMotion);
        WeaponDepthPass.End(world);
        DrawLash();
    }

    private void DrawBlade(Matrix4x4 motion, Matrix4x4 modelMotion)
    {
        // Swing: quickly out across the view from left to right (about a quarter of the time), then calmly back.
        var t = WeaponPose.SwingCurve(_hands.Swing);
        var sweep = t * WeaponPose.SwingYawDegrees;        // degrees around the camera's up axis, the tip turning to the right
        var tilt = 20f + t * WeaponPose.SwingRollDegrees;   // blade leans over while swinging

        // Wind-up while charging: the tip turns back to the left, the hand pulls back. Fully charged, it trembles.
        var tremble = _hands.Tremble;

        if (models is not null && models.TryGetMelee(_hands.Melee, out var blade, out var bladeHand))
        {
            // The sleeve hangs on the grip; the club and the whip bend in the cuff (issues #417, #786), the axe's sleeve
            // turns with its bend (issue #1097).
            // The blade thrusts (issue #977): its pose follows the table of the thrust by the raw swing, and its sleeve stays on the grip.
            var thrust = WeaponPose.Thrusts(_hands.Melee);
            var pose = thrust ? BladeThrust.Drawn(_hands.Swing, _hands.WindUp, tremble) : WeaponPose.MeleeGrip(_hands.Melee, t, _hands.WindUp, tremble);
            var grip = thrust ? BladeThrust.Placed(pose, HandsMotion.ModelMotion(_hands.Soft)) * _camera : pose * modelMotion;
            var bend = thrust ? Matrix4x4.Identity : WeaponPose.MeleeBend(_hands.Melee, t, _hands.WindUp);
            // Probe of issue #1379: the club and the whip like the axe with the closed fist.
            if (_hands.Melee is WeaponKind.Club or WeaponKind.Whip)
            {
            // Round 9: a motion of its own per weapon, out of the rest pose of round 8 (SwingProbe).
            var rest = AxeHoldProbe.Sleeve(0f, 0f, tremble);
            var key = _swingProbe.Pose(_hands.Melee, _hands.Swing, _hands.WindUp);
            var sleeve = rest * SwingProbe.Motion(key);
            var held = AxeHoldProbe.Haft(WeaponPose.MeleeModel(_hands.Melee)!.Scale) * sleeve;
            if (models.TryGetStrike(_hands.Melee, out var lash))
            {
                DrawWhip(blade, lash, held, motion, modelMotion, t);
            }
            else
            {
                DrawOnePart(blade, held * modelMotion);
            }
            var turn = Matrix4x4.Identity;
            DrawSleeve(bladeHand, sleeve * modelMotion, turn);
            if (models.Fist is { } fist)
            {
                DrawOnePart(fist, AxeHoldProbe.AxeFistInSleeve * sleeve * modelMotion);
            }

            return;
            }

            if (models.TryGetStrike(_hands.Melee, out var strike))
            {
                DrawWhip(blade, strike, bend * pose, motion, modelMotion, t);
            }
            else
            {
                DrawOnePart(blade, bend * grip);
            }

            DrawSleeve(bladeHand, thrust ? grip : WeaponPose.MeleeSleeve(_hands.Melee, t, _hands.WindUp, tremble) * modelMotion, thrust ? Matrix4x4.Identity : WeaponPose.MeleeForearm(_hands.Melee, t, _hands.WindUp, tremble, bladeHand.Rig.Pivots[1]));
            return;
        }

        var windUp = new Vector3(-0.03f * _hands.WindUp + tremble, 0.015f * _hands.WindUp, -0.04f * _hands.WindUp);

        var hand =
            Matrix4x4.CreateRotationZ(Deg(-tilt)) *
            Matrix4x4.CreateRotationY(Deg(sweep - 35f * _hands.WindUp)) *
            Matrix4x4.CreateTranslation(BladeHand + windUp + new Vector3(t * 0.06f, t * 0.04f, 0f)) *
            motion;

        if (_hands.Melee == WeaponKind.Club)
        {
            // The club: a wooden handle thickening into a heavy head with iron bands.
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, -0.01f) * hand, new Vector3(0.022f, 0.022f, 0.1f), Wood);
            var head = Matrix4x4.CreateRotationX(Deg(-25f)) * Matrix4x4.CreateTranslation(0f, 0.03f, 0.1f) * hand;
            ShadedBox.Draw(head, new Vector3(0.038f, 0.038f, 0.11f), Wood);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, -0.02f) * head, new Vector3(0.041f, 0.041f, 0.008f), DarkSilver);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.03f) * head, new Vector3(0.041f, 0.041f, 0.008f), DarkSilver);
            return;
        }

        // Handle, guard and the long silver blade pointing forward and a little up.
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, -0.03f) * hand, new Vector3(0.022f, 0.022f, 0.07f), Wood);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.01f) * hand, new Vector3(0.055f, 0.012f, 0.012f), DarkSilver);
        ShadedBox.Draw(
            Matrix4x4.CreateRotationX(Deg(-25f)) * Matrix4x4.CreateTranslation(0f, 0.035f, 0.08f) * hand,
            new Vector3(0.016f, 0.005f, 0.15f), Silver);
    }

    // The whip (issue #786): the rest file with its loop, whirling while charging, drawn whole with the weapons (the loop
    // a little nearer, WhipPose.LoopNearer); or the strike file while a swing is out, its lash rolling out. Then only the
    // handle is drawn with the weapons: the lash reaches metres into the world, so it is posed unshrunk (the same
    // picture) and drawn after the weapons' depth, in the world's (DrawLash).
    private void DrawWhip(TexturedModel rest, TexturedModel strike, Matrix4x4 pose, Matrix4x4 motion, Matrix4x4 modelMotion, float t)
    {
        // Probe of issue #1379: the charge of issue #983. The loop and the lash turn as with the in-game handle, moved to the
        // tip of the handle now held like the axe's haft.
        var reference = WhipChargeProbe.LoopReference(t, _hands.WindUp, _hands.Tremble);
        if (_hands.Swing >= 1f)
        {
            _whipProbe.RestTurns(_whipTurns);
            rest.Rig.Pose(_whipTurns, pose * modelMotion, _whipFrames);
            rest.DrawPart(0, _whipFrames[0]);
            DrawLoop(rest, pose * _loopMotion, reference * _loopMotion, 0f, 1f);
            KeepLoop();
            return;
        }

        var inCoil = _hands.Swing < LoopLeaves || _hands.Swing >= LoopReturns;
        if (_hands.Swing >= LoopReturns)
        {
            // Where the coil at rest will be, so the lash can close into it without a jump.
            _whipProbe.RestTurns(_whipTurns);
            MoveLash(rest, pose * _loopMotion, reference * _loopMotion, 0f);
            KeepLoop();
        }

        var aim = _whipProbe.LashTurns(_hands.Swing, _whipTurns);
        strike.Rig.Pose(_whipTurns, pose * modelMotion, _whipFrames);
        strike.DrawPart(0, _whipFrames[0]);

        // The strike file is drawn small in the coil, its links a thread there: kept as stout as the coil at rest.
        var drawn = Vector3.TransformNormal(Vector3.UnitX, _whipTurns[1]).Length();
        var stout = Math.Clamp(0.36f / drawn, 1f, 2.4f);
        if (inCoil)
        {
            // Right after the release and at the end: drawn with the weapons, as the loop at rest, opening out of the
            // loop as it was last drawn and closing into the loop at rest.
            var kept = _hands.Swing < LoopLeaves
                ? 1f - Ease(_hands.Swing / LoopLeaves)
                : Ease((_hands.Swing - LoopReturns) / (1f - LoopReturns));
            DrawLoop(strike, pose * _loopMotion, reference * _loopMotion, kept, stout);
            return;
        }

        MoveLash(strike, pose * motion, reference * motion, aim);
        Thicken(stout);
        ShapeLash(_hands.Swing);
        _lash = strike;
    }

    // Every part of the lash after the handle: posed on the reference handle, then moved so it starts at the drawn handle
    // and, stretched out, still ends at the same point.
    private const float LoopReach = 0.27f;
    private const float LoopHangDegrees = -45f;

    private void MoveLash(TexturedModel whip, Matrix4x4 handle, Matrix4x4 reference, float aim)
    {
        whip.Rig.Pose(_whipTurns, handle, _whipFrames);
        var root = _whipFrames[1].Translation;   // frames are pivot-relative
        whip.Rig.Pose(_whipTurns, reference, _lashFrames);
        var from = _lashFrames[1].Translation;
        var last = _lashFrames.Length - 1;
        var tip = _lashFrames[last].Translation;
        var move = Matrix4x4.CreateTranslation(root - from);
        var have = tip - from;
        var want = tip - root;
        var turn = Matrix4x4.Identity;
        var axis = Vector3.Cross(have, want);
        if (aim > 0f && axis.LengthSquared() > 1e-10f)
        {
            var angle = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(have), Vector3.Normalize(want)), -1f, 1f));
            turn = Matrix4x4.CreateTranslation(-root) *
                Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), angle * aim) *
                Matrix4x4.CreateTranslation(root);
        }

        // Charged, the handle is raised out of the picture: the loop swings round the tip into the view.
        var hang = LoopHangDegrees * _hands.WindUp * (1f - aim) * MathF.PI / 180f;
        var round = Matrix4x4.CreateTranslation(-root) *
            Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, _camera)), hang) *
            Matrix4x4.CreateTranslation(root);
        for (var part = 1; part < _lashFrames.Length; part++)
        {
            _lashFrames[part] = _lashFrames[part] * move * turn * round;
        }
    }

    // Round 9: a lash running straight ahead is seen end-on, as a stub. While it strikes, its links are laid along a
    // curve: a loop that rides forward from the handle to the target, a flick at the crack, then it drops and is drawn
    // back into the coil.
    // Where the thrown lash goes, as picture slopes (x/z, y/z) and depth: out of the handle tip, up and over to the
    // right and down onto the target beside the crosshair. Straight ahead it would be seen end-on, as a blob.
    private static readonly (float U, float V, float Z)[] LashPath =
    [
        (0.08f, 0.49f, 1.2f), (0.43f, 0.43f, 2.2f), (0.35f, 0.14f, 3.4f), (0.054f, -0.03f, 4.8f),
    ];

    private void ShapeLash(float progress)
    {
        var weight = Ease((progress - LoopLeaves) / 0.12f) * (1f - Ease((progress - 0.56f) / 0.34f));
        if (weight <= 0f || !Matrix4x4.Invert(_camera, out var toCamera))
        {
            return;
        }

        var last = _lashFrames.Length - 1;
        // The loop runs from the handle to the tip and is there when the blow lands.
        var front = 0.2f + (0.8f * Ease((progress - 0.14f) / (WeaponPose.HoldEnd - 0.14f)));
        var crack = MathF.Sin(MathF.PI * Math.Clamp((progress - 0.40f) / 0.09f, 0f, 1f));
        var sag = Ease((progress - 0.43f) / 0.25f);
        Span<Vector3> old = stackalloc Vector3[_lashFrames.Length];
        Span<Vector3> moved = stackalloc Vector3[_lashFrames.Length];
        for (var part = 1; part <= last; part++)
        {
            old[part] = _lashFrames[part].Translation;
        }

        var root = Vector3.Transform(old[1], toCamera);
        moved[1] = old[1];
        for (var part = 2; part <= last; part++)
        {
            var along = (part - 1) / (float)(last - 1);
            var run = along <= front ? along : front - (0.8f * (along - front));
            var point = OnPath(root, run);
            var depth = point.Z;
            if (along > front)
            {
                // The part still coming trails back above the part already laid out.
                var lift = depth * Ease((along - front) / 0.15f);
                point.X += 0.07f * lift;
                point.Y += 0.12f * lift;
            }

            var end = Ease((along - 0.7f) / 0.3f);
            point.Y += depth * ((0.13f * crack * end) - (sag * ((0.16f * along) + (0.20f * along * (1f - along)))));
            point.X -= depth * 0.05f * crack * MathF.Sin(MathF.PI * along);
            moved[part] = Vector3.Lerp(old[part], Vector3.Transform(point, _camera), weight);
        }

        Span<float> thick = stackalloc float[_lashFrames.Length];
        for (var part = 1; part <= last; part++)
        {
            // Far off, the model's own links are a thread: drawn thicker the further they are.
            var far = Math.Clamp((Vector3.Transform(moved[part], toCamera).Z - 1.2f) / 2.5f, 0f, 1f);
            thick[part] = 1f + ((part == last ? 0.6f : 1.8f) * far * weight);
        }

        LayAlong(old, moved, thick);
    }

    // The links moved to new places (world), each turned and stretched to reach the next one.
    private void LayAlong(ReadOnlySpan<Vector3> old, ReadOnlySpan<Vector3> moved, ReadOnlySpan<float> thick)
    {
        var last = _lashFrames.Length - 1;
        for (var part = 1; part <= last; part++)
        {
            var a = part < last ? part : part - 1;
            var have = old[a + 1] - old[a];
            var want = moved[a + 1] - moved[a];
            var turn = Matrix4x4.Identity;
            var axis = Vector3.Cross(have, want);
            if (axis.LengthSquared() > 1e-12f)
            {
                var angle = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(have), Vector3.Normalize(want)), -1f, 1f));
                turn = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), angle);
            }

            var stretch = have.LengthSquared() > 1e-12f ? want.Length() / have.Length() : 1f;
            _lashFrames[part] = Matrix4x4.CreateScale(thick[part], thick[part], stretch) * _lashFrames[part] *
                Matrix4x4.CreateTranslation(-old[part]) * turn * Matrix4x4.CreateTranslation(moved[part]);
        }
    }

    private void Thicken(float stout)
    {
        var last = _lashFrames.Length - 1;
        for (var part = 1; part <= last; part++)
        {
            var by = part == last ? 1f + ((stout - 1f) * 0.4f) : stout;
            _lashFrames[part] = Matrix4x4.CreateScale(by, by, 1f) * _lashFrames[part];
        }
    }

    // A point (camera space) on the curve from the handle tip through LashPath, run from 0 to 1.
    private static Vector3 OnPath(Vector3 root, float run)
    {
        Vector3 At(int i)
        {
            if (i <= 0)
            {
                return root;
            }

            var (u, v, z) = LashPath[Math.Min(i, LashPath.Length) - 1];
            return new Vector3(u * z, v * z, z);
        }

        var t = Math.Clamp(run, 0f, 1f) * LashPath.Length;
        var k = Math.Min((int)t, LashPath.Length - 1);
        var x = t - k;
        Vector3 p0 = At(k - 1), p1 = At(k), p2 = At(k + 1), p3 = At(Math.Min(k + 2, LashPath.Length));
        return 0.5f * ((2f * p1) + ((p2 - p0) * x) + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * x * x) +
            (((3f * p1) - p0 - (3f * p2) + p3) * x * x * x));
    }

    private static float Ease(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    // Swing progress at which the lash leaves the coil for the world, and at which it is back in it.
    private const float LoopLeaves = 0.12f;
    private const float LoopReturns = 0.9f;

    // Where the loop's links are as last drawn at rest or charging, in camera space.
    private void KeepLoop()
    {
        if (!Matrix4x4.Invert(_camera, out var toCamera))
        {
            return;
        }

        for (var part = 1; part < _lashFrames.Length; part++)
        {
            _keptLoop[part] = Vector3.Transform(_lashFrames[part].Translation, toCamera);
        }
    }

    private void DrawLoop(TexturedModel whip, Matrix4x4 handle, Matrix4x4 reference, float kept, float stout)
    {
        MoveLash(whip, handle, reference, 0f);
        Thicken(stout);
        if (kept > 0f)
        {
            Span<Vector3> old = stackalloc Vector3[_lashFrames.Length];
            Span<Vector3> moved = stackalloc Vector3[_lashFrames.Length];
            Span<float> thick = stackalloc float[_lashFrames.Length];
            for (var part = 1; part < _lashFrames.Length; part++)
            {
                old[part] = _lashFrames[part].Translation;
                moved[part] = Vector3.Lerp(old[part], Vector3.Transform(_keptLoop[part], _camera), kept);
                thick[part] = 1f;
            }

            LayAlong(old, moved, thick);
        }

        // Drawn tight, the loop swings its dagger nearer than the handle: shrunk, so it does not loom before the eye.
        if (Matrix4x4.Invert(_camera, out var toCamera))
        {
            var near = Vector3.Transform(_lashFrames[^1].Translation, toCamera).Z;
            _lashFrames[^1] = Matrix4x4.CreateScale(Math.Clamp(1f - ((0.2f - near) * 6f), 0.5f, 1f)) * _lashFrames[^1];
        }

        DrawInReach(whip);
    }

    // The loop keeps within the weapons' reach (rule W11): a link farther out is scaled with all the others towards
    // the eye, which leaves the picture as it is.
    private void DrawInReach(TexturedModel whip)
    {
        var eye = _camera.Translation;
        var far = 0f;
        for (var part = 1; part < _lashFrames.Length; part++)
        {
            far = MathF.Max(far, Vector3.Distance(_lashFrames[part].Translation, eye));
        }

        var shrink = far > LoopReach
            ? Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateScale(LoopReach / far) * Matrix4x4.CreateTranslation(eye)
            : Matrix4x4.Identity;
        for (var part = 1; part < _lashFrames.Length; part++)
        {
            whip.DrawPart(part, _lashFrames[part] * shrink);
        }
    }

    // The whip's lash, in the world's depth: walls in front of it hide it.
    private void DrawLash()
    {
        if (_lash is null)
        {
            return;
        }

        for (var part = 1; part < _lashFrames.Length; part++)
        {
            _lash.DrawPart(part, _lashFrames[part]);
        }

        _lash = null;
    }

    // The stake crossbow when its model files are missing (fallback, issue #203): a wooden stock, the iron bow across its front and the pale
    // stake lying in the groove. No muzzle flash - it fires no powder.
    private static void DrawCrossbowBoxes(Matrix4x4 hand)
    {
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, -0.015f, 0.02f) * hand, new Vector3(0.034f, 0.035f, 0.24f), Wood);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.005f, 0.13f) * hand, new Vector3(0.24f, 0.014f, 0.018f), Iron);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.012f, 0.06f) * hand, new Vector3(0.012f, 0.012f, 0.2f), Silver);
    }

    // The throwing knives when their model files are missing (fallback, issue #204): one knife held by its dark grip,
    // the pale blade forward. No muzzle flash - nothing burns.
    private static void DrawKnifeBoxes(Matrix4x4 hand)
    {
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, -0.02f) * hand, new Vector3(0.018f, 0.026f, 0.09f), Wood);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.03f) * hand, new Vector3(0.05f, 0.012f, 0.012f), Iron);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.11f) * hand, new Vector3(0.006f, 0.03f, 0.15f), Silver);
    }

    private void DrawPistol(Matrix4x4 motion, Matrix4x4 modelMotion)
    {
        // Recoil: kicked back and up at once, then easing back into place.
        var kick = _hands.Kick;
        if (_hands.Ranged == WeaponKind.StakeCrossbow && models is { CrossbowLoaded: { } loaded, CrossbowRelaxed: { } relaxed, OldHand: { } crossbowHand })
        {
            DrawCrossbowModel(loaded, relaxed, crossbowHand, kick);
            return;
        }

        if (_hands.Ranged == WeaponKind.ThrowingKnives && models is { KnifeHand: { } knife, OldHand: { } knifeHand })
        {
            DrawKnivesModel(knife, knifeHand);
            return;
        }

        if (models is { OldHand: { } longHand } && models.LongWeapons.TryGetValue(_hands.Ranged, out var longWeapon))
        {
            DrawLongWeaponModel(longWeapon, longHand);
            return;
        }

        if (_hands.Ranged == WeaponKind.Pistol && models is { Pistol: { } pistol, PistolHand: { } pistolHand })
        {
            DrawPistolModel(pistol, pistolHand, WeaponPose.Pistol(kick, _hands.ReloadProgress, _hands.ReloadWeight) * modelMotion, kick);
            return;
        }

        var hand =
            Matrix4x4.CreateRotationX(Deg(-14f * kick)) *
            Matrix4x4.CreateTranslation(PistolHand + new Vector3(0f, 0.012f * kick, -0.035f * kick)) *
            motion;

        if (_hands.Ranged == WeaponKind.StakeCrossbow)
        {
            DrawCrossbowBoxes(hand);
            return;
        }

        if (_hands.Ranged == WeaponKind.ThrowingKnives)
        {
            DrawKnifeBoxes(hand);
            return;
        }

        // Consecrated ammunition loaded: the barrel shimmers pale and holy.
        var barrel = _hands.Consecrated ? Blend(DarkSilver, HolyGlow, 0.45f + 0.35f * MathF.Sin(_hands.Time * 6f)) : DarkSilver;
        var muzzle = 0.14f;
        if (_hands.Ranged == WeaponKind.Rifle)
        {
            // The rifle: a wooden stock back towards the shoulder, a long barrel far forward.
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, -0.02f, -0.07f) * hand, new Vector3(0.03f, 0.045f, 0.14f), Wood);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.05f) * hand, new Vector3(0.03f, 0.032f, 0.12f), Iron);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.006f, 0.2f) * hand, new Vector3(0.014f, 0.014f, 0.2f), barrel);
            muzzle = 0.31f;
        }
        else if (_hands.Ranged == WeaponKind.Blunderbuss)
        {
            // The blunderbuss: a short stock, a thick barrel and a wide bell-shaped mouth.
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, -0.02f, -0.05f) * hand, new Vector3(0.032f, 0.05f, 0.1f), Wood);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.004f, 0.06f) * hand, new Vector3(0.03f, 0.03f, 0.13f), barrel);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.004f, 0.135f) * hand, new Vector3(0.05f, 0.05f, 0.025f), Iron);
            muzzle = 0.16f;
        }
        else
        {
            // Grip, frame and barrel.
            ShadedBox.Draw(
                Matrix4x4.CreateRotationX(Deg(15f)) * Matrix4x4.CreateTranslation(0f, -0.035f, -0.01f) * hand,
                new Vector3(0.024f, 0.06f, 0.03f), Wood);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.02f) * hand, new Vector3(0.028f, 0.03f, 0.08f), Iron);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.005f, 0.09f) * hand, new Vector3(0.016f, 0.016f, 0.07f), barrel);
        }

        if (_flash > 0f)
        {
            var size = 0.03f + 0.02f * _flash;
            ShadedBox.Draw(
                Matrix4x4.CreateTranslation(0f, 0.005f, muzzle) * hand, new Vector3(size, size, size), _holyFlash ? HolyFlash : MuzzleFlash);
        }
    }

    // The stake crossbow (issue #793): the loaded file while a stake is in it (or the reload is past the catch), else the
    // relaxed one; the stake is drawn only while one lies in the groove. The crank turns in the reload.
    private void DrawCrossbowModel(TexturedModel loaded, TexturedModel relaxed, TexturedModel hand, float kick)
    {
        var magazine = _hands.Magazine;
        var reloading = magazine.IsReloading;
        var progress = _hands.ReloadProgress;
        var grip = StakeCrossbowPose.Pose(kick, progress, _hands.ReloadWeight) * _modelMotion;
        var model = StakeCrossbowPose.ShowsLoaded(magazine.Rounds, reloading, progress) ? loaded : relaxed;
        StakeCrossbowPose.Turns(progress, _hands.ReloadWeight, _crossbowTurns);
        model.Rig.Pose(_crossbowTurns, grip, _crossbowFrames);
        model.DrawPart(0, _crossbowFrames[0]);
        model.DrawPart(StakeCrossbowPose.CrankIndex, _crossbowFrames[StakeCrossbowPose.CrankIndex]);
        if (StakeCrossbowPose.ShowsStake(magazine.Rounds, reloading, progress))
        {
            model.DrawPart(StakeCrossbowPose.StakeIndex, _crossbowFrames[StakeCrossbowPose.StakeIndex]);
        }

        DrawSleeve(hand, grip, StakeCrossbowPose.Forearm(kick, progress, _hands.ReloadWeight, hand.Rig.Pivots[1]));
    }

    // The throwing knives (issue #821): as many as the magazine holds stand as a fan out of the cuff; cuff and knives
    // move as one through throw and reload (ThrowingKnivesPose), the thrown knife flies in the world (ThrownKnifeView).
    private void DrawKnivesModel(TexturedModel knife, TexturedModel hand)
    {
        var magazine = _hands.Magazine;
        var move = ShotGapMotion.OnTop(ThrowingKnivesPose.Motion(_hands.KnifeThrowTick, _hands.ReloadProgress, _hands.ReloadWeight), _hands.WaitProgress, 1f - _hands.ReloadWeight);
        var rounds = ThrowingKnivesPose.ShownRounds(magazine.Rounds, magazine.Size, magazine.IsReloading, magazine.ReloadProgress);
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            if (ThrowingKnivesPose.Shows(index, rounds))
            {
                DrawOnePart(knife, ThrowingKnivesPose.InHand(index, move) * _modelMotion);
            }
        }

        DrawSleeve(hand, ThrowingKnivesPose.Sleeve(move) * _modelMotion, ThrowingKnivesPose.Forearm(move, hand.Rig.Pivots[1]));
    }

    // The rifle and the blunderbuss (issues #859, #878): the weapon on its seat in the hand, the pistol's sleeve on the hand.
    // A shot kicks the hand back and lifts the muzzle (the approved recoil of the probe), blows the muzzle blast and smoke as
    // the pistol does, and with consecrated ammunition the weapon shimmers pale and holy.
    // The reload (issue #926) moves the hand along the table of LongWeaponReload and turns the hammer.
    private void DrawLongWeaponModel(TexturedModel weapon, TexturedModel hand)
    {
        var kick = _hands.LongKick;
        var reload = ShotGapMotion.OnTop(LongWeaponReload.At(_hands.Ranged, _hands.ReloadProgress, _hands.ReloadWeight), _hands.Ranged, _hands.WaitProgress, 1f - _hands.ReloadWeight);
        var grip = LongWeaponPose.Hand(_hands.Ranged, kick, reload) * _modelMotion;
        LongWeaponPose.Turns(reload, _longTurns);
        weapon.Rig.Pose(_longTurns, LongWeaponPose.Weapon(_hands.Ranged, kick, reload) * _modelMotion, _longFrames);
        // The model has no barrel of its own (one part for stock and barrel), so the whole gun shimmers.
        if (_hands.Consecrated)
        {
            shader?.SetFlash(HolyGlow, 0.45f + 0.35f * MathF.Sin(_hands.Time * 6f));
        }

        weapon.DrawPart(0, _longFrames[0]);
        if (_hands.Consecrated)
        {
            shader?.SetFlash(HolyGlow, 0f);
        }

        weapon.DrawPart(1, _longFrames[1]);
        DrawSleeve(hand, grip, LongWeaponPose.Forearm(_hands.Ranged, hand.Rig.Pivots[1], kick, reload));
        DrawMuzzleBlast(_longFrames[0], LongWeaponPose.Hold(_hands.Ranged)!.Muzzle);
    }

    private void DrawPistolModel(TexturedModel pistol, TexturedModel hand, Matrix4x4 grip, float kick)
    {
        for (var p = 0; p < _pistolTurns.Length; p++)
        {
            _pistolTurns[p] = Matrix4x4.Identity;
        }

        _pistolTurns[2] = Rig.Lift(WeaponPose.ReloadCockDegrees(_hands.ReloadProgress, _hands.ReloadWeight, kick));
        pistol.Rig.Pose(_pistolTurns, grip, _pistolFrames);

        pistol.DrawPart(0, _pistolFrames[0]);
        // Consecrated ammunition loaded: the barrel shimmers pale and holy, as with the placeholder.
        if (_hands.Consecrated)
        {
            shader?.SetFlash(HolyGlow, 0.45f + 0.35f * MathF.Sin(_hands.Time * 6f));
        }

        pistol.DrawPart(1, _pistolFrames[1]);
        if (_hands.Consecrated)
        {
            shader?.SetFlash(HolyGlow, 0f);
        }

        pistol.DrawPart(2, _pistolFrames[2]);
        pistol.DrawPart(3, _pistolFrames[3]);
        DrawSleeve(hand, grip, WeaponPose.PistolForearm(kick, _hands.ReloadProgress, _hands.ReloadWeight, hand.Rig.Pivots[1]));

        // The muzzle blast (issue #853): the flash cone and the cloud of smoke, drawn flat over everything, pale cold after a
        // consecrated shot. The model has no flash part any more (#1358).
        DrawMuzzleBlast(_pistolFrames[1], PistolMuzzle);
    }

    // Where the pistol's barrel ends in its own model space (where the muzzle blast starts).
    private static readonly Vector3 PistolMuzzle = new(0f, 0.0126f, 0.2855f);

    // The muzzle blast drawn as flat, hard squares and one polygon in the plane of the picture through the muzzle, painted
    // in order without depth (as the probe paints them). The numbers come from MuzzleBlast, in unshrunk metres; this puts
    // them on the screen: along the barrel as it runs on the screen, which is found from the muzzle and a point 10 cm on.
    private void DrawMuzzleBlast(Matrix4x4 barrel, Vector3 muzzleInModel)
    {
        var right = new Vector3(_camera.M11, _camera.M12, _camera.M13);
        var up = new Vector3(_camera.M21, _camera.M22, _camera.M23);
        var forward = new Vector3(_camera.M31, _camera.M32, _camera.M33);
        var eye = new Vector3(_camera.M41, _camera.M42, _camera.M43);
        var shrink = WeaponPose.ShrinkTowardsEye;

        Vector3 ToCamera(Vector3 world)
        {
            var relative = (world - eye) / shrink;
            return new Vector3(Vector3.Dot(relative, right), Vector3.Dot(relative, up), Vector3.Dot(relative, forward));
        }

        var muzzle = ToCamera(Vector3.Transform(muzzleInModel, barrel));
        var ahead = ToCamera(Vector3.Transform(muzzleInModel + new Vector3(0f, 0f, 0.1f), barrel));
        var onScreen = new Vector2((ahead.X / ahead.Z) - (muzzle.X / muzzle.Z), (ahead.Y / ahead.Z) - (muzzle.Y / muzzle.Z));
        var along = onScreen.LengthSquared() > 1e-10f ? Vector2.Normalize(onScreen) : new Vector2(-0.8821f, 0.4711f);
        _muzzleCamera = muzzle;

        // A shot's smoke is set into the world here, where the muzzle is in the very picture of the shot (the kick has begun),
        // with the place of the eyes and the looking direction of the shot itself. It is first drawn in the next frame, and
        // from then on it stays where it was left, whatever the player does.
        if (_pendingShot is { } shot)
        {
            _smoke.Fire(shot, muzzle, along, shrink);
            _pendingShot = null;
        }

        if (!_blast.IsActive)
        {
            return;
        }

        var across = new Vector2(-along.Y, along.X);   // the barrel's direction turned a quarter to the left

        Vector3 Place(float alongMetres, float sideMetres, float riseMetres) => eye + (
            (right * (muzzle.X + (along.X * alongMetres) + (across.X * sideMetres))) +
            (up * (muzzle.Y + (along.Y * alongMetres) + (across.Y * sideMetres) + riseMetres)) +
            (forward * muzzle.Z)) * shrink;

        // The blast is the source of the light, so it must not be lit by it: its colours are the palette's own.
        Rlgl.DrawRenderBatchActive();
        shader?.SuspendMuzzleLight();
        Rlgl.DisableDepthTest();
        Span<Vector2> corners = stackalloc Vector2[5];
        Span<Vector3> points = stackalloc Vector3[5];
        for (var layer = 0; layer < MuzzleBlast.FlashLayers; layer++)
        {
            if (!MuzzleBlast.FlashPolygon(_blast.Tick, layer, corners))
            {
                break;
            }

            for (var corner = 0; corner < 5; corner++)
            {
                points[corner] = Place(corners[corner].X, corners[corner].Y, 0f);
            }

            DrawFlatPolygon(points, BlastColour(layer == 0 ? BlastShade.FlashOuter : BlastShade.FlashInner));
        }

        Rlgl.DrawRenderBatchActive();
        shader?.ResumeMuzzleLight();
        Rlgl.EnableDepthTest();
    }

    private Color BlastColour(BlastShade shade) => BlastColour(shade, _blast.Consecrated);

    private static Color BlastColour(BlastShade shade, bool consecrated)
    {
        var (r, g, b) = MuzzleBlast.Colour(shade, consecrated);
        return new Color(r, g, b, (byte)255);
    }

    // The smoke of the shots stands in the world: each square is a flat square turned to the eye, at the place the shot left
    // it, with the depth test against the walls but without writing depth (the squares are painted in order over one another,
    // as in the probe; the older cloud, being further away or not, first). It is not lit by the shot's own light and shines
    // with its own colour (glow 1), so it shows its palette colour; the fog still covers it far away.
    public void DrawSmoke(LevelShader levelShader, Vector3 eye, Vector3 forward)
    {
        ArgumentNullException.ThrowIfNull(levelShader);

        if (_smoke.Clouds.Count == 0)
        {
            return;
        }

        var camera = CameraToWorld(eye, forward);
        var facing = camera;
        facing.Translation = Vector3.Zero;
        Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];

        Rlgl.DrawRenderBatchActive();
        levelShader.SuspendMuzzleLight();
        levelShader.SetGlow(1f);
        Rlgl.DisableDepthMask();
        foreach (var cloud in _smoke.Clouds)
        {
            var count = cloud.Squares(squares);
            for (var index = 0; index < count; index++)
            {
                var square = squares[index];
                var place = facing;
                place.Translation = square.Centre;
                ShadedBox.DrawGlowing(place, new Vector3(square.Size, square.Size, 0.0001f), BlastColour(square.Shade, cloud.Consecrated));
            }
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        levelShader.SetGlow(0f);
        levelShader.ResumeMuzzleLight();
    }

    // A flat convex polygon in one colour, every pixel exactly that colour (no shading): a fan of triangles, each drawn from
    // both sides so the winding does not matter.
    private static void DrawFlatPolygon(ReadOnlySpan<Vector3> points, Color colour)
    {
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
        for (var corner = 1; corner < points.Length - 1; corner++)
        {
            Rlgl.Vertex3f(points[0].X, points[0].Y, points[0].Z);
            Rlgl.Vertex3f(points[corner].X, points[corner].Y, points[corner].Z);
            Rlgl.Vertex3f(points[corner + 1].X, points[corner + 1].Y, points[corner + 1].Z);
            Rlgl.Vertex3f(points[0].X, points[0].Y, points[0].Z);
            Rlgl.Vertex3f(points[corner + 1].X, points[corner + 1].Y, points[corner + 1].Z);
            Rlgl.Vertex3f(points[corner].X, points[corner].Y, points[corner].Z);
        }

        Rlgl.End();
    }

    public (Vector3 Position, float Strength) MuzzleLight(Vector3 eye, Vector3 forward)
    {
        var strength = MuzzleBlast.Has(_hands.Ranged) ? _blast.LightStrength : 0f;
        var position = eye + Vector3.TransformNormal(_muzzleCamera * WeaponPose.ShrinkTowardsEye, CameraToWorld(Vector3.Zero, forward));
        return (position, strength);
    }

    // A sleeve on the grip: the cuff rigidly, the forearm turned around its pivot towards the shoulder.
    private void DrawSleeve(TexturedModel sleeve, Matrix4x4 grip, Matrix4x4 forearmTurn)
    {
        _sleeveTurns[1] = forearmTurn;
        sleeve.Rig.Pose(_sleeveTurns, grip, _sleeveFrames);
        sleeve.DrawPart(0, _sleeveFrames[0]);
        sleeve.DrawPart(1, _sleeveFrames[1]);
    }

    // A model of one part (the sword) on the grip.
    private void DrawOnePart(TexturedModel model, Matrix4x4 grip)
    {
        model.Rig.Pose(_oneTurn, grip, _oneFrame);
        model.DrawPart(0, _oneFrame[0]);
    }

    /// <summary>
    /// Matrix from camera space (x = right, y = up, z = forward) to world positions.
    /// Right = forward x up: with the view along +Z, right is -X (same as the player's walking directions).
    /// </summary>
    private static Matrix4x4 CameraToWorld(Vector3 eye, Vector3 forward)
    {
        var f = Vector3.Normalize(forward);
        var right = Vector3.Normalize(Vector3.Cross(f, Vector3.UnitY));
        var up = Vector3.Cross(right, f);
        return new Matrix4x4(
            right.X, right.Y, right.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            f.X, f.Y, f.Z, 0f,
            eye.X, eye.Y, eye.Z, 1f);
    }

    private static float Deg(float degrees) => degrees * MathF.PI / 180f;

    private static Color Blend(Color from, Color to, float amount) => new(
        (byte)(from.R + (to.R - from.R) * amount),
        (byte)(from.G + (to.G - from.G) * amount),
        (byte)(from.B + (to.B - from.B) * amount),
        (byte)255);

    private static float EaseInOut(float t) => t * t * (3f - 2f * t);
}
