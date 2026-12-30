using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Probe #1581, only for films, never on main: one leap of the stronger ghoul. It takes the ghoul over from the tick the target is near
/// enough until the ghoul is back at rest. Lengths of the table are in the ghoul's own metres, here times its size.
/// </summary>
public sealed class GhoulLeapProbe(char version, float startsAt) : IGhoulLeap
{
    public const int AnnounceTicks = 42;

    // Provisional values, all for the film: the spot in front of the target it comes down on, and how near the aimed point a hit counts.
    public const float LandsBefore = 0.95f;
    public const float HitRadius = 1.25f;
    private const float HitHeight = 1.6f;
    private const int Damage = 38;
    private const int TurnTicks = 24;

    private readonly float[][] _hit = version switch { 'A' => GhoulLeapTable.AHit, 'B' => GhoulLeapTable.BHit, 'D' => GhoulLeapTable.DHit, 'Y' => GhoulLeapTable.YHit, _ => GhoulLeapTable.NHit };
    private readonly float[][] _miss = version switch { 'A' => GhoulLeapTable.AMiss, 'B' => GhoulLeapTable.BMiss, 'D' => GhoulLeapTable.DMiss, 'Y' => GhoulLeapTable.YMiss, _ => GhoulLeapTable.NMiss };
    private readonly float[] _approach = version switch { 'A' => GhoulLeapTable.AApproach, 'B' => GhoulLeapTable.BApproach, 'D' => GhoulLeapTable.DApproach, 'Y' => GhoulLeapTable.YApproach, _ => GhoulLeapTable.NApproach };
    private readonly float _arc = version switch { 'A' => 0.30f, 'B' => 0.84f, _ => 0.40f };
    private GhoulPosture? _before;
    private float? _phase;
    private Vector3 _from;
    private Vector3 _to;
    private Vector3 _aim;
    private Vector3 _ahead;

    public int FlightTicks { get; } = version switch { 'A' => 26, 'B' => 44, _ => 28 };

    /// <summary>Ticks since the announcement began; -1 before.</summary>
    public int Tick { get; private set; } = -1;

    public bool? Hit { get; private set; }

    public Vector3 Velocity => Vector3.Zero;

    public bool Active => Tick >= 0 && Tick < Rows.Length - 1;

    public int LandsAt => AnnounceTicks + FlightTicks;

    private float[][] Rows => Hit == true ? _hit : _miss;

    /// <summary>One tick. Gives where the ghoul is and looks, or null while the ghoul does what it always does.</summary>
    public (Vector3 Position, Vector3 Facing)? Step(Ghoul ghoul, Player? target, ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(events);
        if (target is null || (Tick >= 0 && !Active))
        {
            return null;
        }

        if (Tick < 0)
        {
            if (Flat(target.Position - ghoul.Position).Length() > startsAt)
            {
                return null;
            }

            _from = ghoul.Position;
        }

        Tick++;
        var size = ghoul.SizeScale;
        var facing = ghoul.Facing;
        if (Tick <= AnnounceTicks)
        {
            facing = Vector3.Normalize(Flat(target.Position - ghoul.Position));
            var step = Tick == 0 ? 0f : (_approach[Tick] - _approach[Tick - 1]) * size;
            _from += facing * step;
            if (Tick == AnnounceTicks)
            {
                _aim = target.Position;
                _ahead = facing;
                _to = _aim - (facing * LandsBefore);
                _to.Y = _from.Y;
            }

            return (_from, facing);
        }

        if (Tick < LandsAt)
        {
            var u = (Tick - AnnounceTicks) / (float)FlightTicks;
            return (Vector3.Lerp(_from, Landed(After(0)[1], 0f), u) + new Vector3(0f, 4f * _arc * u * (1f - u) * size, 0f), facing);
        }

        if (Tick == LandsAt)
        {
            Hit = Flat(target.Position - _aim).Length() <= HitRadius && target.Position.Y - _to.Y < HitHeight;
            if (Hit == true)
            {
                target.TakeDamage(Damage, events);
            }

            events.Add(new GhoulStruck(ghoul.Id, Hit == true) { Place = ghoul.Position });
        }

        var after = After(Tick - LandsAt);
        if (version is 'N' or 'D' or 'Y')
        {
            // The turn is part of the movement: it stands on one foot and steps with the other.
            facing = Vector3.TransformNormal(_ahead, Matrix4x4.CreateRotationY(after[2] * MathF.PI / 180f));
            return (Landed(after[1], after[0]), facing);
        }

        // Round 1: nobody hit, it turns to where the target is by now while its hands and feet step into the crawl again.
        var turning = Tick - LandsAt - (_miss.Length - 1 - LandsAt - TurnTicks);
        if (Hit != true && turning > 0)
        {
            var u = turning / (float)TurnTicks;
            facing = Vector3.TransformNormal(_ahead, Matrix4x4.CreateRotationY(TurnTo(target, ghoul.Position) * u * u * (3f - (2f * u))));
        }

        return (Landed(after[1], 0f), facing);

        float[] After(int tick) => ((version, Hit) switch
        {
            ('A', true) => GhoulLeapTable.AHitAfter,
            ('A', _) => GhoulLeapTable.AMissAfter,
            ('B', true) => GhoulLeapTable.BHitAfter,
            ('B', _) => GhoulLeapTable.BMissAfter,
            ('D', true) => GhoulLeapTable.DHitAfter,
            ('D', _) => GhoulLeapTable.DMissAfter,
            ('Y', true) => GhoulLeapTable.YHitAfter,
            ('Y', _) => GhoulLeapTable.YMissAfter,
            (_, true) => GhoulLeapTable.NHitAfter,
            _ => GhoulLeapTable.NMissAfter,
        })[tick];

        Vector3 Landed(float along, float across) => _to + (((_ahead * along) + (new Vector3(_ahead.Z, 0f, -_ahead.X) * across)) * size);
    }

    /// <summary>How far, in radians, it would have to turn from the direction of the leap to look at the target from <paramref name="place"/>.</summary>
    public float TurnTo(Player target, Vector3 place)
    {
        ArgumentNullException.ThrowIfNull(target);
        var to = Flat(target.Position - place);
        return MathF.IEEERemainder(MathF.Atan2(to.X, to.Z) - MathF.Atan2(_ahead.X, _ahead.Z), MathF.Tau);
    }

    /// <summary>The crawl stands still during the leap: the leap begins in one of its poses and, nobody hit, ends in the same one.</summary>
    public (float Phase, float Crawl)? Gait(float phase)
    {
        if (version is not ('N' or 'D' or 'Y') || !Active)
        {
            return null;
        }

        _phase ??= phase;
        // Turned to the other side everything since the landing is mirrored, the pose of the crawl it ends in too: half a cycle on.
        var half = Hit == false && (version switch { 'D' => GhoulLeapTable.DMissAfter, 'Y' => GhoulLeapTable.YMissAfter, _ => GhoulLeapTable.NMissAfter })[^1][2] < 0f ? MathF.PI : 0f;
        return (_phase.Value + half, Hit == true ? 0f : 1f);
    }

    /// <summary>The pose of the leap on top of what is left of the crawling in <paramref name="shown"/>.</summary>
    public GhoulPosture Posture(GhoulPosture shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        var none = GhoulPosture.FromValues(new float[20]);
        var pose = GhoulPosture.FromValues(Rows[Tick]);
        if (version is not ('N' or 'D' or 'Y'))
        {
            return shown.CarryingOver(pose, none, 1f);
        }

        // What is left between the crawl as it is and the pose the leap begins with fades out while hands and feet are on their way.
        _before ??= shown.CarryingOver(none, none, 0f);
        var x = Math.Clamp(Tick / 6f, 0f, 1f);
        return pose.CarryingOver(_before, GhoulPosture.FromValues(Rows[0]), 1f - (x * x * (3f - (2f * x))));
    }

    /// <summary>One line per drawn frame: tick of the leap, the ghoul's state, place, facing and the 20 values as shown. For anschluss.py.</summary>
    public void Log(string file, Ghoul ghoul, GhoulPosture shown)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(shown);
        float[] all = [Active ? Tick : -1, (int)ghoul.State, ghoul.Position.X, ghoul.Position.Y, ghoul.Position.Z, ghoul.Facing.X, ghoul.Facing.Z, .. shown.CopyValues()];
        File.AppendAllText(file, string.Join(';', all.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))) + "\n");
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };
}
