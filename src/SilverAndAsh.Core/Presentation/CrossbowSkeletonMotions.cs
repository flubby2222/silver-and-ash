using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The movements and hit flashes of all crossbow skeletons of a run (issue #334), one <see cref="CrossbowSkeletonMotion"/>
/// each. The movements and the hit reactions (issue #1686) count in ticks of the world, the flash in the time of the frames. A
/// skeleton the picture holds on a melee hit (issue #1019) stands still in it and then catches up. Picture only.
/// </summary>
public sealed class CrossbowSkeletonMotions(CrossbowSkeletonBalance values, SkeletonFall? fall)
{
    private readonly Dictionary<int, Shown> _shown = [];
    private readonly HitRecoils _recoils = new(HitRecoilProfile.Skeleton);

    private sealed class Shown(CrossbowSkeletonMotion motion)
    {
        public CrossbowSkeletonMotion Motion { get; } = motion;

        public HitReaction Reaction { get; set; }

        // Where the parts stand in the picture while it is held, and how long they still need to catch up.
        public BonePlacement[]? Held { get; set; }

        public float CatchUp { get; set; }

        // Dead, but the blow that killed it is still on its way.
        public bool Doomed { get; set; }

        // The last blow was a heavy one or a shot of the rifle: its pose goes further.
        public bool Heavy { get; set; }
    }

    /// <summary>
    /// Skeleton <paramref name="skeletonId"/> has been killed in this tick by a blow that is still on its way in the picture
    /// (<see cref="HeldBlows.Doomed"/>, issue #1541): it stands as it is until its death comes with <see cref="OnEvent"/>.
    /// Call before <see cref="Tick"/>.
    /// </summary>
    public void Doom(int skeletonId)
    {
        if (_shown.TryGetValue(skeletonId, out var shown))
        {
            shown.Doomed = true;
        }
    }

    /// <summary>Reads one event as it arrives in the picture. Only a weapon hit counts, not burning (issue #771).</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is CrossbowSkeletonHit { Kind: DamageKind.Strike } hit && _shown.TryGetValue(hit.SkeletonId, out var shown))
        {
            shown.Reaction = HitReaction.Struck(hit.Critical);
            shown.Motion.Struck(hit.Critical);
        }
        else if (gameEvent is CrossbowSkeletonDied died && _shown.TryGetValue(died.SkeletonId, out var dead))
        {
            dead.Doomed = false;
        }
    }

    /// <summary>
    /// A player standing at <paramref name="attacker"/> has hit an enemy (ids that are no skeleton's are passed over). Comes after
    /// the event of the hit itself. <paramref name="leadSeconds"/> and <paramref name="beforeWarning"/>: see
    /// <see cref="HitRecoils.Hit"/>.
    /// </summary>
    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds, bool beforeWarning = false)
    {
        ArgumentNullException.ThrowIfNull(hit);

        // What only burns pushes nothing.
        if (DamageKinds.Of(hit.Weapon) != DamageKind.Strike || !_shown.TryGetValue(hit.TargetId, out var shown))
        {
            return;
        }

        shown.Heavy = HitStopSettings.IsHeavy(hit.Weapon, hit.Charge) || hit.Weapon == Weapon.Rifle;
        _recoils.Hit(hit.TargetId, hit.Weapon, attacker, leadSeconds, beforeWarning);
    }

    /// <summary>One tick of the world on, after its events.</summary>
    public void Tick(IReadOnlyList<CrossbowSkeleton> skeletons)
    {
        ArgumentNullException.ThrowIfNull(skeletons);
        foreach (var skeleton in skeletons)
        {
            var shown = Of(skeleton);
            if (!shown.Doomed)
            {
                React(shown, skeleton);
                shown.Motion.Tick(skeleton);
            }
        }

        foreach (var id in _shown.Keys.Except(skeletons.Where(skeleton => !skeleton.IsGone).Select(skeleton => skeleton.Id)).ToList())
        {
            _shown.Remove(id);
            _recoils.Forget(id);
        }
    }

    // While it makes ready, spans and aims it takes no new pose and a running one gives way: what it announces reads as ever
    // (the little jerk of CrossbowSkeletonActs.Hit shows the hit then). It never turns for a blow.
    private void React(Shown shown, CrossbowSkeleton skeleton)
    {
        var announces = skeleton.State == CrossbowSkeletonState.Announcing;
        var frame = _recoils.Show(
            skeleton.Id, skeleton.ShownPosition, MathF.Atan2(skeleton.Facing.X, skeleton.Facing.Z), (float)SimulationClock.SecondsPerTick,
            free: !announces, canTurn: false, dead: skeleton.IsDead, warning: announces ? skeleton.WindUpProgress : null);
        shown.Motion.React(frame, shown.Heavy, announces);
    }

    /// <summary>Lets the time of the last frame pass; call once per frame, after <see cref="HitStop.Step"/>.</summary>
    public void Update(HitStop hold, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(hold);
        foreach (var (id, shown) in _shown)
        {
            var seconds = hold.SecondsFor(id);
            shown.Reaction = shown.Reaction.After(seconds);
            if (frameSeconds > 0f && seconds <= 0f)
            {
                shown.Held ??= [.. shown.Motion.Bones];
                shown.CatchUp = HitStopSettings.Default.CatchUpSeconds;
            }
            else if (shown.Held is { } held)
            {
                var share = shown.CatchUp <= seconds ? 1f : seconds / shown.CatchUp;
                shown.CatchUp -= seconds;
                for (var i = 0; i < held.Length; i++)
                {
                    held[i] = BonePlacement.Mix(held[i], shown.Motion.Bones[i], share);
                }

                shown.Held = share >= 1f ? null : held;
            }
        }
    }

    /// <summary>Where the parts of <paramref name="skeleton"/> are drawn in the world.</summary>
    public IReadOnlyList<BonePlacement> BonesOf(CrossbowSkeleton skeleton)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        var shown = Of(skeleton);
        return shown.Held ?? shown.Motion.Bones;
    }

    /// <summary>
    /// The size of the star in the eye sockets of <paramref name="skeleton"/> (<see cref="CounterStar"/>, issue #1087), 0 for
    /// none - also dead, as long as the blow that killed it is still on its way (<see cref="Doom"/>).
    /// </summary>
    public float StarOf(CrossbowSkeleton skeleton)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        return CounterStar.Size(skeleton.CounterWindow, skeleton.IsDead, _shown.TryGetValue(skeleton.Id, out var shown) && shown.Doomed);
    }

    /// <summary>The flash of the skeleton <paramref name="skeletonId"/> now; none (all 0) if it was never hit.</summary>
    public HitReaction ReactionOf(int skeletonId) => _shown.TryGetValue(skeletonId, out var shown) ? shown.Reaction : default;

    // One that has not been seen yet takes up its posture at once.
    private Shown Of(CrossbowSkeleton skeleton)
    {
        if (!_shown.TryGetValue(skeleton.Id, out var shown))
        {
            shown = new Shown(new CrossbowSkeletonMotion(values, fall, skeleton.Id));
            shown.Motion.Tick(skeleton);
            _shown[skeleton.Id] = shown;
        }

        return shown;
    }
}
