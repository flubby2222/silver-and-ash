using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A chest (decision record 0006). There is one kind (issue #1306): every chest looks the same, only a lock shows. F
/// opens it - a locked one only with a key, which is used up. The tier of its contents was decided when the level was
/// made, by its place and lock; the piece jumps out towards the player who opens it - when the lid is open, which takes
/// a moment (<see cref="TotalOpeningTicks"/>, issue #1338); the open chest stays standing, empty. A chest planned with <c>RisesWhenCleared</c> (none of level 0 since issue #1568)
/// is hidden in the floor until the room is cleared, then it rises. It does not block walking (a placeholder for now).
/// </summary>
public sealed class Chest : IInteractable
{
    /// <summary>Seconds a chest takes to rise from the floor.</summary>
    public const float RiseSeconds = 1f;

    /// <summary>Width of the chest, from side to side of its front, in metres.</summary>
    public const float Width = 1f;

    /// <summary>Height of the closed chest, in metres.</summary>
    public const float Height = 0.7f;

    /// <summary>Depth of the chest, from front to back, in metres.</summary>
    public const float Depth = 0.7f;

    /// <summary>Ticks a locked chest unlatches (hasp, lock) after F before its lid moves (issue #1338; the motion is in Presentation/ChestOpening).</summary>
    public const int UnlatchTicks = 42;

    /// <summary>Ticks the lid takes from the first crack to wide open.</summary>
    public const int LidTicks = 24;

    private static readonly int RiseTicks = SimulationClock.SecondsToTicks(RiseSeconds);
    private int _risenTicks;
    private int _openingTicks;
    private bool _hadLock;

    internal Chest(int id, ChestPlan plan, Level level)
    {
        Id = id;
        Plan = plan;
        var floor = level[plan.X, plan.Z].FloorHeight;
        Position = new Vector3((plan.X + 0.5f) * Level.CellSize, floor, (plan.Z + 0.5f) * Level.CellSize);
        _risenTicks = plan.RisesWhenCleared ? 0 : RiseTicks;
        IsLocked = plan.IsLocked;
    }

    /// <summary>Number of the chest in its world (position in <see cref="GameWorld.Chests"/>).</summary>
    public int Id { get; }

    /// <summary>Place, tier of the contents and lock as the level was made.</summary>
    public ChestPlan Plan { get; }

    /// <summary>Bottom centre on the floor of its cell.</summary>
    public Vector3 Position { get; }

    /// <summary>True while it still needs a key.</summary>
    public bool IsLocked { get; private set; }

    /// <summary>True once opened (F pressed); then it stays open and empty. The lid takes <see cref="TotalOpeningTicks"/> ticks to follow.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>True once the lid is wide open - the contents come out then, not before.</summary>
    public bool IsLidOpen => IsOpen && _openingTicks >= TotalOpeningTicks(_hadLock);

    /// <summary>All ticks from F to the open lid: the lid alone, and for a chest that was locked the unlatching before it.</summary>
    public static int TotalOpeningTicks(bool hadLock) => (hadLock ? UnlatchTicks : 0) + LidTicks;

    /// <summary>True if it was locked when it was opened: it unlatches before the lid moves.</summary>
    public bool HadLock => _hadLock;

    /// <summary>Ticks since it was opened (0 while closed); stops when the lid is open.</summary>
    public int OpeningTicks => _openingTicks;

    /// <summary>Where the player stood who opened it (the contents jump out towards them).</summary>
    public Vector3 OpenerPosition { get; private set; }

    /// <summary>True once it has started to rise (or was never hidden).</summary>
    public bool IsRising { get; private set; }

    /// <summary>How far it has risen: 0 = still in the floor, 1 = standing. Chests that do not wait for a cleared room stand from the start.</summary>
    public float RiseFraction => (float)_risenTicks / RiseTicks;

    /// <summary>Offered while it stands (fully risen) and is not open yet.</summary>
    public bool CanInteract => RiseFraction >= 1f && !IsOpen;

    public Vector3 BoxMin => Position - HalfBase;

    public Vector3 BoxMax => Position + HalfBase + new Vector3(0f, Height, 0f);

    // Half its footprint along X and Z: a chest that looks along X has width and depth the other way round.
    private Vector3 HalfBase => Plan.Front is ChestFront.PlusX or ChestFront.MinusX
        ? new(Depth / 2f, 0f, Width / 2f)
        : new(Width / 2f, 0f, Depth / 2f);

    /// <summary>
    /// Its solid body for players: as high as it has risen (nothing while still in the floor), so a chest rising under
    /// someone lifts them instead of pushing them away.
    /// </summary>
    public BoxBody Body => new(BoxMin, Position + HalfBase + new Vector3(0f, Height * RiseFraction, 0f));

    /// <summary>
    /// The same for enemies, as a round body around it - they slide round it like round each other. Their way-finding
    /// (cells) does not know chests; a round body keeps them from getting stuck on its corners.
    /// </summary>
    public CylinderBody RoundBody => new(Position, new Vector2(Width / 2f, Depth / 2f).Length(), Height * RiseFraction);

    /// <summary>"Open chest", or for a locked chest "Unlock (1 key)" / "Locked - needs a key" - never the tier of the contents.</summary>
    public InteractionOffer OfferFor(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!IsLocked)
        {
            return new("Open chest", true);
        }

        return player.Keys > 0 ? new("Unlock (1 key)", true) : new("Locked - needs a key", false);
    }

    /// <summary>Starts rising from the floor (only a hidden chest; once).</summary>
    internal bool StartRising()
    {
        if (IsRising || !Plan.RisesWhenCleared)
        {
            return false;
        }

        IsRising = true;
        return true;
    }

    /// <summary>One tick of rising and opening. True in the very tick the lid reaches its open end.</summary>
    internal bool Tick()
    {
        if (IsRising && _risenTicks < RiseTicks)
        {
            _risenTicks++;
        }

        if (!IsOpen || IsLidOpen)
        {
            return false;
        }

        _openingTicks++;
        return IsLidOpen;
    }

    internal void Unlock()
    {
        _hadLock |= IsLocked;
        IsLocked = false;
    }

    /// <summary>Starts the opening: the player at <paramref name="openerPosition"/> pressed F.</summary>
    internal void Open(Vector3 openerPosition)
    {
        IsOpen = true;
        OpenerPosition = openerPosition;
    }

    /// <summary>Open at once, the lid at its end and nothing coming out (a photo set).</summary>
    internal void OpenAtOnce()
    {
        IsOpen = true;
        _openingTicks = TotalOpeningTicks(_hadLock);
    }
}
