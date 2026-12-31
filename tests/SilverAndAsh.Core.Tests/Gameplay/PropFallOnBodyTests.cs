using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1737: a crate that comes down on a living body breaks on it. Nobody is hurt, staggered or moved - checked against
/// a twin: the same input in a world in which that crate was never there, the same positions after every tick.
/// </summary>
public class PropFallOnBodyTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // A dead end one cell wide: beside and behind the stack are walls, so the upper crates come down where they stood.
    private const string DeadEnd = "###\n#P#\n#.#\n###";

    private static readonly Vector2 StackAt = new(3f, 5.3f);

    private static readonly LevelZero Catacombs = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    private static readonly int DashTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);

    // Silver in every prop; 1 m to any side is into a wall of the dead end, however far a crate flies in the game.
    private static readonly Balance Sure = Tough with
    {
        Props = Balance.Default.Props with { SilverChances = SilverChanceOfEveryKind(1f), FallDistance = 1f },
    };

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void In_a_generated_run_it_moves_nobody_who_is_where_it_comes_down(int seed, bool byDash)
    {
        // By dash: into the stack, then stand still. By blow: break the crate below, then run on.
        var built = Catacombs.Build(seed, Balance.Default);
        var (onThem, wrong) = (0, new List<string>());
        foreach (var (upper, start, ahead) in WaysToAStack(built.Level))
        {
            var where = FormattableString.Invariant($"The crate at {upper.Centre}, going {ahead}");
            var attack = Attack(WorldOf(built, built.Level), start, ahead, byDash);
            wrong.AddRange(attack.Landed.Where(landed => landed.InSomebody).Select(_ => $"{where}, landed in the player"));
            if (!attack.Events.OfType<PropBroken>().Any(broken => broken.PlayerId is null))
            {
                continue;
            }

            onThem++;
            var without = built.Level.WithProps(built.Level.Props.Where(prop => prop != upper));
            var twin = Attack(WorldOf(built, without), start, ahead, byDash);
            var apart = attack.Path.Zip(twin.Path, Vector3.Distance).Max();
            if (apart > 0f)
            {
                wrong.Add(FormattableString.Invariant($"{where}, moved the player by {apart:0.000} m"));
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} times: {string.Join("; ", wrong.Take(4))}");
        Assert.True(onThem > 0, "No crate came down on the player - the test would prove nothing.");
    }

    [Fact]
    public void It_goes_to_pieces_with_its_silver_and_its_sound_and_counts_as_nobodys_hit()
    {
        var stack = Stack(PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var world = InTheDeadEnd(stack);
        var health = world.Player.Health;
        var events = RunUnderTheFall(world, Middle(stack[0]), world.Player);
        var fall = world.Props[1].Fall!.Value;
        Assert.Equal(fall.LandTick - 1, world.Ticks);
        Assert.DoesNotContain(events, told => told is SilverDropped { Place: var place } && place == Foot(stack[1]));

        world.Tick(PlayerInput.None);

        var broken = Assert.Single(world.Events.OfType<PropBroken>());
        Assert.Equal((1, (int?)null, (WeaponKind?)null, fall.To), (broken.PropId, broken.PlayerId, broken.Weapon, broken.Prop));
        Assert.Equal(broken.Spot, broken.Place);
        Assert.True(BodySizes.Player.Radius + 0.001f > Vector2.Distance(Flat(broken.Spot), Flat(world.Player.Position)), "Not where the body is.");
        var away = Vector2.Normalize(fall.To.Centre - Flat(world.Player.Position));
        Assert.True(Vector2.Distance(away, Flat(broken.Direction)) < 0.001f, $"The pieces fly {broken.Direction}, not {away}.");
        Assert.Single(world.Events.OfType<SilverDropped>());
        Assert.DoesNotContain(world.Events, told => told is PropLanded or PropDamaged or PropFalling or PlayerHit);
        Assert.Single(new SoundCues(1).For(world.Events, SoundPack.Pack1), cue => cue.Kind == SoundBoard.KindFor(broken));

        var piece = world.Props[1];
        Assert.Equal((PropCondition.Broken, false, world.Ticks), (piece.Condition, piece.IsStanding, piece.HitTick));
        Assert.Equal(fall.To, piece.Prop);
        Assert.Null(piece.Fall);
        Assert.Null(piece.HitBy);
        Assert.Empty(world.Level.Props);
        Assert.Equal(health, world.Player.Health);
        Assert.False(world.IsLost);
    }

    [Fact]
    public void One_that_would_take_more_hits_breaks_all_the_same()
    {
        var hard = Sure with { Props = Sure.Props with { HitsToBreak = Sure.Props.HitsToBreak with { SmallCrate = 3 } } };
        var stack = Stack(PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var world = InTheDeadEnd(stack, hard);
        Break(world, 0);
        world.Player.PlaceAt(Foot(stack[0]));
        var events = Run(world, PlayerInput.None, Second);

        Assert.Equal(1, Assert.Single(events.OfType<PropBroken>()).PropId);
        Assert.Equal(PropCondition.Broken, world.Props[1].Condition);
    }

    [Fact]
    public void Who_is_down_under_a_low_ceiling_stays_down_when_it_breaks_on_them_and_gets_out()
    {
        // Issue #1758: a dodge takes the player under a ceiling of 1.5 m, where the crates stand.
        var stack = Stack(new Vector2(3f, 7.3f), PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var low = new Cell(false, 0f, 1.5f);
        var level = LevelParser.Parse(DeadEnd.Replace("#.#", "#.#\n#.#", StringComparison.Ordinal)).WithCells([(1, 2, low), (1, 3, low)]).WithProps(stack);
        var world = new GameWorld(level, balance: Sure);
        var player = world.Player;
        world.Tick(ForwardDash);
        Run(world, Forward, Second);
        Assert.True(player.IsDucked && !player.IsDodging);

        Break(world, 0);
        player.PlaceAt(Foot(stack[0]));
        var events = Run(world, PlayerInput.None, Second);

        Assert.Equal((1, (int?)null), Assert.Single(events.OfType<PropBroken>().Select(broken => (broken.PropId, broken.PlayerId))));
        Assert.Equal((Foot(stack[0]), true), (player.Position, player.IsDucked));

        Run(world, PlayerInput.None with { Move = new Vector2(0f, -1f) }, Second);
        Assert.True(player.Position.Z < 4f && !player.IsDucked, $"{player.Position}");
    }

    [Fact]
    public void It_does_nothing_to_an_enemy_under_it()
    {
        var map = DeadEnd.Replace("#P#", "#P#\n#G#", StringComparison.Ordinal);
        var stack = Stack(new Vector2(3f, 7.3f), PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var world = new GameWorld(LevelParser.Parse(map).WithProps(stack), balance: Sure);
        var twin = new GameWorld(LevelParser.Parse(map).WithProps([stack[0]]), balance: Sure);
        Break(world, 0);
        Break(twin, 0);
        var fall = world.Props[1].Fall!.Value;
        var events = new List<GameEvent>();
        for (var i = 0; i < 2 * Second; i++)
        {
            foreach (var each in new[] { world, twin })
            {
                // Under the crate in the tick before it comes down.
                if (each.Ticks == fall.LandTick - 1)
                {
                    each.Ghouls[0].PlaceAt(Foot(fall.To));
                }

                each.Tick(PlayerInput.None);
            }

            events.AddRange(world.Events);
            Assert.Equal(twin.Ghouls[0].Position, world.Ghouls[0].Position);
        }

        Assert.Null(Assert.Single(events.OfType<PropBroken>()).PlayerId);
        Assert.DoesNotContain(events, told => told is GhoulHit or GhoulDied or PropLanded);
        Assert.Equal(twin.Ghouls[0].Health, world.Ghouls[0].Health);
        Assert.False(((IEnemy)world.Ghouls[0]).Stagger.IsActive);
    }

    // Issue #334: the crossbow skeleton is a body like any other. It is awake, aims and shoots all the while:
    // the player is at the other end of a long corridor, too far off for it to run.
    [Fact]
    public void It_does_nothing_to_a_crossbow_skeleton_under_it()
    {
        var map = DeadEnd.Replace("#P#", "#P#\n#.#\n#.#\n#.#\n#.#", StringComparison.Ordinal);
        var stack = Stack(new Vector2(3f, 13.3f), PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        GameWorld With(params Prop[] props) =>
            new(LevelParser.Parse(map).WithProps(props).WithEnemies([], [], null, null, [(1, 5)]), balance: Sure);
        var (world, twin) = (With(stack), With(stack[0]));
        Break(world, 0);
        Break(twin, 0);
        var fall = world.Props[1].Fall!.Value;
        var events = new List<GameEvent>();
        for (var i = 0; i < 2 * Second; i++)
        {
            foreach (var each in new[] { world, twin })
            {
                // Under the crate in the tick before it comes down.
                if (each.Ticks == fall.LandTick - 1)
                {
                    each.CrossbowSkeletons[0].PlaceAt(Foot(fall.To));
                }

                each.Tick(PlayerInput.None);
            }

            events.AddRange(world.Events);
            var (skeleton, untouched) = (world.CrossbowSkeletons[0], twin.CrossbowSkeletons[0]);
            Assert.Equal((untouched.Position, untouched.Health), (skeleton.Position, skeleton.Health));
            Assert.False(skeleton.Stagger.IsActive);
            Assert.Equal(twin.Events.OfType<CrossbowSkeletonShot>(), world.Events.OfType<CrossbowSkeletonShot>());
        }

        var broken = Assert.Single(events.OfType<PropBroken>());
        Assert.Equal((1, (int?)null), (broken.PropId, broken.PlayerId));
        Assert.Contains(events, told => told is CrossbowSkeletonWindUp);
        Assert.DoesNotContain(events, told => told is CrossbowSkeletonHit or CrossbowSkeletonDied or CrossbowSkeletonBrokeOff or PropLanded);
    }

    // Beside it, on top of where it lies, dead, or still inside the floor: it comes down as ever.
    [Theory]
    [InlineData("beside")]
    [InlineData("above")]
    [InlineData("dead")]
    [InlineData("hidden ghoul")]
    public void It_lands_whole_where_no_living_body_is(string who)
    {
        var map = who == "hidden ghoul" ? DeadEnd.Replace("#P#", "#P#\n#G#", StringComparison.Ordinal) : DeadEnd;
        var stack = Stack(who == "hidden ghoul" ? new Vector2(3f, 7.3f) : StackAt, PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var world = new GameWorld(LevelParser.Parse(map).WithProps(stack), balance: Sure);
        Break(world, 0);
        var fall = world.Props[1].Fall!.Value;
        Run(world, PlayerInput.None, Second, () => world.Ticks == fall.LandTick - 1);
        var under = Foot(fall.To);
        switch (who)
        {
            case "beside":
                world.Player.PlaceAt(under - new Vector3(0f, 0f, fall.To.Kind.Body.HalfSize.Y + BodySizes.Player.Radius + 0.01f));
                break;
            case "above":
                world.Player.PlaceAt(under with { Y = fall.To.Top + 0.1f });
                break;
            case "dead":
                world.Player.PlaceAt(under);
                world.Player.TakeDamage(int.MaxValue, []);
                break;
            default:
                ((IEnemy)world.Ghouls[0]).HideAt(world.Level, under);
                break;
        }

        world.Tick(PlayerInput.None);

        Assert.Equal(fall.To, Assert.Single(world.Events.OfType<PropLanded>()).Prop);
        Assert.Contains(fall.To, world.Level.Props);
        Assert.True(world.Props[1].IsStanding);
    }

    // Two come down at once, one on the other, and the lower one breaks on the player: the upper one falls on from there
    // and needs its time again. Then the same holds: it breaks on whoever is there, else it lands.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_comes_down_on_one_that_breaks_on_a_body_falls_on_in_its_own_time(bool isUnder)
    {
        var stack = Stack(PropLibrary.LargeCrate, PropLibrary.MediumCrate, PropLibrary.SmallCrate);
        var world = InTheDeadEnd(stack);
        RunUnderTheFall(world, Middle(stack[0]), world.Player);
        var second = world.Props[2].Fall!.Value;
        Assert.Equal(world.Props[1].Fall!.Value.LandTick, second.LandTick);
        Assert.Equal(PropLibrary.MediumCrate.Body.Height, second.To.Foot, 0.001f);

        world.Tick(PlayerInput.None);

        Assert.Equal(1, Assert.Single(world.Events.OfType<PropBroken>()).PropId);
        Assert.Empty(world.Events.OfType<PropLanded>());
        var on = Assert.Single(world.Events.OfType<PropFalling>()).Fall;
        Assert.Equal((second.To, world.Ticks), (on.From, on.StartTick));
        Assert.True(on.LandTick > world.Ticks + 10);

        Run(world, PlayerInput.None, Second, () => world.Ticks == on.LandTick - 1);
        world.Player.PlaceAt(isUnder ? Foot(on.To) : new Vector3(3f, 0f, 3f));
        var before = world.Player.Position;
        world.Tick(PlayerInput.None);

        Assert.Equal(isUnder ? [2] : [], world.Events.OfType<PropBroken>().Select(broken => broken.PropId));
        Assert.Equal(isUnder ? [] : [2], world.Events.OfType<PropLanded>().Select(landed => landed.PropId));
        Run(world, PlayerInput.None, Second);
        Assert.Equal(before, world.Player.Position);
    }

    // The world has one player so far; the rule asks all of them.
    [Fact]
    public void Any_player_counts_and_an_enemy_as_well()
    {
        var level = LevelParser.Parse(DeadEnd);
        var crate = new Prop(PropLibrary.SmallCrate, StackAt.X, StackAt.Y);
        var (first, second) = (new Player(level, new Random(0)), new Player(level, new Random(0)));
        first.PlaceAt(new Vector3(3f, 0f, 3f));
        second.PlaceAt(Foot(crate));

        Assert.Equal(second.Body, PropLanding.BodyUnder(crate, [first, second], []));
        Assert.Equal(second.Body, PropLanding.BodyUnder(crate, [second, first], []));
        Assert.Null(PropLanding.BodyUnder(crate, [first], []));

        second.TakeDamage(int.MaxValue, []);
        Assert.Null(PropLanding.BodyUnder(crate, [first, second], []));
    }

    // Breaking them in another order, or on a body, changes the silver of none.
    [Fact]
    public void The_silver_in_it_is_the_same_as_under_a_blow()
    {
        var luck = Sure with { Props = Sure.Props with { SilverMin = 1, SilverMax = 1000 } };
        var stack = Stack(PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var (onABody, underABlow) = (InTheDeadEnd(stack, luck), InTheDeadEnd(stack, luck));
        RunUnderTheFall(onABody, Middle(stack[0]), onABody.Player);
        onABody.Tick(PlayerInput.None);
        Break(underABlow, 1);

        Assert.Equal(
            Assert.Single(underABlow.Events.OfType<SilverDropped>()).Amount,
            Assert.Single(onABody.Events.OfType<SilverDropped>()).Amount);
    }

    private sealed record Attacked(List<Vector3> Path, List<GameEvent> Events, List<(Prop Prop, bool InSomebody)> Landed);

    private static Attacked Attack(GameWorld world, Vector3 start, Vector2 ahead, bool byDash)
    {
        var result = new Attacked([], [], []);
        void Tick(PlayerInput input)
        {
            world.Tick(input);
            result.Path.Add(world.Player.Position);
            result.Events.AddRange(world.Events);
            result.Landed.AddRange(world.Events.OfType<PropLanded>().Select(landed =>
                (landed.Prop, landed.Prop.Overlaps(world.Player.Position, BodySizes.Player.Radius, world.Player.Body.Height, 0f))));
        }

        world.Player.PlaceAt(start);
        var level = byDash ? world.Player.EyePosition.Y : start.Y + (PropLibrary.LargeCrate.Body.Height / 2f);
        PhotoStudio.Face(world.Player, new Vector3(start.X + (2f * ahead.X), level, start.Z + (2f * ahead.Y)));
        if (byDash)
        {
            Tick(PlayerInput.None with { Jump = true });
            Tick(PlayerInput.None);
            Tick(ForwardDash);
        }
        else
        {
            Tick(PlayerInput.None with { Melee = true });
        }

        for (var i = 0; i < 2 * Second; i++)
        {
            Tick(!byDash || i < DashTicks ? Forward : PlayerInput.None);
        }

        return result;
    }

    // To every stack of the level from the middle of each cell beside it that is free: the crate on top, start and direction.
    private static IEnumerable<(Prop Upper, Vector3 Start, Vector2 Ahead)> WaysToAStack(Level level)
    {
        foreach (var upper in level.Props.Where(prop => level.Props.Any(other => PropStrike.RestsOn(prop, other))))
        {
            var (x, z) = Level.ToGrid(upper.Centre.X, upper.Centre.Y);
            foreach (var ahead in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
            {
                var (besideX, besideZ) = (x - (int)ahead.X, z - (int)ahead.Y);
                var start = level.CellCenter(besideX, besideZ);
                if (!level[besideX, besideZ].IsSolid && start.Y == level.CellCenter(x, z).Y
                    && !level.Solids.Any(solid => solid.Overlaps(start, BodySizes.Player.Radius, BodySizes.Player.Height, 0f)))
                {
                    yield return (upper, start, ahead);
                }
            }
        }
    }

    private static GameWorld WorldOf(GeneratedLevel built, Level level) =>
        new(level, built.Seed, Balance.Default, built.Doors, built.Rooms, built.Chests, built.Well, built.Teleporters) { PlayersCannotDie = true };

    private static GameWorld InTheDeadEnd(Prop[] stack, Balance? balance = null)
    {
        var world = new GameWorld(LevelParser.Parse(DeadEnd).WithProps(stack), balance: balance ?? Sure);
        world.Player.PlaceAt(new Vector3(3f, 0f, 4f));
        return world;
    }

    // One shot at this point, then forward to where the stack stood, up to the tick before the first crate comes down.
    private static List<GameEvent> RunUnderTheFall(GameWorld world, Vector3 at, Player player)
    {
        PhotoStudio.Face(player, at);
        var events = Run(world, PlayerInput.None with { Shoot = true }, Second, () => world.Props.Any(piece => piece.Fall is not null));
        var fall = world.Props.First(piece => piece.Fall is not null).Fall!.Value;
        events.AddRange(Run(world, Forward, Second, () => world.Ticks == fall.LandTick - 1 || player.Position.Z > 4.9f));
        events.AddRange(Run(world, PlayerInput.None, Second, () => world.Ticks == fall.LandTick - 1));
        Assert.True(player.Position.Z > 4.9f, $"Not under the crate, but at {player.Position}.");
        return events;
    }

    // Whatever it takes, at once: the prop of this number breaks.
    private static void Break(GameWorld world, int id) => world.HitAtOnce(world.Props[id], world.Props[id].HitsToBreak, Vector3.UnitZ);

    private static Prop[] Stack(params PropKind[] kinds) => Stack(StackAt, kinds);

    // These kinds standing on one another here, the first on the floor.
    private static Prop[] Stack(Vector2 centre, params PropKind[] kinds)
    {
        var (stack, foot) = (new List<Prop>(), 0f);
        foreach (var kind in kinds)
        {
            stack.Add(new Prop(kind, centre.X, centre.Y, foot));
            foot = stack[^1].Top;
        }

        return [.. stack];
    }

    private static Vector2 Flat(Vector3 point) => new(point.X, point.Z);

    private static Vector3 Foot(Prop prop) => new(prop.Centre.X, prop.Foot, prop.Centre.Y);

    private static Vector3 Middle(Prop prop) => new(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y);
}
