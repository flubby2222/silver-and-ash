using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Discovery;

/// <summary>A piece a chest has just shown for the first time over all runs (issue #1312): where and which.</summary>
public readonly record struct PieceUnlock(int ChestId, Equipment Piece, System.Numerics.Vector3 Position);

/// <summary>
/// Keeps the list of discovered pieces up to date while a run goes on (issue #1312), from the outside: the game calls
/// <see cref="Observe"/> once after every tick and reads what the world shows. <c>GameWorld</c> knows nothing of it (decision
/// record 0003), so an empty and a full list give the same run, tick for tick.
/// <list type="bullet">
/// <item>A chest's piece counts as discovered when its filter bursts (<see cref="ChestRevealTiming.BurstTick"/>); that is the only
/// way to get an <see cref="PieceUnlock"/> - and so the black piece, the splinters and the sound.</item>
/// <item>A piece a player carries by another route (a starting weapon, the boss's find, a pick-up from the floor) counts as discovered
/// at once, without an effect.</item>
/// </list>
/// </summary>
public sealed class PieceDiscovery
{
    private readonly DiscoveredPieces _pieces;
    private readonly string? _path;
    private readonly List<PieceUnlock> _unlocks = [];

    private PieceDiscovery(DiscoveredPieces pieces, string? path)
    {
        _pieces = pieces;
        _path = path;
    }

    /// <summary>The list this one works on.</summary>
    public DiscoveredPieces Pieces => _pieces;

    /// <summary>True if the last write to the file failed (the run went on; the finds just are not kept this time).</summary>
    public bool SaveFailed { get; private set; }

    /// <summary>The unlocks of the last <see cref="Observe"/> call, oldest first; empty if it found none.</summary>
    public IReadOnlyList<PieceUnlock> Unlocks => _unlocks;

    /// <summary>One that reads the file at <paramref name="path"/> now and writes every new find back to it.</summary>
    public static PieceDiscovery FromFile(string path) => new(DiscoveredPiecesFile.Load(path), path);

    /// <summary>One that starts empty and never touches a file (photos of the first find, tests).</summary>
    public static PieceDiscovery InMemory() => new(new DiscoveredPieces(), null);

    /// <summary>One that starts with every piece found and never touches a file (photo mode and bots: nothing is new).</summary>
    public static PieceDiscovery AllFound() => new(DiscoveredPieces.All(), null);

    /// <summary>True if <paramref name="piece"/> has been found: the picture shows a piece that is not black.</summary>
    public bool IsDiscovered(Equipment piece) => _pieces.Contains(piece);

    /// <summary>Looks at <paramref name="world"/> after a tick: notes what the players carry and which chest pieces burst out of their filter.</summary>
    public void Observe(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _unlocks.Clear();
        var changed = false;
        foreach (var drop in world.EquipmentDrops)
        {
            changed |= NoteBurst(drop);
        }

        foreach (var player in world.Players)
        {
            changed |= NoteCarried(player);
        }

        if (changed && _path is not null)
        {
            SaveFailed = !DiscoveredPiecesFile.Save(_pieces, _path);
        }
    }

    // A piece of a chest that has reached the burst of its tier (and is still in the reveal).
    private bool NoteBurst(EquipmentDrop drop)
    {
        if (!drop.IsRevealing || drop.ChestId < 0 || drop.RevealElapsed < ChestRevealTiming.BurstTick(drop.Piece.Tier))
        {
            return false;
        }

        if (!_pieces.Add(drop.Piece))
        {
            return false;
        }

        _unlocks.Add(new PieceUnlock(drop.ChestId, drop.Piece, drop.Position));
        return true;
    }

    private bool NoteCarried(Player player)
    {
        var changed = false;
        foreach (var piece in Carried(player))
        {
            changed |= _pieces.Add(piece);
        }

        return changed;
    }

    private static IEnumerable<Equipment> Carried(Player player)
    {
        yield return Equipment.Of(player.Melee);
        foreach (var slot in player.RangedSlots)
        {
            if (slot is not null)
            {
                yield return Equipment.Of(slot.Kind);
            }
        }

        foreach (var kind in player.Bag)
        {
            if (kind is { } weapon)
            {
                yield return Equipment.Of(weapon);
            }
        }

        foreach (var item in player.Items)
        {
            yield return Equipment.Of(item);
        }
    }
}
