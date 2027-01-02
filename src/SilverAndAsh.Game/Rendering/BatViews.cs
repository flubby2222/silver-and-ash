using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How bats are shown: the designer's model (<see cref="ModelBatView"/>), or boxes when it cannot be loaded.
/// </summary>
internal interface IBatView
{
    /// <summary>Reacts to something that happened in the simulation (hit, died).</summary>
    void OnEvent(GameEvent gameEvent);

    /// <summary>
    /// A hit by a player standing at <paramref name="attacker"/>, after the event of the hit (issue #1022): the reaction of the body.
    /// <paramref name="leadSeconds"/> is how long until a melee swing reaches the target.
    /// </summary>
    void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning);

    /// <summary>
    /// The bat <paramref name="batId"/> has been killed by a blow that is still on its way (<see cref="HeldBlows.Doomed"/>): it hangs as it is
    /// until its death comes with <see cref="OnEvent"/>. Call before <see cref="Tick"/>.
    /// </summary>
    void Doom(int batId);

    /// <summary>Once per tick of the world, after its events (issue #1482).</summary>
    void Tick(IReadOnlyList<Bat> bats);

    /// <summary>Advances the animations by the real time of the last frame.</summary>
    void Update(float frameSeconds);

    /// <summary>
    /// Draws one bat (nothing once its body is gone), turned towards <paramref name="lookAt"/> (the player's eyes).
    /// <paramref name="healFlash"/> brightens it after a crypt warden's ring healed it (issue #1608); a hit flash goes
    /// first. It notes in <paramref name="shown"/> where its parts are (issue #1875). Call between BeginMode3D and EndMode3D.
    /// </summary>
    void Draw(Bat bat, Vector3 lookAt, float healFlash, DrawnFigure? shown = null);
}

/// <summary>
/// The bat as the designer's model (assets/models/bat.glb, issue #249), with the movements of the placeholder: the wings
/// beat, screeching it rears up with the wings high and shivers (the warning before a dive), diving it sweeps the wings
/// back, before a spit it wraps itself in its wings, a star flashes in its eyes (<see cref="CounterStarView"/>, issue #1087)
/// and it rips them open with the shot (issue #1482), it flashes when hit and, hovering, its wings flip over while it turns
/// to the attacker (issue #1022), and dead it folds its wings and tumbles while it falls.
/// </summary>
internal sealed class ModelBatView(TexturedModel model, LevelShader shader) : IBatView
{
    private const float FlashSeconds = 0.15f;
    private const float TumbleDegreesPerSecond = 540f;

    private static readonly Color FlashColor = new(255, 250, 235, 255);

    private static readonly int Head = BatPose.Parts.ToList().FindIndex(part => part.Name == BatPose.Head);

    private readonly Dictionary<int, State> _states = [];
    private readonly FigureSkin _skin = model.Skin();
    private readonly BatMotion _motion = new();
    private readonly HitRecoils _recoils = new(HitRecoilProfile.Bat);
    private float _frameSeconds;
    private readonly Matrix4x4[] _turns = new Matrix4x4[BatPose.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[BatPose.Parts.Count];
    private readonly Matrix4x4[] _shifted = new Matrix4x4[BatPose.Parts.Count];
    private float _time;

    public void OnEvent(GameEvent gameEvent)
    {
        _motion.OnEvent(gameEvent);
        switch (gameEvent)
        {
            case BatHit { Kind: DamageKind.Strike } hit:
                StateOf(hit.BatId).Flash = 1f;
                break;
            case BatDied died:
                StateOf(died.BatId).IsDead = true;
                break;
        }
    }

    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning)
    {
        // The hit of the bat itself came first: anything this view has not heard of is not a bat.
        if (_states.ContainsKey(hit.TargetId))
        {
            _recoils.Hit(hit.TargetId, hit.Weapon, attacker, leadSeconds, beforeWarning);
        }
    }

    public void Doom(int batId) => _motion.Doom(batId, _time);

    public void Tick(IReadOnlyList<Bat> bats) => _motion.Tick(bats, _time);

    public void Update(float frameSeconds)
    {
        _frameSeconds = frameSeconds;
        _time += frameSeconds;
        foreach (var state in _states.Values)
        {
            state.Flash = MathF.Max(0f, state.Flash - frameSeconds / FlashSeconds);
            if (state.IsDead)
            {
                state.Tumble += TumbleDegreesPerSecond * frameSeconds;
            }
        }
    }

    public void Draw(Bat bat, Vector3 lookAt, float healFlash, DrawnFigure? shown = null)
    {
        ArgumentNullException.ThrowIfNull(bat);
        if (bat.IsGone)
        {
            _recoils.Forget(bat.Id);
            return;
        }

        var state = StateOf(bat.Id);
        var look = _motion.Look(bat, _time);
        var toViewer = (lookAt - look.Place) with { Y = 0f };
        var toViewerYaw = toViewer.LengthSquared() > 0.0001f ? MathF.Atan2(toViewer.X, toViewer.Z) : 0f;

        // A hit flips the wings and turns it to the attacker (issue #1022). Whether its death has been told: the event, not the world.
        var recoil = BatRecoilPose.Show(_recoils, bat, look, toViewerYaw, _frameSeconds, deathTold: state.IsDead);

        // As the placeholder: a slight bob with the wing beat, the shiver while screeching, tumbling when dead.
        var posture = look.Posture;
        var tumble = state.IsDead ? MathF.Min(state.Tumble, 160f) : 0f;
        var shiver = look.Stance == BatStance.Screeching ? MathF.Sin(look.Seconds * 90f) * 0.025f : 0f;
        var angles = posture.Angles;
        if (look.Stance == BatStance.Screeching)
        {
            // The wings tremble with the shiver.
            var tremble = MathF.Sin(look.Seconds * 70f) * 6f;
            angles = angles with { InnerUp = angles.InnerUp + tremble, OuterUp = angles.OuterUp + tremble };
        }

        var thrown = recoil.Active ? BatRecoilPose.Pose(angles, recoil, _turns) : default;
        if (!recoil.Active)
        {
            BatPose.Turns(angles, _turns);
        }

        var figure =
            Matrix4x4.CreateRotationZ(Deg(thrown.RollDegrees)) *
            Matrix4x4.CreateRotationX(Deg(tumble)) *
            Matrix4x4.CreateTranslation(new Vector3(shiver + posture.Side, BodySizes.Bat.Height / 2f + posture.Rise, posture.Forward) + thrown.Move) *
            Matrix4x4.CreateRotationY(recoil.Yaw) *
            Matrix4x4.CreateTranslation(look.Place);
        model.Rig.Pose(_turns, figure, _frames);
        shown?.Show(_skin, _frames);

        // A hit flash goes first; the tint of a status (the frost of Grave Chill, issue #775) last.
        var (tint, amount) = state.Flash > 0f ? (FlashColor, state.Flash)
            : healFlash > 0f ? (CryptWardenHealSignView.Tint, healFlash)
            : StatusView.Tint(StatusLooks.TintOf(bat));
        // The ring of Marked and Leech first, round the figure that is then drawn over it (issue #890).
        StatusOutlineView.Draw(
            shader, StatusLooks.OutlineOf(bat), look.Place + new Vector3(0f, bat.Body.Height / 2f, 0f), _frames, _shifted, shifted => model.Draw(shifted));
        if (amount > 0f)
        {
            shader.SetFlash(tint, amount);
            model.Draw(_frames);
            shader.SetFlash(tint, 0f);
        }
        else
        {
            model.Draw(_frames);
        }

        // Clear of the head and of the wings it wraps round itself.
        CounterStarView.Draw(shader, EnemyEyes.Bat, _frames[Head], state.IsDead ? 0f : look.Star, 0.3f);
    }

    private State StateOf(int id)
    {
        if (!_states.TryGetValue(id, out var state))
        {
            state = new State();
            _states[id] = state;
        }

        return state;
    }

    private static float Deg(float degrees) => degrees * MathF.PI / 180f;

    private sealed class State
    {
        public float Flash { get; set; }

        public bool IsDead { get; set; }

        public float Tumble { get; set; }
    }
}

/// <summary>
/// Placeholder bat made of boxes, drawn when the model cannot be loaded: a dark body, two pointed ears and two wings that beat fast. A star flashes in its eyes before a
/// spit, it raises its wings and shivers while screeching, sweeps them back in a dive and flashes when hit; dead, it
/// folds its wings and tumbles while it falls.
/// </summary>
internal sealed class PlaceholderBatView : IBatView
{
    private const float FlashSeconds = 0.15f;
    private const float WingBeatsPerSecond = 7f;
    private const float TumbleDegreesPerSecond = 540f;

    private static readonly Color Fur = new(52, 40, 46, 255);
    private static readonly Color Wing = new(88, 52, 62, 255);
    private static readonly Color Eye = new(220, 40, 40, 255);
    private static readonly EnemyEyes BoxEyes = new([new(-0.05f, 0.03f, 0.13f), new(0.05f, 0.03f, 0.13f)], 1f);
    private static readonly Color FlashColor = new(255, 250, 235, 255);

    private readonly Dictionary<int, State> _states = [];
    private readonly BatMotion _motion = new();
    private float _time;

    public void OnEvent(GameEvent gameEvent)
    {
        _motion.OnEvent(gameEvent);
        switch (gameEvent)
        {
            case BatHit { Kind: DamageKind.Strike } hit:
                StateOf(hit.BatId).Flash = 1f;
                break;
            case BatDied died:
                StateOf(died.BatId).IsDead = true;
                break;
        }
    }

    // The boxes have no parts to throw.
    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning)
    {
    }

    public void Doom(int batId) => _motion.Doom(batId, _time);

    // The boxes have no parts to wrap a cloak with; they take the place and the stance.
    public void Tick(IReadOnlyList<Bat> bats) => _motion.Tick(bats, _time);

    public void Update(float frameSeconds)
    {
        _time += frameSeconds;
        foreach (var state in _states.Values)
        {
            state.Flash = MathF.Max(0f, state.Flash - frameSeconds / FlashSeconds);
            if (state.IsDead)
            {
                state.Tumble += TumbleDegreesPerSecond * frameSeconds;
            }
        }
    }

    public void Draw(Bat bat, Vector3 lookAt, float healFlash, DrawnFigure? shown = null)
    {
        ArgumentNullException.ThrowIfNull(bat);
        if (bat.IsGone)
        {
            return;
        }

        var state = StateOf(bat.Id);
        var look = _motion.Look(bat, _time);
        var toViewer = (lookAt - look.Place) with { Y = 0f };
        var yaw = toViewer.LengthSquared() > 0.0001f ? MathF.Atan2(toViewer.X, toViewer.Z) : 0f;

        // Alive: a slight bob with the wing beat. Dead: tumbling (until it lies still, the core lets it fall).
        // Screeching: it shivers - the warning before a dive.
        var beat = MathF.Sin(look.Seconds * WingBeatsPerSecond * 2f * MathF.PI + bat.Id);
        var bob = state.IsDead ? 0f : beat * 0.04f;
        var tumble = state.IsDead ? MathF.Min(state.Tumble, 160f) : 0f;
        var shiver = look.Stance == BatStance.Screeching ? MathF.Sin(look.Seconds * 90f) * 0.025f : 0f;
        var body =
            Matrix4x4.CreateRotationX(Deg(tumble)) *
            Matrix4x4.CreateTranslation(shiver, 0.2f + bob, 0f) *
            Matrix4x4.CreateRotationY(yaw) *
            Matrix4x4.CreateTranslation(look.Place);

        Color Shown(Color color) => state.Flash > 0f ? Blend(color, FlashColor, state.Flash) : Blend(color, CryptWardenHealSignView.Tint, healFlash);

        ShadedBox.Draw(body, new Vector3(0.2f, 0.18f, 0.24f), Shown(Fur));                                  // body
        ShadedBox.Draw(Matrix4x4.CreateTranslation(-0.06f, 0.13f, 0.05f) * body, new Vector3(0.04f, 0.09f, 0.04f), Shown(Fur));   // ears
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0.06f, 0.13f, 0.05f) * body, new Vector3(0.04f, 0.09f, 0.04f), Shown(Fur));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(-0.05f, 0.03f, 0.125f) * body, new Vector3(0.03f, 0.03f, 0.01f), Eye);         // eyes
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0.05f, 0.03f, 0.125f) * body, new Vector3(0.03f, 0.03f, 0.01f), Eye);

        // Wings: hinged at the body's sides, beating up and down. Screeching: raised high and trembling.
        // Diving: swept back against the body, like dead (which is folded).
        var flap = state.IsDead ? 70f
            : look.Stance == BatStance.Screeching ? -65f + MathF.Sin(look.Seconds * 70f) * 6f
            : look.Stance == BatStance.Diving ? 60f
            : beat * 40f;
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var wing =
                Matrix4x4.CreateTranslation(0.2f * side, 0f, 0f) *
                Matrix4x4.CreateRotationZ(Deg(flap * side)) *
                Matrix4x4.CreateTranslation(0.1f * side, 0.02f, 0f) *
                body;
            ShadedBox.Draw(wing, new Vector3(0.4f, 0.02f, 0.22f), Shown(Wing));
        }

        CounterStarView.Draw(null, BoxEyes, body, state.IsDead ? 0f : look.Star, 0.3f);
    }

    private State StateOf(int id)
    {
        if (!_states.TryGetValue(id, out var state))
        {
            state = new State();
            _states[id] = state;
        }

        return state;
    }

    private static float Deg(float degrees) => degrees * MathF.PI / 180f;

    private static Color Blend(Color from, Color to, float amount) => new(
        (byte)(from.R + (to.R - from.R) * amount),
        (byte)(from.G + (to.G - from.G) * amount),
        (byte)(from.B + (to.B - from.B) * amount),
        (byte)255);

    private sealed class State
    {
        public float Flash { get; set; }

        public bool IsDead { get; set; }

        public float Tumble { get; set; }
    }
}
