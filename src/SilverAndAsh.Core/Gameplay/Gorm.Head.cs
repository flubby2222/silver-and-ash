using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

// Where his head is for hits: always where it is drawn, as a shot body of its own - while he walks or stands (issue
// #1683), while he attacks with hammer, chain or hook (issues #1249, #1534), while he roars (issue #1548) and through his
// whole charge, from the warning to the end of the rest after it (issue #1562).
public sealed partial class Gorm
{
    // Where the head of a blow was, from the middle of his feet, when his latest turn began - what the picture still
    // shows then; and where it was in the blow the roar broke off.
    private Vector3? _struckHead;
    private Vector3? _brokenOffHead;

    /// <summary>What a shot hits: his round body, and the head, which leaves it (issues #1534, #1683).</summary>
    public IReadOnlyList<CylinderBody> ShotBodies => [Body, HeadBody];

    // Round the drawn head. The places come from the poses the picture draws (his walk; the charge: GormChargePose) and
    // from GormHeadTrack for the blows and the roar; here only what this moment is.
    private CylinderBody HeadBody
    {
        get
        {
            var head = DrawnHeadOffset;
            var left = -Right;
            var middle = Position + (left * head.X) + new Vector3(0f, head.Y, 0f) + (Facing * head.Z);
            return new CylinderBody(
                middle - new Vector3(0f, BodySizes.Gorm.AttackHeadHeight / 2f, 0f), BodySizes.Gorm.AttackHeadRadius, BodySizes.Gorm.AttackHeadHeight);
        }
    }

    // The middle of his head from the middle of his feet (X towards his club side, Z in front).
    private Vector3 DrawnHeadOffset =>
        GormChargePose.Handles(Attack, State, ChargeEnding)
            ? GormChargePose.HeadAt(new(State, StateProgress, IsInPhase2, ChargeTicks, ChargeWarned, ChargeEnding))
            : GormHeadTrack.Handles(Attack, State) ? TrackedHead : WalkingHead;

    // ... walking, standing and staggered: his rest, the pose the picture draws then. The stride turns arms and legs only,
    // neither torso nor head, and the figure does not move up or down; a stagger has no picture of its own.
    private Vector3 WalkingHead => GormSkeleton.Standard.HeadIn(IsInPhase2 ? GormBody.Phase2Rest : GormBody.Rest);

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
    /// Which zone a hit at <paramref name="point"/> belongs to: his head is the head where it is drawn, the rest is body.
    /// </summary>
    public HitZone ZoneAt(Vector3 point) => HeadBody.Contains(point, 0.01f) ? HitZone.BossHead : HitZone.Body;

    /// <summary>
    /// The drawn head often lies within his round body: a shot or knife flying against his facing that meets the body
    /// and flies on through the head has hit the head. From behind - and from exactly beside him, where the way leads a
    /// little forward - only what meets the head itself counts.
    /// </summary>
    public HitZone ZoneAlong(Vector3 point, Vector3 direction, float clear)
    {
        if (Vector3.Dot(direction, Facing) > 0f)
        {
            return ZoneAt(point);
        }

        var head = HeadBody;
        return head.Contains(point, 0.01f) || Raycast.AgainstCylinder(point, direction, head) <= clear ? HitZone.BossHead : HitZone.Body;
    }
}
