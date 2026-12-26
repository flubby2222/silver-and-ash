using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Gorm as the designer's model (assets/models/gorm.glb, issue #249): iron mask, a heavy pale chain, the club, and in
/// phase 2 his body texture with the red marks (gorm_body_phase2.png). The movements of the placeholder stay, in the
/// designer's poses (<see cref="GormPose"/>): hammer = club raised high (plus the red circle on the floor); swing =
/// the chain whirled above his head, as long as it reaches; throw = the hook glows red. The chain is laid link by link
/// (<see cref="GormChain"/>) and always ends where it hits in the game: sweeping, as far as the swing reaches at the height
/// it hits; thrown, at the hook's place in the simulation. A stuck club glows while he bends forward, he flashes when
/// hit (red for his head), roars into phase 2 and, when he dies, sinks to his knees and pitches onto his face
/// (<see cref="GormDeathPlay"/>, issue #1530).
/// </summary>
internal sealed class ModelGormView(TexturedModel model, LevelShader shader) : IGormView
{
    /// <summary>The picture of phase 2 next to the model - give it to <see cref="TexturedModel.TryLoad"/> as alternate 0.</summary>
    public const string Phase2Texture = "gorm_body_phase2.png";

    private const float FlashSeconds = 0.12f;

    // After his death the chain and the hook come down from wherever they were over so many ticks.
    private const float ChainFallTicks = 20f;

    // Issue #437 (display only, provisional): a missed hook falls from hand height to the floor in this time ...
    private const float HookFallSeconds = 0.3f;
    private const float DropHeight = 1.6f;

    // ... and the warning before a chase throw swings the hook to and fro, ever wider.
    private const float SwingStartDegrees = 10f;
    private const float SwingEndDegrees = 35f;
    private const float SwingsPerSecond = 1.5f;

    private static readonly Color FlashColor = new(255, 250, 235, 255);
    private static readonly Color CriticalFlashColor = new(230, 40, 50, 255);
    private static readonly Color Warning = new(200, 30, 30, 255);
    private static readonly Color Glow = new(255, 120, 60, 255);
    private static readonly int ChainForearm = GormPose.IndexOf(GormPose.ChainForearm);
    private static readonly int ClubIndex = GormPose.IndexOf(GormPose.Club);
    private static readonly int LinkIndex = GormPose.IndexOf(GormPose.ChainLink);
    private static readonly int HookIndex = GormPose.IndexOf(GormPose.Hook);
    private static readonly HashSet<int> Phase2Parts =
        [GormPose.IndexOf(GormPose.Torso), GormPose.IndexOf(GormPose.Head), GormPose.IndexOf(GormPose.Jaw)];

    private readonly GormAnimator _animator = new();
    private readonly Matrix4x4[] _turns = new Matrix4x4[GormPose.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[GormPose.Parts.Count];
    private readonly Matrix4x4[] _shifted = new Matrix4x4[GormPose.Parts.Count];
    private readonly List<Matrix4x4> _links = [];
    private readonly Matrix4x4[] _figure = new Matrix4x4[GormPose.Parts.Count];   // the parts in his own space
    private readonly Matrix4x4[] _alive = new Matrix4x4[GormPose.BodyPartCount];   // as he was last drawn alive
    private bool _drawnAlive;
    private bool _standsDead;   // dead in the rules, the killing blow still on its way

    // His death (issue #1530): the fall, its ticks and how far he slides out of the stone.
    private GormDeathPlay? _death;
    private int _deathTicks;
    private Vector3 _wayOut;

    // Where the chain was last drawn alive: its bend, the far end of the hook and the way the hook pointed.
    private Vector3 _chainBend;
    private Vector3 _chainTip;
    private Vector3 _chainAlong;

    private float _flash;
    private bool _flashIsCritical;
    private (Color Colour, float Amount) _body;   // what lies on his body this frame: the hit flash or a status tint
    private float _stridePhase;
    private float _walkPace;   // his speed in the last frame before a charge: the phase keeps that pace while he runs
    private float _time;

    // How far a missed hook has fallen to the floor, 0 to 1 (issue #437).
    private float _hookFall = 1f;

    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case GormHit { Kind: DamageKind.Strike } hit:
                _flash = 1f;
                _flashIsCritical = hit.Critical;
                break;
            case HookStopped:
                _hookFall = 0f;
                break;
        }
    }

    public void Tick(Gorm? gorm, bool dead)
    {
        _standsDead = gorm is { IsDead: true } && !dead;
        if (_standsDead)
        {
            return;   // he stands as he was drawn last until the blow arrives (issue #1558)
        }

        if (gorm is null)
        {
            return;
        }

        _animator.Tick(gorm);
        if (_death is not null)
        {
            _deathTicks = Math.Min(_deathTicks + 1, GormDeath.LastTick);
        }
        else if (gorm.IsDead)
        {
            Die(gorm);
        }
    }

    // His death counts in ticks.
    public void Update(Gorm? gorm, float frameSeconds)
    {
    }

    public void Draw(Gorm gorm, float frameSeconds, EnemyTremble tremble)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        ArgumentNullException.ThrowIfNull(tremble);
        _flash = MathF.Max(0f, _flash - frameSeconds / FlashSeconds);
        _time += frameSeconds;
        _hookFall = MathF.Min(1f, _hookFall + frameSeconds / HookFallSeconds);
        var dead = gorm.IsDead && !_standsDead;
        var place = Matrix4x4.CreateRotationY(MathF.Atan2(gorm.Facing.X, gorm.Facing.Z))
            * Matrix4x4.CreateTranslation(gorm.Position + (_death is null ? Vector3.Zero : _wayOut * GormDeath.SlideShare(_deathTicks)));
        var motion = Pose(gorm, frameSeconds);
        for (var part = 0; part < _frames.Length; part++)
        {
            _frames[part] = _figure[part] * place;
        }

        // The ring of Marked and Leech first, round the body that is then drawn over it (issue #890); the chain and the hook
        // are not part of the silhouette's ring.
        StatusOutlineView.Draw(
            shader, StatusLooks.OutlineOf(gorm), gorm.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f), _frames, _shifted, shifted =>
        {
            for (var part = 0; part < GormPose.BodyPartCount; part++)
            {
                model.DrawPart(part, shifted[part]);
            }
        });

        // A weapon hit makes the whole figure tremble (issue #1529); chain and hook hang from his fist and follow.
        var shake = tremble.Show(gorm);
        for (var part = 0; part < _frames.Length; part++)
        {
            _frames[part] *= Matrix4x4.CreateTranslation(shake);
        }

        // A hit flash tints everything and wins over the glow of the club and the hook. Without one the tint of a status
        // (the frost of Grave Chill, issue #775) lies on him - but the glows of club and hook still show through it.
        // The ring of Marked and Leech first, round the body that is then drawn over it (issue #890); the chain and the hook
        // are not part of the silhouette's ring.
        StatusOutlineView.Draw(
            shader, StatusLooks.OutlineOf(gorm), gorm.Position + shake + new Vector3(0f, gorm.Body.Height / 2f, 0f), _frames, _shifted, shifted =>
        {
            for (var part = 0; part < GormPose.BodyPartCount; part++)
            {
                model.DrawPart(part, shifted[part]);
            }
        });

        var flashing = _flash > 0f;
        _body = flashing ? (_flashIsCritical ? CriticalFlashColor : FlashColor, _flash)
            : gorm.Deflects ? (GormWard.Colour, GormWard.Amount(gorm))   // nothing gets through (issue #1584)
            : StatusView.Tint(StatusLooks.TintOf(gorm));
        if (_body.Amount > 0f)
        {
            shader.SetFlash(_body.Colour, _body.Amount);
        }

        // Phase 2 changes the texture of his body, head and jaw: the red marks.
        int? skin = gorm.IsInPhase2 ? 0 : null;
        for (var part = 0; part < GormPose.BodyPartCount; part++)
        {
            if (part == ClubIndex && !flashing && gorm.State == GormState.Stuck && !dead)
            {
                // The stuck club glows - the moment to hit him (as the placeholder).
                var pulse = MathF.Sin(_time * 8f);
                shader.SetFlash(Glow, 0.3f + (0.35f * pulse * pulse));
                model.DrawPart(part, _frames[part]);
                shader.SetFlash(_body.Colour, _body.Amount);
                continue;
            }

            model.DrawPart(part, _frames[part], alternate: Phase2Parts.Contains(part) ? skin : null);
        }

        // Once he is dead in the rules, hook and sweep are gone there: the chain is drawn where it was last.
        var hookGlows = !flashing && !gorm.IsDead && gorm is { State: GormState.WindingUp, Attack: GormAttack.Throw };
        if (gorm.IsDead)
        {
            DrawFallingChain(gorm);
        }
        else
        {
            DrawChain(gorm, motion, hookGlows);
        }

        if (_body.Amount > 0f)
        {
            shader.SetFlash(_body.Colour, 0f);
        }
    }

    // The parts of this frame in his own space, and the motion they show: alive as the animator says, dead as the fall.
    private GormMotion Pose(Gorm gorm, float frameSeconds)
    {
        // The stride runs with his speed. In his charge the phase keeps the pace of his walk (the run has its own stride,
        // counted in ticks: GormCharge); at 16 m/s the walking rate would only make the first ticks of the run flicker.
        var speed = new Vector2(gorm.Velocity.X, gorm.Velocity.Z).Length();
        var pace = gorm.State == GormState.Charging ? _walkPace : speed;
        _walkPace = gorm.State == GormState.Charging ? _walkPace : speed;
        _stridePhase += pace * frameSeconds * 1.6f * MathF.PI;
        var motion = _animator.Timed(GormMotion.Of(gorm, _stridePhase, MathF.Min(1f, speed)));
        if (_death is { } death)
        {
            death.FramesAt(_deathTicks, _figure.AsSpan(0, GormPose.BodyPartCount));
            return motion;
        }

        if (_standsDead && _drawnAlive)
        {
            _alive.CopyTo(_figure.AsSpan());
            return motion;
        }

        if (gorm.IsDead)
        {
            motion = GormAnimator.Dead(motion);
        }

        var lift = _animator.Turns(model.Rig, motion, _turns);
        model.Rig.Pose(_turns, Matrix4x4.CreateTranslation(0f, lift, 0f), _figure);
        if (!gorm.IsDead)
        {
            _figure.AsSpan(0, GormPose.BodyPartCount).CopyTo(_alive);
            _drawnAlive = true;
        }

        return motion;
    }

    // The tick of his death: the fall starts from the pose he was last drawn in (from his rest if he never was).
    private void Die(Gorm gorm)
    {
        if (!_drawnAlive)
        {
            var lift = _animator.Turns(model.Rig, GormAnimator.Dead(_animator.Timed(GormMotion.Of(gorm, 0f, 0f))), _turns);
            model.Rig.Pose(_turns, Matrix4x4.CreateTranslation(0f, lift, 0f), _figure);
            _figure.AsSpan(0, GormPose.BodyPartCount).CopyTo(_alive);
        }

        _death = new GormDeathPlay(_alive);
        _deathTicks = 0;
        _wayOut = gorm.CorpseSlide;
    }

    public void DrawEffects(Gorm gorm)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        if (!gorm.IsDead)
        {
            GormFloorEffects.Draw(gorm);
        }
    }

    // The chain from his fist, link by link, with the hook at its end - as far as it reaches in the game.
    private void DrawChain(Gorm gorm, GormMotion motion, bool hookGlows)
    {
        var fist = Vector3.Transform(GormPose.Fist, _frames[ChainForearm]);
        Matrix4x4 hook;
        Vector3? bend = null;   // where the chain sags to; null: it runs straight
        _links.Clear();

        if (gorm.SwingDirection is { } sweep)
        {
            // The sweep: stretched out to exactly where the swing reaches, at the middle of the height it hits.
            var end = GormChain.SwingEnd(gorm.Position, sweep, gorm.SwingArea);
            var along = Vector3.Normalize(end - fist);
            GormChain.Lay(fist, GormChain.HookEye(end, along), _links);
            hook = GormChain.HookAt(end, along, Vector3.UnitY);
        }
        else if (GormStrikes.WhirlAngle(motion) is { } whirled)
        {
            // Arm raised: whirled above his head, as long as the swing will reach, ending at his left where the sweep
            // begins; in the last ticks the arm (GormStrikes) draws it down to the height it sweeps at. (While he raises
            // the arm the chain still hangs, as at rest.)
            var right = new Vector3(-gorm.Facing.Z, 0f, gorm.Facing.X);
            var direction = (gorm.Facing * MathF.Cos(whirled)) + (right * MathF.Sin(whirled));
            var end = GormChain.WhirlEnd(gorm.Position, fist, direction, gorm.SwingArea.Reach);
            var along = Vector3.Normalize(end - fist);
            GormChain.Lay(fist, GormChain.HookEye(end, along), _links);
            hook = GormChain.HookAt(end, along, Vector3.UnitY);
        }
        else if (gorm.Hook is { } flying)
        {
            // Thrown: the chain runs from his fist to the hook, whose middle sits where the simulation has it.
            var along = Vector3.Normalize(flying - fist);
            var tip = flying + (along * (GormChain.HookLength / 2f));
            GormChain.Lay(fist, GormChain.HookEye(tip, along), _links);
            hook = GormChain.HookAt(tip, along, Vector3.UnitY);
        }
        else if (hookGlows)
        {
            // Ready to throw: the hook hangs short below his fist and glows (forward over the floor while the fist is low).
            hook = GormChain.Ready(fist, gorm.Position.Y, gorm.Facing, _links);
        }
        else if (gorm.LyingHook is { } lying)
        {
            hook = LyingHook(fist, lying);
            bend = fist with { Y = lying.Y + 0.03f };
        }
        else if (gorm.ChaseWarning is { } warning)
        {
            // Issue #437: chased too long, he swings the short hook to and fro - ever wider - before he throws anyway.
            var amplitude = float.DegreesToRadians(SwingStartDegrees + ((SwingEndDegrees - SwingStartDegrees) * warning));
            var angle = amplitude * MathF.Sin(_time * 2f * MathF.PI * SwingsPerSecond);
            var swung = Vector3.TransformNormal(gorm.Facing, Matrix4x4.CreateRotationY(angle));
            hook = GormChain.Ready(fist, gorm.Position.Y, swung, _links);
        }
        else
        {
            // At rest: down from his fist to the floor, then lying there, out and forward.
            var floor = (fist with { Y = gorm.Position.Y + 0.03f });
            var drag = Drag(gorm);
            var tip = floor + (drag * GormDeath.DragLength);
            var eye = GormChain.HookEye(tip, drag);
            if (fist.Y - floor.Y > GormChain.LinkLength)
            {
                GormChain.Lay(fist, floor, _links);
                GormChain.Lay(floor, eye, _links, _links.Count);
            }
            else
            {
                GormChain.Lay(fist, eye, _links);
            }

            hook = GormChain.HookAt(tip, drag, Vector3.UnitY);
            bend = floor;
        }

        // The hook's frame: its y axis runs from the far end back to the eye, where its origin lies.
        _chainAlong = -Vector3.Normalize(new Vector3(hook.M21, hook.M22, hook.M23));
        _chainTip = hook.Translation + (_chainAlong * GormChain.HookLength);
        _chainBend = bend ?? (fist + hook.Translation) / 2f;

        DrawLinks();
        DrawHook(hook, hookGlows);
    }

    // Dead, the chain and the hook come down from where they were to how they lie at rest - out of the sweep, the whirl
    // or the flight, without a jump.
    private void DrawFallingChain(Gorm gorm)
    {
        var fist = Vector3.Transform(GormPose.Fist, _frames[ChainForearm]);
        var share = MathF.Min(1f, _deathTicks / ChainFallTicks);
        var flat = share * share * (3f - (2f * share));
        var down = share * share;

        var floor = fist with { Y = gorm.Position.Y + 0.03f };
        var drag = Drag(gorm);
        var rest = floor + (drag * GormDeath.DragLength);

        // Across the floor softly, downwards ever faster.
        Vector3 Falling(Vector3 from, Vector3 to) =>
            Vector3.Lerp(from, to, flat) with { Y = float.Lerp(from.Y, to.Y, down) };

        var tip = _drawnAlive ? Falling(_chainTip, rest) : rest;
        var bend = _drawnAlive ? Falling(_chainBend, floor) : floor;
        var along = _drawnAlive ? Vector3.Normalize(Vector3.Lerp(_chainAlong, drag, flat)) : drag;
        _links.Clear();
        GormChain.Lay(fist, bend, _links);
        GormChain.Lay(bend, GormChain.HookEye(tip, along), _links, _links.Count);
        DrawLinks();
        DrawHook(GormChain.HookAt(tip, along, Vector3.UnitY), false);
    }

    private static Vector3 Drag(Gorm gorm) => Vector3.TransformNormal(
        GormDeath.DragDirection, Matrix4x4.CreateRotationY(MathF.Atan2(gorm.Facing.X, gorm.Facing.Z)));

    private void DrawLinks()
    {
        foreach (var link in _links)
        {
            model.DrawPart(LinkIndex, link);
        }
    }

    // Issue #437: a missed hook drops from where it stopped (at hand height) to the floor and lies there, the chain
    // slack from his fist, until his pause ends and he has it back.
    private Matrix4x4 LyingHook(Vector3 fist, Vector3 lying)
    {
        var flat = (lying - fist) with { Y = 0f };
        var along = flat.LengthSquared() > 0.0001f ? Vector3.Normalize(flat) : Vector3.UnitZ;
        var drop = 1f - (_hookFall * _hookFall);
        var tip = lying + new Vector3(0f, 0.03f + (DropHeight * drop), 0f);
        var floor = fist with { Y = lying.Y + 0.03f };
        if (fist.Y - floor.Y > GormChain.LinkLength)
        {
            GormChain.Lay(fist, floor, _links);
            GormChain.Lay(floor, GormChain.HookEye(tip, along), _links, _links.Count);
        }
        else
        {
            GormChain.Lay(fist, GormChain.HookEye(tip, along), _links);
        }

        return GormChain.HookAt(tip, along, Vector3.UnitY);
    }

    private void DrawHook(Matrix4x4 hook, bool hookGlows)
    {
        if (hookGlows)
        {
            var pulse = MathF.Sin(_time * 12f);
            shader.SetFlash(Warning, 0.4f + (0.5f * pulse * pulse));
            model.DrawPart(HookIndex, hook);
            shader.SetFlash(_body.Colour, _body.Amount);
        }
        else
        {
            model.DrawPart(HookIndex, hook);
        }
    }
}
