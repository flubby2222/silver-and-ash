using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The teleporters of this world (issues #436 and #480): unlocking one by standing on it, the travel choice and the
/// travel itself - from a teleporter, or from the map (issue #980). Moved out of GameWorld.cs (issue #1164).
/// </summary>
public sealed partial class GameWorld
{
    // Issue #436: a living player whose feet come within the radius of a locked teleporter unlocks it - for everyone.
    private void UnlockTeleporters(Player player)
    {
        if (player.IsDead)
        {
            return;
        }

        foreach (var teleporter in _teleporters.Where(teleporter => !teleporter.IsUnlocked && StandsOn(player, teleporter)))
        {
            teleporter.Unlock();
            _events.Add(new TeleporterUnlocked(teleporter.Id, player.Id, teleporter.Position) { Place = teleporter.Position });
        }
    }

    /// <summary>
    /// The unlocked teleporter <paramref name="player"/> stands on and could travel from right now - or null: when they
    /// are dead, stand on none (or only on a locked one), or are in a sealed room (there it rests until the fight ends).
    /// </summary>
    public Teleporter? TeleporterUnder(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsDead || IsInSealedRoom(player))
        {
            return null;
        }

        return _teleporters.FirstOrDefault(teleporter => teleporter.IsUnlocked && StandsOn(player, teleporter));
    }

    /// <summary>
    /// The destinations <paramref name="player"/> can see in the travel choice (issue #480): every unlocked teleporter in
    /// number order, each marked as the one they stand on, ready, or in a sealed room. Locked ones are left out. Empty
    /// when they could not travel at all (see <see cref="TeleporterUnder"/>).
    /// </summary>
    public IReadOnlyList<TravelChoice> TravelChoices(Player player)
    {
        if (TeleporterUnder(player) is not { } from)
        {
            return [];
        }

        return _teleporters
            .Where(teleporter => teleporter.IsUnlocked)
            .Select(teleporter => new TravelChoice(teleporter, TravelStateOf(teleporter, from)))
            .ToList();
    }

    /// <summary>
    /// The destinations on <paramref name="player"/>'s map (issue #980): every unlocked teleporter in number order, the
    /// one they stand on marked as such, one in a sealed room as sealed. Locked ones are left out. Listed whether or not
    /// they may travel now - that says <see cref="MapTravelBlockOf"/>.
    /// </summary>
    public IReadOnlyList<TravelChoice> MapTravelChoices(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return _teleporters
            .Where(teleporter => teleporter.IsUnlocked)
            .Select(teleporter => new TravelChoice(teleporter, MapTravelStateOf(teleporter, player)))
            .ToList();
    }

    /// <summary>
    /// Why <paramref name="player"/> cannot travel from the map right now (issue #980), or
    /// <see cref="MapTravelBlock.None"/>. From the map a player travels from anywhere - but not while dead, not out of a
    /// sealed room and not while a living enemy is after them.
    /// </summary>
    public MapTravelBlock MapTravelBlockOf(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return player.IsDead ? MapTravelBlock.Dead
            : !MapTravelChoices(player).Any(choice => choice.CanTravel) ? MapTravelBlock.NoDestination
            : IsInSealedRoom(player) ? MapTravelBlock.SealedRoom
            : IsHunted(player) ? MapTravelBlock.Hunted
            : MapTravelBlock.None;
    }

    // Issue #980: an enemy that is after them - wherever it is, its room is fighting this player. A sleeping one has not
    // started (Gorm knows where the players are only once his fight has begun).
    private bool IsHunted(Player player) =>
        Enemies.Any(enemy => !enemy.IsDead && !_asleep.Contains(enemy.Id) && enemy.HasNoticed(player));

    private TravelState MapTravelStateOf(Teleporter teleporter, Player player) =>
        StandsOn(player, teleporter) ? TravelState.Here
        : IsInSealedRoom(teleporter) ? TravelState.Sealed
        : TravelState.Ready;

    /// <summary>
    /// What <paramref name="teleporter"/> shows (issue #1575): in use while any player stands on it and could travel from
    /// it (<see cref="TeleporterUnder"/>), else active once unlocked, else dormant. In a sealed room it stays active.
    /// </summary>
    public TeleporterState StateOf(Teleporter teleporter)
    {
        ArgumentNullException.ThrowIfNull(teleporter);
        if (!teleporter.IsUnlocked)
        {
            return TeleporterState.Dormant;
        }

        return Players.Any(player => ReferenceEquals(TeleporterUnder(player), teleporter)) ? TeleporterState.InUse : TeleporterState.Active;
    }

    private TravelState TravelStateOf(Teleporter teleporter, Teleporter from) =>
        ReferenceEquals(teleporter, from) ? TravelState.Here
        : IsInSealedRoom(teleporter) ? TravelState.Sealed
        : TravelState.Ready;

    private bool StandsOn(Player player, Teleporter teleporter) =>
        teleporter.Reaches(player.Position, Balance.Teleporters.Radius, Balance.Teleporters.Height);

    private bool IsInSealedRoom(Player player) => SealedRoomOf(player) is not null;

    // Issue #480, trap 3: in co-op another player's fight may have sealed the room a teleporter stands in.
    private bool IsInSealedRoom(Teleporter teleporter) =>
        _roomOfCell.TryGetValue((teleporter.Plan.X, teleporter.Plan.Z), out var room) && room.IsSealed;

    // Issue #480, trap 2: a strike or shot of this tick happens where the player stood; travelling in the same tick
    // would hit from the old place but knock back from the new one. The attack wins, the travel is refused.
    private static bool AttacksThisTick(Player player) =>
        player.Events.Any(e => e is MeleeSwung or ShotFired);

    // Issue #436, input TeleportTo: from the unlocked teleporter the player stands on to another unlocked one. Anything
    // else - no choice, an unknown number, a locked or the same teleporter, not standing on one, a sealed room here or
    // there, an attack in the same tick - does nothing.
    private void Teleport(Player player, int? target)
    {
        if (target is not { } id || id < 0 || id >= _teleporters.Count || TeleporterUnder(player) is not { } from)
        {
            return;
        }

        var to = _teleporters[id];
        if (!to.IsUnlocked || TravelStateOf(to, from) != TravelState.Ready || AttacksThisTick(player))
        {
            return;
        }

        Carry(player, from.Id, from.Position, to);
    }

    // Issue #980, input TravelFromMapTo: from anywhere to an unlocked teleporter, under the rules of MapTravelBlockOf.
    // The map closes with the journey. Like at a teleporter, an attack in the same tick wins.
    private void TravelFromMap(Player player, int? target)
    {
        if (target is not { } id || MapTravelBlockOf(player) != MapTravelBlock.None || AttacksThisTick(player)
            || MapTravelChoices(player).FirstOrDefault(choice => choice.Teleporter.Id == id) is not { CanTravel: true } choice)
        {
            return;
        }

        var left = _teleporters.FirstOrDefault(teleporter => teleporter.IsUnlocked && StandsOn(player, teleporter));
        Carry(player, left?.Id, left?.Position ?? player.Position, choice.Teleporter);
        player.CloseMenu();
    }

    // The journey itself, the same from a teleporter and from the map: its events and with them its sounds.
    private void Carry(Player player, int? fromId, Vector3 from, Teleporter to)
    {
        player.TeleportTo(to.Position);
        _events.Add(new PlayerTeleported(player.Id, fromId, to.Id, from, to.Position) { Place = from });
        _events.Add(new PlayerArrived(player.Id, to.Id) { Place = to.Position });
    }
}
