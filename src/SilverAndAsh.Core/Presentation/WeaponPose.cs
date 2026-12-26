using System.Collections.Immutable;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The parts of the weapon models in the hands (assets/models/pistol.glb, blade_fist.glb and the hands pistol_hand.glb,
/// blade_fist_hand.glb, issue #249) and where they are held: in camera space, x = right, y = up, z = forward (metres), the
/// same space and the same movements as the placeholder boxes.
/// <para>
/// In the files the origin is the grip, the barrel or blade points to +z, and +x is the weapon's <em>left</em> side (a
/// normal right-handed model). Camera space has +x on the right, so every pose starts with <see cref="FileToCamera"/>,
/// a mirror of x. The placeholder's camera matrix mirrors as well - together the two give a real turn again, and
/// the faces of the model keep their front sides.
/// </para>
/// </summary>
public static class WeaponPose
{
    public const string Stock = "stock";
    public const string Barrel = "barrel";
    public const string Cock = "cock";
    public const string Fittings = "fittings";
    public const string Sword = "sword";

    /// <summary>Grip and pommel of the whole silver blade (assets/models/blade_whole.glb, issue #841); the file for the hand has them in its one part.</summary>
    public const string Hilt = "hilt";
    public const string Club = "club";
    public const string Axe = "axe";

    /// <summary>The cuff of a sleeve with the short piece of sleeve behind it: hangs rigidly on the weapon.</summary>
    public const string Cuff = "arm_cuff";

    /// <summary>The forearm of a sleeve: a long straight tube, its pivot at the back end of the cuff (issue #265).</summary>
    public const string Forearm = "arm_forearm";

    /// <summary>The sleeve of the throwing knives, the crossbow, the rifle and the blunderbuss: the pistol's old hand, kept for them when the pistol got a new one (#1358). Its forearm points at <see cref="PistolShoulder"/> at rest.</summary>
    public const string OldHandFile = "old_pistol_hand.glb";

    /// <summary>The pistol is rolled this far around its barrel, its top towards the middle of the picture (degrees).</summary>
    public const float PistolRollDegrees = 15f;

    /// <summary>Full recoil: the pistol is lifted this far around the grip (degrees, front end up).</summary>
    public const float RecoilLiftDegrees = 14f;

    /// <summary>Full recoil: the hammer falls forward (degrees for <see cref="Rig.Lift"/>).</summary>
    public const float CockFallDegrees = -38f;

    /// <summary>The blade at rest leans this far over, its top towards the middle of the picture (degrees).</summary>
    public const float BladeRestRollDegrees = 20f;

    /// <summary>
    /// The club and the whip are held this much higher than the blade, the tip up (degrees around the camera's x axis, the
    /// whole pose together with its sleeve) and turned <see cref="MeleeGripYawDegrees"/> about the up axis: they point less
    /// at the middle of the picture (issue #1069, the human's pick "S1" of the second round).
    /// </summary>
    public const float MeleeGripLiftDegrees = 14f;

    /// <summary>The turn about the camera's up axis that goes with <see cref="MeleeGripLiftDegrees"/> (degrees).</summary>
    public const float MeleeGripYawDegrees = -4f;

    /// <summary>At the height of a swing it leans this much further (degrees).</summary>
    public const float SwingRollDegrees = 8f;

    /// <summary>At the height of a swing the tip has turned this far to the right (degrees).</summary>
    public const float SwingYawDegrees = 50f;

    /// <summary>At the height of a swing the tip has dipped this far (degrees, as <see cref="Rig.Lift"/> negated): a chop, not a sweep.</summary>
    public const float SwingDipDegrees = 12f;

    /// <summary>Fully wound up for a charged swing, the tip has turned this far to the left (degrees).</summary>
    public const float WindUpYawDegrees = 35f;

    /// <summary>
    /// Fully wound up, the blade is also lifted this far, its tip up (degrees, as <see cref="Rig.Lift"/>). Without the
    /// lift the sleeve behind the grip swung so close to the eyes that the near plane cut it open in the lower left of
    /// the picture (issue #256); lifted, it runs down out of the picture before it gets that close.
    /// </summary>
    public const float WindUpLiftDegrees = 40f;

    /// <summary>
    /// Every point of a weapon model and its sleeve that lies within the picture stays this close to the eyes (metres),
    /// in every pose, with the forearm turned towards the shoulder as drawn (tested) - the long sleeves run on out of
    /// the picture. The player keeps 35 cm
    /// from every wall (its radius) - the rest is room for bob, sway and the landing dip.
    /// </summary>
    public const float Reach = 0.30f;

    /// <summary>
    /// Nothing of the weapons and sleeves nearer to the eyes than this is drawn (metres): the near plane of their own
    /// depth (<see cref="WeaponDepth"/>). What lies closer is cut off - the sleeve running back past the eyes to the
    /// elbow, but never the cuff or the weapon in view (tested). The world keeps raylib's near plane of 5 cm; with that
    /// one the cuffs were cut open in the lower left of the picture (issue #624).
    /// </summary>
    public const float NearPlane = 0.005f;

    /// <summary>
    /// The models are drawn this much smaller and that much nearer to the eyes, in camera space before the camera
    /// matrix. Shrinking around the eye leaves the picture exactly as it is (every corner stays on its line of sight),
    /// but brings the far end of the barrel, the flash and the blade within <see cref="Reach"/> - out of the walls.
    /// Not smaller: the near plane would cut away the hand (tried with 0.3, then still a glove).
    /// </summary>
    public const float ShrinkTowardsEye = 0.5f;

    /// <summary>The pistol's parts in the order of the rig: barrel, hammer, fittings and flash hang on the stock.</summary>
    public static IReadOnlyList<RigPart> PistolParts { get; } =
    [
        new(Stock, null),
        new(Barrel, Stock),
        new(Cock, Stock),
        new(Fittings, Stock),
    ];

    /// <summary>The silver blade is one part.</summary>
    public static IReadOnlyList<RigPart> BladeParts { get; } = [new(Sword, null)];

    /// <summary>
    /// The whole silver blade without a hand (assets/models/blade_whole.glb, issue #841): cross-guard and blade, grip and
    /// pommel, all on one axis - for every view without a sleeve (HUD, inventory, loot). The file for the hand
    /// (<see cref="BladeParts"/>) has the same axes and the hand with it (issue #1583).
    /// </summary>
    public static IReadOnlyList<RigPart> BladeWholeParts { get; } = [new(Sword, null), new(Hilt, null)];

    /// <summary>The club is one part as well (assets/models/club.glb, issue #403).</summary>
    public static IReadOnlyList<RigPart> ClubParts { get; } = [new(Club, null)];

    /// <summary>The hunter's axe is one part, too (assets/models/hunters_axe.glb, issue #776).</summary>
    public static IReadOnlyList<RigPart> AxeParts { get; } = [new(Axe, null)];

    /// <summary>
    /// The model files of a melee weapon and how it is held (issue #403): one entry per weapon. The hunter's axe, the club and
    /// the whip are held in the closed fist (<see cref="FistGrip"/>, issues #1064 and #1379) and each strikes in its own way
    /// (<see cref="AxeStrike"/>, <see cref="ClubStrike"/>, <see cref="WhipStrike"/>). The whip has a second file for the strike
    /// (<see cref="WhipPose"/>, issue #786); its bend and turn at the grip are those of the handle its lash is posed on
    /// (<see cref="WhipPose.LashReference"/>).
    /// </summary>
    private static readonly ImmutableDictionary<WeaponKind, MeleeModelFiles> MeleeModels =
        new Dictionary<WeaponKind, MeleeModelFiles>
        {
            [WeaponKind.SilverBlade] = new("blade_fist.glb", "blade_fist_hand.glb", BladeParts) { Thrusts = true, SwingSecondsFixed = BladeThrust.Seconds, ImpactShare = BladeThrust.ImpactProgress },
            [WeaponKind.Club] = new("club.glb", "club_hand.glb", ClubParts) { FistTurnDegrees = 0f, FistScale = 1f / FistGrip.Size, FistShift = FistGrip.ShiftOnHandle },
            [WeaponKind.HuntersAxe] = new("hunters_axe.glb", FistGrip.SleeveFile, AxeParts) { FistTurnDegrees = -30f, SwingShareOfCooldown = 0.7f },
            [WeaponKind.Whip] = new("whip_rest.glb", "club_hand.glb", WhipPose.Parts)
            {
                FistTurnDegrees = 0f, FistScale = WhipPose.Scale / FistGrip.Size, FistShift = FistGrip.ShiftOnHandle, Scale = WhipPose.Scale,
                SwingShareOfCooldown = WhipPose.SwingShareOfCooldown, ImpactShare = HoldEnd, StrikeWeapon = "whip_strike.glb",
                BendsAtGrip = true, GripLiftDegrees = MeleeGripLiftDegrees, GripYawDegrees = MeleeGripYawDegrees,
            },
        }.ToImmutableDictionary();

    /// <summary>
    /// The model files of <paramref name="kind"/> (<see cref="MeleeModels"/>). Null: the weapon has no model and is
    /// drawn as placeholder boxes.
    /// </summary>
    public static MeleeModelFiles? MeleeModel(WeaponKind kind) => MeleeModels.GetValueOrDefault(kind);

    /// <summary>
    /// A hand file (pistol_hand.glb, blade_hand.glb) is a sleeve in two parts, both drawn on the frame of the stock or
    /// the sword: the cuff hangs rigidly on the weapon, the forearm turns around its pivot so it always points at the
    /// shoulder (<see cref="ForearmTurn"/>). In the file the forearm already points at the shoulder of the resting pose.
    /// </summary>
    public static IReadOnlyList<RigPart> HandParts { get; } = [new(Cuff, null), new(Forearm, null)];

    /// <summary>
    /// Where the shoulder of the blade's arm is (camera space, before <see cref="ShrinkTowardsEye"/>): below the eyes,
    /// to the left and a little behind them. The blade's forearm always points here.
    /// </summary>
    public static Vector3 BladeShoulder { get; } = new(-0.40f, -0.65f, -0.20f);

    /// <summary>Where the shoulder of the pistol's arm is: the mirror image of <see cref="BladeShoulder"/>.</summary>
    public static Vector3 PistolShoulder { get; } = new(0.40f, -0.65f, -0.20f);

    /// <summary>The shoulder only the pistol's forearm points at (#1358): the arm comes from low right behind, straight into the hand on the grip.</summary>
    public static Vector3 PistolGripShoulder { get; } = new(0.736877f, -0.341709f, -0.752088f);

    /// <summary>Where the pistol's grip rests (camera space).</summary>
    public static Vector3 PistolGrip { get; } = new(0.130565f, -0.075f, 0.255f);

    /// <summary>Where the blade's grip rests (camera space).</summary>
    public static Vector3 BladeGrip { get; } = new(-0.11f, -0.095f, 0.19f);

    /// <summary>Full recoil: the pistol moves this far up and back.</summary>
    public static Vector3 RecoilShift { get; } = new(0f, 0.012f, -0.035f);

    /// <summary>Fully wound up: the blade hand pulls back and to the left (a little down, the lift raises the tip).</summary>
    public static Vector3 WindUpShift { get; } = new(-0.03f, -0.01f, -0.03f);

    /// <summary>At the height of a swing the blade hand has moved this far to the right and up.</summary>
    public static Vector3 SwingShift { get; } = new(0.09f, 0f, 0.03f);

    /// <summary>
    /// How far a swing has come (0..1 of its time) -> the swing value for <see cref="Blade"/> (0 rest, 1 the height).
    /// Weight comes from the timing: a fast strike (the first quarter), a short hold with a little overshoot where
    /// the blade would meet something, then a slow way back that dips a touch past rest and settles. Values above 1 and
    /// below 0 are the overshoot - small (<see cref="SwingOvershoot"/>).
    /// </summary>
    public static float SwingCurve(float s)
    {
        s = Math.Clamp(s, 0f, 1f);
        if (s < StrikeEnd)
        {
            var u = s / StrikeEnd;
            return 1f - ((1f - u) * (1f - u) * (1f - u));
        }

        if (s < HoldEnd)
        {
            var u = (s - StrikeEnd) / (HoldEnd - StrikeEnd);
            return 1f + (SwingOvershoot * MathF.Sin(MathF.PI * u));
        }

        var back = (s - HoldEnd) / (1f - HoldEnd);
        var eased = back * back * (3f - (2f * back));
        var settle = back > 0.55f ? 0.04f * MathF.Sin(MathF.PI * (back - 0.55f) / 0.45f) : 0f;
        return 1f - eased - settle;
    }

    /// <summary>The strike takes this part of a swing (a quarter: 4 of 17 ticks) ...</summary>
    public const float StrikeEnd = 0.25f;

    /// <summary>... the hold at the height until here ...</summary>
    public const float HoldEnd = 0.40f;

    /// <summary>... overshooting by this much of the swing.</summary>
    public const float SwingOvershoot = 0.06f;

    /// <summary>From a model file (+x = the weapon's left) to camera space (+x = right): x mirrored.</summary>
    public static Matrix4x4 FileToCamera { get; } = Matrix4x4.CreateScale(-1f, 1f, 1f);

    /// <summary>
    /// The pistol's grip from the file into camera space. <paramref name="kick"/>: 1 right after a shot, easing to 0.
    /// At rest the barrel runs along the line of sight, rolled so its top leans towards the middle of the picture.
    /// </summary>
    public static Matrix4x4 Pistol(float kick) => Pistol(kick, 0f, 0f);

    /// <summary>
    /// The same with a reload: <paramref name="reload"/> is how far the reload has come (0..1 of its time),
    /// <paramref name="weight"/> how much of the reload motion is shown (0..1: fades in and, if the reload is cancelled,
    /// out again).
    /// </summary>
    public static Matrix4x4 Pistol(float kick, float reload, float weight)
    {
        var (roll, lift, shift) = ReloadOffsets(reload);
        return FileToCamera *
            Matrix4x4.CreateRotationZ(Radians(PistolRollDegrees - (roll * weight))) *
            Matrix4x4.CreateRotationX(Radians((-RecoilLiftDegrees * kick) - (lift * weight))) *
            Matrix4x4.CreateTranslation(PistolGrip + (RecoilShift * kick) + (shift * weight));
    }

    /// <summary>
    /// The reload motion at <paramref name="p"/> (0..1): extra roll (degrees, the top turning away to the right), extra
    /// lift of the muzzle (degrees) and the shift of the hand (camera space). Away in the first 20 %, held (with two
    /// small taps where the rounds go in) until 80 %, back by 92 %, then the hammer click and a small nudge. At 0 and 1
    /// everything is zero. The pistol tilts to the right and the muzzle rises steeply; the hand itself hardly moves (see <see cref="ReloadShift"/>).
    /// </summary>
    public static (float Roll, float Lift, Vector3 Shift) ReloadOffsets(float p)
    {
        p = Math.Clamp(p, 0f, 1f);
        float env;
        if (p < 0.2f)
        {
            var u = p / 0.2f;
            env = u * u * (3f - (2f * u));
        }
        else if (p < 0.8f)
        {
            env = 1f;
        }
        else if (p < 0.92f)
        {
            var u = (p - 0.8f) / 0.12f;
            env = 1f - (u * u * (3f - (2f * u)));
        }
        else
        {
            env = 0f;
        }

        // Two taps while the rounds go in: the hand bobs.
        var tap = (p is > 0.3f and < 0.7f) ? MathF.Abs(MathF.Sin((p - 0.3f) / 0.4f * 2f * MathF.PI)) * 0.012f : 0f;
        // The nudge of the hammer click.
        var nudge = p > 0.92f ? MathF.Sin(MathF.PI * (p - 0.92f) / 0.08f) * 0.012f : 0f;
        var click = new Vector3(0f, nudge, -nudge);
        return (ReloadRollDegrees * env, ReloadLiftDegrees * env,
            (ReloadShift * env) + new Vector3(0f, -tap, 0f) + click);
    }

    /// <summary>Reloading: the pistol rolls this far (degrees, its top turning away to the right) ...</summary>
    public const float ReloadRollDegrees = 25f;

    /// <summary>... the muzzle rises this far (degrees) ...</summary>
    public const float ReloadLiftDegrees = 40f;

    /// <summary>... and the hand moves a little to the right and back, not down (camera space, metres): more would cover the reload display of the HUD.</summary>
    public static Vector3 ReloadShift { get; } = new(0.01f, 0.0f, -0.02f);

    /// <summary>How fast the reload motion fades in and out (per second): a tenth of a second from nothing to all.</summary>
    public const float ReloadFadePerSecond = 10f;

    /// <summary>
    /// The next value of the reload motion's weight (0..1): rises while a reload runs, falls when it is gone (cancelled by a
    /// weapon switch), so the pistol eases back instead of jumping.
    /// </summary>
    public static float ReloadWeightStep(float weight, bool reloading, float frameSeconds) =>
        Math.Clamp(weight + ((reloading ? 1f : -1f) * frameSeconds * ReloadFadePerSecond), 0f, 1f);

    /// <summary>
    /// The hammer while reloading: fallen forward until the click (92 % of the reload), then cocked. <paramref name="kick"/>
    /// is how far the last shot still holds it down (1 = fallen); the game passes the pistol's table of the motion between
    /// two shots here (<see cref="ShotGapMotion.Pistol(float)"/>), not the recoil (issue #1146).
    /// </summary>
    public static float ReloadCockDegrees(float reload, float weight, float kick) =>
        reload >= 0.92f || weight <= 0f ? CockDegrees(kick) : CockFallDegrees * Math.Max(kick, weight);

    /// <summary>How far the hammer is turned (degrees for <see cref="Rig.Lift"/>): fallen forward after a shot.</summary>
    public static float CockDegrees(float kick) => CockFallDegrees * kick;

    /// <summary>
    /// The blade's grip from the file into camera space. <paramref name="swing"/>: 0 at rest, 1 at the height of a
    /// swing; <paramref name="windUp"/>: 0 at rest, 1 fully drawn back; <paramref name="tremble"/>: a small sideways
    /// shake when fully charged (metres).
    /// </summary>
    public static Matrix4x4 Blade(float swing, float windUp, float tremble) => Blade(swing, windUp, tremble, 0f, 0f);

    /// <summary>
    /// The pose of a melee weapon's grip: <see cref="Blade"/>, for a weapon whose entry says so
    /// (<see cref="MeleeModelFiles.GripLiftDegrees"/>, <see cref="MeleeModelFiles.GripYawDegrees"/>) held a little higher
    /// and turned a little away from the middle of the picture at rest (issue #1069). The turn belongs to the rest pose:
    /// it fades out as the swing comes on (<see cref="GripHold"/>), so at the hit the weapon is where it always was and
    /// strikes what the crosshair is on. The blade is not turned: for it this is <see cref="Blade"/>.
    /// </summary>
    public static Matrix4x4 MeleeGrip(WeaponKind kind, float swing, float windUp, float tremble) => MeleeModel(kind) switch
    {
        null => Blade(swing, windUp, tremble),
        var files => Blade(swing, windUp, tremble, files.GripLiftDegrees * GripHold(swing), files.GripYawDegrees * GripHold(swing)),
    };

    /// <summary>
    /// How much of the rest turn of the grip (<see cref="MeleeGripLiftDegrees"/>) is still held at this swing value:
    /// all of it at rest and on the way back past rest, none from the height of the swing (the hit) on. Linear in between,
    /// so the turn goes with the swing without a jump.
    /// </summary>
    public static float GripHold(float swing) => 1f - Math.Clamp(swing, 0f, 1f);

    /// <summary>
    /// The turn of a melee weapon's forearm (file space) in the pose <see cref="MeleeGrip"/> gives for the same values,
    /// measured from the resting grip, in which the forearm points at the shoulder as it stands in the file.
    /// </summary>
    public static Matrix4x4 MeleeForearm(WeaponKind kind, float swing, float windUp, float tremble, Vector3 pivot) =>
        ForearmTurn(MeleeGrip(kind, swing, windUp, tremble), MeleeGrip(kind, 0f, 0f, 0f), pivot, BladeShoulder);

    internal static Matrix4x4 Blade(float swing, float windUp, float tremble, float liftDegrees, float yawDegrees) =>
        FileToCamera *
        Matrix4x4.CreateRotationZ(Radians(-(BladeRestRollDegrees + (SwingRollDegrees * swing)))) *
        Matrix4x4.CreateRotationX(Radians((-WindUpLiftDegrees * windUp) + (SwingDipDegrees * swing) - liftDegrees)) *
        Matrix4x4.CreateRotationY(Radians((SwingYawDegrees * swing) - (WindUpYawDegrees * windUp) + yawDegrees)) *
        Matrix4x4.CreateTranslation(BladeGrip + (WindUpShift * windUp) + new Vector3(tremble, 0f, 0f) + (SwingShift * swing));

    /// <summary>
    /// The club at rest is bent against its sleeve this far at the grip, its head up (degrees, issue #417). There is no
    /// hand to show: the sleeve stays as it is, only the club turns in the cuff, which hides where it bends.
    /// </summary>
    public const float ClubBendRestDegrees = 35f;

    /// <summary>... and turned this far outward, its head to the left (degrees).</summary>
    public const float ClubBendRestOutwardDegrees = 10f;

    /// <summary>Fully wound up the bend is this much (degrees, head up) ...</summary>
    public const float ClubBendWindUpDegrees = 20f;

    /// <summary>... and this much outward (degrees, negative: the head turns to the right).</summary>
    public const float ClubBendWindUpOutwardDegrees = -10f;

    /// <summary>
    /// Where the club bends (file space): on its handle, inside the cuff (the handle runs from z -0.136 to the grip at 0,
    /// the cuff's mouth lies at about -0.005). Checked against the cuff of club_hand.glb in the tests.
    /// </summary>
    public static Vector3 ClubBendPivot { get; } = new(0f, 0f, -0.06f);

    /// <summary>
    /// How far the club is bent at the grip (degrees): its pitch (head up) and its turn outward (head to the left). At
    /// rest <see cref="ClubBendRestDegrees"/>, at the height of a swing (<paramref name="swing"/> 1) straight - the club
    /// meets its target in line with the blow -, fully wound up (<paramref name="windUp"/> 1)
    /// <see cref="ClubBendWindUpDegrees"/>; in between along the same values as <see cref="Blade"/>. The swing scales the
    /// whole bend, wind-up included: after a charged swing the wind-up only eases off (<see cref="WindUpStep"/>) while the
    /// swing is already at its height, and there the club must still be straight. The overshoot past the height
    /// (<see cref="SwingOvershoot"/>) keeps it straight as well: bent back by a degree or two, it showed more of its
    /// handle's end at the lower edge of the picture than the straight club, close to the eyes, where the weapons' near
    /// plane no longer cuts it away (issue #624).
    /// </summary>
    public static (float Pitch, float Outward) ClubBendDegrees(float swing, float windUp)
    {
        var left = 1f - MathF.Min(swing, 1f);
        return (left * (ClubBendRestDegrees + ((ClubBendWindUpDegrees - ClubBendRestDegrees) * windUp)),
            left * (ClubBendRestOutwardDegrees + ((ClubBendWindUpOutwardDegrees - ClubBendRestOutwardDegrees) * windUp)));
    }

    /// <summary>How long a melee swing takes (seconds) unless its entry follows the cooldown or names a time of its own: the club's.</summary>
    public const float FixedSwingSeconds = 0.28f;

    /// <summary>
    /// How long a melee swing of <paramref name="kind"/> takes (seconds), from its start until <c>swing</c> reaches 1:
    /// a share (<see cref="MeleeModelFiles.SwingShareOfCooldown"/>, issue #776: the axe) of
    /// <paramref name="cooldownSeconds"/>, the weapon's cooldown from balance.json - or <see cref="FixedSwingSeconds"/>
    /// for a weapon whose entry has no share.
    /// </summary>
    public static float SwingSeconds(WeaponKind kind, float cooldownSeconds) =>
        MeleeModel(kind) switch
        {
            { SwingShareOfCooldown: { } share } => share * cooldownSeconds,
            { SwingSecondsFixed: { } seconds } => seconds,
            _ => FixedSwingSeconds,
        };

    /// <summary>True if the weapon thrusts (<see cref="BladeThrust"/>) instead of swinging: its pose comes from the thrust's table.</summary>
    public static bool Thrusts(WeaponKind kind) => MeleeModel(kind)?.Thrusts == true;

    /// <summary>How quickly the wind-up follows its target (per second, as the other soft movements of the hands).</summary>
    public const float WindUpCatchUp = 6f;

    /// <summary>
    /// The wind-up one frame later: it catches up a part of the way to <paramref name="target"/> (1 while a charge is
    /// full, 0 after the release), so it never jumps.
    /// </summary>
    public static float WindUpStep(float windUp, float target, float frameSeconds) =>
        windUp + ((target - windUp) * MathF.Min(1f, 2f * (1f - MathF.Exp(-WindUpCatchUp * frameSeconds))));

    /// <summary>
    /// The club's bend at the grip (file space, before the pose of <see cref="Blade"/>): turned around
    /// <see cref="ClubBendPivot"/>, first the pitch, then outward.
    /// </summary>
    public static Matrix4x4 ClubBend(float swing, float windUp)
    {
        var (pitch, outward) = ClubBendDegrees(swing, windUp);
        return Matrix4x4.CreateTranslation(-ClubBendPivot) *
            Matrix4x4.CreateRotationX(Radians(-pitch)) *
            Matrix4x4.CreateRotationY(Radians(outward)) *
            Matrix4x4.CreateTranslation(ClubBendPivot);
    }

    /// <summary>
    /// How a melee weapon is bent against its sleeve (file space, before the pose of <see cref="Blade"/>; the sleeve
    /// itself is not bent): a weapon whose entry says so (<see cref="MeleeModelFiles.BendsAtGrip"/>, the club
    /// and the whip) at the grip (<see cref="ClubBend"/>), the blade not at all. First the model is scaled around its grip by
    /// its entry's <see cref="MeleeModelFiles.Scale"/> (the whip, <see cref="WhipPose.Scale"/>).
    /// </summary>
    public static Matrix4x4 MeleeBend(WeaponKind kind, float swing, float windUp) => MeleeModel(kind) switch
    {
        null => Matrix4x4.Identity,
        var files => Matrix4x4.CreateScale(files.Scale) * (files.BendsAtGrip ? ClubBend(swing, windUp) : Matrix4x4.Identity),
    };

    /// <summary>
    /// The turn of the blade's forearm around its pivot (file space, for <see cref="Rig.Pose"/>) in the pose
    /// <see cref="Blade"/> gives for the same values. <paramref name="pivot"/>: the forearm's pivot from the file.
    /// </summary>
    public static Matrix4x4 BladeForearm(float swing, float windUp, float tremble, Vector3 pivot) =>
        ForearmTurn(Blade(swing, windUp, tremble), Blade(0f, 0f, 0f), pivot, BladeShoulder);

    /// <summary>The turn of the pistol's forearm around its pivot in the pose <see cref="Pistol"/> gives.</summary>
    public static Matrix4x4 PistolForearm(float kick, Vector3 pivot) =>
        ForearmTurn(Pistol(kick), Pistol(0f), pivot, PistolGripShoulder);

    /// <summary>The same in a reload (see <see cref="Pistol(float, float, float)"/>).</summary>
    public static Matrix4x4 PistolForearm(float kick, float reload, float weight, Vector3 pivot) =>
        ForearmTurn(Pistol(kick, reload, weight), Pistol(0f), pivot, PistolGripShoulder);

    /// <summary>
    /// The forearm of a sleeve points from its pivot to the shoulder in every pose: the weapon turns, the cuff turns with
    /// it, the forearm only as far as it must to keep pointing at the shoulder. Returns its turn around the pivot (file
    /// space): the shortest one from where it points at rest to where it points in <paramref name="weapon"/>. The
    /// shortest turn changes smoothly with the pose and never rolls the tube over, as long as the forearm does not
    /// turn right round (it turns far less, tested).
    /// </summary>
    /// <param name="weapon">The weapon's pose, file -> camera space, without bob, sway and shrinking.</param>
    /// <param name="rest">The weapon's resting pose: in it the forearm points as it stands in the file.</param>
    /// <param name="pivot">The forearm's pivot (file space).</param>
    /// <param name="shoulder">The shoulder (camera space).</param>
    public static Matrix4x4 ForearmTurn(Matrix4x4 weapon, Matrix4x4 rest, Vector3 pivot, Vector3 shoulder) =>
        ShortestTurn(ShoulderDirection(rest, pivot, shoulder), ShoulderDirection(weapon, pivot, shoulder));

    /// <summary>
    /// The direction from the forearm's <paramref name="pivot"/> to the <paramref name="shoulder"/> (camera space), in
    /// the file's space of a weapon held in <paramref name="weapon"/> (file -> camera space). The poses mirror x
    /// (<see cref="FileToCamera"/>); inverting the whole pose takes the mirror back with it.
    /// </summary>
    public static Vector3 ShoulderDirection(Matrix4x4 weapon, Vector3 pivot, Vector3 shoulder)
    {
        if (!Matrix4x4.Invert(weapon, out var cameraToFile))
        {
            throw new ArgumentException("A weapon pose must be invertible.", nameof(weapon));
        }

        return Vector3.Normalize(Vector3.Transform(shoulder, cameraToFile) - pivot);
    }

    // The shortest turn that brings the unit vector `from` onto the unit vector `to` (row vectors: from * turn = to).
    // Half-way quaternion: axis from x to, its length the sine; 1 + cosine as the real part, normalized, is the turn
    // by the angle between them. Straight opposite there is no shortest turn - half round about any axis across.
    private static Matrix4x4 ShortestTurn(Vector3 from, Vector3 to)
    {
        var cosine = Vector3.Dot(from, to);
        if (cosine < -0.9999f)
        {
            var across = Vector3.Cross(from, MathF.Abs(from.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY);
            return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(across), MathF.PI);
        }

        return Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), 1f + cosine)));
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}

/// <summary>A melee weapon's model files (in assets/models): the weapon with its <paramref name="Parts"/> and its sleeve.</summary>
public sealed record MeleeModelFiles(string Weapon, string Hand, IReadOnlyList<RigPart> Parts)
{
    /// <summary>True if the weapon is bent at the grip against its sleeve (<see cref="WeaponPose.ClubBend"/>), like the club.</summary>
    public bool BendsAtGrip { get; init; }

    /// <summary>
    /// Not null: the weapon is held in the closed fist (<see cref="FistGrip"/>, issue #1064), turned this far about its haft
    /// in it (degrees); fist, weapon and sleeve are then drawn by <see cref="FistGrip.Hold"/>, not on the blade's grip.
    /// </summary>
    public float? FistTurnDegrees { get; init; }

    /// <summary>In the fist: how large the weapon is against the fist (1: as the axe, whose file the fist is measured in).</summary>
    public float FistScale { get; init; } = 1f;

    /// <summary>In the fist: how far the weapon is pushed forward along its haft (<see cref="FistGrip.ShiftOnHandle"/>).</summary>
    public float FistShift { get; init; }

    /// <summary>
    /// How much the weapon is scaled around its grip as drawn (1: as in the file). A weapon in the fist is
    /// scaled with it (<see cref="FistGrip.FistInSleeve"/>, <see cref="FistScale"/>).
    /// </summary>
    public float Scale { get; init; } = 1f;

    /// <summary>The whole pose (arm and weapon) is held this much higher at rest, fading out with the swing (<see cref="WeaponPose.MeleeGrip"/>, degrees, tip up); 0: as the blade.</summary>
    public float GripLiftDegrees { get; init; }

    /// <summary>... and turned this much about the camera's up axis (degrees).</summary>
    public float GripYawDegrees { get; init; }

    /// <summary>
    /// Which share of the weapon's cooldown its swing takes on screen (<see cref="WeaponPose.SwingSeconds"/>); null: the
    /// fixed <see cref="WeaponPose.FixedSwingSeconds"/>. The axe's 0.7 makes the heavy weapon swing slower (issue #776).
    /// </summary>
    public float? SwingShareOfCooldown { get; init; }

    /// <summary>A time of its own for the swing (seconds, issue #977: the blade's thrust, <see cref="BladeThrust.Seconds"/>) when there is no <see cref="SwingShareOfCooldown"/>; null: <see cref="WeaponPose.FixedSwingSeconds"/>.</summary>
    public float? SwingSecondsFixed { get; init; }

    /// <summary>True if the weapon thrusts (<see cref="BladeThrust"/>, issues #977 and #1583): the picture follows the poses of the thrust, not the swing curve, and the sleeve stays on the grip.</summary>
    public bool Thrusts { get; init; }

    /// <summary>
    /// Which share of the swing is gone when the weapon meets its target (the hit-stop of issue #1019 begins then); null:
    /// <see cref="WeaponPose.StrikeEnd"/>, where the swing curve reaches the target. The whip's lash only lies straight
    /// at <see cref="WeaponPose.HoldEnd"/> (<see cref="WhipPose.LashTurns"/>).
    /// </summary>
    public float? ImpactShare { get; init; }

    /// <summary>
    /// A second file of the weapon with the same <see cref="Parts"/>, drawn while it strikes (<see cref="WhipPose"/>: the
    /// whip's straight lash, issue #786); null: the weapon has one file.
    /// </summary>
    public string? StrikeWeapon { get; init; }
}
