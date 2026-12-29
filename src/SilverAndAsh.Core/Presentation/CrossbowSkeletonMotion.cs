using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The movements of one crossbow skeleton (issue #334): reads what it does (<see cref="CrossbowSkeleton.State"/>) once per
/// tick and says where each of its parts is in the world. Picture only - the rules never read it, and it runs without a
/// window. Every movement begins in the posture of the one before, so nothing jumps.
/// </summary>
public sealed class CrossbowSkeletonMotion
{
    // A movement that has no beginning of its own is blended in over this many ticks.
    private const float BlendTicks = 14f;

    // How long the pieces need from the last posture into the fall. The table starts upright and only sinks after some 16
    // ticks: with a short way there, one that is shot while it runs away would first stand up straight.
    private const float FallBlendTicks = 26f;

    private static readonly Vector2 StandLeft = new(0.11f, 0.1f), StandRight = new(-0.11f, -0.06f);
    private static readonly Vector2 AimLeft = new(0.14f, 0.22f), AimRight = new(-0.13f, -0.13f);
    private static readonly Vector2 StirrupLeft = new(0.035f, 0.29f), StirrupRight = new(-0.2f, -0.08f);

    private readonly CrossbowSkeletonBalance _values;
    private readonly SkeletonFall? _fall;
    private readonly SkeletonFeet _feet = new();
    private readonly SkeletonDangling _dangling = new();
    private readonly SkeletonBolt _bolt = new();
    private readonly List<Blow> _blows = [];
    private readonly BonePlacement[] _bones = new BonePlacement[CrossbowSkeletonBones.Pivots.Count];

    private SkeletonPosture _from = CrossbowSkeletonActs.Ready;
    private SkeletonPosture _last = CrossbowSkeletonActs.Ready;
    private CrossbowSkeletonState? _state;
    private float _film = -1f;
    private float _clock;
    private float _phase;
    private float _pace;
    private bool _strode;
    private float _lookGoal;
    private float _look;
    private float _lookShare;
    private float _glances;
    private int _blowCount;
    private int _deadFor = -1;
    private BonePlacement[]? _fallsFrom;

    /// <param name="values">The balancing values of the world: its walking and running speed.</param>
    /// <param name="fall">How it falls apart; null (the file is missing): it is gone at once.</param>
    /// <param name="id">Two skeletons side by side do not sway in step.</param>
    public CrossbowSkeletonMotion(CrossbowSkeletonBalance values, SkeletonFall? fall, int id = 0)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
        _fall = fall;
        _clock = id * 47 % 180;
    }

    /// <summary>Where each part is in the world, in the order of <see cref="CrossbowSkeletonLook.Parts"/>.</summary>
    public IReadOnlyList<BonePlacement> Bones => _bones;

    /// <summary>By how many metres an arm or a leg was too short in the last tick (for the tests).</summary>
    internal float Missing { get; private set; }

    internal SkeletonFeet Feet => _feet;

    private readonly SkeletonRecoil _recoil = new();

    private sealed record Blow(int Tick, float Side, float Strength);

    /// <summary>It was hit: shown from the next tick on.</summary>
    public void Struck(bool critical)
    {
        _blows.Add(new Blow(0, _blowCount++ % 2 == 0 ? 1f : -1f, critical ? 1.35f : 1f));
        if (_blows.Count > 2)
        {
            _blows.RemoveAt(0);
        }
    }

    /// <summary>
    /// The hit reaction of this tick (issue #1686), before <see cref="Tick"/>. It stands in for the jerk of <see cref="Struck"/>:
    /// where it takes a blow, the jerk of that blow is not shown.
    /// </summary>
    internal void React(in RecoilFrame frame, bool heavy, bool announces)
    {
        if (frame.Took && frame.Active)
        {
            _blows.RemoveAll(blow => blow.Tick == 0);     // not shown yet: nothing jumps
        }

        _recoil.Show(frame, heavy, announces);
    }

    /// <summary>One tick of the world on.</summary>
    public void Tick(CrossbowSkeleton skeleton)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        var yaw = MathF.Atan2(skeleton.Facing.X, skeleton.Facing.Z) * 180f / MathF.PI;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * MathF.PI / 180f);
        if (skeleton.IsDead)
        {
            FallApart(turn, skeleton.ShownPosition);
            return;
        }

        _clock++;
        var entered = _state != skeleton.State;
        if (entered)
        {
            Enter(skeleton);
        }

        var film = FilmOf(skeleton);
        _feet.Follow(skeleton.ShownPosition, yaw, skeleton.Knockback.IsActive);
        StepAlong(skeleton, film);
        var posture = Pose(skeleton, film);
        _film = film;
        _last = posture;

        posture = _recoil.On(WithBlows(posture));
        posture = LookAt(skeleton, posture, yaw, film);
        var (left, right) = _feet.InFigure;
        Missing = CrossbowSkeletonBones.Solve(posture, left, right, _bones);
        _dangling.Hang(_bones, turn, skeleton.ShownPosition);
        _bolt.Place(skeleton.State == CrossbowSkeletonState.Announcing ? film : null, _bones, turn, skeleton.ShownPosition);
        for (var i = 0; i < _bones.Length; i++)
        {
            _bones[i] = _bones[i].In(turn, skeleton.ShownPosition);
        }

        _bolt.Fall(_bones);
    }

    private void Enter(CrossbowSkeleton skeleton)
    {
        var before = _state;
        _state = skeleton.State;
        _from = _last;
        _film = -1f;
        switch (skeleton.State)
        {
            case CrossbowSkeletonState.BreakingOff:
                _bolt.Drop(skeleton.ShownPosition.Y);
                break;
            case CrossbowSkeletonState.Cornered:
                _feet.TakeStance(new(0.23f, 0.12f), new(-0.23f, -0.04f), 9, 0.09f, 3);
                break;
            case CrossbowSkeletonState.Regrouping or CrossbowSkeletonState.Ready or CrossbowSkeletonState.Lurking
                when before is not (null or CrossbowSkeletonState.Settling):
                _feet.TakeStance(StandLeft, StandRight, 10, 0.09f, 5);
                break;
        }
    }

    // The tick of the film the state is at.
    private static float FilmOf(CrossbowSkeleton skeleton) => skeleton.State switch
    {
        CrossbowSkeletonState.Announcing => skeleton.WindUpProgress * CrossbowSkeletonActs.AnnounceTicks,
        CrossbowSkeletonState.Settling => skeleton.RecoverProgress * CrossbowSkeletonActs.ShotTicks,
        _ => skeleton.StateTicks,
    };

    private void StepAlong(CrossbowSkeleton skeleton, float film)
    {
        bool Passes(float at) => _film < at && film >= at;

        var strides = skeleton.GaitTicks > 0;
        if (strides)
        {
            var (period, swing, across, lift) = skeleton.IsRunning
                ? (CrossbowSkeletonGait.RunPeriod, CrossbowSkeletonGait.RunSwing, 0.09f, 0.15f)
                : (CrossbowSkeletonGait.WalkPeriod, CrossbowSkeletonGait.WalkSwing, 0.105f, 0.11f);
            var tick = (skeleton.GaitTicks - 1) % period;
            _phase = (float)tick / period;
            if (tick == 0 || tick == period / 2)
            {
                _feet.Stride(tick == 0, across, swing, period - swing, lift);
            }
        }
        else if (_strode)
        {
            _feet.TakeStance(StandLeft, StandRight, 10, 0.07f, 4);
        }

        _strode = strides;
        var fastest = skeleton.IsRunning ? _values.EvadeSpeed : _values.WalkSpeed;
        var pace = strides ? Math.Clamp(new Vector2(skeleton.Velocity.X, skeleton.Velocity.Z).Length() / fastest, 0f, 1f) : 0f;
        _pace += Math.Clamp(pace - _pace, -0.1f, 0.1f);

        switch (skeleton.State)
        {
            case CrossbowSkeletonState.Announcing when Passes(CrossbowSkeletonActs.StirrupAt):
                _feet.Step(true, StirrupLeft, 9, 0.2f);
                _feet.Step(false, StirrupRight, 8, 0.05f, 2);
                break;
            case CrossbowSkeletonState.Announcing when Passes(CrossbowSkeletonActs.StanceAt):
                _feet.TakeStance(AimLeft, AimRight, 9, 0.12f, 0);
                break;
            case CrossbowSkeletonState.Settling when Passes(2f):
                _feet.Step(false, new(-0.16f, -0.3f), 7, 0.06f);
                break;
            case CrossbowSkeletonState.Settling when Passes(28f):
                _feet.TakeStance(StandLeft, StandRight, 11, 0.08f, 7);
                break;
            case CrossbowSkeletonState.Evading when Passes(2f) && !strides:
                _feet.TakeStance(new(0.12f, 0.05f), new(-0.12f, -0.05f), 6, 0.1f, 2);
                break;
        }

        _feet.Tick(strides, skeleton.Knockback.IsActive ? Vector3.Zero : skeleton.Velocity);
    }

    private SkeletonPosture Pose(CrossbowSkeleton skeleton, float film)
    {
        var lurks = skeleton.State == CrossbowSkeletonState.Lurking;
        _glances += Math.Clamp((lurks ? 1f : 0f) - _glances, -0.12f, 0.05f);
        return skeleton.State switch
        {
            CrossbowSkeletonState.Announcing => CrossbowSkeletonActs.Announce(film, _from),
            CrossbowSkeletonState.Settling => CrossbowSkeletonActs.Shot(film, _from),
            CrossbowSkeletonState.BreakingOff => CrossbowSkeletonActs.BreakOff(film, _from),
            CrossbowSkeletonState.Evading => CrossbowSkeletonActs.Flee(film, _phase, _pace, _from),
            CrossbowSkeletonState.Cornered => CrossbowSkeletonActs.Cower(film, _from),
            CrossbowSkeletonState.Regrouping => CrossbowSkeletonActs.Regroup(film, CrossbowSkeletonGait.Regroup, _from),
            _ => SkeletonPosture.Mix(_from, StandOrWalk(), CrossbowSkeletonActs.Smooth(film / BlendTicks)),
        };
    }

    private SkeletonPosture StandOrWalk()
    {
        var glance = SkeletonPosture.Mix(default, CrossbowSkeletonActs.Glance(_clock), _glances);
        return SkeletonPosture.Mix(CrossbowSkeletonActs.Stand(_clock, 1f), CrossbowSkeletonActs.Walk(_phase, 1f), _pace) + glance;
    }

    private SkeletonPosture WithBlows(SkeletonPosture posture)
    {
        for (var i = _blows.Count - 1; i >= 0; i--)
        {
            var blow = _blows[i] with { Tick = _blows[i].Tick + 1 };
            _blows[i] = blow;
            if (blow.Tick >= CrossbowSkeletonActs.HitTicks)
            {
                _blows.RemoveAt(i);
                continue;
            }

            posture += CrossbowSkeletonActs.Hit(blow.Tick, blow.Side, blow.Strength);
        }

        return posture;
    }

    // The skull follows whom it watches in jerks: it holds, jumps, holds. While it aims, it looks along the crossbow.
    private SkeletonPosture LookAt(CrossbowSkeleton skeleton, SkeletonPosture posture, float yaw, float film)
    {
        var (share, widest) = skeleton.State switch
        {
            CrossbowSkeletonState.Announcing => (1f - CrossbowSkeletonActs.Smooth((film - 42f) / 6f), 95f),
            CrossbowSkeletonState.Settling => (CrossbowSkeletonActs.Smooth((film - 30f) / 12f), 95f),
            CrossbowSkeletonState.Evading => (1f, 165f),
            CrossbowSkeletonState.Cornered => (0.7f, 60f),
            CrossbowSkeletonState.Regrouping => (1f, 110f),
            _ => (1f, 95f),
        };
        if (skeleton.Watches is not { } watched)
        {
            _lookShare = MathF.Max(0f, _lookShare - 0.1f);
        }
        else
        {
            _lookShare += Math.Clamp(share - _lookShare, -0.17f, 0.12f);
            var way = watched - skeleton.Position;
            var round = Wrap((MathF.Atan2(way.X, way.Z) * 180f / MathF.PI) - yaw);

            // Nearly behind it: it keeps looking over the shoulder it already looks over.
            if (MathF.Abs(round) > 115f && MathF.Abs(_look) > 60f && round * _look < 0f)
            {
                round = -round;
            }

            round = Math.Clamp(round, -widest, widest);
            if (MathF.Abs(round - _lookGoal) > 14f)
            {
                _lookGoal = round;
            }
        }

        _look += Math.Clamp((_lookGoal - _look) * 0.55f, -26f, 26f);
        return CrossbowSkeletonActs.Look(posture, _look, _lookShare);
    }

    private void FallApart(Quaternion turn, Vector3 place)
    {
        _deadFor++;
        if (_fall is null)
        {
            Array.Fill(_bones, BonePlacement.Absent);
            return;
        }

        _fallsFrom ??= [.. _bones];
        var share = CrossbowSkeletonActs.Smooth((_deadFor + 1) / FallBlendTicks);
        for (var i = 0; i < _bones.Length; i++)
        {
            // A bolt it did not have does not lie there either.
            _bones[i] = _fallsFrom[i].IsThere ? BonePlacement.Mix(_fallsFrom[i], _fall.At(_deadFor, i).In(turn, place), share) : BonePlacement.Absent;
        }
    }

    private static float Wrap(float degrees) => degrees - (360f * MathF.Floor((degrees + 180f) / 360f));
}
