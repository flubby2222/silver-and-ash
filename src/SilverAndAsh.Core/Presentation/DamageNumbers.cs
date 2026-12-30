using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What kind of hit a damage number stands for (issue #343); decides its look.</summary>
public enum DamageNumberKind
{
    /// <summary>A hit of a weapon on the body.</summary>
    Normal,

    /// <summary>A critical hit - a head shot (issue #1551), the only one there is.</summary>
    Critical,

    /// <summary>Damage over time (burning), several pulses bundled into one number.</summary>
    Burn,
}

/// <summary>
/// One damage number over an enemy (issue #343): <paramref name="Amount"/> over the enemy <paramref name="EnemyId"/>,
/// standing at <paramref name="Anchor"/> in the world (just above its head, where it was when hit), <paramref name="Age"/>
/// ticks old. <paramref name="Class"/> is null for a training dummy. <paramref name="Lane"/> counts the numbers of one
/// enemy, so that two in a row stand side by side and not on each other; <paramref name="Push"/> is what a wide number
/// stands further out than its lane, so that it does not touch its neighbour, and <paramref name="Placed"/> says that this
/// is settled (<see cref="DamageNumbers.Spread"/>).
/// </summary>
public sealed record DamageNumber(int EnemyId, int Amount, DamageNumberKind Kind, Vector3 Anchor, EnemyClass? Class, int Age, int Lane, int Push = 0, bool Placed = false)
{
    /// <summary>Picture pixels the number stands to the side of its enemy.</summary>
    public int SidePx => DamageNumbers.SideOf(Lane) + Push;

    /// <summary>Picture pixels the number has risen: fast at first (it jumps up), then slower.</summary>
    public int RisePx => DamageNumbers.RiseAt(Age);

    /// <summary>How opaque it is, 0 to 1: solid, then fading in a few hard steps.</summary>
    public float Opacity => DamageNumbers.OpacityAt(Age);

    /// <summary>The enlargement of the pixel font: a fresh number is one size larger for a few ticks (it pops).</summary>
    public int Scale => DamageNumbers.ScaleOf(Kind, Age);
}

/// <summary>
/// The damage numbers of one player's picture (issue #343), read from the events of <c>Core</c>: one number per enemy and
/// tick (the pellets of a blunderbuss add up), damage over time bundled over <see cref="BurnWindowTicks"/>. Presentation
/// only - it reads the world and never changes it. Call <see cref="Tick"/> once for every tick in which the world went on.
/// The numbers are always collected; whether they are drawn is the player's setting
/// (<see cref="GameSettings.DamageNumbers"/>).
/// </summary>
public sealed class DamageNumbers
{
    /// <summary>How long a number stays, in ticks.</summary>
    public const int LifeTicks = 48;

    /// <summary>The ticks at the end of a number's life in which it fades.</summary>
    public const int FadeTicks = 12;

    /// <summary>The ticks a fresh number is drawn one size larger.</summary>
    public const int PopTicks = 5;

    /// <summary>How long the pulses of damage over time are gathered before they show as one number.</summary>
    public const int BurnWindowTicks = 60;

    /// <summary>How far a number rises over its life, in picture pixels.</summary>
    public const int RiseTotalPx = 18;

    /// <summary>At most this many numbers are on screen; beyond that the oldest goes.</summary>
    public const int MaxNumbers = 40;

    /// <summary>No number stands higher than this in the picture, so one over a near or tall enemy stays in view.</summary>
    public const int TopMarginPx = 48;

    // Free picture columns between the digits of two numbers of up to two digits: less than one, and they touch.
    private const int ShortGapPx = 1;

    // With three digits or more they read as one long number unless more is free than between two digits.
    private const int LongGapPx = 4;

    private const int FadeSteps = 4;

    private readonly List<DamageNumber> _numbers = [];
    private readonly Dictionary<int, Spot> _spots = [];
    private readonly Dictionary<int, Bundle> _burns = [];
    private readonly Dictionary<int, int> _lanes = [];

    // Where a target's next number stands, and whether it is still up (a dead one gets no more pulses).
    private readonly record struct Spot(Vector3 Anchor, EnemyClass? Class, bool IsUp);

    private readonly record struct Bundle(int Amount, int TicksLeft);

    /// <summary>The numbers to draw, the oldest first.</summary>
    public IReadOnlyList<DamageNumber> Current => _numbers;

    /// <summary>The colour of a number: silver, gold for a critical hit, the flame's orange for burning - never red.</summary>
    public static HudColor ColourOf(DamageNumberKind kind) => kind switch
    {
        DamageNumberKind.Critical => new(238, 206, 92),
        DamageNumberKind.Burn => new(234, 128, 38),
        _ => new(232, 230, 238),
    };

    /// <summary>
    /// How far the bottom of a fresh number stands above the point of its anchor in the picture: over the health bar of
    /// its enemy if one shows (in the strip the bar keeps free for it), else just over the head.
    /// </summary>
    public static int LiftPx(EnemyClass? enemyClass, float distance, bool barsOn) =>
        enemyClass is { } shown && EnemyLifeBarLayout.ShowsBar(shown, barsOn)
            ? new EnemyLifeBar(0, shown, 1f, default, distance).TopLiftPx + 1
            : EnemyLifeBarLayout.GapAboveHeadPx;

    /// <summary>The numbers in front of the camera at <paramref name="eye"/> and not behind stone, the oldest first.</summary>
    public IReadOnlyList<DamageNumber> Visible(GameWorld world, Vector3 eye, Vector3 forward)
    {
        ArgumentNullException.ThrowIfNull(world);
        return _numbers
            .Where(number => Vector3.Dot(number.Anchor - eye, forward) >= 0.5f && ShowroomLabelSight.Sees(world.Level, eye, number.Anchor))
            .ToList();
    }

    /// <summary>
    /// Gives every number of <paramref name="shown"/> (as <see cref="Visible"/> gives them) its place beside its enemy, the
    /// first time it is drawn: one that would reach into an older number of the same enemy moves further out to its own
    /// side, by the widths of both. <paramref name="anchorX"/> is the picture column of a number's anchor,
    /// <paramref name="width"/> the width of a text at an enlargement in the game's font. The place then stays: a number
    /// only goes with its anchor and upwards, also if two of them come close while the player moves. Only the place in the
    /// picture changes.
    /// </summary>
    public IReadOnlyList<DamageNumber> Spread(IReadOnlyList<DamageNumber> shown, Func<DamageNumber, int> anchorX, Func<string, int, int> width)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(anchorX);
        ArgumentNullException.ThrowIfNull(width);
        var placed = shown.ToList();
        var taken = new List<Box>(placed.Count);

        // The settled ones first: a number that comes into view late gives way to all of them.
        foreach (var index in Enumerable.Range(0, placed.Count).OrderBy(i => !placed[i].Placed))
        {
            var number = placed[index];
            var wide = width(number.Amount.ToString(CultureInfo.InvariantCulture), number.Scale);
            var start = anchorX(number) + number.SidePx - (wide / 2);
            var left = number.Placed ? start : Clear(start, wide, number, taken);
            if (!number.Placed)
            {
                placed[index] = number with { Push = left - start, Placed = true };
                Keep(number, placed[index]);
            }

            taken.Add(new Box(number.EnemyId, number.Amount, left, left + wide));
        }

        return placed;
    }

    // The first column from 'left' outwards (the third lane to the left, the others to the right) that is free.
    private static int Clear(int left, int wide, DamageNumber number, List<Box> taken)
    {
        var outwards = number.Lane % 3 == 2 ? -1 : 1;
        while (true)
        {
            var blocking = taken.FindIndex(other =>
                other.EnemyId == number.EnemyId
                && left < other.Right + GapBetween(number.Amount, other.Amount)
                && other.Left < left + wide + GapBetween(number.Amount, other.Amount));
            if (blocking < 0)
            {
                return left;
            }

            var gap = GapBetween(number.Amount, taken[blocking].Amount);
            left = outwards > 0 ? taken[blocking].Right + gap : taken[blocking].Left - gap - wide;
        }
    }

    private static int GapBetween(int amount, int other) => Math.Max(amount, other) >= 100 ? LongGapPx : ShortGapPx;

    // The columns one placed number covers.
    private readonly record struct Box(int EnemyId, int Amount, int Left, int Right);

    private void Keep(DamageNumber before, DamageNumber after)
    {
        var index = _numbers.FindIndex(number => ReferenceEquals(number, before));
        if (index >= 0)
        {
            _numbers[index] = after;
        }
    }

    /// <summary>Lanes side by side: first in the middle, then right, then left.</summary>
    public static int SideOf(int lane) => (lane % 3) switch { 1 => 24, 2 => -24, _ => 0 };

    /// <summary>The rise in picture pixels at <paramref name="age"/> ticks (ease-out).</summary>
    public static int RiseAt(int age)
    {
        var left = 1f - Math.Clamp(age / (float)LifeTicks, 0f, 1f);
        return (int)MathF.Round(RiseTotalPx * (1f - (left * left)));
    }

    /// <summary>The opacity at <paramref name="age"/> ticks: 1, then <see cref="FadeSteps"/> steps down.</summary>
    public static float OpacityAt(int age)
    {
        var left = LifeTicks - age;
        return left >= FadeTicks ? 1f : MathF.Ceiling(Math.Max(0, left) * FadeSteps / (float)FadeTicks) / FadeSteps;
    }

    /// <summary>The enlargement of the pixel font: the others have the size of the HUD text (2), a critical hit is one size larger;
    /// a fresh number is one size larger still.</summary>
    public static int ScaleOf(DamageNumberKind kind, int age) =>
        (kind == DamageNumberKind.Critical ? 3 : 2) + (age < PopTicks ? 1 : 0);

    /// <summary>
    /// Ages the numbers by one tick and adds those of <paramref name="events"/> - the events of this tick of
    /// <paramref name="world"/>, or what the picture shows of them (<see cref="HeldBlows.Shown"/>). With
    /// <paramref name="blows"/> an enemy that a blow on its way has killed counts as still up: what had been gathered of its
    /// burning shows when that blow arrives (issue #1558).
    /// </summary>
    public void Tick(GameWorld world, IReadOnlyList<GameEvent> events, HeldBlows? blows = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(events);
        Age();
        Look(world, blows);
        AddStrikes(events);
        AddBurns(events);
        FlushBurns();
    }

    private void Age()
    {
        for (var i = _numbers.Count - 1; i >= 0; i--)
        {
            var older = _numbers[i] with { Age = _numbers[i].Age + 1 };
            if (older.Age >= LifeTicks)
            {
                _numbers.RemoveAt(i);
            }
            else
            {
                _numbers[i] = older;
            }
        }
    }

    // Where every target stands now. A dead one keeps the place it was last seen at: the kill's number comes from there.
    private void Look(GameWorld world, HeldBlows? blows)
    {
        foreach (var enemy in world.Enemies)
        {
            if (!enemy.IsDead)
            {
                _spots[enemy.Id] = SpotOf(enemy);
            }
            else
            {
                var last = _spots.TryGetValue(enemy.Id, out var seen) ? seen : SpotOf(enemy);
                _spots[enemy.Id] = last with { IsUp = blows?.KillIsOnItsWay(enemy.Id) == true };
            }
        }

        foreach (var dummy in world.Dummies)
        {
            var anchor = dummy.Position + new Vector3(0f, BodySizes.Dummy.Height + EnemyLifeBarLayout.HeadClearance, 0f);
            _spots[dummy.Id] = new Spot(anchor, null, !dummy.IsDown);
        }
    }

    // The same place as the health bar (issue #1279): above the highest of its shot bodies and above the timers' lift.
    private static Spot SpotOf(IEnemy enemy)
    {
        var body = enemy.Body;
        var head = enemy.ShotBodies.MaxBy(shot => shot.Position.Y + shot.Height);
        var top = head.Position.Y + head.Height - body.Position.Y;
        var height = top + EnemyLifeBarLayout.HeadClearance + EnemyStatusReadout.TimerLiftOf(enemy);
        return new Spot(enemy.ShownPosition + new Vector3(0f, height, 0f), enemy.Class, true);
    }

    // All strikes of one tick on one target are one number; one critical pellet makes it a critical one.
    private void AddStrikes(IReadOnlyList<GameEvent> events)
    {
        var strikes = events.Select(HitOf).OfType<Hit>().Where(hit => !hit.Burn && hit.Amount > 0)
            .GroupBy(hit => hit.TargetId);
        foreach (var target in strikes)
        {
            var kind = target.Any(hit => hit.Critical) ? DamageNumberKind.Critical : DamageNumberKind.Normal;
            Add(target.Key, target.Sum(hit => hit.Amount), kind);
        }
    }

    private void AddBurns(IReadOnlyList<GameEvent> events)
    {
        foreach (var hit in events.Select(HitOf).OfType<Hit>().Where(hit => hit.Burn && hit.Amount > 0))
        {
            var bundle = _burns.TryGetValue(hit.TargetId, out var open) ? open : new Bundle(0, BurnWindowTicks);
            _burns[hit.TargetId] = bundle with { Amount = bundle.Amount + hit.Amount };
        }
    }

    // A bundle shows when its window is over, or at once when its target is gone.
    private void FlushBurns()
    {
        foreach (var (id, bundle) in _burns.ToList())
        {
            var ticksLeft = bundle.TicksLeft - 1;
            if (ticksLeft > 0 && _spots.TryGetValue(id, out var spot) && spot.IsUp)
            {
                _burns[id] = bundle with { TicksLeft = ticksLeft };
                continue;
            }

            _burns.Remove(id);
            Add(id, bundle.Amount, DamageNumberKind.Burn);
        }
    }

    private void Add(int targetId, int amount, DamageNumberKind kind)
    {
        if (!_spots.TryGetValue(targetId, out var spot))
        {
            return;
        }

        // The next lane only while an earlier number of this target is still up.
        var lane = _numbers.Any(number => number.EnemyId == targetId) ? _lanes.GetValueOrDefault(targetId) + 1 : 0;
        _lanes[targetId] = lane;
        _numbers.Add(new DamageNumber(targetId, amount, kind, spot.Anchor, spot.Class, 0, lane));
        if (_numbers.Count > MaxNumbers)
        {
            _numbers.RemoveAt(0);
        }
    }

    private readonly record struct Hit(int TargetId, int Amount, bool Critical, bool Burn);

    /// <summary>The target of a hit event; null for every other event.</summary>
    internal static int? TargetOf(GameEvent gameEvent) => HitOf(gameEvent)?.TargetId;

    // One entry per hit event of a target; a new kind of enemy is one more line.
    private static Hit? HitOf(GameEvent gameEvent) => gameEvent switch
    {
        GhoulHit hit => new(hit.GhoulId, hit.Damage, hit.Critical, hit.Kind == DamageKind.Burn),
        BatHit hit => new(hit.BatId, hit.Damage, false, hit.Kind == DamageKind.Burn),
        CryptWardenHit hit => new(hit.WardenId, hit.Damage, hit.Critical, hit.Kind == DamageKind.Burn),
        CrossbowSkeletonHit hit => new(hit.SkeletonId, hit.Damage, hit.Critical, hit.Kind == DamageKind.Burn),
        GormHit hit => new(hit.GormId, hit.Damage, hit.Critical, hit.Kind == DamageKind.Burn),
        DummyHit hit => new(hit.DummyId, hit.Damage, hit.Critical, false),
        _ => null,
    };
}
