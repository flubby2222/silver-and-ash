using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>Which rooms a run of mode "run" goes to (<c>--order</c>).</summary>
internal enum RunOrder
{
    /// <summary>Only the rooms on the shortest way from the start to Gorm.</summary>
    Shortest,

    /// <summary>Every room, the side and secret rooms too; Gorm last.</summary>
    All,
}

/// <summary>
/// The kinds of chores, in the order they are done in one room: a new one is a new line here and a method that lists its
/// chores (<see cref="RunBot"/>).
/// </summary>
internal enum ChoreKind
{
    Key,
    Silver,
    Vial,
    Ammo,
    Item,
    Chest,
    Prop,
    Well,
    Room,
    Boss,
    Stairs,
}

/// <summary>When a chore is due: the ordinary ones first, then the well, then Gorm, then the stairs.</summary>
internal enum ChoreStage
{
    Normal,

    /// <summary>The well in another room: the silver of the whole level goes there once there is nothing else to do.</summary>
    Well,
    Boss,
    Stairs,
}

/// <summary>One thing left to do in the level: where it is, whether it still is to do, and what a tick of it looks like.</summary>
internal sealed record Chore(
    ChoreKind Kind, int Id, int Room, Vector3 Spot, Func<bool> IsOpen, Func<Player, PlayerInput> Act, ChoreStage Stage = ChoreStage.Normal)
{
    public (ChoreKind Kind, int Id) Key => (Kind, Id);
}

/// <summary>
/// The player of mode "run" (issue #1859): the fight bot (<see cref="FightBot"/>) fights, and between the fights this one
/// picks the chores of the level - keys, silver, vials, items, chests, breakable props, Sirius' Relief, the rooms, Gorm and
/// the stairs - the nearest first, and walks to them through the doors. It acts through <see cref="PlayerInput"/>, except
/// for the view: that it turns straight to its target, as the fight bot does (<see cref="PhotoStudio.Face"/>).
/// It knows the whole map and everything lying in it, unlike a player; it takes no weapon, uses no teleporter and never
/// dashes in the air.
/// </summary>
internal sealed class RunBot
{
    /// <summary>A chore worked on for this many ticks without getting on (<see cref="ChoreEffort"/>) is given up.</summary>
    public const int ChoreTicks = 60 * 20;

    // How often the chores are looked through again for a nearer one than the one at hand.
    private const int PlanEvery = 30;

    // How long the bot follows an enemy it remembers but does not see, before it goes on with its chores.
    private const int MemoryPatience = 60 * 20;

    // The side from which a thing is gone up to changes after this many ticks without reaching it.
    private const int SideTicks = 60 * 4;

    // How far beside a thing (m) the bot stands to use or strike it.
    private const float Beside = 0.75f;

    private static readonly Vector2[] Sides = [new(0, 1), new(1, 0), new(0, -1), new(-1, 0)];

    private readonly GameWorld _world;
    private readonly Balance _balance;
    private readonly FightBot _fight;
    private readonly RunOrder _order;
    private readonly int _choreTicks;
    private readonly HashSet<int> _plan;
    private readonly Dictionary<(ChoreKind Kind, int Id), string> _givenUp = [];
    private readonly List<Func<IEnumerable<Chore>>> _sources;
    private Dictionary<int, Way> _ways = [];
    private int _waysFrom = -1;
    private Chore? _chore;
    private ((ChoreKind Kind, int Id) Key, int Tried, long At, List<Vector3> Spots)? _sides;
    private long _plannedAt = long.MinValue / 2;
    private readonly ChoreEffort _effort = new();
    private int _spent;
    private int _followed;
    private int _followedRoom = -1;

    /// <param name="choreTicks">After how many ticks a chore is given up (<see cref="ChoreTicks"/>; a test takes less).</param>
    public RunBot(Play play, FightBot fight, Balance balance, RunOrder order, int choreTicks = ChoreTicks)
    {
        _world = play.World;
        _balance = balance;
        _fight = fight;
        _order = order;
        _choreTicks = choreTicks;
        _plan = order == RunOrder.All ? [.. _world.Rooms.Select(room => room.Index)] : ShortestWay(_world);
        _sources = [LootChores, PickupChores, ItemChores, ChestChores, PropChores, WellChores, RoomChores, BossChores, StairsChores];
    }

    /// <summary>The rooms the bot means to go to.</summary>
    public IReadOnlySet<int> Plan => _plan;

    /// <summary>The chore at hand, or null.</summary>
    public Chore? Current => _chore;

    /// <summary>The chores given up, with the reason.</summary>
    public IReadOnlyDictionary<(ChoreKind Kind, int Id), string> GivenUp => _givenUp;

    /// <summary>Called for every chore given up (the chore and the reason).</summary>
    public Action<Chore, string>? OnGiveUp { get; set; }

    /// <summary>True when there is nothing left the bot could go and do.</summary>
    public bool IsOutOfChores { get; private set; }

    /// <summary>The input of the next tick.</summary>
    public PlayerInput Next() => _fight.Next(Errand);

    /// <summary>Gives up everything in a room the bot has spent too long in.</summary>
    public void GiveUpRoom(int room, string reason)
    {
        foreach (var chore in OpenChores().Where(each => each.Room == room).ToList())
        {
            GiveUp(chore, reason);
        }
    }

    // A tick of the chore at hand, or null to leave the tick to the fight.
    private PlayerInput? Errand(Player player)
    {
        if (_fight.IsUnderAttack || Follows())
        {
            IsOutOfChores = false;
            return null;
        }

        if (Pick(player) is not { } chore)
        {
            return PlayerInput.None;
        }

        Spend(chore);
        return Go(player, chore);
    }

    // The fight bot goes after an enemy it remembers - but not for ever: one it cannot come to would hold up the whole run.
    private bool Follows()
    {
        var room = _fight.Room.Index;
        if (room != _followedRoom)
        {
            _followedRoom = room;
            _followed = 0;
        }

        return _fight.RemembersAnEnemy && ++_followed <= MemoryPatience;
    }

    private void Spend(Chore chore)
    {
        var doors = _ways.TryGetValue(RoomOrHere(chore), out var way) ? way.Doors : int.MaxValue;
        _spent = _effort.Spend(chore.Key, doors, Achieved.In(_world));
        if (_spent > _choreTicks)
        {
            GiveUp(chore, $"gave up after {_choreTicks / 60} s");
            _plannedAt = long.MinValue / 2;
        }
    }

    private void GiveUp(Chore chore, string reason)
    {
        if (_givenUp.TryAdd(chore.Key, reason))
        {
            OnGiveUp?.Invoke(chore, reason);
        }

        if (_chore?.Key == chore.Key)
        {
            _chore = null;
        }
    }

    // The chore at hand stays until it is done or another is due earlier or lies fewer doors away.
    private Chore? Pick(Player player)
    {
        var held = _chore is { } current && current.IsOpen() && !_givenUp.ContainsKey(current.Key) ? current : null;
        // The ways start in the room they were looked for from: in another room they are looked for anew.
        if (held is not null && _world.Ticks - _plannedAt < PlanEvery && _waysFrom == _fight.Room.Index && _ways.ContainsKey(RoomOrHere(held)))
        {
            return held;
        }

        _plannedAt = _world.Ticks;
        _waysFrom = _fight.Room.Index;
        _ways = Ways(player);
        var best = OpenChores().OrderBy(each => Rank(player, each)).FirstOrDefault();
        var keep = held is not null && best is not null && _ways.TryGetValue(RoomOrHere(held), out var way)
            && (held.Stage, way.Doors).CompareTo((best.Stage, _ways[RoomOrHere(best)].Doors)) <= 0;
        var next = keep ? held : best;
        IsOutOfChores = next is null;
        return _chore = next;
    }

    private IEnumerable<Chore> OpenChores()
    {
        var gormFell = _world.Gorm is { IsDead: true };
        var boss = BossRoom();
        return _sources.SelectMany(source => source())
            .Where(each => !_givenUp.ContainsKey(each.Key) && each.IsOpen() && _ways.ContainsKey(RoomOrHere(each)))
            // Gorm's room counts as a way only for him; after him, nothing outside it does any more.
            .Where(each => gormFell ? each.Room == boss || each.Kind == ChoreKind.Stairs : each.Room != boss || each.Kind == ChoreKind.Boss);
    }

    private (ChoreStage, int, ChoreKind, float, int) Rank(Player player, Chore chore)
    {
        var doors = _ways[RoomOrHere(chore)].Doors;
        var stage = chore.Stage == ChoreStage.Well && doors == 0 ? ChoreStage.Normal : chore.Stage;
        return (stage, doors, chore.Kind, Play.Distance(player.Position, chore.Spot), chore.Id);
    }

    // A chore outside every room (in a hallway) is walked to from here.
    private int RoomOrHere(Chore chore) => chore.Room >= 0 ? chore.Room : _fight.Room.Index;

    private PlayerInput Go(Player player, Chore chore)
    {
        var room = RoomOrHere(chore);
        if (room == _fight.Room.Index || !_ways.TryGetValue(room, out var way) || way.First is not { } door)
        {
            return chore.Act(player);
        }

        var next = Play.OtherRoom(_world, door, _fight.Room);
        return door.Kind == DoorKind.Cracked && !door.IsOpen ? StrikeWall(player, door, next) : _fight.Pass(door, next);
    }

    /// <summary>A way from the room of the bot: how many doors, and the first of them.</summary>
    private readonly record struct Way(int Doors, Door? First, int Keys);

    // The rooms the bot can get to from where it stands, by the fewest doors. Every locked door on the way takes one of
    // its keys; Gorm's room is a goal, never a way through.
    private Dictionary<int, Way> Ways(Player player)
    {
        var start = _fight.Room.Index;
        var found = new Dictionary<int, Way> { [start] = new(0, null, player.Keys) };
        var queue = new Queue<int>([start]);
        while (queue.TryDequeue(out var room))
        {
            var here = found[room];
            foreach (var door in _world.Rooms[room].DoorIds.Select(id => _world.Doors[id]))
            {
                var next = door.RoomA == room ? door.RoomB : door.RoomA;
                var cost = door.Kind == DoorKind.Locked && !door.IsOpen ? 1 : 0;
                if (next < 0 || next >= _world.Rooms.Count || found.ContainsKey(next) || !_plan.Contains(next) || !MayPass(door, here.Keys))
                {
                    continue;
                }

                found[next] = new(here.Doors + 1, here.First ?? door, here.Keys - cost);
                if (_world.Rooms[next].Kind != RoomKind.Boss)
                {
                    queue.Enqueue(next);
                }
            }
        }

        return found;
    }

    private bool MayPass(Door door, int keys) => door.IsOpen || door.Kind switch
    {
        DoorKind.Locked => keys > 0,
        DoorKind.Cracked => _order == RunOrder.All,
        _ => true,
    };

    // The rooms on the shortest way from the start to Gorm: without locked doors and secret walls if there is such a way.
    internal static HashSet<int> ShortestWay(GameWorld world) =>
        Path(world, door => door.Kind is not (DoorKind.Locked or DoorKind.Cracked))
        ?? Path(world, door => door.Kind != DoorKind.Cracked)
        ?? [.. world.Rooms.Select(room => room.Index)];

    private static HashSet<int>? Path(GameWorld world, Func<Door, bool> usable)
    {
        var start = world.Rooms.First(room => room.Kind == RoomKind.Start).Index;
        var from = new Dictionary<int, int> { [start] = -1 };
        var queue = new Queue<int>([start]);
        while (queue.TryDequeue(out var room))
        {
            if (world.Rooms[room].Kind == RoomKind.Boss)
            {
                var path = new HashSet<int>();
                for (var at = room; at >= 0; at = from[at])
                {
                    path.Add(at);
                }

                return path;
            }

            foreach (var door in world.Rooms[room].DoorIds.Select(id => world.Doors[id]).Where(usable))
            {
                var next = door.RoomA == room ? door.RoomB : door.RoomA;
                if (next >= 0 && next < world.Rooms.Count && from.TryAdd(next, room))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return null;
    }

    private int BossRoom() => _world.Rooms.FirstOrDefault(room => room.Kind == RoomKind.Boss)?.Index ?? -2;

    /// <summary>The room a spot lies in, or -1 for a hallway or a doorway.</summary>
    internal static int RoomOf(GameWorld world, Vector3 spot)
    {
        var cell = Play.Cell(spot);
        return world.Rooms.FirstOrDefault(room => room.Cells.Contains(cell))?.Index ?? -1;
    }

    private IEnumerable<Chore> LootChores() => _world.Loot.Select(loot => new Chore(
        loot.Kind == LootKind.Key ? ChoreKind.Key : ChoreKind.Silver, loot.Id, RoomOf(_world, loot.Position), loot.Position,
        () => !loot.IsTaken, _ => _fight.Toward(loot.Position)));

    // A vial is left lying until it heals in full, as a player would.
    private IEnumerable<Chore> PickupChores() => _world.Pickups.Select(pickup => new Chore(
        pickup.Kind == ConsumableKind.BloodVial ? ChoreKind.Vial : ChoreKind.Ammo, pickup.Id, RoomOf(_world, pickup.Position), pickup.Position,
        () => !pickup.IsTaken && (pickup.Kind != ConsumableKind.BloodVial || WantsVial(_world.Player)),
        _ => _fight.Toward(pickup.Position)));

    private bool WantsVial(Player player) => player.MaxHealth - player.Health >= _balance.BloodVial.Heal;

    // Items only: a weapon would change what the bot fights with. While a piece still rises out of its chest, the bot waits.
    private IEnumerable<Chore> ItemChores() => _world.EquipmentDrops.OfType<ItemDrop>().Select(drop => new Chore(
        ChoreKind.Item, drop.Id, RoomOf(_world, drop.Position), drop.Position,
        () => _world.EquipmentDrops.Contains(drop) && (drop.IsRevealing || drop.OfferFor(_world.Player).IsPossible),
        player => drop.CanInteract ? Use(player, ChoreKind.Item, drop.Id, drop, null) : Near(player, drop.Position)));

    // A chest stays a chore until its lid is open: the piece comes out only then.
    private IEnumerable<Chore> ChestChores() => _world.Chests.Select(chest => new Chore(
        ChoreKind.Chest, chest.Id, RoomOf(_world, chest.Position), chest.Position,
        () => !chest.IsLidOpen && chest.RiseFraction >= 1f && (chest.IsOpen || !chest.IsLocked || _world.Player.Keys > 0),
        player => chest.IsOpen ? PlayerInput.None : Use(player, ChoreKind.Chest, chest.Id, chest, FrontOf(chest.Plan.Front))));

    private static Vector2 FrontOf(ChestFront front) => front switch
    {
        ChestFront.PlusX => new(1, 0),
        ChestFront.MinusX => new(-1, 0),
        ChestFront.MinusZ => new(0, -1),
        _ => new(0, 1),
    };

    // A blow passes the things nobody walks into (a hanging chain): they cannot be broken so.
    private IEnumerable<Chore> PropChores() => _world.Props
        .Where(piece => piece.IsStanding && piece.Prop.Kind.Breaks && piece.Prop.Kind.BlocksWay).Select(piece =>
    {
        var spot = new Vector3(piece.Prop.Centre.X, piece.Prop.Foot, piece.Prop.Centre.Y);
        return new Chore(
            ChoreKind.Prop, piece.Id, RoomOf(_world, spot), spot, () => piece.IsStanding, player => Strike(player, piece));
    });

    private IEnumerable<Chore> WellChores()
    {
        if (_world.Well is not { } well)
        {
            return [];
        }

        return
        [
            new Chore(
                ChoreKind.Well, 0, RoomOf(_world, well.Position), well.Position,
                () => !well.IsSpent && _world.Player.Silver >= well.Price,
                player => well.IsBusy ? Near(player, well.Position) : Use(player, ChoreKind.Well, 0, well, null), ChoreStage.Well),
        ];
    }

    // Every room but Gorm's is to be stepped into, an arena to be cleared. On the shortest way, the way to Gorm does that.
    private IEnumerable<Chore> RoomChores() => _order != RunOrder.All
        ? []
        : _world.Rooms.Where(room => room.Kind != RoomKind.Boss).Select(room => Visit(room, ChoreKind.Room, ChoreStage.Normal));

    private IEnumerable<Chore> BossChores() =>
        _world.Rooms.Where(room => room.Kind == RoomKind.Boss).Select(room => Visit(room, ChoreKind.Boss, ChoreStage.Boss));

    private Chore Visit(RoomState room, ChoreKind kind, ChoreStage stage)
    {
        var middle = MiddleOf(room);
        return new Chore(
            kind, room.Index, room.Index, middle, () => room.IsArena ? !room.IsCleared : !room.IsEntered, _ => _fight.Toward(middle), stage);
    }

    private Vector3 MiddleOf(RoomState room)
    {
        var x = room.Cells.Average(each => (float)each.X);
        var z = room.Cells.Average(each => (float)each.Z);
        var cell = room.Cells
            .OrderBy(each => ((each.X - x) * (each.X - x)) + ((each.Z - z) * (each.Z - z)))
            .ThenBy(each => each.X)
            .ThenBy(each => each.Z)
            .First();
        return _world.Level.CellCenter(cell.X, cell.Z);
    }

    private IEnumerable<Chore> StairsChores()
    {
        if (_world.Stairs is not { } stairs)
        {
            return [];
        }

        return
        [
            new Chore(
                ChoreKind.Stairs, 0, BossRoom(), stairs.Position, () => !_world.IsWon,
                player =>
                {
                    if (Play.Distance(player.Position, stairs.Position) > Play.StairsReach)
                    {
                        return _fight.Toward(stairs.Position);
                    }

                    PhotoStudio.Face(player, new Vector3(stairs.Position.X, player.EyePosition.Y, stairs.Position.Z));
                    return _world.Ticks % 2 == 0 ? Play.Interact : PlayerInput.None;
                },
                ChoreStage.Stairs),
        ];
    }

    // Walks close to a spot and waits there.
    private PlayerInput Near(Player player, Vector3 spot) =>
        Play.Distance(player.Position, spot) > ControlSettings.InteractionReach ? _fight.Toward(spot) : PlayerInput.None;

    // Looks at a thing and presses F when the game offers it; otherwise goes up to one of its sides.
    private PlayerInput Use(Player player, ChoreKind kind, int id, IInteractable thing, Vector2? front)
    {
        var (low, high) = (thing.BoxMin, thing.BoxMax);
        var middle = (low + high) / 2f;
        if (Outside(player.Position, low, high) < ControlSettings.InteractionReach)
        {
            PhotoStudio.Face(player, middle);
            if (ReferenceEquals(_world.InteractionTarget(player), thing))
            {
                // Pressed anew every other tick.
                return _world.Ticks % 2 == 0 ? Play.Interact : PlayerInput.None;
            }
        }

        return _fight.Toward(SideOf(player, (kind, id), middle, (high - low) / 2f, front));
    }

    // Strikes a prop once the blade reaches it from where the bot stands.
    private PlayerInput Strike(Player player, PropPiece piece)
    {
        var prop = piece.Prop;
        var ground = prop.Ground;
        var low = new Vector3(ground.Min.X, prop.Foot, ground.Min.Y);
        var high = new Vector3(ground.Max.X, prop.Top, ground.Max.Y);
        var blade = _balance.Melee(player.Melee);
        if (Outside(player.Position, low, high) < blade.Range)
        {
            PhotoStudio.Face(player, (low + high) / 2f);
            if (PropStrike.Reaches(_world.Level, player.EyePosition, player.View.Forward, prop, blade, out _))
            {
                return PlayerInput.None with { Melee = _world.Ticks % 2 == 0 };
            }
        }

        return _fight.Toward(SideOf(player, (ChoreKind.Prop, piece.Id), (low + high) / 2f, (high - low) / 2f, null));
    }

    // A secret wall: walk up to it and strike it. From beside a corner of it the blade goes past: then the cell before it
    // first, as from farther away.
    internal PlayerInput StrikeWall(Player player, Door wall, RoomState next)
    {
        var middle = (wall.BoxMin + wall.BoxMax) / 2f;
        var away = Outside(player.Position, wall.BoxMin, wall.BoxMax);
        if ((away > 1.2f || IsAtACorner(player.Position, wall.BoxMin, wall.BoxMax))
            && _fight.CellBefore(wall, next) is { } before && Play.Distance(player.Position, before) > 0.4f)
        {
            return _fight.Toward(before);
        }

        PhotoStudio.Face(player, middle with { Y = player.EyePosition.Y - 0.3f });
        if (away > 1.2f)
        {
            return Play.Forward;
        }

        // Only a fully charged blow breaks a wall: hold the button that long, then let go.
        var hold = (int)(_balance.Melee(player.Melee).ChargeTime * 60) + 15;
        return PlayerInput.None with { Melee = _world.Ticks % (hold + 45) < hold };
    }

    // How far (flat) a spot lies outside a box.
    private static float Outside(Vector3 at, Vector3 low, Vector3 high) => new Vector2(
        at.X - Math.Clamp(at.X, low.X, high.X), at.Z - Math.Clamp(at.Z, low.Z, high.Z)).Length();

    // True where a spot lies outside a box both ways (flat): off its corner, not in front of one of its sides.
    private static bool IsAtACorner(Vector3 at, Vector3 low, Vector3 high) =>
        (at.X < low.X || at.X > high.X) && (at.Z < low.Z || at.Z > high.Z);

    // A spot beside a thing to use or strike it from: its front first, then the side nearest to the bot - and the next
    // one every few seconds while the chore is not done.
    private Vector3 SideOf(Player player, (ChoreKind Kind, int Id) key, Vector3 middle, Vector3 half, Vector2? front)
    {
        var tried = _chore?.Key == key ? _spent / SideTicks : 0;

        // Looked for anew only now and then: every side asks for a way of its own.
        if (_sides is not { } known || known.Key != key || known.Tried != tried || _world.Ticks - known.At >= PlanEvery)
        {
            known = (key, tried, _world.Ticks, SidesOf(player, middle, half, front));
            _sides = known;
        }

        return known.Spots.Count == 0 ? middle with { Y = player.Position.Y } : known.Spots[tried % known.Spots.Count];
    }

    // The spots beside a thing that can be stood on and walked to, the best first.
    private List<Vector3> SidesOf(Player player, Vector3 middle, Vector3 half, Vector2? front)
    {
        var level = _world.Level;
        var from = Play.Cell(player.Position);
        return Sides
            .Select(side => (
                Side: side,
                Spot: middle + new Vector3(side.X * (half.X + Beside), 0f, side.Y * (half.Z + Beside))))
            .Where(each => Play.Cell(each.Spot) is var (x, z) && level.IsInside(x, z) && !level[x, z].IsSolid
                && !FightProps.Fill(level, new Vector2(each.Spot.X, each.Spot.Z), level.CellCenter(x, z).Y))
            .OrderBy(each => each.Side == front ? 0 : 1)
            .ThenBy(each => Vector2.Dot(each.Side, new Vector2(player.Position.X - middle.X, player.Position.Z - middle.Z)) > 0f ? 0 : 1)
            .ThenBy(each => Array.IndexOf(Sides, each.Side))
            .Where(each => Pathfinder.FindPath(level, from, Play.Cell(each.Spot)) is not null)
            .Select(each => each.Spot with { Y = level.CellCenter(Play.Cell(each.Spot).X, Play.Cell(each.Spot).Z).Y })
            .ToList();
    }
}
