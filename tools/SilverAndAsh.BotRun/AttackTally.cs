using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>How often one kind of attack was announced and how often it hurt a player.</summary>
internal readonly record struct AttackCount(int Announced, int Hit)
{
    public AttackCount With(AttackCount other) => new(Announced + other.Announced, Hit + other.Hit);
}

/// <summary>
/// "announced / hit" per kind of attack (issue #1404), counted from the events of every tick. Announced is what the
/// enemies showed, also when the enemy was stunned or killed before the blow fell; hit is what took health. So the rest
/// of an announcement is what the player got out of the way of or broke off.
/// </summary>
internal sealed class AttackTally : IEquatable<AttackTally>
{
    // One line per kind of attack: a new one is a new line here. The order is the order of the output.
    private static readonly (string Name, Func<GameEvent, bool> Announces, Func<GameEvent, bool> Hits)[] Kinds =
    [
        ("ghoul", e => e is GhoulWindUp, e => e is GhoulStruck { Hit: true }),
        ("bat dive", e => e is BatScreeched, e => e is BatBit),
        ("bat spit", e => e is BatSpitWindUp, e => e is ProjectileHitPlayer),
        ("warden swing", e => e is CryptWardenWindUp, e => e is CryptWardenStruck { Hit: true }),
        ("warden ring", e => e is CryptWardenRingWindUp, e => e is CryptWardenRingReleased { PlayersHit: > 0 }),
        ("Gorm swing", e => e is GormWindUp { Attack: GormAttack.Swing }, e => e is GormSwung { Hit: true }),
        ("Gorm wave", e => e is GormWindUp { Attack: GormAttack.Hammer } or GormChargeCrashed, e => e is ShockwaveHit),
        ("Gorm charge", e => e is GormChargeStarted, e => e is GormChargeHit),
        ("Gorm hook", e => e is GormWindUp { Attack: GormAttack.Throw }, e => e is HookHit),
        ("Gorm stone", e => e is StoneFalling, e => e is StoneHit),
    ];

    private readonly AttackCount[] _counts = new AttackCount[Kinds.Length];

    /// <summary>The names of the kinds, in the order of the output.</summary>
    public static IEnumerable<string> Names => Kinds.Select(kind => kind.Name);

    /// <summary>The counts of one kind by its name.</summary>
    public AttackCount Of(string name) => _counts[Array.FindIndex(Kinds, kind => kind.Name == name)];

    /// <summary>One tick.</summary>
    public void Add(IReadOnlyList<GameEvent> events)
    {
        foreach (var gameEvent in events)
        {
            for (var i = 0; i < Kinds.Length; i++)
            {
                _counts[i] = _counts[i].With(new AttackCount(
                    Kinds[i].Announces(gameEvent) ? 1 : 0, Kinds[i].Hits(gameEvent) ? 1 : 0));
            }
        }
    }

    /// <summary>Adds the counts of another run.</summary>
    public void Add(AttackTally other)
    {
        for (var i = 0; i < Kinds.Length; i++)
        {
            _counts[i] = _counts[i].With(other._counts[i]);
        }
    }

    /// <summary>"ghoul 12/3, bat dive 4/0" (announced/hit), only the kinds that came up; "none" without any.</summary>
    public string Text()
    {
        var parts = Kinds.Select((kind, i) => (kind.Name, Count: _counts[i]))
            .Where(each => each.Count != default)
            .Select(each => $"{each.Name} {each.Count.Announced}/{each.Count.Hit}")
            .ToList();
        return parts.Count == 0 ? "none" : string.Join(", ", parts);
    }

    public bool Equals(AttackTally? other) => other is not null && _counts.SequenceEqual(other._counts);

    public override bool Equals(object? obj) => Equals(obj as AttackTally);

    public override int GetHashCode() => _counts.Aggregate(0, HashCode.Combine);
}
