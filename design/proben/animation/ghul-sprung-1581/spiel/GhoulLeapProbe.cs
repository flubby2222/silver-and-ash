using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Probe #1581, only for films, never on main: one leap of the stronger ghoul. It takes the ghoul over from the tick the target is near
/// enough until the ghoul is back at rest. Lengths of the table are in the ghoul's own metres, here times its size.
/// </summary>
public sealed class GhoulLeapProbe(char version, float startsAt)
{
    public const int AnnounceTicks = 42;

    // Provisional values, all for the film: the spot in front of the target it comes down on, and how near the aimed point a hit counts.
    public const float LandsBefore = 0.95f;
    public const float HitRadius = 1.25f;
    private const float HitHeight = 1.6f;
    private const int Damage = 38;
    private const int TurnTicks = 24;

    private readonly float[][] _hit = version == 'A' ? GhoulLeapTable.AHit : GhoulLeapTable.BHit;
    private readonly float[][] _miss = version == 'A' ? GhoulLeapTable.AMiss : GhoulLeapTable.BMiss;
    private readonly float[] _approach = version == 'A' ? GhoulLeapTable.AApproach : GhoulLeapTable.BApproach;
    private readonly float _arc = version == 'A' ? 0.30f : 0.84f;
    private Vector3 _from;
    private Vector3 _to;
    private Vector3 _aim;
    private Vector3 _ahead;

    public int FlightTicks { get; } = version == 'A' ? 26 : 44;

    /// <summary>Ticks since the announcement began; -1 before.</summary>
    public int Tick { get; private set; } = -1;

    public bool? Hit { get; private set; }

    public bool Active => Tick >= 0 && Tick < Rows.Length - 1;

    public int LandsAt => AnnounceTicks + FlightTicks;

    private float[][] Rows => Hit == true ? _hit : _miss;

    /// <summary>One tick. Gives where the ghoul is and looks, or null while the ghoul does what it always does.</summary>
    internal (Vector3 Position, Vector3 Facing)? Step(Ghoul ghoul, Player? target, ICollection<GameEvent> events)
    {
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
            return (Vector3.Lerp(_from, _to, u) + new Vector3(0f, 4f * _arc * u * (1f - u) * size, 0f), facing);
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

        var after = (version, Hit) switch
        {
            ('A', true) => GhoulLeapTable.AHitAfter,
            ('A', _) => GhoulLeapTable.AMissAfter,
            (_, true) => GhoulLeapTable.BHitAfter,
            _ => GhoulLeapTable.BMissAfter,
        };
        // Nobody hit: while hands and feet step into the crawl again it turns to where the target is by now, so the chase begins without a jerk.
        var turning = Tick - LandsAt - (after.Length - 1 - TurnTicks);
        if (Hit != true && turning > 0)
        {
            var u = turning / (float)TurnTicks;
            var to = Flat(target.Position - ghoul.Position);
            var left = MathF.IEEERemainder(MathF.Atan2(to.X, to.Z) - MathF.Atan2(_ahead.X, _ahead.Z), MathF.Tau);
            facing = Vector3.TransformNormal(_ahead, Matrix4x4.CreateRotationY(left * u * u * (3f - (2f * u))));
        }

        return (_to + (_ahead * after[Tick - LandsAt] * size), facing);
    }

    /// <summary>The pose of the leap on top of what is left of the crawling in <paramref name="shown"/>.</summary>
    public GhoulPosture Posture(GhoulPosture shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        return shown.CarryingOver(GhoulPosture.FromValues(Rows[Tick]), GhoulPosture.FromValues(new float[20]), 1f);
    }

    /// <summary>One line per drawn frame: tick of the leap, the ghoul's state, place, facing and the 20 values as shown. For anschluss.py.</summary>
    public void Log(string file, Ghoul ghoul, GhoulPosture shown)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(shown);
        float[] all = [Tick, (int)ghoul.State, ghoul.Position.X, ghoul.Position.Y, ghoul.Position.Z, ghoul.Facing.X, ghoul.Facing.Z, .. shown.CopyValues()];
        File.AppendAllText(file, string.Join(';', all.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))) + "\n");
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };
}
