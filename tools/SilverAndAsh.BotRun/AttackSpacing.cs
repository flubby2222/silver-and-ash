using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>
/// How far apart the attacks on a player land (issue #1403), and how long an enemy waits for its own: measured from the
/// events and the places of one fight, not from the rule that keeps them apart. An attack lands in the tick in which it
/// hits a player who stood still since it left the enemy; one that was dodged counts as well, one that was broken off
/// before does not. Gorm fights alone and is left out. Public for <c>tools/attack-spacing.cs</c>.
/// </summary>
public sealed class AttackSpacing : IEquatable<AttackSpacing>
{
    private static readonly float SecondsPerTick = 1f / SimulationClock.TicksPerSecond;

    private readonly BatBalance _bat;
    private readonly BloodBoltBalance _bolt;
    private readonly CrossbowSkeletonBalance _skeleton;
    private readonly float _ghoulReach;
    private readonly int _batPause;
    private readonly int _skeletonPause;

    private readonly List<long> _landings = [];
    private readonly List<long> _hurts = [];
    private readonly List<int> _ghoulWaits = [];
    private readonly List<int> _batWaits = [];
    private readonly List<int> _skeletonWaits = [];
    private readonly Dictionary<int, int> _waiting = [];
    private readonly Dictionary<int, Vector3> _diveGoals = [];
    private readonly Dictionary<int, long> _dives = [];
    private readonly Dictionary<int, long> _shots = [];

    public AttackSpacing(Balance balance)
    {
        _bat = balance.Bat;
        _bolt = balance.BloodBolt;
        _skeleton = balance.CrossbowSkeleton;
        _skeletonPause = SimulationClock.SecondsToTicks(_skeleton.RecoverTime) + SimulationClock.SecondsToTicks(_skeleton.PauseTime);
        _ghoulReach = balance.Ghoul.AttackReach;
        // A spit is due when the pause since the last one is over but for the glow.
        _batPause = SimulationClock.SecondsToTicks(_bat.SpitInterval) - SimulationClock.SecondsToTicks(_bat.SpitWindUpTime);
    }

    /// <summary>The ticks between one attack that landed (hit or dodged) and the next.</summary>
    public IReadOnlyList<long> BetweenLandings => Gaps(_landings);

    /// <summary>The ticks between one loss of health and the next.</summary>
    public IReadOnlyList<long> BetweenHurts => Gaps(_hurts);

    /// <summary>For every blow of a ghoul the ticks it stood ready and in reach before it; the last wait of one that never struck counts too.</summary>
    public IReadOnlyList<int> GhoulWaits => [.. _ghoulWaits, .. _waiting.Where(each => each.Key > 0).Select(each => each.Value)];

    /// <summary>For every spit of a bat the ticks it circled on although it was due (or did not see the player).</summary>
    public IReadOnlyList<int> BatWaits => _batWaits;

    /// <summary>For every announcement of a crossbow skeleton that follows a shot the ticks past its pause; what it walked or could not see in between counts too. None after it ran away.</summary>
    public IReadOnlyList<int> SkeletonWaits => _skeletonWaits;

    /// <summary>The tick <paramref name="world"/> has just played.</summary>
    public void Add(GameWorld world)
    {
        var player = world.Player;
        foreach (var gameEvent in world.Events)
        {
            switch (gameEvent)
            {
                case PlayerHit:
                    _hurts.Add(world.Ticks);
                    break;
                case GhoulStruck or CryptWardenStruck or CryptWardenRingReleased or BatBit:
                    _landings.Add(world.Ticks);
                    break;
                case BatDiveMissed missed when _dives.TryGetValue(missed.BatId, out var landsAt):
                    _landings.Add(landsAt);
                    break;
                case BatSpat spat:
                    // It flies on in the tick it is spat.
                    var aim = player.EyePosition - new Vector3(0f, _bat.SpitAimBelowEyes, 0f);
                    _landings.Add(world.Ticks - 1 + TicksToTouch(spat.Origin, aim, _bolt.Speed, _bolt.Radius, float.PositiveInfinity));
                    _waiting.Remove(-spat.BatId); // its pause begins now
                    break;
                case CrossbowSkeletonShot shot:
                    // Straight at him; it also flies on in the tick it is shot.
                    var way = Flat(shot.Origin, player.Position) / MathF.Max(0.01f, Flat(shot.Direction, Vector3.Zero));
                    _landings.Add(world.Ticks - 1 + TicksToTouch(shot.Origin, shot.Origin + (shot.Direction * way), _skeleton.BoltSpeed, _skeleton.BoltRadius, float.PositiveInfinity));
                    _shots[shot.SkeletonId] = world.Ticks;
                    break;
                case CrossbowSkeletonWindUp spans when _shots.Remove(spans.SkeletonId, out var shotAt):
                    _skeletonWaits.Add((int)(world.Ticks - shotAt) - _skeletonPause);
                    break;
                case BatScreeched screeched:
                    _diveGoals[screeched.BatId] = player.Position + new Vector3(0f, player.Body.Height / 2f, 0f);
                    break;
                case GhoulWindUp windUp:
                    _ghoulWaits.Add(TakeWait(windUp.GhoulId));
                    break;
                case BatSpitWindUp spit:
                    _batWaits.Add(Math.Max(0, TakeWait(-spit.BatId) - _batPause));
                    break;
            }
        }

        foreach (var ghoul in world.Ghouls)
        {
            if (!ghoul.IsDead && ghoul.State == GhoulState.Chasing && Flat(ghoul.Position, player.Position) <= _ghoulReach)
            {
                _waiting[ghoul.Id] = _waiting.GetValueOrDefault(ghoul.Id) + 1;
            }
        }

        foreach (var skeleton in world.CrossbowSkeletons.Where(each => each.State is CrossbowSkeletonState.Evading or CrossbowSkeletonState.Cornered))
        {
            _shots.Remove(skeleton.Id);
        }

        foreach (var bat in world.Bats.Where(bat => !bat.IsDead))
        {
            if (bat.State == BatState.Circling)
            {
                _waiting[-bat.Id] = _waiting.GetValueOrDefault(-bat.Id) + 1;
            }

            // Its first step comes in the next tick.
            if (bat.State != BatState.Diving)
            {
                _dives.Remove(bat.Id);
            }
            else if (!_dives.ContainsKey(bat.Id) && _diveGoals.TryGetValue(bat.Id, out var goal))
            {
                _dives[bat.Id] = world.Ticks + TicksToTouch(bat.Body.Position + new Vector3(0f, bat.Body.Height / 2f, 0f), goal, _bat.DiveSpeed, bat.Body.Radius, (player.Body.Height + bat.Body.Height) / 2f);
            }
        }
    }

    /// <summary>"least / mean / share under 0.45 s", in seconds, for the gaps of several fights together; "-" without any.</summary>
    public static string Text(IEnumerable<long> gaps, int limit)
    {
        var all = gaps.ToList();
        return all.Count == 0
            ? "-"
            : string.Create(CultureInfo.InvariantCulture,
                $"{all.Min() * SecondsPerTick:0.00} / {all.Average() * SecondsPerTick:0.00} / {100.0 * all.Count(gap => gap < limit) / all.Count:0}% of {all.Count}");
    }

    /// <summary>"mean / longest", in seconds.</summary>
    public static string Text(IEnumerable<int> waits)
    {
        var all = waits.ToList();
        return all.Count == 0
            ? "-"
            : string.Create(CultureInfo.InvariantCulture, $"{all.Average() * SecondsPerTick:0.00} / {all.Max() * SecondsPerTick:0.00} of {all.Count}");
    }

    public bool Equals(AttackSpacing? other) =>
        other is not null && _landings.SequenceEqual(other._landings) && _hurts.SequenceEqual(other._hurts)
        && GhoulWaits.SequenceEqual(other.GhoulWaits) && _batWaits.SequenceEqual(other._batWaits)
        && _skeletonWaits.SequenceEqual(other._skeletonWaits);

    public override bool Equals(object? obj) => Equals(obj as AttackSpacing);

    public override int GetHashCode() => HashCode.Combine(_landings.Count, _hurts.Count, _ghoulWaits.Count, _batWaits.Count);

    private int TakeWait(int key) => _waiting.Remove(key, out var ticks) ? ticks : 0;

    private static List<long> Gaps(List<long> ticks)
    {
        var sorted = ticks.Order().ToList();
        return [.. sorted.Zip(sorted.Skip(1), (one, next) => next - one)];
    }

    // Step by step towards the goal until a body of this radius touches the player's cylinder round the goal's axis.
    private static int TicksToTouch(Vector3 from, Vector3 goal, float speed, float radius, float height)
    {
        const float PlayerRadius = 0.35f;
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(from, goal) / (speed * SecondsPerTick)));
        var step = Vector3.Normalize(goal - from) * speed * SecondsPerTick;
        for (var tick = 1; tick < steps; tick++)
        {
            var at = from + (step * tick);
            if (Flat(at, goal) <= radius + PlayerRadius && at.Y - goal.Y <= height)
            {
                return tick;
            }
        }

        return steps;
    }

    private static float Flat(Vector3 a, Vector3 b) => ((a - b) with { Y = 0f }).Length();
}
