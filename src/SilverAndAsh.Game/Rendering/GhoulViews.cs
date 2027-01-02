using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How ghouls are shown. Behind this interface so the model (<see cref="ModelGhoulView"/>) and the placeholder
/// (<see cref="PlaceholderGhoulView"/>, when the model cannot be loaded) can be swapped without touching the game loop.
/// </summary>
internal interface IGhoulView
{
    /// <summary>Reacts to something that happened in the simulation (hit, died).</summary>
    void OnEvent(GameEvent gameEvent);

    /// <summary>
    /// A hit by a player standing at <paramref name="attacker"/>, after the event of the hit (issue #1022): the reaction of the body.
    /// <paramref name="leadSeconds"/> is how long until a melee swing reaches the target.
    /// </summary>
    void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning);

    /// <summary>Advances the animations by the real time of the last frame (<see cref="HitStop.SecondsFor"/>); the ghouls <paramref name="hold"/> holds (issue #1019) get none of it.</summary>
    void Update(HitStop hold);

    /// <summary>
    /// Draws one ghoul at <paramref name="shownPosition"/> in <paramref name="level"/>, whose walls its falling body keeps out of (nothing
    /// once its body is gone), shaken by <paramref name="tremble"/> if it trembles (issue #1529). <paramref name="healFlash"/>
    /// brightens it after a crypt warden's ring healed it (issue #1608); a hit flash goes first. It notes in <paramref name="shown"/>
    /// where its parts are (issue #1875). Call between BeginMode3D and EndMode3D.
    /// </summary>
    void Draw(Ghoul ghoul, Vector3 shownPosition, Level level, float healFlash, EnemyTremble tremble, DrawnFigure? shown = null);

    /// <summary>
    /// The crawling of the ghoul <paramref name="ghoulId"/> as this view draws it (phase and weight), or null when the view does not
    /// crawl by the cycle of <see cref="GhoulPose"/> (the placeholder): the rime and the flames sit on the body as it is posed.
    /// </summary>
    GhoulMotion? GaitOf(int ghoulId);
}

/// <summary>
/// What every ghoul view keeps per ghoul between frames: the flash and flinch of a hit, the blow, the collapse after
/// death and where in the crawling cycle it is. Shared by the model and the placeholder, so both move alike.
/// </summary>
internal sealed class GhoulAnimations(bool tableGait = true)
{
    private const float CollapseSeconds = 0.4f;
    private const float LungeSeconds = 0.2f;
    private const float PlaceholderCyclesPerMetre = 0.9f;

    /// <summary>The flash of a normal hit.</summary>
    public static readonly Color FlashColor = new(255, 250, 235, 255);

    /// <summary>The flash of a critical hit (headshot): blood red.</summary>
    public static readonly Color CriticalFlashColor = new(230, 40, 50, 255);

    private readonly Dictionary<int, GhoulAnimation> _states = [];

    /// <summary>Whether this view has heard of a hit or blow of the ghoul <paramref name="id"/> - a hit on anything else is not its own.</summary>
    public bool Knows(int id) => _states.ContainsKey(id);

    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case GhoulHit { Kind: DamageKind.Strike } hit:
                StateOf(hit.GhoulId).Reaction = HitReaction.Struck(hit.Critical);
                break;
            case GhoulDied died:
                StateOf(died.GhoulId).IsDead = true;
                break;
            case GhoulStruck struck:
                StateOf(struck.GhoulId).Lunge = 1f;
                break;
        }
    }

    public void Update(HitStop hold)
    {
        foreach (var (id, state) in _states)
        {
            // A ghoul held by a hit (issue #1019) goes on with no time: its pose stands still.
            var seconds = hold.SecondsFor(id);
            state.Seconds = seconds;
            state.FrameSeconds = hold.FrameSeconds;
            state.StillStands = hold.Stands(id);
            state.Lunge = MathF.Max(0f, state.Lunge - seconds / LungeSeconds);
            state.Reaction = state.Reaction.After(seconds, hold.FlashSecondsFor(id));
            if (state.IsDead)
            {
                state.Collapse = MathF.Min(1f, state.Collapse + seconds / CollapseSeconds);
            }
        }
    }

    /// <summary>
    /// The state of <paramref name="ghoul"/> for this frame. Call once per frame and ghoul, when drawing it: it moves the
    /// crawling cycle on - faster the faster the ghoul moves.
    /// </summary>
    public GhoulAnimation Advance(Ghoul ghoul)
    {
        var state = StateOf(ghoul.Id);
        if (tableGait)
        {
            (state.CrawlPhase, state.Crawl) = GhoulGait.Advance(state.CrawlPhase, state.Crawl, GhoulGait.SpeedOf(ghoul.Velocity), GhoulGait.SecondsOf(ghoul, state.Seconds));
            state.CrawlPhase = GhoulGait.InStep(state.CrawlPhase, ghoul.Leap, state.Seconds);
        }
        else
        {
            // The placeholder keeps its own sway as before: 0.9 cycles per metre, the weight by the speed against the ghoul's own.
            var speed = new Vector2(ghoul.Velocity.X, ghoul.Velocity.Z).Length();
            state.CrawlPhase += speed * state.Seconds * PlaceholderCyclesPerMetre * 2f * MathF.PI;
            state.Crawl = MathF.Min(1f, speed / ghoul.Speed);
        }

        return state;
    }

    /// <summary>The crawling phase and weight of the ghoul as last drawn, or null when it was never drawn.</summary>
    public GhoulMotion? GaitOf(int id) => _states.TryGetValue(id, out var state) ? new GhoulMotion(0f, 0f, state.CrawlPhase, state.Crawl) : null;

    private GhoulAnimation StateOf(int id)
    {
        if (!_states.TryGetValue(id, out var state))
        {
            state = new GhoulAnimation();
            _states[id] = state;
        }

        return state;
    }
}

/// <summary>The animation state of one ghoul (see <see cref="GhoulAnimations"/>).</summary>
internal sealed class GhoulAnimation
{
    /// <summary>The seconds of the last frame that count for this ghoul (0 while a hit holds it, issue #1019).</summary>
    public float Seconds { get; set; }

    /// <summary>The real seconds of the last frame, held or not.</summary>
    public float FrameSeconds { get; set; }

    /// <summary>True while it is dead but the blow that killed it has not arrived in the picture (<see cref="HitStop.Stands"/>, issue #1541).</summary>
    public bool StillStands { get; set; }

    /// <summary>The flash and jerk of the last hit (<see cref="HitReaction"/>, shared with the crypt warden).</summary>
    public HitReaction Reaction { get; set; }

    /// <summary>1 right after a hit, falling to 0.</summary>
    public float Flash => Reaction.Flash;

    public bool IsDead { get; set; }

    /// <summary>0 alive, rising to 1 after death.</summary>
    public float Collapse { get; set; }

    /// <summary>1 right when it strikes, falling to 0.</summary>
    public float Lunge { get; set; }

    /// <summary>Where in the crawling cycle it is, radians.</summary>
    public float CrawlPhase { get; set; }

    /// <summary>How much it crawls, 0 (still) .. 1 (moving), eased over a few ticks.</summary>
    public float Crawl { get; set; }

    /// <summary>The flash colour of the last hit.</summary>
    public Color FlashColor => Reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;

    /// <summary>The size of the flash in the eyes of <paramref name="ghoul"/>, 0 for none (<see cref="CounterStar"/>, issue #1087).</summary>
    public float Star(Ghoul ghoul) => CounterStar.Size(ghoul.CounterWindow, ghoul.IsDead, StillStands);

    /// <summary>The flinch eased: a fast jerk, a soft return.</summary>
    public float EasedFlinch => Reaction.EasedFlinch;

    /// <summary>The collapse eased: falls fast, settles softly.</summary>
    public float EasedCollapse => 1f - (1f - Collapse) * (1f - Collapse);
}

/// <summary>
/// The ghoul as the grafikdesigner modelled it (assets/models/ghoul.glb): a gaunt human crawling on all fours, its
/// parts turned by code (<see cref="GhoulPose"/>). Crawling, the arms reach forward in turn and the legs push; winding
/// up, it rears up around the hip, lifts its arms and opens its jaw wide (the warning to step away); the blow slams the
/// claws to the floor, it lies open and pants, then pushes back up (<see cref="GhoulStrikes"/>, issue #1481). It flashes
/// when hit (blood red for a headshot); crawling or lurking, its head is thrown back and it turns to the attacker
/// (<see cref="GhoulRecoilPose"/>, issue #1022), otherwise it flinches back; a blow that staggers it tears it round
/// (<see cref="GhoulStaggers"/>, issue #1089). It dies one of three deaths
/// (<see cref="GhoulDeaths"/>, issue #1480); without their table it sinks and rolls onto its side as the placeholder does.
/// When it can be countered its eyes flash (<see cref="CounterStarView"/>, issue #1087); the flash moves with the head.
/// </summary>
internal sealed class ModelGhoulView(TexturedModel ordinaryModel, LevelShader shader, TexturedModel? strongModel, GhoulDeaths deaths) : IGhoulView
{
    // Metres the flash stands before the eyes, towards the viewer: clear of the head and the raised arms.
    private const float StarClear = 0.35f;

    private readonly GhoulAnimations _animations = new();
    private readonly GhoulStrikes _strikes = new();
    private readonly HitRecoils _recoils = new(HitRecoilProfile.Ghoul);
    private readonly GhoulStaggers _staggers = new();
    private readonly GhoulLeapSteps _leapSteps = new();
    private readonly Dictionary<int, GhoulRecoilBody> _reacting = [];
    private readonly FigureSkin _skin = ordinaryModel.Skin();
    private readonly FigureSkin? _strongSkin = strongModel?.Skin();
    private readonly int _head = IndexOfHead(ordinaryModel);
    private readonly int _strongHead = strongModel is null ? -1 : IndexOfHead(strongModel);
    private readonly Matrix4x4[] _turns = new Matrix4x4[GhoulPose.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[GhoulPose.Parts.Count];
    private readonly Matrix4x4[] _shifted = new Matrix4x4[GhoulPose.Parts.Count];

    public void OnEvent(GameEvent gameEvent)
    {
        _animations.OnEvent(gameEvent);
        deaths.OnEvent(gameEvent);
    }

    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning)
    {
        if (_animations.Knows(hit.TargetId))
        {
            _recoils.Hit(hit.TargetId, hit.Weapon, attacker, leadSeconds, beforeWarning);
            _staggers.Hit(hit.TargetId, hit.Weapon);
        }
    }

    public void Update(HitStop hold) => _animations.Update(hold);

    public GhoulMotion? GaitOf(int ghoulId) =>
        _animations.GaitOf(ghoulId) is { } gait
            ? gait with { Shown = _strikes.ShownOf(ghoulId), Recoil = _reacting.GetValueOrDefault(ghoulId) }
            : null;

    public void Draw(Ghoul ghoul, Vector3 shownPosition, Level level, float healFlash, EnemyTremble tremble, DrawnFigure? shown = null)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(tremble);
        if (ghoul.IsGone)
        {
            deaths.Forget(ghoul.Id);
            _strikes.Forget(ghoul.Id);
            _recoils.Forget(ghoul.Id);
            _staggers.Forget(ghoul.Id);
            _leapSteps.Forget(ghoul.Id);
            _reacting.Remove(ghoul.Id);
            return;
        }

        var state = _animations.Advance(ghoul);
        var strong = ghoul.IsVariant && strongModel is not null;
        var model = strong ? strongModel! : ordinaryModel;
        var head = strong ? _strongHead : _head;

        // The parts: crawling, winding up, the blow and the rest after it (GhoulStrikes, tested in Core).
        var motion = new GhoulMotion(ghoul.WindUpProgress, 0f, state.CrawlPhase, state.Crawl);
        var posture = _strikes.Show(ghoul, motion, state.Seconds);
        posture.Turns(_turns);

        // A blow that staggers it tears it round (issue #1089). Any other hit throws the body and turns it to the attacker
        // (issue #1022). Either way it then has no jerk of its own on top.
        var worldYaw = MathF.Atan2(ghoul.Facing.X, ghoul.Facing.Z);
        var stagger = _staggers.Show(ghoul, worldYaw, state.Seconds, state.FrameSeconds);
        if (stagger.Took)
        {
            _recoils.Dismiss(ghoul.Id);
        }

        var recoil = _recoils.Show(
            ghoul.Id, ghoul.Position, worldYaw, state.Seconds,
            GhoulRecoilPose.Reacts(ghoul), canTurn: GhoulRecoilPose.MayTurn(ghoul), ghoul.IsDead, GhoulRecoilPose.WarningOf(ghoul));
        if (recoil.Took || stagger.Took)
        {
            state.Reaction = state.Reaction with { Flinch = 0f };
        }

        // The stronger ghoul trembles instead of jerking back (issue #1529), on top of its reaction if it has one.
        var shake = tremble.Show(ghoul, recoil.Yaw, recoil.Took || stagger.Took);
        state.Reaction = tremble.Still(ghoul, state.Reaction);

        // The whole figure: the pose carries it forward, a hit jerks it back and up a little; dead without a fall of its
        // own it sinks and rolls onto its side. Then turned to where it faces and put where it is.
        var place =
            Matrix4x4.CreateScale(ghoul.SizeScale) *
            Matrix4x4.CreateRotationY(recoil.Yaw) *
            Matrix4x4.CreateTranslation(shownPosition);
        Matrix4x4 figure;
        if (recoil.Active || stagger.Active)
        {
            var own = GhoulRecoilPose.Pose(posture, recoil, model.Rig.Pivots, _turns, stagger);
            _leapSteps.Forget(ghoul.Id);   // torn away, no hand or foot stands where it did in the leap
            _reacting[ghoul.Id] = new GhoulRecoilBody([.. _turns], own * Matrix4x4.CreateRotationY(recoil.Yaw - worldYaw));
            figure = own * place;
        }
        else if (_leapSteps.Hold(ghoul, posture, place, model.Rig.Pivots, _turns, state.Seconds))
        {
            // Leaping, its hands and feet stay where they were set down (issue #1581); the frost and the flames know it as they do a hit.
            var own = posture.Figure(state.EasedFlinch, 0f);
            _reacting[ghoul.Id] = new GhoulRecoilBody([.. _turns], own);
            figure = own * place;
        }
        else
        {
            _reacting.Remove(ghoul.Id);
            figure = posture.Figure(state.EasedFlinch, state.EasedCollapse) * place;
        }

        if (!ghoul.IsDead)
        {
            model.Rig.Pose(_turns, figure, _frames);
            deaths.Alive(ghoul, place, _frames);
            // After the death has taken note of the pose: a corpse does not keep the shake.
            for (var part = 0; part < _frames.Length; part++)
            {
                _frames[part] *= Matrix4x4.CreateTranslation(shake);
            }
        }
        else if (!deaths.Pose(ghoul, strong, level, place, state.Seconds, _frames))
        {
            model.Rig.Pose(_turns, figure, _frames);
        }

        shown?.Show(strong ? _strongSkin! : _skin, _frames);

        // A hit flashes over the brightening of a heal, and both over the tint of a status (the frost of Grave Chill, issue #775).
        var (colour, amount) = state.Flash > 0f ? (state.FlashColor, state.Flash)
            : healFlash > 0f ? (CryptWardenHealSignView.Tint, healFlash)
            : StatusView.Tint(StatusLooks.TintOf(ghoul));
        // The ring of Marked and Leech first, round the figure that is then drawn over it (issue #890).
        StatusOutlineView.Draw(
            shader, StatusLooks.OutlineOf(ghoul), shownPosition + shake + new Vector3(0f, ghoul.Body.Height / 2f, 0f), _frames, _shifted, shifted => model.Draw(shifted));
        if (amount > 0f)
        {
            shader.SetFlash(colour, amount);
            model.Draw(_frames);
            shader.SetFlash(colour, 0f);
        }
        else
        {
            model.Draw(_frames);
        }

        // From the figure's own space to "relative to the head pivot", then with the head into the world.
        CounterStarView.Draw(
            shader, strong ? EnemyEyes.StrongGhoul : EnemyEyes.Ghoul,
            Matrix4x4.CreateTranslation(-model.Rig.Pivots[head]) * _frames[head], state.Star(ghoul), StarClear);
    }

    private static int IndexOfHead(TexturedModel model)
    {
        var index = model.Rig.Names.ToList().IndexOf(GhoulPose.Head);
        return index >= 0 ? index : throw new InvalidOperationException("The ghoul model has no head.");
    }

}

/// <summary>
/// Placeholder ghoul made of boxes, drawn when the model cannot be loaded: crouched hips, a hunched torso, the head
/// pushed forward, long arms reaching for the ground. Movement by code: the arms reach forward in turn while it
/// crawls; winding up, it rears up and lifts its arms (the warning to step away); the blow is a short lunge. It
/// flashes when hit (blood red for a headshot), flinches back, and at death it sinks and rolls onto its side. When it can
/// be countered a star flashes in its eyes.
/// </summary>
internal sealed class PlaceholderGhoulView : IGhoulView
{
    private static readonly Color Skin = new(124, 132, 112, 255);
    private static readonly Color Rags = new(62, 52, 54, 255);

    // (size, centre above the feet, tilt forward in degrees, colour) - local space: x right, y up, z forward.
    private static readonly (Vector3 Size, Vector3 Centre, float Tilt, Color Color)[] BodyParts =
    [
        (new(0.46f, 0.34f, 0.40f), new(0f, 0.30f, -0.24f), 0f, Rags),       // hips and bent legs
        (new(0.50f, 0.34f, 0.66f), new(0f, 0.62f, 0.02f), 18f, Rags),       // hunched torso
        (new(0.26f, 0.24f, 0.30f), new(0f, 0.82f, 0.36f), 0f, Skin),        // head, pushed forward (= its hit zone, BodySizes.Ghoul)
    ];

    // On the front face of the head box: z = 0.36 + 0.30 / 2 = 0.51.
    private static readonly EnemyEyes BoxEyes = new([new(-0.06f, 0.86f, 0.51f), new(0.06f, 0.86f, 0.51f)], 1f);

    // Arms hang from the shoulders (pivot) and are turned around it: x of the shoulder, arm size.
    private static readonly Vector3 ArmSize = new(0.10f, 0.62f, 0.10f);
    private const float ShoulderHeight = 0.66f;
    private const float ShoulderForward = 0.30f;

    private readonly GhoulAnimations _animations = new(tableGait: false);

    public void OnEvent(GameEvent gameEvent) => _animations.OnEvent(gameEvent);

    // The boxes have no parts to throw: they flinch as ever.
    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning)
    {
    }

    public void Update(HitStop hold) => _animations.Update(hold);

    public GhoulMotion? GaitOf(int ghoulId) => null;

    public void Draw(Ghoul ghoul, Vector3 shownPosition, Level level, float healFlash, EnemyTremble tremble, DrawnFigure? shown = null)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(tremble);
        if (ghoul.IsGone)
        {
            return;
        }

        var state = _animations.Advance(ghoul);
        var yaw = MathF.Atan2(ghoul.Facing.X, ghoul.Facing.Z);

        // Crawling: the arms reach forward in turn, faster the faster it moves.
        var crawl = state.Crawl;

        // Winding up: rears up and lifts both arms. Blow: a short lunge forward.
        var windUp = ghoul.WindUpProgress;
        var lunge = state.Lunge;

        // Flinch: jerks back and up a little - the stronger ghoul trembles instead (issue #1529). Death: sinks and rolls onto its side.
        var shake = tremble.Show(ghoul, yaw);
        var flinch = tremble.Still(ghoul, state.Reaction).EasedFlinch;
        var collapse = state.EasedCollapse;
        var body =
            Matrix4x4.CreateRotationX(Deg(HitReaction.FlinchPitchDegrees * flinch - 22f * windUp + 14f * lunge)) *
            Matrix4x4.CreateTranslation(0f, 0f, 0.25f * lunge) *
            Matrix4x4.CreateRotationZ(Deg(75f * collapse)) *
            Matrix4x4.CreateTranslation(0f, -0.2f * collapse, -HitReaction.FlinchBack * flinch) *
            Matrix4x4.CreateScale(ghoul.SizeScale) *
            Matrix4x4.CreateRotationY(yaw) *
            Matrix4x4.CreateTranslation(shownPosition + shake);

        Color Shown(Color color) => state.Flash > 0f ? Blend(color, state.FlashColor, state.Flash)
            : Blend(color, CryptWardenHealSignView.Tint, healFlash);

        foreach (var (size, centre, tilt, color) in BodyParts)
        {
            ShadedBox.Draw(Matrix4x4.CreateRotationX(Deg(tilt)) * Matrix4x4.CreateTranslation(centre) * body, size, Shown(color));
        }

        // Arms: turned around the shoulder. Resting they reach down and forward; crawling they swing in turn;
        // winding up they are lifted high; in the blow they slam forward.
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var swing = MathF.Sin(state.CrawlPhase + (side > 0f ? MathF.PI : 0f)) * 28f * crawl;
            var armTilt = 25f + swing + 115f * windUp + 55f * lunge;
            var arm =
                Matrix4x4.CreateTranslation(0f, -ArmSize.Y / 2f, 0f) *
                Matrix4x4.CreateRotationX(Deg(-armTilt)) *
                Matrix4x4.CreateTranslation(0.30f * side, ShoulderHeight, ShoulderForward) *
                body;
            ShadedBox.Draw(arm, ArmSize, Shown(Skin));
        }

        CounterStarView.Draw(null, BoxEyes, body, state.Star(ghoul), 0.35f);
    }

    private static float Deg(float degrees) => degrees * MathF.PI / 180f;

    private static Color Blend(Color from, Color to, float amount) => new(
        (byte)(from.R + (to.R - from.R) * amount),
        (byte)(from.G + (to.G - from.G) * amount),
        (byte)(from.B + (to.B - from.B) * amount),
        (byte)255);
}
