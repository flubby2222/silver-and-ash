using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the hands of one player move in the first-person view, as pure arithmetic (issue #881, moved out of the game's
/// weapon view): the soft movements of both hands - a slow, gentle bob while walking, hands that trail behind when looking
/// around or walking sideways ("weapon sway"), a dip with the landing nod - and the clocks of the weapons' own movements
/// (the swing and wind-up of the melee weapon, the kick of the pistol and the crossbow, the kick of the long weapons, the
/// reload and the throw of the knives). The game calls <see cref="OnEvent"/> for every event of a tick and <see cref="Step"/> once a
/// frame with the frame's real time, and draws the weapons with these values; the tests drive it the same way, tick by tick.
/// The flash, the muzzle blast and the smoke are effects of the picture and stay in the game.
/// </summary>
public sealed class HandsMotion
{
    // The pistol's and the crossbow's kick: back and up at once, then easing back into place in this time.
    private const float RecoilSeconds = 0.18f;

    // Bob: how far the hands move while walking, and how many bob cycles per metre walked. Small and slow = gliding.
    private const float BobAmount = 0.004f;
    private const float BobCyclesPerMetre = 0.3f;

    // Sway: how far the hands trail behind per radian of turning, the most they trail, and how quickly they catch up
    // (per second - higher = stiffer). Also how far they lean against walking sideways or forward, per m/s.
    private const float TurnSwayPerRadian = 0.05f;

    /// <summary>
    /// The most the hands trail behind when looking around (metres), however fast the view turns and at any frame rate. It
    /// is what was drawn at most at 60 frames per second before the cap came last (0.025 m less one frame's catching up,
    /// issue #881): the picture at 60 frames per second keeps its greatest trailing.
    /// </summary>
    public const float MaxTurnSway = 0.0226f;

    private const float SwayCatchUp = WeaponPose.WindUpCatchUp;
    private const float WalkSwayPerSpeed = 0.0016f;

    // Landing: the hands sink this much further than the eyes per metre of landing dip, and tilt down a little.
    private const float DipFollow = 0.35f;
    private const float DipTiltDegreesPerMetre = 60f;

    private readonly ReloadMotion _reload = new();
    private readonly LongWeaponRecoilClock _longRecoil = new();   // the kick of the rifle and the blunderbuss (issue #878)
    private readonly AxeStrike _axe = new();              // the strike of the hunter's axe (issue #1103)
    private readonly BladeThrust _blade = new();          // the thrust of the silver blade (issue #1583)
    private readonly ClubStrike _club = new();            // the strikes of the club and the whip (issue #1379)
    private readonly WhipStrike _whip = new();
    private readonly WhipCharge _whipCharge = new();      // the whip's loop while charging (issue #983)
    private readonly WhipLash _whipLash = new();
    private readonly KnifeHandClock _knives = new();      // the throw and the reload of the knives (issue #1459)
    private readonly KnifeHandDive _knifeHand = new();    // the hand with them as it is drawn (issue #1751)
    private bool _knifeThrown;      // the wait of the knives in the hand comes from a throw of this hand (issue #1459)
    private float _recoil = 1f;     // 0 = shot fired, 1 = settled
    private float _bobPhase;
    private float _bobStrength;
    private Vector2 _turnSway;      // x = right, y = up, in metres
    private Vector2 _walkSway;
    private float _dip;             // landing dip of the eyes, followed softly
    private float? _lastYaw;
    private float? _lastPitch;

    /// <summary>The hands of player <paramref name="playerId"/>; the events of other players are ignored (ADR 0003).</summary>
    public HandsMotion(int playerId) => PlayerId = playerId;

    /// <summary>The player whose hands these are.</summary>
    public int PlayerId { get; }

    /// <summary>The swing of the melee weapon: 0 = the swing starts, 1 = finished.</summary>
    public float Swing { get; private set; } = 1f;

    /// <summary>The wind-up of a charged swing: 0 = at rest, 1 = fully drawn back.</summary>
    public float WindUp { get; private set; }

    /// <summary>True while a charged swing is fully charged (the weapon trembles).</summary>
    public bool FullyCharged { get; private set; }

    /// <summary>The real time passed since the start, in seconds (for trembling and shimmering).</summary>
    public float Time { get; private set; }

    /// <summary>How the whip's loop hangs: swinging and curled tighter while charging (<see cref="WhipCharge"/>).</summary>
    public WhipLoop WhipLoop => _whipCharge.Loop;

    /// <summary>Consecrated ammunition is loaded (the barrel shimmers).</summary>
    public bool Consecrated { get; private set; }

    /// <summary>The melee weapon in the left hand.</summary>
    public WeaponKind Melee { get; private set; }

    /// <summary>The ranged weapon in the right hand.</summary>
    public WeaponKind Ranged { get; private set; }

    /// <summary>The magazine of the ranged weapon in the hand, as of the last <see cref="Step"/>.</summary>
    public Magazine Magazine { get; private set; } = new(1, 1f);

    /// <summary>How far the reload motion is (see <see cref="ReloadMotion.Progress"/>).</summary>
    public float ReloadProgress => _reload.Progress;

    /// <summary>How far the wait after the last shot has run (issue #1146): 0 = just shot, 1 = ready (see <see cref="Cooldown.RemainingFraction"/>), as of the last <see cref="Step"/>.</summary>
    public float WaitProgress { get; private set; } = 1f;

    /// <summary>How strongly the reload motion is shown (see <see cref="ReloadMotion.Weight"/>).</summary>
    public float ReloadWeight => _reload.Weight;

    /// <summary>
    /// The tick of the knife hand's table (issue #1459, see <see cref="KnifeHandClock.Tick"/>), as of the last <see cref="Step"/>:
    /// the wait after the last throw, <see cref="KnifeHandMotion.WaitTicks"/> when the hand is at rest.
    /// </summary>
    public float KnifeTick => _knives.Tick;

    /// <summary>The posture of the hand with the throwing knives: the throw and the reload, as of the last <see cref="Step"/>.</summary>
    public KnifeHandRow KnifeRow => _knifeHand.Row;

    /// <summary>The kick of the pistol and the crossbow: 1 at the shot, easing back to 0.</summary>
    public float Kick => 1f - EaseOut(_recoil);

    /// <summary>The kick of the long weapon in the hand (see <see cref="LongWeaponRecoilClock.Amount"/>).</summary>
    public float LongKick => _longRecoil.Amount(Ranged);

    /// <summary>How far the hands trail behind the turning view (metres), as of the last <see cref="Step"/>.</summary>
    public float TurnSway => _turnSway.Length();

    /// <summary>True if the view turned so fast in the last <see cref="Step"/> that the trailing reached <see cref="MaxTurnSway"/>.</summary>
    public bool TurnSwayCapped { get; private set; }

    /// <summary>The trembling of a fully charged melee weapon (metres to the side), 0 otherwise.</summary>
    public float Tremble => FullyCharged ? MathF.Sin(Time * 45f) * 0.0012f : 0f;

    /// <summary>How strongly the hands bob, 0 to 1: the share of the player's current walking speed they are going at.</summary>
    public float BobStrength => _bobStrength;

    /// <summary>
    /// All soft movements together, applied to both hands in camera space (x = right, y = up, z = forward): the tilt of the
    /// landing dip, then the bob - a small figure eight, side to side once, up and down twice per cycle - and the trailing.
    /// </summary>
    public Matrix4x4 Soft
    {
        get
        {
            var bob = new Vector3(MathF.Sin(_bobPhase) * BobAmount, -MathF.Abs(MathF.Cos(_bobPhase)) * BobAmount, 0f)
                * _bobStrength;
            var sway = new Vector3(_turnSway.X + _walkSway.X, _turnSway.Y + _walkSway.Y - _dip * DipFollow, 0f);
            return
                Matrix4x4.CreateRotationX(Deg(_dip * DipTiltDegreesPerMetre)) *
                Matrix4x4.CreateTranslation(bob + sway);
        }
    }

    /// <summary>
    /// The arm that holds the melee weapon in its fist (<see cref="MeleeModelFiles.FistTurnDegrees"/>: the hunter's axe, the club
    /// and the whip), as of the last <see cref="Step"/>, without the soft movements. <paramref name="forearmPivot"/>: from the
    /// sleeve's file.
    /// </summary>
    public FistArm Fist(Vector3 forearmPivot) => Melee switch
    {
        WeaponKind.Club => FistGrip.Hold(_club.Pose, Tremble),
        WeaponKind.Whip => FistGrip.Hold(_whip.Pose, Tremble),
        _ => FistGrip.Hold(_axe.Pose, AxeStrike.Rest, Tremble, forearmPivot),
    };

    /// <summary>
    /// Every part of the whip in the fist, as of the last <see cref="Step"/>: corner relative to its pivot to camera space, soft
    /// movements and shrinking (<see cref="ModelMotion"/>) included. The handle and a coiled lash are drawn with the weapons, a
    /// thrown lash in the world (<see cref="WhipPicture.InWorld"/>).
    /// </summary>
    /// <param name="rest">The rig of the rest file.</param>
    /// <param name="strike">The rig of the strike file.</param>
    /// <param name="frames">Gets the frames, in the order of <see cref="WhipPose.Parts"/>.</param>
    public WhipPicture Whip(Rig rest, Rig strike, Span<Matrix4x4> frames)
    {
        var handle = FistGrip.WeaponInFist(WeaponPose.MeleeModel(WeaponKind.Whip)!) * FistGrip.Hold(_whip.Pose, Tremble).Unit;
        return _whipLash.Place(rest, strike, handle, Soft, Swing, WindUp, _whipCharge, frames);
    }

    /// <summary>
    /// The grip of the weapon that thrusts (<see cref="MeleeModelFiles.Thrusts"/>: the silver blade), as of the last <see cref="Step"/>, trembling
    /// when fully charged, without the soft movements (<see cref="BladeThrust.Placed"/>). The sleeve has its own pose (<see cref="ThrustSleeve"/>).
    /// </summary>
    public Matrix4x4 Thrust => _blade.Pose * Matrix4x4.CreateTranslation(Tremble, 0f, 0f);

    /// <summary>
    /// The sleeve of the weapon that thrusts, file to camera space, trembling with it (<see cref="BladeThrust.Sleeve"/>, issue #1661):
    /// the arm keeps the way it runs, the hand bends in the cuff. Placed like <see cref="Thrust"/>.
    /// </summary>
    public Matrix4x4 ThrustSleeve => _blade.Sleeve * Matrix4x4.CreateTranslation(Tremble, 0f, 0f);

    /// <summary>
    /// The hand with the throwing knives, as of the last <see cref="Step"/>, without the soft movements (issue #1459): the
    /// throw, the reload and the knives left in it. <paramref name="hand"/> is the rig of <see cref="KnifeHandPose.HandFile"/>.
    /// </summary>
    public KnifeHandPicture Knives(Rig hand) => KnifeHandPose.Place(
        hand,
        KnifeRow,
        _knifeHand.Stock);

    /// <summary>
    /// The movements of the models: <paramref name="soft"/> (<see cref="Soft"/>), then shrunk towards the eye
    /// (<see cref="WeaponPose.ShrinkTowardsEye"/>: out of the walls, the picture unchanged). Still in camera space.
    /// </summary>
    public static Matrix4x4 ModelMotion(Matrix4x4 soft) => soft * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);

    /// <summary>The movements of the whip's loop at rest: as <see cref="ModelMotion"/>, shrunk a little more (<see cref="WhipPose.LoopNearer"/>).</summary>
    public static Matrix4x4 LoopMotion(Matrix4x4 soft) => soft * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye * WhipPose.LoopNearer);

    /// <summary>Reacts to something this player did in the simulation: a swing, a blow that landed, a finished reload, a shot.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case MeleeSwung swung when swung.PlayerId == PlayerId:
                Swing = 0f;
                _axe.Begin(WindUp);
                _blade.Begin(WindUp);
                _club.Begin(WindUp);
                _whip.Begin(WindUp);
                _whipCharge.Release();
                break;
            case TargetHitBy { Weapon: Weapon.HuntersAxe } hit when hit.PlayerId == PlayerId:
                _axe.Land();
                break;
            case ReloadFinished finished when finished.PlayerId == PlayerId:
                // The reload ran to its end: the click was the last of it, nothing to fade out.
                _reload.Reset();
                _knives.Reset();
                _knifeHand.Reset();
                break;
            case ShotFired shot when shot.PlayerId == PlayerId:
                _recoil = 0f;
                _longRecoil.Fire(shot.Weapon);
                _knifeThrown = shot.Weapon == WeaponKind.ThrowingKnives;
                _knives.Throw();
                _knifeHand.Throw();
                break;
        }
    }

    /// <summary>Lets the real time of one frame (<paramref name="frameSeconds"/>) pass for the hands of <paramref name="player"/>.</summary>
    public void Step(float frameSeconds, Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        // The heavy axe's swing takes a share of its cooldown (issue #776); blade and club keep their fixed time.
        var swingSeconds = WeaponPose.SwingSeconds(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
        Swing = MathF.Min(1f, Swing + frameSeconds / swingSeconds);
        _recoil = MathF.Min(1f, _recoil + frameSeconds / RecoilSeconds);
        _longRecoil.Step(frameSeconds);

        Consecrated = player.IsConsecrated;
        Melee = player.Melee;
        Ranged = player.Ranged.Kind;

        // Reloading: the motion follows the magazine of the weapon in the hand, and only if that weapon has a motion of
        // its own; a weapon switch starts from rest, a cancel fades out in a tenth of a second.
        var magazine = player.Ranged.Magazine;
        Magazine = magazine;
        _reload.Step(Ranged, magazine is { IsReloading: true }, magazine.ReloadProgress, frameSeconds);
        _knifeThrown &= Ranged == WeaponKind.ThrowingKnives;   // put away: the wait after it starts anew, without a throw
        WaitProgress = player.Ranged.Cooldown.IsReady ? 1f : 1f - player.Ranged.Cooldown.RemainingFraction;
        if (Ranged == WeaponKind.ThrowingKnives)
        {
            _knives.Step(KnifeHandMotion.TickOf(WaitProgress, _knifeThrown), magazine, ReloadWeight, frameSeconds);
            _knifeHand.Step(magazine, KnifeTick, ReloadProgress, _knives.ReloadWeight, frameSeconds);
        }
        else
        {
            _knives.Reset();
            _knifeHand.Reset();
        }

        // Bob only while walking on the ground; fades in and out instead of switching on and off.
        var walking = player.IsGrounded ? Math.Clamp(player.HorizontalSpeed / player.CurrentWalkSpeed, 0f, 1f) : 0f;
        _bobStrength += (walking - _bobStrength) * MathF.Min(1f, frameSeconds * 8f);
        _bobPhase += player.HorizontalSpeed * frameSeconds * BobCyclesPerMetre * 2f * MathF.PI;

        // Every soft movement uses the same "catch up a part of the way each frame" smoothing, so nothing jumps.
        var catchUp = 1f - MathF.Exp(-SwayCatchUp * frameSeconds);
        Time += frameSeconds;

        // Charging the blade: drawn back a little at once, further the longer it is held.
        var charge = player.MeleeCharge;
        var windUpTarget = charge.IsCharging ? 0.25f + 0.75f * charge.Fraction : 0f;
        WindUp = WeaponPose.WindUpStep(WindUp, windUpTarget, frameSeconds);
        FullyCharged = charge.IsCharging && charge.Fraction >= 1f;
        _axe.Step(Swing, WindUp);
        _blade.Step(Swing, WindUp);
        _club.Step(Swing, WindUp);
        _whip.Step(Swing, WindUp);
        _whipCharge.Step(frameSeconds, WindUp, charge.IsCharging, charge.Fraction);

        // Turning: the hands lag behind the view and then glide back to their place. First they catch up a part of the way,
        // then they fall behind by this frame's turning, and the cap comes last: what is drawn never trails further than
        // MaxTurnSway, at any frame rate (issue #881, review of PR 883 - with the cap before the catching up, the drawn
        // trailing reached the cap less the catch-up of one frame, more the shorter the frame: 0.0226 m at 60 frames/s,
        // 0.0244 m at 240).
        var yaw = player.View.YawRadians;
        var pitch = player.View.PitchRadians;
        TurnSwayCapped = false;
        _turnSway -= _turnSway * catchUp;
        if (_lastYaw is { } lastYaw && _lastPitch is { } lastPitch)
        {
            var turned = new Vector2(
                MathF.IEEERemainder(yaw - lastYaw, 2f * MathF.PI),
                pitch - lastPitch);
            _turnSway -= turned * TurnSwayPerRadian;
            if (_turnSway.Length() > MaxTurnSway)
            {
                _turnSway = Vector2.Normalize(_turnSway) * MaxTurnSway;
                TurnSwayCapped = true;
            }
        }

        _lastYaw = yaw;
        _lastPitch = pitch;

        // Walking: the hands lean a little against the direction of movement (sideways and forward/back).
        var velocity = player.Velocity;
        var sideways = Vector3.Dot(velocity, player.View.FlatRight);
        var forwards = Vector3.Dot(velocity, player.View.FlatForward);
        var walkTarget = new Vector2(-sideways, -forwards * 0.3f) * WalkSwayPerSpeed;
        _walkSway += (walkTarget - _walkSway) * catchUp;

        // Landing: follow the eyes' nod a little deeper and a little later.
        _dip += (player.LandingDip.Depth - _dip) * MathF.Min(1f, catchUp * 2f);
    }

    private static float Deg(float degrees) => degrees * MathF.PI / 180f;

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
}
