using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>How much a prop has taken (issue #1443).</summary>
public enum PropCondition
{
    /// <summary>Nobody has hit it.</summary>
    Intact,

    /// <summary>Hit, but still standing (only a prop that takes more than one hit, the table).</summary>
    Damaged,

    /// <summary>Gone to pieces: it blocks nothing any more, the rubble stays where it stood.</summary>
    Broken,
}

/// <summary>
/// The fall of a prop whose support broke (a crate of the stack, issue #1443): it leaves <paramref name="From"/> after
/// <paramref name="DelayTicks"/> and lands as <paramref name="To"/> <paramref name="FallTicks"/> later. In between it
/// stands nowhere: it blocks nothing and cannot be hit.
/// </summary>
/// <param name="StartTick">The tick of the world in which its support broke.</param>
public readonly record struct PropFall(Prop From, Prop To, long StartTick, int DelayTicks, int FallTicks)
{
    /// <summary>The tick in which it stands again.</summary>
    public long LandTick => StartTick + DelayTicks + FallTicks;
}

/// <summary>
/// One prop of a world with all that happened to it (issue #1443): part of the game state, the level only knows the
/// props that stand. The presentation draws the props from these.
/// </summary>
public sealed class PropPiece
{
    private readonly List<Vector3> _marks = [];
    private bool _isShattered;

    internal PropPiece(int id, Prop prop, int hitsToBreak, int silver)
    {
        Id = id;
        Prop = prop;
        HitsToBreak = hitsToBreak;
        Silver = silver;
    }

    /// <summary>Its number in this world (the events carry it).</summary>
    public int Id { get; }

    /// <summary>
    /// Where it stands - a broken one: where it broke; a falling one: where it falls from (<see cref="Fall"/> says where
    /// to).
    /// </summary>
    public Prop Prop { get; internal set; }

    /// <summary>How many hits it takes to break it.</summary>
    public int HitsToBreak { get; }

    /// <summary>Hits it has taken.</summary>
    public int Hits => _marks.Count;

    /// <summary>Where the hits landed, in world coordinates, in their order.</summary>
    public IReadOnlyList<Vector3> Marks => _marks;

    public PropCondition Condition =>
        _isShattered || Hits >= HitsToBreak ? PropCondition.Broken : Hits > 0 ? PropCondition.Damaged : PropCondition.Intact;

    /// <summary>The way the last hit went, flat and of length 1 (zero before the first).</summary>
    public Vector3 HitDirection { get; private set; }

    /// <summary>The weapon of the last hit; null before the first, and when a dash or a fall onto a body dealt it (issue #1737).</summary>
    public WeaponKind? HitBy { get; private set; }

    /// <summary>The tick of the last hit (0 before the first): for a broken one the tick it broke.</summary>
    public long HitTick { get; private set; }

    /// <summary>Its fall, while it is in the air; null when it stands (or lies broken).</summary>
    public PropFall? Fall { get; internal set; }

    /// <summary>True while it is part of the level: not broken and not in the air.</summary>
    public bool IsStanding => Condition != PropCondition.Broken && Fall is null;

    /// <summary>The silver inside, planned from the seed when the world was made (0 = none).</summary>
    internal int Silver { get; }

    internal void Mark(Vector3 spot, Vector3 direction, WeaponKind? weapon, long tick)
    {
        _marks.Add(spot);
        var flat = direction with { Y = 0f };
        HitDirection = flat.LengthSquared() > 1e-8f ? Vector3.Normalize(flat) : Vector3.UnitZ;
        HitBy = weapon;
        HitTick = tick;
    }

    /// <summary>It fell onto a body and broke there, however many hits it would have taken (issue #1737).</summary>
    internal void Shatter(Vector3 spot, Vector3 direction, long tick)
    {
        Mark(spot, direction, weapon: null, tick);
        _isShattered = true;
        Fall = null;
    }
}
