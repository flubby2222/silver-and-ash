using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// The player of mode "fight" (issue #803): one input per tick, chosen by <see cref="FightPolicy"/> from what the bot
/// sees. It acts only through <see cref="PlayerInput"/> and turns its view like a mouse (<see cref="Play.Face"/>, the
/// same call the game makes every frame). It never sets health, position or damage. The route runs through the doors
/// from the room it stands in to the boss room, by the shortest way; side rooms it does not visit. How it moves in a
/// fight (round the target, out of the way of blows) is in <c>FightBot.Moves.cs</c>.
/// </summary>
internal sealed partial class FightBot
{
    // The way (a few points) is worked out again this often, and when the goal moves to another cell.
    private const int RepathEvery = 15;

    // Enemies this close (to the edge of the body) push the retreat away from themselves, too.
    private const float PushRange = 6f;

    // A vial is given up when the bot has not come this much nearer (m) in this many ticks.
    private const float VialProgress = 0.5f;

    private const int VialPatience = 180;

    private const float DoorReach = 1.8f;

    private const float WaypointReach = 0.4f;

    // How long it stands that no cell of the room behind a door could be reached.
    private const int EntryRetryTicks = 60;

    private readonly Dictionary<int, (Vector3? Point, long RetryAt)> _entries = [];
    // Standing still: less than this far in a tick, this many ticks in a row. Then a sidestep of this many ticks.
    private const float StillDistance = 0.02f;

    private const int StillTicks = 12;

    private const int SidestepTicks = 40;

    // A prop this near (m, to the edge of the body) in the way is struck when the bot is stuck, for this long at most.
    private const float BreakReach = 0.3f;

    private const int BreakTicks = 240;

    private readonly Dictionary<int, Vector3?> _nearSides = [];
    private readonly Balance _balance;
    private Vector2? _lastStep;
    private readonly HashSet<Vector3> _givenUp = [];
    private Vector3 _vialAim;
    private float _vialBest;
    private long _vialSince;
    private readonly Play _play;
    private readonly FightMemory _memory;
    private readonly GameWorld _world;
    private readonly WeaponKind _weapon;
    private readonly bool _isRanged;
    private readonly bool _bothHands;
    private readonly WeaponKind? _otherWeapon;
    private readonly float _reach;
    private bool _pressed;
    private Vector3 _lastWalk;
    private int _still;
    private int _sidestepLeft;
    private bool _sidestepRight;
    private Prop? _barrier;
    private long _breakUntil;
    private int _sinceRepath = RepathEvery;
    private (int X, int Z) _wayGoal;
    private IReadOnlyList<Vector3> _way = [];
    private RoomState _room;

    /// <param name="bothHands">With a melee weapon: shoot whenever the combo wants the ranged hand next (issue #1593).</param>
    /// <param name="reaction">Seconds a threat must show before the bot gets out of its way (issue #1404).</param>
    /// <param name="ranged">The ranged weapon of the other hand with <paramref name="bothHands"/>; null: the one in hand.</param>
    public FightBot(Play play, WeaponKind weapon, Balance balance, bool bothHands = false, float reaction = 0f, WeaponKind? ranged = null)
    {
        _play = play;
        _world = play.World;
        _memory = new FightMemory(_world);
        _threats = new FightThreats(_world, balance, reaction);
        _mover = FightMover.From(balance.Player);
        _weapon = weapon;
        _balance = balance;
        _isRanged = Weapons.Info(weapon).Hand == WeaponHand.Ranged;
        _bothHands = bothHands && !_isRanged;
        _otherWeapon = _bothHands ? ranged : null;
        _reach = _isRanged ? balance.Ranged(weapon).Range : balance.Melee(weapon).Range;

        // A room on its own (--room) has no start room: the player stands in its doorway, before the one room there is.
        _room = _world.Rooms.FirstOrDefault(room => room.Kind == RoomKind.Start) ?? _world.Rooms[0];
    }

    /// <summary>The input of the next tick.</summary>
    public PlayerInput Next() => Next(_ => null);

    private PlayerInput Choose(Player player)
    {
        if ((_isRanged ? _weapon : _otherWeapon) is { } wanted && player.Ranged.Kind != wanted)
        {
            return Draw(player, wanted);
        }

        var seen = _memory.Seen;
        var target = seen.FirstOrDefault();
        var remembered = target is null ? _memory.LastSeenSpot(player) : null;
        var search = target is null && remembered is null ? _memory.SearchPoint(player, _room) : null;
        var threat = seen.FirstOrDefault(each => IsAnnouncingBlow(each) && _threats.Notices(each));
        var vial = Nearest(player, _world.KnownBloodVials.Where(each => !each.IsTaken && !_givenUp.Contains(each.Position)).Select(each => each.Position));
        var key = Nearest(player, _world.Loot.Where(each => each.Kind == LootKind.Key && !each.IsTaken && _memory.KnowsKey(each)).Select(each => each.Position));
        var rounds = _isRanged ? player.Ranged.Magazine.Rounds : 0;
        var reloading = _isRanged && player.Ranged.Magazine.IsReloading;
        var view = new FightView(
            player.Health, player.MaxHealth, _isRanged, _reach, reloading, rounds,
            AimDistance(player, target, remembered), target is not null,
            vial?.Distance, key?.Distance, threat is null ? null : DistanceTo(player, threat),
            player.IsGrounded && !player.IsDodging && player.Stamina.CanPayFor(_balance.Player.DodgeStaminaSegments), search is not null);
        var choice = FightPolicy.Decide(view);
        _mayDodge = choice.Dodge;
        if (_bothHands && OtherHand(player, target, choice.Goal) is { } shot)
        {
            return shot;
        }

        _pressed = choice.Attack && !_pressed;
        return choice.Goal switch
        {
            FightGoal.Hold => Hold(player, target, choice.Reload),
            FightGoal.Fight => Circle(player, target!, Attack(player, target!)),
            FightGoal.Retreat => Retreat(player, target!, threat ?? target!, seen, choice.Attack, choice.Reload),
            FightGoal.Approach => WalkTo(target?.Body.Position ?? remembered!.Value),
            FightGoal.Vial => WalkToVial(vial!.Value),
            FightGoal.Key => WalkTo(key!.Value.Point),
            FightGoal.Search => WalkTo(search!.Value),
            _ => Route(player),
        };
    }

    // Takes the ranged weapon into the hand.
    private static PlayerInput Draw(Player player, WeaponKind wanted)
    {
        var slot = player.RangedSlots.ToList().FindIndex(each => each?.Kind == wanted);
        return slot < 0
            ? throw new InvalidOperationException($"{wanted} is not in a ranged slot of the player")
            : PlayerInput.None with { SelectSlot = slot };
    }

    // Walks to a vial. A vial the bot does not come nearer to for VialPatience ticks (behind something the way finder
    // does not know) is given up for good.
    private PlayerInput WalkToVial((Vector3 Point, float Distance) vial)
    {
        if (vial.Point != _vialAim || vial.Distance < _vialBest - VialProgress)
        {
            _vialAim = vial.Point;
            _vialBest = vial.Distance;
            _vialSince = _world.Ticks;
        }
        else if (_world.Ticks - _vialSince >= VialPatience)
        {
            _givenUp.Add(vial.Point);
        }

        return WalkTo(vial.Point);
    }

    // A tap each other tick: the press starts the swing or shot, the release lets the blade fly. The weapon's own
    // cooldown decides how often it really strikes.
    private PlayerInput Attack(Player player, ITarget target)
    {
        PhotoStudio.Face(player, FightProps.AimAt(_world.Level, player.EyePosition, target));
        return _isRanged ? PlayerInput.None with { Shoot = _pressed } : PlayerInput.None with { Melee = _pressed };
    }

    // The ranged hand of a bot that plays for the combo (issue #1593): it reloads with nobody in sight, opens a fight with
    // a shot and shoots again whenever that hand is next, standing still until the weapon is ready. Null: the melee
    // weapon's turn - also while it reloads, so the bot never stands without a weapon.
    private PlayerInput? OtherHand(Player player, ITarget? target, FightGoal goal)
    {
        var magazine = player.Ranged.Magazine;
        if (target is null)
        {
            return magazine.Rounds < magazine.Size && !magazine.IsReloading && goal is FightGoal.Route or FightGoal.Search
                ? PlayerInput.None with { Reload = true }
                : null;
        }

        if (goal is not (FightGoal.Fight or FightGoal.Approach) || magazine.IsReloading || player.Combo.NextHand == WeaponHand.Melee)
        {
            return null;
        }

        if (magazine.Rounds == 0)
        {
            return PlayerInput.None with { Reload = true };
        }

        PhotoStudio.Face(player, FightProps.AimAt(_world.Level, player.EyePosition, target));
        _pressed = !_pressed;
        return PlayerInput.None with { Shoot = _pressed };
    }

    // What an enemy shows before it strikes: the ghoul and the crypt warden draw back, the bat hovers and screeches.
    // The rest of what is coming (the warden's ring, bolts, Gorm) only FightThreats reads: the bot does not step back for it.
    private static bool IsAnnouncingBlow(ITarget enemy) =>
        enemy is Ghoul { State: GhoulState.WindingUp } or Bat { State: BatState.Screeching }
            or CryptWarden { State: CryptWardenState.WindingUp };

    // The step of a retreat: the view stays on the aim, the walk goes where FightRetreat finds the ground free of the
    // blows that are coming; where every way is a wall the bot stands and fights. Whether it dodges, Evade decides.
    private PlayerInput Retreat(Player player, ITarget target, ITarget from, IReadOnlyList<ITarget> seen, bool shoot, bool reload)
    {
        var aimAt = _isRanged ? target : from;
        PhotoStudio.Face(player, FightProps.AimAt(_world.Level, player.EyePosition, aimAt));
        var foes = seen.Where(each => DistanceTo(player, each) < PushRange).Select(FoeOf).ToList();
        var here = new Vector2(player.Position.X, player.Position.Z);
        var step = FightRetreat.Choose(here, foes, end => IsFree(player, end), _lastStep, end => Openness(player, end));
        _lastStep = step;
        if (step is not { } direction)
        {
            return Attack(player, target) with { Reload = reload };
        }

        return PlayerInput.None with { Move = ToMove(player, direction), Shoot = shoot && _pressed, Reload = reload };
    }

    // An enemy as the choice of a way sees it: its body. Where its blow lands, FightThreats tells.
    private static Foe FoeOf(ITarget enemy) =>
        new(new Vector2(enemy.Body.Position.X, enemy.Body.Position.Z), enemy.Body.Radius, null);

    // Free for the retreat: a straight way to the point, no wall, no step up, no prop.
    private bool IsFree(Player player, Vector2 end)
    {
        var to = new Vector3(end.X, player.Position.Y, end.Y);
        return IsFreeWay(_world.Level, player.Position, to) && FightProps.LetPass(_world.Level, player.Position, to);
    }

    // The check looks at the corners of a square round the body, which reach farther than the round body: beside the
    // corner of a wall it would fail where the player stands, and every way with it. Then the square inside the body
    // is looked at.
    internal static bool IsFreeWay(Level level, Vector3 from, Vector3 to)
    {
        var radius = BodySizes.Player.Radius;
        if (!Pathfinder.CanWalkStraight(level, from, from, radius))
        {
            radius *= MathF.Sqrt(0.5f);
        }

        return Pathfinder.CanWalkStraight(level, from, to, radius);
    }

    private void UpdateRoom()
    {
        var cell = Play.Cell(_world.Player.Position);
        _room = _world.Rooms.FirstOrDefault(room => room.Cells.Contains(cell)) ?? _room;
    }

    // The distance to the enemy in sight, or to the spot where one was last seen; null with neither.
    private static float? AimDistance(Player player, ITarget? target, Vector3? remembered) =>
        target is not null ? DistanceTo(player, target) : remembered is { } spot ? Play.Distance(player.Position, spot) : null;

    private static float DistanceTo(Player player, ITarget target) =>
        MathF.Max(0f, Play.Distance(player.Position, target.Body.Position) - target.Body.Radius);

    private static (Vector3 Point, float Distance)? Nearest(Player player, IEnumerable<Vector3> points) => points
        .Select(point => (Point: point, Distance: Play.Distance(player.Position, point)))
        .OrderBy(each => each.Distance)
        .Cast<(Vector3 Point, float Distance)?>()
        .FirstOrDefault();

    // Walks towards a point: the first point of the way to it, with the view turned that way.
    private PlayerInput WalkTo(Vector3 point)
    {
        if (BreakThrough() is { } strike)
        {
            return strike;
        }

        _play.Face(NextPoint(point));
        return Walk();
    }

    // Strikes (a tap each other tick) at the prop the bot got stuck at until it breaks (or for BreakTicks); null without one.
    private PlayerInput? BreakThrough()
    {
        if (_barrier is not { } prop || _world.Ticks >= _breakUntil || !_world.Level.Props.Contains(prop))
        {
            _barrier = null;
            return null;
        }

        PhotoStudio.Face(_world.Player, new Vector3(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y));
        return PlayerInput.None with { Melee = _world.Ticks % 2 == 0 };
    }

    // Forward - with a sidestep when the bot has stood in one place while walking: the way finder knows walls, not the
    // things that stand in a room (a pedestal, a chest). The sidestep changes side every time. A prop that can be broken
    // is struck instead (issue #1443).
    private PlayerInput Walk()
    {
        var at = _world.Player.Position;
        _still = Play.Distance(at, _lastWalk) < StillDistance ? _still + 1 : 0;
        _lastWalk = at;
        if (_still >= StillTicks)
        {
            _still = 0;
            _barrier = FightProps.BreakableInTheWay(_world.Level, at, at + _world.Player.View.FlatForward, BreakReach);
            _breakUntil = _world.Ticks + BreakTicks;
            _sidestepLeft = SidestepTicks;
            _sidestepRight = !_sidestepRight;
        }

        if (_sidestepLeft == 0)
        {
            return Play.Forward;
        }

        _sidestepLeft--;
        return Play.Forward with { Move = new Vector2(_sidestepRight ? 1f : -1f, 1f) };
    }

    private Vector3 NextPoint(Vector3 point)
    {
        var level = _world.Level;
        var from = Play.Cell(_world.Player.Position);
        var goal = Play.Cell(point);
        if (_sinceRepath >= RepathEvery || goal != _wayGoal)
        {
            _wayGoal = goal;
            _sinceRepath = 0;
            _way = Pathfinder.FindPath(level, from, goal) is { } path
                ? [.. Pathfinder.Smooth(level, path, BodySizes.Player.Radius).SkipLast(1), point]
                : [point];
        }

        _sinceRepath++;
        var at = _world.Player.Position;
        while (_way.Count > 1
            && (Play.Distance(at, _way[0]) < WaypointReach || FightProps.Fill(level, Flat(_way[0]), at.Y)))
        {
            _way = [.. _way.Skip(1)];
        }

        return FightProps.Around(level, at, _way[0]);
    }

    // The way on: the stairs once Gorm is down, otherwise the next door on the way to the boss room.
    private PlayerInput Route(Player player)
    {
        if (_world.Stairs is { CanInteract: true } stairs)
        {
            if (Play.Distance(player.Position, stairs.Position) > Play.StairsReach)
            {
                return WalkTo(stairs.Position);
            }

            _play.Face(stairs.Position);
            return Play.Interact;
        }

        if (NextHop() is not { } hop)
        {
            return PlayerInput.None;
        }

        return Through(player, hop.Door, hop.Next);
    }

    // Through a door of the room the bot stands in, into the room behind it: walks up to it, opens it with F.
    private PlayerInput Through(Player player, Door door, RoomState next)
    {
        if (door.IsOpen)
        {
            return EntryPoint(door, next) is { } entry ? WalkTo(entry) : PlayerInput.None;
        }

        if (!door.CanInteract)
        {
            return PlayerInput.None;
        }

        var middle = (door.BoxMin + door.BoxMax) / 2;
        if (Play.Distance(player.Position, middle) > DoorReach)
        {
            // A closed door is wall to the way finder: walk to the cell in front of it, then straight at it.
            if (NearSide(door) is { } near && Play.Distance(player.Position, near) > WaypointReach)
            {
                return WalkTo(near);
            }

            _play.Face(middle);
            return Walk();
        }

        _play.Face(middle);
        return Play.Interact;
    }

    // The middle of the cell in front of a door (any side, but none of the room behind) that can be walked to from here.
    // Found once per door.
    internal Vector3? NearSide(Door door, RoomState? behind = null)
    {
        if (_nearSides.TryGetValue(door.Id, out var known))
        {
            return known;
        }

        var level = _world.Level;
        var from = Play.Cell(_world.Player.Position);
        var found = door.Cells
            .SelectMany(cell => new[] { (cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1) })
            .Where(cell => level.IsInside(cell.Item1, cell.Item2) && !door.Cells.Contains(cell)
                && behind?.Cells.Contains(cell) != true)
            .Select(cell => level.CellCenter(cell.Item1, cell.Item2))
            .OrderBy(point => Play.Distance(point, _world.Player.Position))
            .Where(point => Pathfinder.FindPath(level, from, Play.Cell(point)) is not null)
            .Select(point => (Vector3?)point)
            .FirstOrDefault();
        _nearSides[door.Id] = found;
        return found;
    }

    // Where to walk to through an open door: the middle of the cell of the room behind it that lies nearest to the door
    // and can be reached on foot (a hallway of many metres may lie between; some cells of a room are on a ledge).
    // Found once per door; a door without a way is tried again after a while.
    private Vector3? EntryPoint(Door door, RoomState next)
    {
        if (_entries.TryGetValue(door.Id, out var known) && (known.Point is not null || _world.Ticks < known.RetryAt))
        {
            return known.Point;
        }

        var middle = (door.BoxMin + door.BoxMax) / 2;
        var from = Play.Cell(_world.Player.Position);
        var found = next.Cells
            .OrderBy(each => Play.Distance(_world.Level.CellCenter(each.X, each.Z), middle))
            .Where(each => Pathfinder.FindPath(_world.Level, from, each) is not null)
            .Select(each => (Vector3?)_world.Level.CellCenter(each.X, each.Z))
            .FirstOrDefault();
        _entries[door.Id] = (found, _world.Ticks + EntryRetryTicks);
        return found;
    }

    // The first door of the shortest way from the room to the boss room, with the room behind it. A locked door counts
    // only with a key in the pocket; a cracked wall is no door for this bot.
    private (Door Door, RoomState Next)? NextHop()
    {
        // A combat room on its own has no boss room to walk to.
        if (_world.Rooms.SingleOrDefault(room => room.Kind == RoomKind.Boss) is not { Index: var goal })
        {
            return null;
        }

        var first = new Dictionary<int, Door>();
        var queue = new Queue<int>([_room.Index]);
        var seen = new HashSet<int> { _room.Index };
        while (queue.TryDequeue(out var room))
        {
            foreach (var door in _world.Doors.Where(each => IsUsable(each) && (each.RoomA == room || each.RoomB == room)))
            {
                var next = door.RoomA == room ? door.RoomB : door.RoomA;
                if (next < 0 || next >= _world.Rooms.Count || !seen.Add(next))
                {
                    continue;
                }

                first[next] = room == _room.Index ? door : first[room];
                if (next == goal)
                {
                    var through = first[next];
                    return (through, Play.OtherRoom(_world, through, _room));
                }

                queue.Enqueue(next);
            }
        }

        return null;
    }

    private bool IsUsable(Door door) =>
        door.Kind != DoorKind.Cracked && (door.Kind != DoorKind.Locked || _world.Player.Keys > 0);
}
