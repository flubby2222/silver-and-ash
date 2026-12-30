using System.Numerics;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The phases of <see cref="Tick"/>, in the order Tick calls them, and the report of a lost run at the end of the tick.
/// Tick itself stays in GameWorld.cs as the table of contents. Moved out of GameWorld.cs unchanged (issue #1164).
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// The music clock goes on by this tick (issue #1207): it reads the tick's events and Gorm's health, plans tension,
    /// drop and outro on the beat - and on the tick of the drop Gorm begins his phase 2. It also learns whether a fight
    /// goes on (issue #1208), for the combat music. After ClearRooms, so the start and end of the boss fight of this tick
    /// count; before CountTheRun, so the statistics see the roar.
    /// </summary>
    private void PaceTheMusic()
    {
        bool boss = false, antechamber = false;
        foreach (var player in Players)
        {
            var (inBoss, inAntechamber) = RoomKindsAt(player.Position);
            boss |= inBoss;
            antechamber |= inAntechamber;
        }

        Music.Step(Ticks, _gorm, _events, boss, antechamber, !IsShowroom && SomeEnemyIsAfterAPlayer(Players, Enemies, CanComeFor));
    }

    /// <summary>
    /// What a fight is for the music (issue #1208): any living player with any living enemy that has noticed them (online
    /// co-op, decision record 0003: one is enough) and that <paramref name="canComeFor"/> lets through to them.
    /// </summary>
    internal static bool SomeEnemyIsAfterAPlayer(
        IReadOnlyList<Player> players, IEnumerable<IEnemy> enemies, Func<IEnemy, Player, bool> canComeFor) =>
        players.Any(player => !player.IsDead
            && enemies.Any(enemy => !enemy.IsDead && enemy.HasNoticed(player) && canComeFor(enemy, player)));

    // A sleeping enemy has not started (Gorm "knows" the players only once his fight has begun), and the grates of a
    // sealed room keep the two apart unless both are inside it: whoever waits behind them is no fight.
    internal bool CanComeFor(IEnemy enemy, Player player) =>
        !_asleep.Contains(enemy.Id) && ReferenceEquals(SealedRoomOf(player), SealedRoomAt(enemy.Body.Position));

    /// <summary>
    /// Whether a position lies in a boss room or an antechamber, or in the doorway of one (issues #1219 and #1254): the
    /// music follows the rooms, and the cells of a door belong to no room - without the doorway the level music would
    /// be planned for the few ticks it takes to walk through.
    /// </summary>
    private (bool Boss, bool Antechamber) RoomKindsAt(Vector3 position)
    {
        if (RoomAt(position) is { } room)
        {
            return (room.Kind == RoomKind.Boss, room.Kind == RoomKind.Antechamber);
        }

        var cell = Level.ToGrid(position.X, position.Z);
        bool boss = false, antechamber = false;
        foreach (var door in _doors)
        {
            if (!door.Cells.Contains(cell))
            {
                continue;
            }

            foreach (var index in (int[])[door.RoomA, door.RoomB])
            {
                if (index >= 0 && index < _rooms.Count)
                {
                    boss |= _rooms[index].Kind == RoomKind.Boss;
                    antechamber |= _rooms[index].Kind == RoomKind.Antechamber;
                }
            }
        }

        return (boss, antechamber);
    }

    /// <summary>
    /// A level up waits for its bonus - but the world goes on (decision record 0008): the choice comes in as input
    /// whenever a player makes it (online co-op rule 2 - everything that changes the game is tick input). Several level
    /// ups wait in line and are chosen one after the other.
    /// </summary>
    private void ChooseBoon(PlayerInput input)
    {
        if (input.ChooseBoon is { } boon && Players.FirstOrDefault(player => player.PendingBoons > 0) is { } choosing)
        {
            choosing.Choose(boon, _events);
        }
    }

    /// <summary>
    /// The tick of <paramref name="player"/> itself: moving, its weapons and menus. A sealed room keeps them in.
    /// </summary>
    private void MovePlayer(Player player, PlayerInput input)
    {
        var sealedIn = SealedRoomOf(player);
        player.SetLevelIsEmpty(NoEnemyAlive());
        player.Combo.HoldTime(_gorm is { Deflects: true });   // no hit can count in these ticks (issue #1618)

        // What a dash broke happened within the tick (issue #1737): it is told after the dash, as after a blow.
        var told = _events.Count;
        player.Tick(input);
        _events.InsertRange(told, player.Events);
        KeepInSealedRoom(player, sealedIn);
    }

    /// <summary>
    /// True when no enemy is there (issue #978, "no enemy spawned"): every one is dead or still hidden, sunk in the floor
    /// or ceiling of a room nobody has sealed yet. One that comes out ends it, and so does Gorm once his fight has begun
    /// (issue #1372, see <see cref="IsWaitingForTheFight"/>). A
    /// world that never had an enemy (hand-made test halls) does not count: there nobody was cleared. Read from the
    /// world's own enemies each tick, never kept in a static.
    /// </summary>
    private bool NoEnemyAlive() =>
        Enemies.Any() && Enemies.All(enemy => enemy.IsDead || enemy.IsHidden || IsWaitingForTheFight(enemy));

    /// <summary>
    /// Gorm is never hidden, but he sleeps (<see cref="IsAsleep"/>) until a player enters his arena with the whole body or
    /// hits him - the moment his fight begins. Until then he does not count as an enemy for the walking pace (issue #1372).
    /// The same trigger that wakes him, no new one; a world rule read from the world's own state, so it holds for any
    /// player (online co-op, decision record 0003).
    /// </summary>
    private bool IsWaitingForTheFight(IEnemy enemy) => ReferenceEquals(enemy, _gorm) && _asleep.Contains(enemy.Id);

    /// <summary>What <paramref name="player"/> does to the world around them: interact, travel, enter rooms, unlock teleporters.</summary>
    private void UseTheWorld(Player player, PlayerInput input)
    {
        if (input.Interact)
        {
            Interact(player);
        }

        Teleport(player, input.TeleportTo);
        TravelFromMap(player, input.TeleportTo is null ? input.TravelFromMapTo : null);
        EnterRooms(player);
        UnlockTeleporters(player);
    }

    /// <summary>Every blow and every shot <paramref name="player"/> made in this tick hits what it hits.</summary>
    private void StrikeAndShoot(Player player)
    {
        foreach (var swing in player.Events.OfType<MeleeSwung>())
        {
            StrikeWithMelee(swing, player);
        }

        foreach (var shot in player.Events.OfType<ShotFired>())
        {
            FireShot(shot, player);
        }
    }

    private void TickDummies()
    {
        foreach (var dummy in _dummies)
        {
            dummy.Tick(_events);
        }
    }

    /// <summary>Every ghoul that is awake and out acts (not in the showroom); all of them tick.</summary>
    private void TickGhouls()
    {
        foreach (var ghoul in _ghouls)
        {
            if (!_asleep.Contains(ghoul.Id) && ((IEnemy)ghoul).IsOut && !IsShowroom)
            {
                ghoul.Act(_enemyLevel, Players, ObstaclesFor(ghoul), _events, EnemyPaths());
            }

            ghoul.Tick(_events);
        }
    }

    /// <summary>Every crypt warden that is awake and out acts (not in the showroom); all of them tick.</summary>
    private void TickCryptWardens()
    {
        foreach (var warden in _wardens)
        {
            if (!_asleep.Contains(warden.Id) && ((IEnemy)warden).IsOut && !IsShowroom)
            {
                warden.Act(_enemyLevel, Players, ObstaclesFor(warden), _events, EnemyPaths(), Enemies);
            }

            warden.Tick(_events);
        }
    }

    /// <summary>Gorm acts once awake (not in the showroom); a column his blows broke falls.</summary>
    private void TickGorm()
    {
        if (_gorm is not null && !_asleep.Contains(_gorm.Id) && !IsShowroom)
        {
            _gorm.Act(_enemyLevel, Players, ObstaclesFor(_gorm), _events, EnemyPaths(), _columnWear);
            RemoveBrokenColumns();
        }
    }

    /// <summary>Every bat that is awake and out acts (not in the showroom); all of them tick. Every spit of this tick becomes a blood bolt.</summary>
    private void TickBats()
    {
        var batEventsFrom = _events.Count;
        foreach (var bat in _bats)
        {
            if (!_asleep.Contains(bat.Id) && ((IEnemy)bat).IsOut && !IsShowroom)
            {
                bat.Act(_enemyLevel, Players, _events, FlierPaths());
            }

            bat.Tick(_enemyLevel, _events);
        }

        foreach (var spit in _events.Skip(batEventsFrom).OfType<BatSpat>().ToList())
        {
            Fire(spit.Origin, spit.Direction);
        }
    }

    /// <summary>Bolts and bullets fly, thrown knives fly or stick.</summary>
    private void MoveMissiles()
    {
        MoveProjectiles();
        MoveKnives();
    }

    /// <summary>The dead of this tick drop what they carry; Gorm drops his loot.</summary>
    private void DropLoot()
    {
        DropFromTheDead();
        DropGormsLoot();
    }

    /// <summary>What lies or falls: pickups, loot and dropped equipment.</summary>
    private void MoveFinds()
    {
        MovePickups();
        MoveLoot();
        foreach (var drop in _equipmentDrops)
        {
            drop.Fall(Level, Balance.Player.Gravity);
        }
    }

    /// <summary>What belongs to the level and moves on its own: chests, doors and the stairs.</summary>
    private void TickFixtures()
    {
        foreach (var chest in _chests)
        {
            if (chest.Tick())
            {
                DropChestContents(chest);
            }
        }

        TickDoors();
        _stairs?.Tick();
        LandFallingProps();
    }

    /// <summary>
    /// The end of the tick: a lost run is reported, the statistics count this tick's events, the run's clock goes on
    /// (it stops with victory or defeat; that tick still counts), and the waits for a restart and the end screen count.
    /// </summary>
    private void CountTheRun()
    {
        var wasOver = IsWon || _lossReported;
        ReportLoss();
        Statistics.Count(_events);
        if (!wasOver)
        {
            Statistics.AddTick();
        }

        _ticksAllPlayersDead = Players.All(player => player.IsDead) ? _ticksAllPlayersDead + 1 : 0;
        CountTicksSinceVictory();
    }

    /// <summary>Counts the ticks since the victory (the tick of the victory itself is the first); stands still before it.</summary>
    private void CountTicksSinceVictory()
    {
        if (IsWon)
        {
            _ticksSinceVictory++;
        }
    }

    private void ReportLoss()
    {
        if (IsLost && !_lossReported)
        {
            _lossReported = true;
            _events.Add(new RunLost());
        }
    }
}
