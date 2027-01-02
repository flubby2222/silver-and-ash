using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Diagnostics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Mode "stuck": enemies that hang (issue #591). In every combat room the bot walks in until the arena seals, then
/// stands still (it cannot die) first where it came in, then in the middle of the room, and then moves about there
/// (<see cref="Moving"/>: walking, jumping, dodging, the same way every run); in the boss room the same with Gorm.
/// Meanwhile it watches every enemy. One hangs if it is awake and hunting, sees a living player by its own rule (or is in
/// the same room with him), and for <see cref="Kind.Ticks"/> ticks in a row starts no attack and reaches no new ground:
/// it stays within its own body radius (flat) of places it has been since its last attack - so one going to and fro
/// hangs as well as one standing. The number of ticks comes from the balancing: the longest pause a healthy one of its
/// kind takes standing still between two attacks, twice over. One that waits for its turn to attack does not hang,
/// however long its turn takes (<see cref="TurnQueue"/>, issue #1889). One instance is one run over all its seeds (no
/// static state).
/// </summary>
internal sealed class HangingEnemies
{
    /// <summary>How many times the longest legitimate pause an enemy may stand still before it counts as hanging.</summary>
    private const float Margin = 2f;

    /// <summary>How many times the longest threshold of the room the bot stands at each place.</summary>
    private const int StandFor = 2;

    /// <summary>The moving player: ticks he walks one way before he turns to the next of the four.</summary>
    private const int StepTicks = 30;

    /// <summary>The moving player: farther from where he started than this (m), he walks back.</summary>
    private const float Leash = 3f;

    /// <summary>Forward, right, back, left (by where he looks): a square, jumping into the second side and dodging into the fourth.</summary>
    private static readonly Vector2[] Steps = [new(0f, 1f), new(1f, 0f), new(0f, -1f), new(-1f, 0f)];

    // Over all seeds of the run, per kind: how many were watched, and the longest still spell without an attack that
    // stayed below the threshold, with its seed and enemy - printed once at the end, so a threshold far too generous
    // shows and a kind close to hanging can be replayed (issue #699).
    private readonly Dictionary<string, int> _watched = [];
    private readonly LongestStillSpells _longest = new();

    // The longest spell of a kind that reached the threshold and was no finding, because it waited for its turn.
    private readonly Dictionary<string, StillSpell> _longestWait = [];

    /// <summary>
    /// One kind of enemy: its name, its body radius (it hangs while it stays within it), the longest pause it takes
    /// standing still between two attacks (seconds, from the balancing), its enemies in a world, whether it hunts
    /// (awake, not lurking, not flung away by a blow), whether it sees a player by its own rule, its state for the
    /// finding, and which of its events are an attack (the id of the enemy that attacked, else null). One that
    /// <paramref name="Queues"/> may wait pressed against another enemy that attacks, or against a watched one that is
    /// nearer to the player (ghouls walk up to a player one behind the other, see <see cref="Justifies"/>).
    /// </summary>
    private sealed record Kind(
        string Name,
        bool Queues,
        float Radius,
        Func<Balance, float> PauseSeconds,
        Func<GameWorld, IEnumerable<ITarget>> All,
        Func<ITarget, bool> Hunts,
        Func<GameWorld, ITarget, Player, bool> Sees,
        Func<ITarget, string> State,
        Func<GameEvent, int?> Attacked)
    {
        public int Ticks(Balance balance) => SimulationClock.SecondsToTicks(PauseSeconds(balance) * Margin);
    }

    // A new kind of enemy is one more line here. Each sight rule is the enemy's own (Ghoul/Bat.CanSee, Gorm.IsInSight).
    private static readonly Kind[] Kinds =
    [
        new(
            "ghoul",
            true,
            BodySizes.Ghoul.Radius,
            // wind-up, blow, rest, and the way searched again before it walks on
            b => b.Ghoul.WindUpTime + b.Ghoul.RecoverTime + b.Ghoul.RepathTime,
            world => world.Ghouls,
            e => e is Ghoul ghoul && ghoul.State != GhoulState.Lurking && !ghoul.Knockback.IsActive,
            (world, e, player) => e is Ghoul ghoul
                && Play.Distance(ghoul.Position, player.Position) <= world.Balance.Ghoul.SightRange
                && LineOfSight.IsClear(world.EnemyLevel, ghoul.Position + new Vector3(0f, BodySizes.Ghoul.EyeHeight, 0f), player.EyePosition),
            e => ((Ghoul)e).State.ToString(),
            ev => ev switch
            {
                GhoulWindUp w => w.GhoulId,
                GhoulStruck s => s.GhoulId,
                GhoulLeapAnnounced l => l.GhoulId,
                _ => null,
            }),
        new(
            "bat",
            false,
            BodySizes.Bat.Radius,
            // a spit (count and glow), a screech, rising again from a dive straight down, the way searched again
            b => b.Bat.SpitInterval + b.Bat.SpitWindUpTime + b.Bat.ScreechTime + (b.Bat.CircleHeightMax / b.Bat.ClimbSpeed) + b.Bat.RepathTime,
            world => world.Bats,
            e => e is Bat bat && bat.State != BatState.Lurking && !bat.Knockback.IsActive,
            (world, e, player) => e is Bat bat
                && Vector3.Distance(bat.Centre, player.EyePosition) <= world.Balance.Bat.SightRange
                && LineOfSight.IsClear(world.EnemyLevel, bat.Centre, player.EyePosition),
            e => ((Bat)e).State.ToString(),
            ev => ev switch
            {
                BatSpitWindUp w => w.BatId,
                BatSpat s => s.BatId,
                BatScreeched s => s.BatId,
                BatBit b => b.BatId,
                BatDiveMissed m => m.BatId,
                _ => null,
            }),
        new(
            "Gorm",
            false,
            BodySizes.Gorm.Radius,
            // hammer wind-up, shock wave, club stuck, rest, the roar of phase 2, the way searched again
            b => b.Gorm.HammerWindUp + (b.Gorm.ShockwaveRadius / b.Gorm.ShockwaveSpeed) + b.Gorm.StuckTime + b.Gorm.PauseTime + b.Gorm.RoarTime + b.Gorm.RepathTime,
            world => world.Gorm is { } gorm ? [gorm] : [],
            _ => true,
            (world, e, player) => e is Gorm gorm
                && LineOfSight.IsClear(world.EnemyLevel, gorm.Hand, player.Position + new Vector3(0f, BodySizes.Player.Height / 2f, 0f)),
            e => ((Gorm)e).State.ToString(),
            ev => ev switch
            {
                GormWindUp w => w.GormId,
                GormSlammed s => s.GormId,
                GormSwingStarted s => s.GormId,
                GormSwung s => s.GormId,
                GormHookLocked l => l.GormId,
                GormThrew t => t.GormId,
                ClubFreed f => f.GormId,
                GormRoared r => r.GormId,
                _ => null,
            }),
        new(
            "crossbow skeleton",
            false,
            BodySizes.CrossbowSkeleton.Radius,
            // the announcement, recoil, waiting before the next one, the way searched again
            b => b.CrossbowSkeleton.WindUpTime + b.CrossbowSkeleton.RecoverTime + b.CrossbowSkeleton.PauseTime + b.CrossbowSkeleton.RepathTime,
            world => world.CrossbowSkeletons,
            // With its back to the wall it stands still by design until a player is gone or a way opens: counted in Stand.
            e => e is CrossbowSkeleton skeleton
                && skeleton.State is not (CrossbowSkeletonState.Lurking or CrossbowSkeletonState.Cornered) && !skeleton.Knockback.IsActive,
            (world, e, player) => e is CrossbowSkeleton skeleton
                && Play.Distance(skeleton.Position, player.Position) <= world.Balance.CrossbowSkeleton.SightRange
                && LineOfSight.IsClear(world.EnemyLevel, skeleton.Position + new Vector3(0f, BodySizes.CrossbowSkeleton.EyeHeight, 0f), player.EyePosition),
            e => ((CrossbowSkeleton)e).State.ToString(),
            ev => ev switch
            {
                CrossbowSkeletonWindUp w => w.SkeletonId,
                CrossbowSkeletonShot s => s.SkeletonId,
                _ => null,
            }),
    ];

    public void Run(LevelZero zero, int seed, Report report)
    {
        var probe = zero.NewRun(seed, Play.Balance);
        var seen = new Seen();
        foreach (var room in probe.Rooms.Where(room => room.Kind == RoomKind.Combat))
        {
            report.Try($"seed {seed} room {room.Index}", () => InArena(zero, seed, room.Index, report, seen));
        }

        report.Try($"seed {seed} boss room", () => InBossRoom(zero, seed, report, seen));

        // A mode that watches nobody must fail loudly, not end with "0 finding(s)" (PR #641): every level has ghouls
        // and Gorm. Bats are not in every level; they are checked over the whole run (PrintLongest).
        foreach (var kind in new[] { "ghoul", "Gorm" })
        {
            report.Check(seen.Watched.GetValueOrDefault(kind) == 0, $"seed {seed} stuck: no {kind} watched while it hunted a player - the mode checks (almost) nothing");
        }

        // The same for the moving player: if he no longer walks, jumps or dodges, that half of the mode checks nothing.
        report.Check(seen.Walked == 0, $"seed {seed} stuck: the moving player never walked away from where he started");
        report.Check(seen.Jumps == 0, $"seed {seed} stuck: the moving player never jumped");
        report.Check(seen.Dodges == 0, $"seed {seed} stuck: the moving player never dodged");

        foreach (var (kind, count) in seen.Watched)
        {
            _watched[kind] = _watched.GetValueOrDefault(kind) + count;
        }
    }

    /// <summary>
    /// After the last seed: per kind the threshold and the longest still spell seen below it, with seed, enemy and place.
    /// </summary>
    public void PrintLongest(Report report)
    {
        report.Check(_watched.GetValueOrDefault("bat") == 0, "stuck: no bat watched in any seed - the mode checks (almost) nothing for bats");
        report.Check(_watched.GetValueOrDefault("crossbow skeleton") == 0, "stuck: no crossbow skeleton watched in any seed - the mode checks (almost) nothing for them");
        foreach (var kind in Kinds)
        {
            Console.WriteLine(_longest.Line(kind.Name, _watched.GetValueOrDefault(kind.Name), kind.Ticks(Play.Balance)));
            if (_longestWait.TryGetValue(kind.Name, out var wait))
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"stuck: {kind.Name}: longest spell that was no finding because it waited for its turn {wait.Ticks} ticks ({wait.Kind} {wait.EnemyId}, seed {wait.Seed}, {wait.Place})"));
            }
        }
    }

    /// <summary>The longest still spell of a kind seen so far (what <see cref="PrintLongest"/> names), or null.</summary>
    internal StillSpell? Longest(string kind) => _longest.Longest(kind);

    /// <summary>Walks into the combat room until it seals, then stands where it came in and in the middle, then moves there.</summary>
    internal void InArena(LevelZero zero, int seed, int roomIndex, Report report, Seen seen)
    {
        var world = zero.NewRun(seed, Play.Balance);
        var room = world.Rooms[roomIndex];
        var arena = room.DoorIds.Select(id => world.Doors[id])
            .Where(door => door.Kind != DoorKind.Cracked)
            .Select(door => Arena.Find(world, door))
            .FirstOrDefault(arena => arena?.Room == room);
        if (arena is null)
        {
            report.Count("combat room without an arena door (skipped)");
            return;
        }

        var play = new Play(world, report, $"seed {seed} room {roomIndex}");
        arena.Enter(play);
        if (!room.IsSealed)
        {
            report.Count("arena not sealed on walking in (skipped)");
            return;
        }

        report.Count("arenas played");
        var place = new Place(seed, $"room {roomIndex}");
        Stand(play, report, place, "at the door", room, seen, _ => PlayerInput.None);
        play.PlaceAt(Middle(world, room));
        Stand(play, report, place, "in the middle", room, seen, _ => PlayerInput.None);
        StandMoving(play, report, place, "in the middle, moving", room, seen);
    }

    /// <summary>Opens the boss door, walks in until the fight starts, then stands and moves as in an arena.</summary>
    private void InBossRoom(LevelZero zero, int seed, Report report, Seen seen)
    {
        var world = zero.NewRun(seed, Play.Balance);
        var play = new Play(world, report, $"seed {seed} boss room");
        Play.KillEnemies(world, null);
        if (PortalSite.Find(world, report, play.Context) is not { } site || !site.Open(play, report) || !site.WalkIn(play, report))
        {
            return;
        }

        report.Count("boss rooms played");
        var place = new Place(seed, "boss room");
        Stand(play, report, place, "at the boss door", site.Boss, seen, _ => PlayerInput.None);
        play.PlaceAt(Middle(world, site.Boss));
        Stand(play, report, place, "in the middle", site.Boss, seen, _ => PlayerInput.None);
        StandMoving(play, report, place, "in the middle, moving", site.Boss, seen);
    }

    /// <summary>The floor cell of <paramref name="room"/> nearest its middle.</summary>
    private static (int X, int Z) Middle(GameWorld world, RoomState room)
    {
        var x = room.Cells.Average(cell => cell.X);
        var z = room.Cells.Average(cell => cell.Z);
        return room.Cells
            .Where(cell => !world.Level[cell.X, cell.Z].IsSolid)
            .OrderBy(cell => ((cell.X - x) * (cell.X - x)) + ((cell.Z - z) * (cell.Z - z)))
            .ThenBy(cell => cell.X)
            .ThenBy(cell => cell.Z)
            .First();
    }

    /// <summary>
    /// The input of the moving player in <paramref name="tick"/> of his stay round <paramref name="spot"/>: round a
    /// square (<see cref="Steps"/>), with a jump and a dodge in every round; too far away, he walks back. No chance in
    /// it: the same world gives the same way.
    /// </summary>
    internal static PlayerInput Moving(Play play, Vector3 spot, int tick)
    {
        var step = tick / StepTicks % Steps.Length;
        var starts = tick % StepTicks == 0;
        var move = Steps[step];
        if (Play.Distance(play.World.Player.Position, spot) > Leash)
        {
            play.Face(spot);
            move = Play.Forward.Move;
        }

        return PlayerInput.None with { Move = move, Jump = starts && step == 1, Dash = starts && step == 3 };
    }

    /// <summary>Like <see cref="Stand"/>, but the player moves about (<see cref="Moving"/>) round where he is now.</summary>
    internal void StandMoving(Play play, Report report, Place place, string where, RoomState room, Seen seen)
    {
        var spot = play.World.Player.Position;
        var first = play.Events.Count;
        Stand(play, report, place, where, room, seen, tick =>
        {
            var input = Moving(play, spot, tick);

            // Away from his spot only counts while he is told to walk: a dodge or a push alone moves him too.
            seen.Walked += input.Move != Vector2.Zero && Play.Distance(play.World.Player.Position, spot) > 1f ? 1 : 0;
            return input;
        });
        seen.Jumps += play.Events.Skip(first).OfType<PlayerJumped>().Count();
        seen.Dodges += play.Events.Skip(first).OfType<PlayerDodged>().Count();
    }

    /// <summary>
    /// Plays <see cref="StandFor"/> times the longest threshold of the enemies there, with the player's input from
    /// <paramref name="input"/> (by the tick of the stay), and watches every one of them, tick by tick.
    /// </summary>
    internal void Stand(Play play, Report report, Place place, string where, RoomState room, Seen seen, Func<int, PlayerInput> input)
    {
        var world = play.World;
        var watches = Kinds.SelectMany(kind => kind.All(world).Where(enemy => !IsDead(enemy)).Select(enemy => new Watch(kind, enemy, kind.Ticks(world.Balance)))).ToList();
        var inRoom = watches.Where(watch => room.Cells.Contains(Play.Cell(watch.Enemy.Body.Position))).ToList();
        if (inRoom.Count == 0)
        {
            report.Count($"{where}: no enemy in the room (skipped)");
            return;
        }

        var ticks = StandFor * inRoom.Max(watch => watch.Threshold);
        var lastAttack = new Dictionary<int, long>();
        var spot = place with { Name = $"{place.Name} {where}" };
        var turns = new TurnQueue();
        foreach (var watch in watches)
        {
            watch.Restart(world);
        }

        for (var i = 0; i < ticks; i++)
        {
            play.Tick(input(i));
            turns.Note(world);
            foreach (var id in world.Events.Select(Attacker).OfType<int>())
            {
                lastAttack[id] = world.Ticks;
            }

            foreach (var watch in watches)
            {
                Observe(play, report, spot, where, watch, lastAttack, turns);
            }
        }

        foreach (var _ in watches.Where(watch => watch.Enemy is CrossbowSkeleton { State: CrossbowSkeletonState.Cornered }))
        {
            report.Count("crossbow skeleton: with its back to the wall at the end of the stay (by design it does not shoot then)");
        }

        foreach (var watch in watches.Where(watch => watch.WasWatched))
        {
            seen.Watched[watch.Kind.Name] = seen.Watched.GetValueOrDefault(watch.Kind.Name) + 1;
        }
    }

    private void Observe(Play play, Report report, Place place, string where, Watch watch, Dictionary<int, long> lastAttack, TurnQueue turns)
    {
        var world = play.World;
        var enemy = watch.Enemy;
        var at = enemy.Body.Position;
        var hunting = enemy.IsHittable && !world.IsAsleep(enemy) && watch.Kind.Hunts(enemy);
        var prey = hunting ? world.Players.FirstOrDefault(player => !player.IsDead && (watch.Kind.Sees(world, enemy, player) || SameRoom(world, at, player.Position))) : null;
        if (prey is null || lastAttack.GetValueOrDefault(enemy.Id, -1) == world.Ticks)
        {
            watch.Restart(world);
            return;
        }

        watch.Walk(world);
        watch.WasWatched = true;
        var queues = watch.Kind.Queues && Queued(world, enemy, prey, watch.Since, lastAttack);
        watch.Press(world, queues);
        var spell = new StillSpell(watch.Kind.Name, place.Seed, place.Name, enemy.Id, (int)(world.Ticks - watch.Since), watch.Threshold)
        {
            Pressed = watch.Pressed,
        };
        var still = spell.Ticks;
        if (!spell.Hangs)
        {
            // One that waits, pressed or for its turn, is not how near its kind comes to hanging.
            if (!queues && !turns.Awaits(enemy.Id, watch.Since, watch.Threshold))
            {
                _longest.Record(spell);
            }

            return;
        }

        // A ghoul pressed against an enemy that strikes, or a watched one nearer to the player, waits its turn; it
        // does not hang. Counted, so a level where that happens a lot still shows. A bat flies round the others, Gorm is
        // alone.
        if (queues)
        {
            report.Count($"{watch.Kind.Name}: stood {watch.Threshold} ticks pressed against another enemy (not counted as hanging)");
            watch.Restart(world);
            return;
        }

        // It waits for its turn to attack (issue #1889). Not started anew: as soon as the wait is none any more, it hangs.
        if (turns.Awaits(enemy.Id, watch.Since, watch.Threshold))
        {
            Excuse(report, watch, spell);
            return;
        }

        if (!watch.Reported)
        {
            watch.Reported = true;
            var cell = Play.Cell(at);
            var others = Everyone(world).Where(other => other != enemy && !IsDead(other)).Select(other => Play.Distance(other.Body.Position, at)).DefaultIfEmpty(float.PositiveInfinity).Min();
            report.Finding(string.Create(CultureInfo.InvariantCulture,
                $"{play.Context} ({where}): {watch.Kind.Name} {enemy.Id} hangs from tick {watch.Since} to {world.Ticks}: no new ground (within {watch.Kind.Radius:0.00} m of where it had been) for {still} ticks without an attack, state {watch.Kind.State(enemy)}, at ({at.X:0.00}, {at.Y:0.00}, {at.Z:0.00}) cell {cell.X},{cell.Z}, player at ({prey.Position.X:0.00}, {prey.Position.Z:0.00}) {Play.Distance(prey.Position, at):0.00} m away, {(float.IsInfinity(others) ? "no other enemy" : "next enemy " + others.ToString("0.00", CultureInfo.InvariantCulture) + " m away")}"));
        }
    }

    // Counted once per spell, so a level where that happens a lot still shows, and the longest one of the run is named.
    private void Excuse(Report report, Watch watch, StillSpell spell)
    {
        if (!watch.Excused)
        {
            watch.Excused = true;
            report.Count($"{watch.Kind.Name}: stood {watch.Threshold} ticks or more waiting for its turn to attack (not counted as hanging)");
        }

        if (!_longestWait.TryGetValue(spell.Kind, out var longest) || spell.Ticks > longest.Ticks)
        {
            _longestWait[spell.Kind] = spell;
        }
    }

    private static bool IsDead(ITarget enemy) => enemy switch
    {
        Ghoul ghoul => ghoul.IsDead,
        Bat bat => bat.IsDead,
        CryptWarden warden => warden.IsDead,
        CrossbowSkeleton skeleton => skeleton.IsDead,
        Gorm gorm => gorm.IsDead,
        _ => !enemy.IsHittable,
    };

    // Every enemy of the world, also the crypt wardens: they are not watched, but a ghoul may queue behind one.
    private static IEnumerable<ITarget> Everyone(GameWorld world) => Kinds.SelectMany(kind => kind.All(world)).Concat(world.CryptWardens);

    /// <summary>The id of the enemy whose attack the event is, else null.</summary>
    internal static int? Attacker(GameEvent ev) => ev switch
    {
        CryptWardenWindUp w => w.WardenId,
        CryptWardenStruck s => s.WardenId,
        CryptWardenRingWindUp w => w.WardenId,
        CryptWardenRingReleased r => r.WardenId,
        CryptWardenSummonWindUp w => w.WardenId,
        CryptWardenSummoned s => s.WardenId,
        _ => Kinds.Select(kind => kind.Attacked(ev)).FirstOrDefault(id => id is not null),
    };

    // It waits its turn behind one of the enemies its body touches (with 5 cm to spare; a bat flying over a ghoul does
    // not touch it) that gives it a reason to (<see cref="Justifies"/>).
    private static bool Queued(GameWorld world, ITarget enemy, Player prey, long since, Dictionary<int, long> lastAttack)
    {
        var body = enemy.Body;
        var own = Play.Distance(body.Position, prey.Position);
        return Everyone(world).Any(other => other != enemy && !IsDead(other)
            && Play.Distance(other.Body.Position, body.Position) < body.Radius + other.Body.Radius + 0.05f
            && other.Body.Position.Y < body.Position.Y + body.Height
            && body.Position.Y < other.Body.Position.Y + other.Body.Height
            && Justifies(own, Nearness(other, prey), lastAttack.TryGetValue(other.Id, out var at) ? at : null, since));
    }

    // How far the touched enemy is from the player, as a reason to wait. Standing nearer counts only for an enemy the
    // mode watches itself: if that one hangs too, it is reported. A crypt warden is not watched - were its place enough,
    // a warden and a ghoul behind it could both hang unreported. It is a reason only once it has attacked.
    private static float Nearness(ITarget other, Player prey) =>
        other is CryptWarden ? float.PositiveInfinity : Play.Distance(other.Body.Position, prey.Position);

    /// <summary>
    /// Whether the touched enemy is a reason to wait: it attacked itself since the waiting one reached new ground or
    /// attacked (<paramref name="since"/>), or it is nearer to the player (<see cref="Nearness"/>). Two ghouls caught at
    /// one edge of which neither strikes are no queue: the one in front has nobody to wait for.
    /// </summary>
    internal static bool Justifies(float ownDistance, float otherDistance, long? otherAttacked, long since) =>
        otherAttacked >= since || otherDistance < ownDistance;

    // Both in the same room (by the cells under their feet).
    private static bool SameRoom(GameWorld world, Vector3 a, Vector3 b)
    {
        var (ca, cb) = (Play.Cell(a), Play.Cell(b));
        return world.Rooms.Any(room => room.Cells.Contains(ca) && room.Cells.Contains(cb));
    }

    /// <summary>Where the bot stands: the seed and the place, e.g. "room 4" or, while it stands, "room 4 at the door".</summary>
    internal readonly record struct Place(int Seed, string Name);

    /// <summary>What one seed has seen: the enemies watched per kind, and what the moving player did.</summary>
    internal sealed class Seen
    {
        public Dictionary<string, int> Watched { get; } = [];

        /// <summary>Ticks in which the moving player was more than a metre from where he started.</summary>
        public int Walked { get; set; }

        public int Jumps { get; set; }

        public int Dodges { get; set; }
    }

    /// <summary>One enemy being watched: the ground it has been on, and since which world tick it has reached no new one.</summary>
    private sealed class Watch(Kind kind, ITarget enemy, int threshold)
    {
        public Kind Kind => kind;

        public ITarget Enemy => enemy;

        public int Threshold => threshold;

        // Places it has been since the last restart, each more than its radius from all the others.
        private readonly List<Vector3> _ground = [];

        public long Since { get; private set; }

        /// <summary>The ticks since <see cref="Since"/> in which it stood pressed against another enemy, waiting its turn.</summary>
        public int Pressed { get; private set; }

        public bool WasWatched { get; set; }

        public bool Reported { get; set; }

        /// <summary>Whether the spell since <see cref="Since"/> has been counted as a wait for its turn.</summary>
        public bool Excused { get; set; }

        public void Restart(GameWorld world)
        {
            _ground.Clear();
            _ground.Add(enemy.Body.Position);
            StartAnew(world);
        }

        /// <summary>Takes in whether it waits in this tick; the tick it starts anew in is no tick of the still spell.</summary>
        public void Press(GameWorld world, bool waits) => Pressed += waits && world.Ticks > Since ? 1 : 0;

        private void StartAnew(GameWorld world)
        {
            Since = world.Ticks;
            Pressed = 0;
            Excused = false;
        }

        /// <summary>Takes in where it is now: more than its radius from everywhere it has been, it starts anew.</summary>
        public void Walk(GameWorld world)
        {
            var at = enemy.Body.Position;
            if (_ground.TrueForAll(place => Play.Distance(at, place) > kind.Radius))
            {
                _ground.Add(at);
                StartAnew(world);
            }
        }
    }
}
