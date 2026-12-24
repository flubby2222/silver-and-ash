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

    /// <summary>Once per tick of the world, after its events (issue #1482).</summary>
    void Tick(IReadOnlyList<Bat> bats);

    /// <summary>Advances the animations by the real time of the last frame.</summary>
    void Update(float frameSeconds);

    /// <summary>
    /// Draws one bat (nothing once its body is gone), turned towards <paramref name="lookAt"/> (the player's eyes).
    /// Call between BeginMode3D and EndMode3D.
    /// </summary>
    void Draw(Bat bat, Vector3 lookAt);
}

/// <summary>
/// The bat as the designer's model (assets/models/bat.glb, issue #249), with the movements of the placeholder: the wings
/// beat, screeching it rears up with the wings high and shivers (the warning before a dive), diving it sweeps the wings
/// back, before a spit it wraps itself in its wings, glowing red, and rips them open with the shot (issue #1482), it
/// flashes when hit, and dead it folds its wings and tumbles while it falls.
/// </summary>
internal sealed class ModelBatView(TexturedModel model, LevelShader shader) : IBatView
{
    private const float FlashSeconds = 0.15f;
    private const float TumbleDegreesPerSecond = 540f;

    private static readonly Color FlashColor = new(255, 250, 235, 255);
    private static readonly Color GlowColor = new(255, 60, 50, 255);

    private readonly Dictionary<int, State> _states = [];
    private readonly BatMotion _motion = new();
    private readonly Matrix4x4[] _turns = new Matrix4x4[BatPose.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[BatPose.Parts.Count];
    private readonly Matrix4x4[] _shifted = new Matrix4x4[BatPose.Parts.Count];
    private float _time;

    // PROBE (issue #1022, not for main): the hit reaction, chosen with SILVERANDASH_RECOIL=a|b. SILVERANDASH_HITFROM=side|back
    // pretends the attacker stands to the side of the bat or behind it (a second player: alone, the bat always faces the player).
    private readonly RecoilVariant _recoilVariant = ProbeRecoil.Variant;
    private readonly float _hitFrom = ProbeRecoil.HitFromRadians;
    private readonly Dictionary<int, (HitRecoil Recoil, RecoilTurn Turn)> _recoils = [];
    private readonly List<(int Id, Vector3 Attacker, float Lead)> _pendingHits = [];
    private float _frameTicks;

    public void OnHit(TargetHitBy hit, Vector3 attacker, float secondsToImpact)
    {
        if (_recoilVariant != RecoilVariant.Today && hit.Weapon != Weapon.CleansingFlame)
        {
            _pendingHits.Add((hit.TargetId, attacker, secondsToImpact));
        }
    }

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

    public void Tick(IReadOnlyList<Bat> bats) => _motion.Tick(bats, _time);

    public void Update(float frameSeconds)
    {
        _time += frameSeconds;
        _frameTicks = frameSeconds * SimulationClock.TicksPerSecond;
        foreach (var state in _states.Values)
        {
            state.Flash = MathF.Max(0f, state.Flash - frameSeconds / FlashSeconds);
            if (state.IsDead)
            {
                state.Tumble += TumbleDegreesPerSecond * frameSeconds;
            }
        }
    }

    public void Draw(Bat bat, Vector3 lookAt)
    {
        ArgumentNullException.ThrowIfNull(bat);
        if (bat.IsGone)
        {
            return;
        }

        var state = StateOf(bat.Id);
        var toViewer = (lookAt - bat.Position) with { Y = 0f };
        var yaw = toViewer.LengthSquared() > 0.0001f ? MathF.Atan2(toViewer.X, toViewer.Z) : 0f;

        // As the placeholder: a slight bob with the wing beat, the shiver while screeching, tumbling when dead.
        var stance = BatMotion.StanceOf(bat);
        var posture = _motion.Posture(bat, _time);
        var tumble = state.IsDead ? MathF.Min(state.Tumble, 160f) : 0f;
        var shiver = bat.State == BatState.Screeching && !state.IsDead ? MathF.Sin(_time * 90f) * 0.025f : 0f;
        // PROBE (#1022): the reaction only while it flies free; the warnings (screech, spit) and the dive stay as they are.
        if (!_recoils.TryGetValue(bat.Id, out var reaction))
        {
            _recoils[bat.Id] = reaction = (new HitRecoil(), new RecoilTurn());
        }

        var free = !state.IsDead && stance == BatStance.Hovering && bat.SpitWindUpProgress <= 0f;
        reaction.Recoil.Step(_frameTicks);
        foreach (var pending in _pendingHits.Where(pending => pending.Id == bat.Id))
        {
            var away = (bat.Position - pending.Attacker) with { Y = 0f };
            if (free && away.LengthSquared() > 0.0001f)
            {
                away = Vector3.Transform(Vector3.Normalize(away), Matrix4x4.CreateRotationY(_hitFrom));
                reaction.Recoil.Hit(away, pending.Lead * SimulationClock.TicksPerSecond, _recoilVariant);
                reaction.Turn.Start(yaw, MathF.Atan2(-away.X, -away.Z));
            }
        }

        _pendingHits.RemoveAll(pending => pending.Id == bat.Id);
        if (!free)
        {
            reaction.Recoil.Cancel();
            reaction.Turn.Cancel();
        }

        yaw = reaction.Turn.Show(yaw, _frameTicks);
        var roll = 0f;
        var move = Vector3.Zero;
        var recoiling = _recoilVariant != RecoilVariant.Today && reaction.Recoil.Active(_recoilVariant);
        if (recoiling)
        {
            var away = reaction.Recoil.Away;
            var own = new Vector3(
                (away.X * MathF.Cos(yaw)) - (away.Z * MathF.Sin(yaw)), 0f, (away.X * MathF.Sin(yaw)) + (away.Z * MathF.Cos(yaw)));
            var hurt = BatRecoilPose.Pose(posture.Angles, reaction.Recoil, _recoilVariant, own, _turns);
            (roll, move) = (hurt.RollDegrees, hurt.Move);
        }

        var figure =
            Matrix4x4.CreateRotationZ(Deg(roll)) *
            Matrix4x4.CreateRotationX(Deg(tumble)) *
            Matrix4x4.CreateTranslation(shiver + posture.Side + move.X, BodySizes.Bat.Height / 2f + posture.Rise + move.Y, posture.Forward + move.Z) *
            Matrix4x4.CreateRotationY(yaw) *
            Matrix4x4.CreateTranslation(bat.ShownPosition);

        var angles = posture.Angles;
        if (stance == BatStance.Screeching)
        {
            // The wings tremble with the shiver.
            var tremble = MathF.Sin(_time * 70f) * 6f;
            angles = angles with { InnerUp = angles.InnerUp + tremble, OuterUp = angles.OuterUp + tremble };
        }

        if (!recoiling)
        {
            BatPose.Turns(angles, _turns);
        }

        model.Rig.Pose(_turns, figure, _frames);

        // Before a spit it glows up red - the warning, a tint in code (the model has no red). A hit flash wins; the
        // tint of a status (the frost of Grave Chill, issue #775) gives way to both.
        var glow = state.IsDead ? 0f : bat.SpitWindUpProgress;
        var (tint, amount) = state.Flash > 0f ? (FlashColor, state.Flash)
            : glow > 0f ? (GlowColor, 0.25f + 0.65f * glow)
            : StatusView.Tint(StatusLooks.TintOf(bat));
        // The ring of Marked and Leech first, round the figure that is then drawn over it (issue #890).
        StatusOutlineView.Draw(
            shader, StatusLooks.OutlineOf(bat), bat.ShownPosition + new Vector3(0f, bat.Body.Height / 2f, 0f), _frames, _shifted, shifted => model.Draw(shifted));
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
/// Placeholder bat made of boxes, drawn when the model cannot be loaded: a dark body, two pointed ears and two wings that beat fast. It glows red before a
/// spit, raises its wings and shivers while screeching, sweeps them back in a dive and flashes when hit; dead, it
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
    private static readonly Color FlashColor = new(255, 250, 235, 255);
    private static readonly Color GlowColor = new(255, 60, 50, 255);

    private readonly Dictionary<int, State> _states = [];
    private float _time;

    public void OnEvent(GameEvent gameEvent)
    {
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

    // The boxes have no parts to wrap a cloak with.
    public void Tick(IReadOnlyList<Bat> bats)
    {
    }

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

    public void Draw(Bat bat, Vector3 lookAt)
    {
        ArgumentNullException.ThrowIfNull(bat);
        if (bat.IsGone)
        {
            return;
        }

        var state = StateOf(bat.Id);
        var toViewer = (lookAt - bat.Position) with { Y = 0f };
        var yaw = toViewer.LengthSquared() > 0.0001f ? MathF.Atan2(toViewer.X, toViewer.Z) : 0f;

        // Alive: a slight bob with the wing beat. Dead: tumbling (until it lies still, the core lets it fall).
        // Screeching: it shivers - the warning before a dive.
        var beat = MathF.Sin(_time * WingBeatsPerSecond * 2f * MathF.PI + bat.Id);
        var bob = state.IsDead ? 0f : beat * 0.04f;
        var tumble = state.IsDead ? MathF.Min(state.Tumble, 160f) : 0f;
        var shiver = bat.State == BatState.Screeching ? MathF.Sin(_time * 90f) * 0.025f : 0f;
        var body =
            Matrix4x4.CreateRotationX(Deg(tumble)) *
            Matrix4x4.CreateTranslation(shiver, 0.2f + bob, 0f) *
            Matrix4x4.CreateRotationY(yaw) *
            Matrix4x4.CreateTranslation(bat.ShownPosition);

        // Before a spit it glows up red - the warning. A hit flash wins over the glow.
        var glow = state.IsDead ? 0f : bat.SpitWindUpProgress;
        Color Shown(Color color)
        {
            var glowing = glow > 0f ? Blend(color, GlowColor, 0.25f + 0.65f * glow) : color;
            return state.Flash > 0f ? Blend(glowing, FlashColor, state.Flash) : glowing;
        }

        ShadedBox.Draw(body, new Vector3(0.2f, 0.18f, 0.24f), Shown(Fur));                                  // body
        ShadedBox.Draw(Matrix4x4.CreateTranslation(-0.06f, 0.13f, 0.05f) * body, new Vector3(0.04f, 0.09f, 0.04f), Shown(Fur));   // ears
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0.06f, 0.13f, 0.05f) * body, new Vector3(0.04f, 0.09f, 0.04f), Shown(Fur));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(-0.05f, 0.03f, 0.125f) * body, new Vector3(0.03f, 0.03f, 0.01f), Eye);         // eyes
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0.05f, 0.03f, 0.125f) * body, new Vector3(0.03f, 0.03f, 0.01f), Eye);

        // Wings: hinged at the body's sides, beating up and down. Screeching: raised high and trembling.
        // Diving: swept back against the body, like dead (which is folded).
        var flap = state.IsDead ? 70f
            : bat.State == BatState.Screeching ? -65f + MathF.Sin(_time * 70f) * 6f
            : bat.State == BatState.Diving ? 60f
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
