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

    /// <summary>Advances the animations by the real time of the last frame.</summary>
    void Update(float frameSeconds, Player player);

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
internal sealed class WeaponView(WeaponModels? models = null, LevelShader? shader = null) : IWeaponView
{
    private const float RecoilSeconds = 0.18f;
    private const float FlashSeconds = 0.06f;

    // Bob: how far the hands move while walking, and how many bob cycles per metre walked. Small and slow = gliding.
    private const float BobAmount = 0.004f;
    private const float BobCyclesPerMetre = 0.3f;

    // Sway: how far the hands trail behind per radian of turning, the most they trail, and how quickly they catch up
    // (per second - higher = stiffer). Also how far they lean against walking sideways or forward, per m/s.
    private const float TurnSwayPerRadian = 0.05f;
    private const float MaxTurnSway = 0.025f;
    private const float SwayCatchUp = WeaponPose.WindUpCatchUp;
    private const float WalkSwayPerSpeed = 0.0016f;

    // Landing: the hands sink this much further than the eyes per metre of landing dip, and tilt down a little.
    private const float DipFollow = 0.35f;
    private const float DipTiltDegreesPerMetre = 60f;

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

    private float _swing = 1f;      // 0 = swing starts, 1 = finished
    private float _swingSeconds = WeaponPose.FixedSwingSeconds; // the melee weapon's (the axe's from its cooldown)
    private float _windUp;          // 0 = blade at rest, 1 = fully drawn back for a charged swing
    private bool _fullyCharged;
    private float _time;
    private float _recoil = 1f;     // 0 = shot fired, 1 = settled
    private float _flash;           // 1 = bright, fading to 0
    private bool _holyFlash;        // the last shot was consecrated: white-blue flash
    private bool _consecrated;      // consecrated ammunition loaded: the barrel shimmers
    private WeaponKind _melee;      // which melee weapon is in the left hand
    private WeaponKind _ranged;     // which ranged weapon is in the right hand
    private readonly ReloadMotion _reload = new();
    private readonly KnifeThrowClock _knifeThrow = new();
    private readonly LongWeaponRecoilClock _longRecoil = new();   // the kick of the rifle and the blunderbuss (issue #878)
    private readonly MuzzleBlastClock _blast = new();   // the pistol's flash, smoke and light (issue #853)
    private Matrix4x4 _camera = Matrix4x4.Identity;      // camera space to world, of the frame being drawn
    private ShotFired? _pendingShot;     // a pistol shot whose smoke is set into the world when its muzzle is drawn
    private int _pendingDraws;          // the pictures drawn since then: a shot whose muzzle was not drawn in its own picture is dropped
    private readonly MuzzleSmoke _smoke = new();      // the smoke of the shots, standing in the world (issue #853)
    private Vector3 _muzzleCamera = new(0.12f, -0.07f, 0.466f);   // the pistol's muzzle in camera space (unshrunk metres)
    private float _bobPhase;
    private float _bobStrength;
    private Vector2 _turnSway;      // x = right, y = up, in metres
    private Vector2 _walkSway;
    private float _dip;             // landing dip of the eyes, followed softly
    private float? _lastYaw;
    private float? _lastPitch;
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
    private Magazine _magazine = new(1, 1f);   // the drawn ranged weapon's, set in Update
    private Matrix4x4 _modelMotion = Matrix4x4.Identity;
    private readonly Matrix4x4[] _whipTurns = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Matrix4x4[] _whipFrames = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Matrix4x4[] _lashFrames = new Matrix4x4[WhipPose.Parts.Count];
    private TexturedModel? _lash;   // the whip whose lash is still to be drawn in the world's depth
    private float _whirl;           // the whip's loop whirling while charging (turns, 0..1)
    private Matrix4x4 _loopMotion;  // the movements for the whip's loop at rest: shrunk a little more (WhipPose.LoopNearer)

    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case MeleeSwung:
                _swing = 0f;
                _whirl = 0f;
                break;
            case ReloadFinished:
                // The reload ran to its end: the click was the last of it, nothing to fade out.
                _reload.Reset();
                break;
            case ShotFired shot:
                _recoil = 0f;
                _flash = 1f;
                _holyFlash = shot.Consecrated;
                _longRecoil.Fire(shot.Weapon);
                if (MuzzleBlast.Has(shot.Weapon))
                {
                    _blast.Fire(shot.Consecrated);
                    _pendingShot = shot;
                    _pendingDraws = 0;
                }

                _knifeThrow.Released(shot.Weapon);
                break;
        }
    }

    public void Update(float frameSeconds, Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        // The heavy axe's swing takes a share of its cooldown (issue #776); blade and club keep their fixed time.
        _swingSeconds = WeaponPose.SwingSeconds(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
        _swing = MathF.Min(1f, _swing + frameSeconds / _swingSeconds);
        _recoil = MathF.Min(1f, _recoil + frameSeconds / RecoilSeconds);
        _flash = MathF.Max(0f, _flash - frameSeconds / FlashSeconds);
        _blast.Step(frameSeconds);
        _longRecoil.Step(frameSeconds);
        _smoke.Step(frameSeconds);

        _consecrated = player.IsConsecrated;
        _melee = player.Melee;
        _ranged = player.Ranged.Kind;

        // Reloading: the motion follows the magazine of the weapon in the hand, and only if that weapon has a motion of
        // its own; a weapon switch starts from rest, a cancel fades out in a tenth of a second.
        var magazine = player.Ranged.Magazine;
        _magazine = magazine;
        _reload.Step(_ranged, magazine is { IsReloading: true }, magazine.ReloadProgress, frameSeconds);
        _knifeThrow.Step(_ranged, frameSeconds);

        // Bob only while walking on the ground; fades in and out instead of switching on and off.
        var walking = player.IsGrounded ? Math.Clamp(player.HorizontalSpeed / player.WalkSpeed, 0f, 1f) : 0f;
        _bobStrength += (walking - _bobStrength) * MathF.Min(1f, frameSeconds * 8f);
        _bobPhase += player.HorizontalSpeed * frameSeconds * BobCyclesPerMetre * 2f * MathF.PI;

        // Every soft movement uses the same "catch up a part of the way each frame" smoothing, so nothing jumps.
        var catchUp = 1f - MathF.Exp(-SwayCatchUp * frameSeconds);
        _time += frameSeconds;

        // Charging the blade: drawn back a little at once, further the longer it is held.
        var charge = player.MeleeCharge;
        var windUpTarget = charge.IsCharging ? 0.25f + 0.75f * charge.Fraction : 0f;
        _windUp = WeaponPose.WindUpStep(_windUp, windUpTarget, frameSeconds);
        _fullyCharged = charge.IsCharging && charge.Fraction >= 1f;
        _whirl = WhipPose.WhirlStep(_whirl, _windUp, charge.IsCharging, frameSeconds);

        // Turning: the hands lag behind the view and then glide back to their place.
        var yaw = player.View.YawRadians;
        var pitch = player.View.PitchRadians;
        if (_lastYaw is { } lastYaw && _lastPitch is { } lastPitch)
        {
            var turned = new Vector2(
                MathF.IEEERemainder(yaw - lastYaw, 2f * MathF.PI),
                pitch - lastPitch);
            _turnSway -= turned * TurnSwayPerRadian;
            if (_turnSway.Length() > MaxTurnSway)
            {
                _turnSway = Vector2.Normalize(_turnSway) * MaxTurnSway;
            }
        }

        _lastYaw = yaw;
        _lastPitch = pitch;
        _turnSway -= _turnSway * catchUp;

        // Walking: the hands lean a little against the direction of movement (sideways and forward/back).
        var velocity = player.Velocity;
        var sideways = Vector3.Dot(velocity, player.View.FlatRight);
        var forwards = Vector3.Dot(velocity, player.View.FlatForward);
        var walkTarget = new Vector2(-sideways, -forwards * 0.3f) * WalkSwayPerSpeed;
        _walkSway += (walkTarget - _walkSway) * catchUp;

        // Landing: follow the eyes' nod a little deeper and a little later.
        _dip += (player.LandingDip.Depth - _dip) * MathF.Min(1f, catchUp * 2f);
    }

    public void Draw(Vector3 eye, Vector3 forward)
    {
        // The shot's smoke is made when the pistol is drawn in the picture of the shot. If that picture did not draw it
        // (another weapon in hand, no weapon shown), the shot is dropped, not set down later at a stale place.
        if (_pendingShot is not null && _pendingDraws++ >= 1)
        {
            _pendingShot = null;
        }

        // Bob: a small figure eight - side to side once, up and down twice per cycle.
        var bob = new Vector3(MathF.Sin(_bobPhase) * BobAmount, -MathF.Abs(MathF.Cos(_bobPhase)) * BobAmount, 0f)
            * _bobStrength;
        var sway = new Vector3(_turnSway.X + _walkSway.X, _turnSway.Y + _walkSway.Y - _dip * DipFollow, 0f);

        // All soft movements together, applied to both hands in camera space.
        var soft =
            Matrix4x4.CreateRotationX(Deg(_dip * DipTiltDegreesPerMetre)) *
            Matrix4x4.CreateTranslation(bob + sway);
        var camera = CameraToWorld(eye, forward);
        _camera = camera;
        var motion = soft * camera;

        // The models: the same movements, then shrunk towards the eye (out of the walls, the picture unchanged).
        var modelMotion = soft * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye) * camera;
        _loopMotion = soft * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye * WhipPose.LoopNearer) * camera;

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
        var t = WeaponPose.SwingCurve(_swing);
        var sweep = t * WeaponPose.SwingYawDegrees;        // degrees around the camera's up axis, the tip turning to the right
        var tilt = 20f + t * WeaponPose.SwingRollDegrees;   // blade leans over while swinging

        // Wind-up while charging: the tip turns back to the left, the hand pulls back. Fully charged, it trembles.
        var tremble = _fullyCharged ? MathF.Sin(_time * 45f) * 0.0012f : 0f;

        if (models is not null && models.TryGetMelee(_melee, out var blade, out var bladeHand))
        {
            // The sleeve hangs on the grip; the club, the axe and the whip bend in the cuff (issues #417, #776, #786).
            var pose = WeaponPose.Blade(t, _windUp, tremble);
            var grip = pose * modelMotion;
            var bend = WeaponPose.MeleeBend(_melee, t, _windUp);
            if (models.TryGetStrike(_melee, out var strike))
            {
                DrawWhip(blade, strike, bend * pose, motion, modelMotion, t);
            }
            else
            {
                DrawOnePart(blade, bend * grip);
            }

            DrawSleeve(bladeHand, grip, WeaponPose.BladeForearm(t, _windUp, tremble, bladeHand.Rig.Pivots[1]));
            return;
        }

        var windUp = new Vector3(-0.03f * _windUp + tremble, 0.015f * _windUp, -0.04f * _windUp);

        var hand =
            Matrix4x4.CreateRotationZ(Deg(-tilt)) *
            Matrix4x4.CreateRotationY(Deg(sweep - 35f * _windUp)) *
            Matrix4x4.CreateTranslation(BladeHand + windUp + new Vector3(t * 0.06f, t * 0.04f, 0f)) *
            motion;

        if (_melee == WeaponKind.Club)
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
        if (!WhipPose.ShowsStrike(_swing, t))
        {
            WhipPose.RestTurns(_whirl, _whipTurns);
            rest.Rig.Pose(_whipTurns, pose * modelMotion, _whipFrames);
            rest.DrawPart(0, _whipFrames[0]);
            rest.Rig.Pose(_whipTurns, pose * _loopMotion, _lashFrames);
            for (var part = 1; part < _lashFrames.Length; part++)
            {
                rest.DrawPart(part, _lashFrames[part]);
            }

            return;
        }

        WhipPose.LashTurns(_swing, _whipTurns);
        strike.Rig.Pose(_whipTurns, pose * modelMotion, _whipFrames);
        strike.DrawPart(0, _whipFrames[0]);
        strike.Rig.Pose(_whipTurns, pose * motion, _lashFrames);
        _lash = strike;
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
        var kick = 1f - EaseOut(_recoil);
        if (_ranged == WeaponKind.StakeCrossbow && models is { CrossbowLoaded: { } loaded, CrossbowRelaxed: { } relaxed, PistolHand: { } crossbowHand })
        {
            DrawCrossbowModel(loaded, relaxed, crossbowHand, kick);
            return;
        }

        if (_ranged == WeaponKind.ThrowingKnives && models is { KnifeHand: { } knife, PistolHand: { } knifeHand })
        {
            DrawKnivesModel(knife, knifeHand);
            return;
        }

        if (models is { PistolHand: { } longHand } && models.LongWeapons.TryGetValue(_ranged, out var longWeapon))
        {
            DrawLongWeaponModel(longWeapon, longHand);
            return;
        }

        if (_ranged == WeaponKind.Pistol && models is { Pistol: { } pistol, PistolHand: { } pistolHand })
        {
            DrawPistolModel(pistol, pistolHand, WeaponPose.Pistol(kick, _reload.Progress, _reload.Weight) * modelMotion, kick);
            return;
        }

        var hand =
            Matrix4x4.CreateRotationX(Deg(-14f * kick)) *
            Matrix4x4.CreateTranslation(PistolHand + new Vector3(0f, 0.012f * kick, -0.035f * kick)) *
            motion;

        if (_ranged == WeaponKind.StakeCrossbow)
        {
            DrawCrossbowBoxes(hand);
            return;
        }

        if (_ranged == WeaponKind.ThrowingKnives)
        {
            DrawKnifeBoxes(hand);
            return;
        }

        // Consecrated ammunition loaded: the barrel shimmers pale and holy.
        var barrel = _consecrated ? Blend(DarkSilver, HolyGlow, 0.45f + 0.35f * MathF.Sin(_time * 6f)) : DarkSilver;
        var muzzle = 0.14f;
        if (_ranged == WeaponKind.Rifle)
        {
            // The rifle: a wooden stock back towards the shoulder, a long barrel far forward.
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, -0.02f, -0.07f) * hand, new Vector3(0.03f, 0.045f, 0.14f), Wood);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.05f) * hand, new Vector3(0.03f, 0.032f, 0.12f), Iron);
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.006f, 0.2f) * hand, new Vector3(0.014f, 0.014f, 0.2f), barrel);
            muzzle = 0.31f;
        }
        else if (_ranged == WeaponKind.Blunderbuss)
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
        var magazine = _magazine;
        var reloading = magazine.IsReloading;
        var progress = _reload.Progress;
        var grip = StakeCrossbowPose.Pose(kick, progress, _reload.Weight) * _modelMotion;
        var model = StakeCrossbowPose.ShowsLoaded(magazine.Rounds, reloading, progress) ? loaded : relaxed;
        StakeCrossbowPose.Turns(progress, _reload.Weight, _crossbowTurns);
        model.Rig.Pose(_crossbowTurns, grip, _crossbowFrames);
        model.DrawPart(0, _crossbowFrames[0]);
        model.DrawPart(StakeCrossbowPose.CrankIndex, _crossbowFrames[StakeCrossbowPose.CrankIndex]);
        if (StakeCrossbowPose.ShowsStake(magazine.Rounds, reloading, progress))
        {
            model.DrawPart(StakeCrossbowPose.StakeIndex, _crossbowFrames[StakeCrossbowPose.StakeIndex]);
        }

        DrawSleeve(hand, grip, StakeCrossbowPose.Forearm(kick, progress, _reload.Weight, hand.Rig.Pivots[1]));
    }

    // The throwing knives (issue #821): as many as the magazine holds stand as a fan out of the cuff; cuff and knives
    // move as one through throw and reload (ThrowingKnivesPose), the thrown knife flies in the world (ThrownKnifeView).
    private void DrawKnivesModel(TexturedModel knife, TexturedModel hand)
    {
        var magazine = _magazine;
        var move = ThrowingKnivesPose.Motion(_knifeThrow.Tick, _reload.Progress, _reload.Weight);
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
    // the pistol does, and with consecrated ammunition the weapon shimmers pale and holy. Reload comes with issue #860.
    private void DrawLongWeaponModel(TexturedModel weapon, TexturedModel hand)
    {
        var kick = _longRecoil.Amount(_ranged);
        var grip = LongWeaponPose.Hand(_ranged, kick) * _modelMotion;
        weapon.Rig.Pose(_longTurns, LongWeaponPose.Weapon(_ranged, kick) * _modelMotion, _longFrames);
        // The model has no barrel of its own (one part for stock and barrel), so the whole gun shimmers.
        if (_consecrated)
        {
            shader?.SetFlash(HolyGlow, 0.45f + 0.35f * MathF.Sin(_time * 6f));
        }

        weapon.DrawPart(0, _longFrames[0]);
        if (_consecrated)
        {
            shader?.SetFlash(HolyGlow, 0f);
        }

        weapon.DrawPart(1, _longFrames[1]);
        DrawSleeve(hand, grip, LongWeaponPose.Forearm(_ranged, hand.Rig.Pivots[1], kick));
        DrawMuzzleBlast(_longFrames[0], LongWeaponPose.Hold(_ranged)!.Muzzle);
    }

    private void DrawPistolModel(TexturedModel pistol, TexturedModel hand, Matrix4x4 grip, float kick)
    {
        for (var p = 0; p < _pistolTurns.Length; p++)
        {
            _pistolTurns[p] = Matrix4x4.Identity;
        }

        _pistolTurns[2] = Rig.Lift(WeaponPose.ReloadCockDegrees(_reload.Progress, _reload.Weight, kick));
        pistol.Rig.Pose(_pistolTurns, grip, _pistolFrames);

        pistol.DrawPart(0, _pistolFrames[0]);
        // Consecrated ammunition loaded: the barrel shimmers pale and holy, as with the placeholder.
        if (_consecrated)
        {
            shader?.SetFlash(HolyGlow, 0.45f + 0.35f * MathF.Sin(_time * 6f));
        }

        pistol.DrawPart(1, _pistolFrames[1]);
        if (_consecrated)
        {
            shader?.SetFlash(HolyGlow, 0f);
        }

        pistol.DrawPart(2, _pistolFrames[2]);
        pistol.DrawPart(3, _pistolFrames[3]);
        DrawSleeve(hand, grip, WeaponPose.PistolForearm(kick, _reload.Progress, _reload.Weight, hand.Rig.Pivots[1]));

        // The muzzle blast (issue #853): the flash cone and the cloud of smoke, drawn flat over everything, pale cold after a
        // consecrated shot. The model's own flash part (4) is no longer drawn.
        DrawMuzzleBlast(_pistolFrames[1], PistolMuzzle);
    }

    // Where the pistol's barrel ends in its own model space (the flash part of the model starts there).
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
        var strength = MuzzleBlast.Has(_ranged) ? _blast.LightStrength : 0f;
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

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

    private static float EaseInOut(float t) => t * t * (3f - 2f * t);
}
