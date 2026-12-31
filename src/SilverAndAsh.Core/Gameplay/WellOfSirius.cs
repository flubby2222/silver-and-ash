using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Sirius' Relief (issue #438, named so since #716; the code still says well): an eight-sided stone basin with
/// one bowl on a pillar and a spire, in the middle of its cell. Nobody walks through it - players,
/// ghouls and Gorm bump into a circle of <see cref="WellBalance.CollisionRadius"/>, and ghouls and Gorm plan their way
/// round its cell as round a standing chest (they still see past it; bats fly over it). It is
/// ready until it gave a piece or took its last throw, then it is spent and stays dry.
/// <para>
/// A player uses it with F to throw <see cref="WellBalance.Price"/> silver of their own in. With
/// <see cref="WellBalance.HitChance"/> a piece of equipment comes up (<see cref="WellOfSiriusGave"/>), on top of the
/// level's loot and takeable by any player. All players share the <see cref="ThrowsLeft"/> throws of the well.
/// </para>
/// <para>
/// A throw is decided in its own tick (<see cref="LastThrow"/>) and then plays out (<see cref="WellThrowTiming"/>): while a
/// miss plays the well takes no throw, a piece can be taken once it rests at the rim, and the well is dry only when its
/// basin has run empty (<see cref="IsDry"/>). This runs on the ticks of the world, so it goes on whatever the players do.
/// </para>
/// <para>
/// Heard (issue #815): the coin when it lands, the luck when the light rises, and the water as a loop while it runs
/// (<see cref="Audio.SoundLoops"/>).
/// </para>
/// </summary>
public sealed class WellOfSirius : IInteractable
{
    /// <summary>Name shown in the game.</summary>
    public const string Name = "Sirius' Relief";

    /// <summary>Height of the well with its spire, in metres (from the model).</summary>
    public const float Height = 2.3f;

    private readonly Func<bool> _hasGifts;
    private readonly Func<long> _now;
    private bool _gave;

    internal WellOfSirius(WellPlan plan, Level level, WellBalance balance, Func<bool> hasGifts, Func<long> now)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(hasGifts);
        ArgumentNullException.ThrowIfNull(now);
        _hasGifts = hasGifts;
        _now = now;
        Plan = plan;
        Price = balance.Price;
        ThrowsLeft = balance.MaxThrows;
        Radius = balance.CollisionRadius;
        Position = level.CellCenter(plan.X, plan.Z);
    }

    /// <summary>Place as the level was made.</summary>
    public WellPlan Plan { get; }

    /// <summary>Bottom centre on the floor of its cell.</summary>
    public Vector3 Position { get; }

    /// <summary>Radius of its solid circle, in metres.</summary>
    public float Radius { get; }

    /// <summary>Silver one throw costs.</summary>
    public int Price { get; }

    /// <summary>Throws the well still takes if none of them gives a piece.</summary>
    public int ThrowsLeft { get; private set; }

    /// <summary>The last throw into it; null before the first one.</summary>
    public WellThrow? LastThrow { get; private set; }

    /// <summary>Ticks since <see cref="LastThrow"/>; 0 before the first one.</summary>
    public long SinceThrow => LastThrow is { } last ? _now() - last.Tick : 0;

    /// <summary>True once it gave a piece or took its last throw; then it takes no throw any more.</summary>
    public bool IsSpent => _gave || ThrowsLeft == 0;

    /// <summary>True while a miss plays out (<see cref="WellThrowTiming.MissDone"/>): the next throw has to wait.</summary>
    public bool IsBusy => LastThrow is { Hit: false } && SinceThrow < WellThrowTiming.MissDone;

    /// <summary>True once it is used up and its basin has run empty: from then on it shows and counts as dry.</summary>
    public bool IsDry => IsSpent && (LastThrow is not { } last || SinceThrow >= WellThrowTiming.DryTick(last.Hit, last.Tier));

    /// <summary>True while its water runs: until the spouts break off after the throw that used it up.</summary>
    public bool WaterRuns => !IsSpent || (LastThrow is { } last && SinceThrow < WellThrowTiming.BreakTick(last.Hit));

    /// <summary>Offered while it takes a throw (also to a player who cannot pay: the offer says so).</summary>
    public bool CanInteract => !IsSpent && !IsBusy;

    public Vector3 BoxMin => Position - new Vector3(Radius, 0f, Radius);

    public Vector3 BoxMax => Position + new Vector3(Radius, Height, Radius);

    /// <summary>Its solid body: a standing cylinder, as high as the well.</summary>
    public CylinderBody Body => new(Position, Radius, Height);

    /// <summary>
    /// "Use Sirius' Relief (25 silver)" while it is ready and <paramref name="player"/> can pay; otherwise why a throw is
    /// not possible. With nothing left in the loot pool it takes no silver.
    /// </summary>
    public InteractionOffer OfferFor(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!CanInteract)
        {
            return new($"Use {Name}", false);
        }

        if (!_hasGifts())
        {
            return new($"{Name} has nothing left to give", false);
        }

        return player.Silver < Price ? new("Not enough silver", false) : new($"Use {Name} ({Price} silver)", true);
    }

    /// <summary>
    /// Counts one throw of <paramref name="thrower"/> and remembers it as <see cref="LastThrow"/>; with a
    /// <paramref name="gift"/> it was the last one.
    /// </summary>
    internal void Throw(Player thrower, Equipment? gift)
    {
        if (!CanInteract)
        {
            throw new InvalidOperationException($"{Name} takes no throw now.");
        }

        ThrowsLeft--;
        _gave = gift is not null;
        var towards = thrower.Position - Position;
        var angle = WellThrowTiming.EmergeAngle(MathF.Atan2(towards.Z, towards.X));
        LastThrow = new(_now(), gift is not null, gift?.Tier ?? ItemTier.Common, angle, thrower.EyePosition, thrower.View.Forward);
    }

    /// <summary>The piece of <see cref="LastThrow"/> is the equipment drop <paramref name="dropId"/>.</summary>
    internal void Holds(int dropId) => LastThrow = LastThrow! with { DropId = dropId };

    /// <summary>Leaves it dry without a throw (for the photo scenes).</summary>
    internal void RunDry() => ThrowsLeft = 0;
}
