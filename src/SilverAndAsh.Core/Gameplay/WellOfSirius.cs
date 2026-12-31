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
/// Heard (issue #815): the coin at every throw, the luck only when it gives, and the water as a loop while the well is
/// ready (<see cref="Audio.SoundLoops"/>).
/// </para>
/// </summary>
public sealed class WellOfSirius : IInteractable
{
    /// <summary>Name shown in the game.</summary>
    public const string Name = "Sirius' Relief";

    /// <summary>Height of the well with its spire, in metres (from the model).</summary>
    public const float Height = 2.3f;

    // Where its gift hovers, from the middle towards the player who threw: over the water, between bowl and rim.
    private const float GiftOut = 0.6f;
    private const float GiftHeight = 1f;

    private readonly Func<bool> _hasGifts;
    private bool _gave;

    internal WellOfSirius(WellPlan plan, Level level, WellBalance balance, Func<bool> hasGifts)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(hasGifts);
        _hasGifts = hasGifts;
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

    /// <summary>True once it gave a piece or took its last throw; then it stays dry.</summary>
    public bool IsSpent => _gave || ThrowsLeft == 0;

    /// <summary>Offered while it is ready (also to a player who cannot pay: the offer says so).</summary>
    public bool CanInteract => !IsSpent;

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
        if (IsSpent)
        {
            return new($"Use {Name}", false);
        }

        if (!_hasGifts())
        {
            return new($"{Name} has nothing left to give", false);
        }

        return player.Silver < Price ? new("Not enough silver", false) : new($"Use {Name} ({Price} silver)", true);
    }

    /// <summary>Counts one throw of a ready well; with <paramref name="gave"/> it was the last one.</summary>
    internal void Throw(bool gave)
    {
        if (IsSpent)
        {
            throw new InvalidOperationException($"{Name} is spent and takes no throw.");
        }

        ThrowsLeft--;
        _gave = gave;
    }

    /// <summary>Leaves it dry without a throw (for the photo scenes).</summary>
    internal void RunDry() => ThrowsLeft = 0;

    /// <summary>Where the piece it gives <paramref name="player"/> hovers.</summary>
    internal Vector3 GiftPlaceFor(Player player)
    {
        var towards = new Vector3(player.Position.X - Position.X, 0f, player.Position.Z - Position.Z);
        var side = towards.LengthSquared() > 0f ? Vector3.Normalize(towards) : -Vector3.UnitZ;
        return Position + (side * GiftOut) + new Vector3(0f, GiftHeight, 0f);
    }
}
