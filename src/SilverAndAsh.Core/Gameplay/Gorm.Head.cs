using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

// Where his head is for hits: on top of his round body while he stands, and where it is drawn while he attacks with
// hammer, chain or hook (issues #1249, #1534), while he roars (issue #1548) and through his whole charge, from the warning
// to the end of the rest after it (issue #1562).
public sealed partial class Gorm
{
    // Where the head of a blow was, from the middle of his feet, when his latest turn began - what the picture still
    // shows then; and where it was in the blow the roar broke off.
    private Vector3? _struckHead;
    private Vector3? _brokenOffHead;

    /// <summary>What a shot hits: his round body, and while he attacks, charges or roars the head, which leaves it (issue #1534).</summary>
    public IReadOnlyList<CylinderBody> ShotBodies => PosedHead is { } head ? [Body, head] : [Body];

    // Round the drawn head while he attacks, charges or roars - null while it sits on top of his round body. The places come
    // from GormHeadTrack and, for the charge, from the poses the picture draws (GormChargePose); here only what this moment is.
    private CylinderBody? PosedHead
    {
        get
        {
            if (DrawnHeadOffset is not { } head)
            {
                return null;
            }

            var left = -Right;
            var middle = Position + (left * head.X) + new Vector3(0f, head.Y, 0f) + (Facing * head.Z);
            return new CylinderBody(
                middle - new Vector3(0f, BodySizes.Gorm.AttackHeadHeight / 2f, 0f), BodySizes.Gorm.AttackHeadRadius, BodySizes.Gorm.AttackHeadHeight);
        }
    }

    // The middle of his head from the middle of his feet (X towards his club side, Z in front) - null while it sits on top.
    private Vector3? DrawnHeadOffset =>
        GormChargePose.Handles(Attack, State, ChargeEnding)
            ? GormChargePose.HeadAt(new(State, StateProgress, IsInPhase2, ChargeTicks, ChargeWarned, ChargeEnding))
            : GormHeadTrack.Handles(Attack, State) ? TrackedHead : null;

    // ... in a moment the track handles.
    private Vector3 TrackedHead =>
        GormHeadTrack.At(new(
            Attack, State, IsInPhase2, StateProgress, HeadTicks, Attack == GormAttack.Hammer && !_waveHit, _brokenOffHead));

    // Called before anything moves him on: the roar may come later in the same tick (the drop of the music), and the
    // picture then still shows him as he was.
    private void RememberStruckHead() => _struckHead = GormHeadTrack.Strikes(Attack, State) ? TrackedHead : null;

    // Slamming and throwing have no progress: the wave and the hook say how long they have been under way. After the
    // throw the flown way stays; he stood still from the tick before the hook stopped. A roar counts its ticks too.
    private float HeadTicks
    {
        get
        {
            const float tick = SimulationClock.SecondsPerTick;
            return (Attack, State) switch
            {
                (GormAttack.Hammer, GormState.Slamming) => (Shockwave?.Radius ?? 0f) / (_gorm.ShockwaveSpeed * tick),
                (GormAttack.Throw, GormState.Throwing) => _hookTravelled / (_gorm.HookSpeed * tick),
                (GormAttack.Throw, GormState.Recovering) => MathF.Max(0f, (_hookTravelled / (_gorm.HookSpeed * tick)) - 1f),
                (_, GormState.Roaring) => _stateTicks - _stateTicksLeft,
                _ => 0f,
            };
        }
    }

    /// <summary>
    /// Which zone a hit at <paramref name="point"/> belongs to. Standing, his head is the top of his body, at the front,
    /// as wide as it is drawn; while he attacks, charges or roars it is the head where it is drawn, and nothing else. The rest is body.
    /// </summary>
    public HitZone ZoneAt(Vector3 point)
    {
        if (PosedHead is { } head)
        {
            return head.Contains(point, 0.01f) ? HitZone.BossHead : HitZone.Body;
        }

        var top = Position.Y + BodySizes.Gorm.Height;
        var onHeadHeight = point.Y >= top - BodySizes.Gorm.HeadHeight && point.Y <= top;
        var flatOffset = (point - Position) with { Y = 0f };
        var forward = Vector3.Dot(flatOffset, Facing);
        var side = MathF.Abs(Vector3.Dot(flatOffset, Right));
        return onHeadHeight && forward > 0f && side <= BodySizes.Gorm.HeadWidth / 2f ? HitZone.BossHead : HitZone.Body;
    }

    /// <summary>
    /// While he attacks, charges or roars, the drawn head often lies within his round body: a shot or knife from in front or from the side
    /// that meets the body and flies on through the head has hit the head. From behind his back covers it.
    /// </summary>
    public HitZone ZoneAlong(Vector3 point, Vector3 direction, float clear)
    {
        if (PosedHead is not { } head || Vector3.Dot(direction, Facing) > 0f)
        {
            return ZoneAt(point);
        }

        return head.Contains(point, 0.01f) || Raycast.AgainstCylinder(point, direction, head) <= clear ? HitZone.BossHead : HitZone.Body;
    }
}
