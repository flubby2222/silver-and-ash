using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Probe #1581, round 5, only for films: the leap out of the run into the run. The run before it is the game's own; the leap is a table
/// made by runde5_tabelle.py (one line a tick: x, z, turn from the first tick's facing, then the 20 values); after it the game's own
/// crawl goes on in the phase the table ends in, first straight on, then in a bow to where the target is by now.
/// </summary>
public sealed class GhoulRunLeapProbe(string name, float startsAt, float runsBefore, int straightOnTicks) : IGhoulLeap
{
    public const int TakesOffAt = 42;
    public const int StrikesAt = 66;
    private const float StrikeReach = 1.25f;
    private const int Damage = 38;
    private const float Speed = 5f;
    private const float MostTurn = 4.1f * MathF.PI / 180f;

    private readonly float[][] _rows = Read(name);
    private Vector3 _from;
    private Vector3 _aim;
    private float _yaw;
    private float _turn;
    private bool _inStep;

    public int Tick { get; private set; } = -1;

    public int LandsAt => 70;

    public bool? Hit { get; private set; }

    public bool Active { get; private set; }

    public Vector3 Velocity { get; private set; }

    private int Last => _rows.Length - 1;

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

            Active = true;
            _from = ghoul.Position;
            _yaw = YawOf(ghoul.Facing);
            Tick = 0;      // the line of tick 0 is where it is already: it goes on without a halt
        }

        Tick++;
        if (Tick == TakesOffAt)
        {
            _aim = target.Position;
        }

        if (Tick == StrikesAt)
        {
            Hit = Flat(target.Position - _aim).Length() <= StrikeReach;
            if (Hit != name.Contains("hit", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The table '{name}' does not fit what happened (hit: {Hit}).");
            }

            if (Hit == true)
            {
                target.TakeDamage(Damage, events);
            }

            events.Add(new GhoulStruck(ghoul.Id, Hit == true) { Place = ghoul.Position });
        }

        var before = ghoul.Position;
        var (position, facing) = Tick <= Last ? Leaping() : RunningOn(ghoul, target);
        Velocity = Flat(position - before) * 60f;
        return (position, facing);
    }

    /// <summary>The crawl stands still in the background during the leap and goes on by itself from the phase the leap ends in.</summary>
    public (float Phase, float Crawl)? Gait(float phase)
    {
        if (Tick < 0 && !_inStep)
        {
            // Once, before it runs: so far on in its stride that the leap begins in the phase the table begins with (4/18; it runs 0.8 of a tick past the mark).
            _inStep = true;
            return (((3.2f / 18f) - (runsBefore / GhoulCrawlTable.StrideMetres)) * MathF.Tau, 0f);
        }

        return !Active || Tick > Last ? null : (_rows[Last][23] * MathF.Tau, 1f);
    }

    public GhoulPosture Posture(GhoulPosture shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (Tick <= Last)
        {
            return GhoulPosture.FromValues(_rows[Tick][3..23]);
        }

        // It looks to where it wants to go, before the body follows.
        var values = shown.CopyValues();
        values[17] += _look * 180f / MathF.PI;
        return GhoulPosture.FromValues(values);
    }

    public void Log(string file, Ghoul ghoul, GhoulPosture shown)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(shown);
        float[] all = [Active ? Tick : -1, (int)ghoul.State, ghoul.Position.X, ghoul.Position.Y, ghoul.Position.Z, ghoul.Facing.X, ghoul.Facing.Z, .. shown.CopyValues()];
        File.AppendAllText(file, string.Join(';', all.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + "\n");
    }

    private (Vector3 Position, Vector3 Facing) Leaping()
    {
        var row = _rows[Tick];
        var turn = Matrix4x4.CreateRotationY(_yaw);
        return (_from + Vector3.TransformNormal(new Vector3(row[0], 0f, row[1]), turn), Along(_yaw + row[2]));
    }

    private float _look;

    private (Vector3 Position, Vector3 Facing) RunningOn(Ghoul ghoul, Player target)
    {
        var facing = YawOf(ghoul.Facing);
        var to = Flat(target.Position - ghoul.Position);
        var off = MathF.IEEERemainder(YawOf(to) - facing, MathF.Tau);
        var since = Tick - Last;
        var wanted = since <= straightOnTicks ? 0f : Math.Clamp(off * 0.12f, -MostTurn, MostTurn);
        _turn += Math.Clamp(wanted - _turn, -MostTurn / 10f, MostTurn / 10f);
        var look = since < 6 ? 0f : Math.Clamp(off * 0.6f, -0.5f, 0.5f);
        _look += Math.Clamp(look - _look, -0.045f, 0.045f);
        if (since > straightOnTicks && MathF.Abs(off) < 0.05f && MathF.Abs(_look) < 0.05f)
        {
            Active = false;
        }

        var ahead = Along(facing + _turn);
        return (ghoul.Position + (ahead * Speed / 60f), ahead);
    }

    private static float YawOf(Vector3 v) => MathF.Atan2(v.X, v.Z);

    private static Vector3 Along(float yaw) => new(MathF.Sin(yaw), 0f, MathF.Cos(yaw));

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };

    private static float[][] Read(string name) =>
        [.. File.ReadAllLines(Path.Combine(Environment.GetEnvironmentVariable("LEAP_TABLES") ?? ".", name + ".txt"))
            .Select(line => line.Split(';').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray())];
}
