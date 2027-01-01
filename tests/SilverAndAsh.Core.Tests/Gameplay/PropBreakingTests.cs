using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Issue #1443: props break under the players' weapons, give a little silver, and what stood on them falls.</summary>
public class PropBreakingTests
{
    // An open room of 7 x 7 cells of 2 m: its floor runs from 2 to 16 both ways.
    private const string Room = """
        #########
        #.......#
        #.......#
        #.......#
        #...P...#
        #.......#
        #.......#
        #.......#
        #########
        """;

    // The same with a ghoul two cells ahead of the player.
    private const string GhoulRoom = """
        #########
        #.......#
        #.......#
        #.......#
        #...P...#
        #.......#
        #...G...#
        #.......#
        #########
        """;

    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly Vector2 Start = new(9f, 9f);

    public static TheoryData<string> OneHitKinds => new("barrel", "pumpkin", "large crate", "medium crate", "small crate", "chair", "bucket", "urn", "jug");

    [Fact]
    public void Every_kind_that_breaks_has_its_number_of_hits()
    {
        var hits = Balance.Default.Props.HitsToBreak;

        foreach (var kind in PropLibrary.Kinds.Where(kind => kind.Breaks))
        {
            Assert.True(hits.Has(kind), $"No hits to break for the {kind.Name}.");
            // Issue #1531: the pew shows its damaged model after the first hit and breaks with the second.
            Assert.Equal(kind == PropLibrary.Table ? 3 : kind == PropLibrary.Pew ? 2 : 1, hits.Of(kind));
        }
    }

    [Theory]
    [MemberData(nameof(OneHitKinds))]
    public void Wood_clay_and_pumpkin_break_under_one_blow(string name)
    {
        var (world, prop) = Before(name);

        var events = Swing(world, Middle(prop));

        var broken = Assert.Single(events.OfType<PropBroken>());
        Assert.Equal(prop, broken.Prop);
        Assert.Equal(WeaponKind.SilverBlade, broken.Weapon);
        Assert.Equal(PropCondition.Broken, world.Props[broken.PropId].Condition);
        Assert.Empty(world.Level.Props);
    }

    [Theory]
    [MemberData(nameof(OneHitKinds))]
    public void Wood_clay_and_pumpkin_break_under_one_shot_and_keep_no_bullet_mark(string name)
    {
        var (world, prop) = Before(name);

        var events = Fire(world, Middle(prop));

        var broken = Assert.Single(events.OfType<PropBroken>());
        Assert.Equal(prop, broken.Prop);
        Assert.Equal(broken.PropId, Assert.Single(events.OfType<BulletImpact>()).PropId);
        Assert.Empty(world.Level.Props);
    }

    [Theory]
    [InlineData(PropMaterial.Stone)]
    [InlineData(PropMaterial.Iron)]
    public void Stone_and_iron_stay_whatever_hits_them(PropMaterial material)
    {
        var kind = material == PropMaterial.Iron
            ? PropLibrary.CandleStand
            : new PropKind("statue", "statue", PropBody.Box(0.6f, 0.6f, 1.6f), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };
        var prop = new Prop(kind, Start.X, Start.Y + 1.3f);
        var world = WorldWith(Balance.Default, prop);

        var events = Swing(world, Middle(prop));
        events.AddRange(Fire(world, Middle(prop)));

        Assert.Null(Assert.Single(events.OfType<BulletImpact>()).PropId);
        Assert.Empty(events.OfType<PropDamaged>());
        Assert.Empty(events.OfType<PropBroken>());
        Assert.Equal([prop], world.Level.Props);
        Assert.Equal(PropCondition.Intact, world.Props[0].Condition);
    }

    [Fact]
    public void A_table_holds_until_the_last_hit_and_shows_its_damage_before()
    {
        var (world, table) = Before("table");

        var first = Swing(world, Middle(table));
        var second = Fire(world, Middle(table));

        var damaged = Assert.Single(first.OfType<PropDamaged>());
        Assert.Equal(1, damaged.Hits);
        Assert.Equal(2, Assert.Single(second.OfType<PropDamaged>()).Hits);
        Assert.Equal(0, Assert.Single(second.OfType<BulletImpact>()).PropId);
        Assert.Equal(PropCondition.Damaged, world.Props[0].Condition);
        Assert.Equal(2, world.Props[0].Marks.Count);
        Assert.Equal([table], world.Level.Props);

        var third = Swing(world, Middle(table));

        Assert.Empty(third.OfType<PropDamaged>());
        Assert.Equal(table, Assert.Single(third.OfType<PropBroken>()).Prop);
        Assert.Empty(world.Level.Props);
    }

    [Fact]
    public void The_pellets_of_one_shot_are_one_hit()
    {
        var (world, table) = Before("table");
        world.Player.Equip(0, WeaponKind.Blunderbuss);

        var events = Fire(world, Middle(table));

        Assert.Equal(1, Assert.Single(events.OfType<PropDamaged>()).Hits);
        Assert.Equal(1, world.Props[0].Hits);
    }

    [Fact]
    public void A_shot_that_meets_two_crates_of_the_stack_breaks_both_and_lets_neither_fall()
    {
        var (world, large, _, small) = BeforeTheStack();
        world.Player.Equip(0, WeaponKind.Blunderbuss);

        // At the edge between the two, on their near side.
        var events = Fire(world, new Vector3(small.Centre.X, small.Foot, large.Ground.Min.Y));

        var broken = events.OfType<PropBroken>().Select(e => e.Prop).ToList();
        Assert.Contains(large, broken);
        Assert.Contains(small, broken);
        Assert.Empty(events.OfType<PropFalling>());
    }

    [Fact]
    public void A_thrown_knife_breaks_a_barrel_and_is_spent_in_it()
    {
        var (world, barrel) = Before("barrel", distance: 4f);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);

        var events = Fire(world, Middle(barrel));

        Assert.Equal(WeaponKind.ThrowingKnives, Assert.Single(events.OfType<PropBroken>()).Weapon);
        Assert.Empty(events.OfType<KnifeStuck>());
        Assert.Empty(world.Level.Props);
    }

    [Fact]
    public void The_way_is_free_in_the_tick_after_it_broke()
    {
        // A crate across a corridor of one cell: nobody gets past it until it is gone.
        var crate = new Prop(PropLibrary.LargeCrate, 3f, 5f);
        var wide = new Prop(PropLibrary.LargeCrate, 2.35f, 5f);
        var other = new Prop(PropLibrary.LargeCrate, 3.65f, 5f);
        var level = LevelParser.Parse("###\n#P#\n#.#\n#.#\n#.#\n###").WithProps([crate, wide, other]);
        var world = new GameWorld(level);
        var walk = PlayerInput.None with { Move = new Vector2(0f, 1f) };
        PhotoStudio.Face(world.Player, new Vector3(3f, world.Player.EyePosition.Y, 9f));
        RunTicks(world, walk, 2 * Second);
        Assert.True(world.Player.Position.Z < 5f, $"Walked through: z = {world.Player.Position.Z}.");

        foreach (var prop in new[] { crate, wide, other })
        {
            Swing(world, Middle(prop));
        }

        Assert.Empty(world.Level.Props);
        PhotoStudio.Face(world.Player, new Vector3(3f, world.Player.EyePosition.Y, 9f));
        RunTicks(world, walk, 2 * Second);
        Assert.True(world.Player.Position.Z > 6f, $"Still held: z = {world.Player.Position.Z}.");
    }

    // Large and small stand on each other: one blow takes one of the two, or nothing would ever fall. (The medium crate
    // stands beside them and may go with it.)
    [Theory]
    [InlineData("large crate")]
    [InlineData("small crate")]
    public void A_blow_never_takes_two_crates_that_stand_on_each_other(string name)
    {
        var (world, large, _, small) = BeforeTheStack();
        var (aimed, other) = name == "large crate" ? (large, small) : (small, large);

        var broken = Swing(world, Middle(aimed)).OfType<PropBroken>().Select(e => e.Prop).ToList();

        Assert.Contains(aimed, broken);
        Assert.DoesNotContain(other, broken);
    }

    [Fact]
    public void The_crate_on_the_broken_one_falls_lands_on_the_floor_and_breaks_there()
    {
        var (world, large, medium, small) = BeforeTheStack();
        var fall = Balance.Default.Props;

        PhotoStudio.Face(world.Player, Middle(large));
        var events = new List<GameEvent>();
        for (var tick = 0; tick < Second && !events.OfType<PropFalling>().Any(); tick++)
        {
            world.Tick(PlayerInput.None with { Shoot = tick == 0 });
            events.AddRange(world.Events);
        }

        var falling = Assert.Single(events.OfType<PropFalling>());
        var piece = world.Props[falling.PropId];
        Assert.Equal(small, falling.Fall.From);
        Assert.Equal(0f, falling.Fall.To.Foot);
        Assert.False(piece.IsStanding);
        Assert.Equal([medium], world.Level.Props);
        Assert.Equal(SimulationClock.SecondsToTicks(fall.FallDelay), falling.Fall.DelayTicks);
        Assert.Equal(SimulationClock.SecondsToTicks(fall.FallTime), falling.Fall.FallTicks);

        // It stands again in the tick its fall ends, not before.
        while (world.Ticks < falling.Fall.LandTick - 1)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.NotNull(piece.Fall);
        world.Tick(PlayerInput.None);
        Assert.Equal(falling.Fall.To, Assert.Single(world.Events.OfType<PropLanded>()).Prop);
        Assert.True(piece.IsStanding);
        Assert.Equal(PropCondition.Intact, piece.Condition);
        Assert.Equal([medium, falling.Fall.To], world.Level.Props);
        AssertNothingFloats(world);

        RunTicks(world, PlayerInput.None, Second);      // the pistol is ready again
        Assert.Equal(falling.Fall.To, Assert.Single(Fire(world, Middle(falling.Fall.To)).OfType<PropBroken>()).Prop);
        Assert.Equal([medium], world.Level.Props);
    }

    [Theory]
    [InlineData("medium crate")]
    [InlineData("small crate")]
    public void Each_crate_of_the_stack_breaks_on_its_own_and_an_upper_one_brings_nothing_down(string name)
    {
        var (world, large, medium, small) = BeforeTheStack();
        var target = name == "medium crate" ? medium : small;

        var events = Fire(world, Middle(target));

        Assert.Equal(target, Assert.Single(events.OfType<PropBroken>()).Prop);
        Assert.Empty(events.OfType<PropFalling>());
        AssertNothingFloats(world);
    }

    // The place is chosen when the fall begins; nobody looks again when the crate lands. Who has walked there by then
    // ('G' ghoul, 'B' bat, '.' the player himself) breaks it (issue #1737; before, it pushed them aside): he stands free, was
    // not moved, and the enemy still gets at the player. In the open and where the crate lands beside a wall with no room
    // for a body in between.
    [Theory]
    [InlineData('.', 4)]
    [InlineData('.', 7)]
    [InlineData('G', 4)]
    [InlineData('G', 7)]
    [InlineData('B', 4)]
    [InlineData('B', 7)]
    public void Who_stands_where_the_crate_lands_breaks_it_and_goes_on(char who, int column)
    {
        var landings = 0;
        foreach (var x in new[] { -0.3f, -0.1f, 0f, 0.1f, 0.3f })
        {
            foreach (var z in new[] { -0.3f, -0.1f, 0f, 0.1f, 0.3f })
            {
                landings += LandOn(who, column, new Vector2(x, z)) ? 1 : 0;
            }
        }

        Assert.True(landings >= 10, $"Only {landings} places under the crate were free to stand on.");
    }

    // One fall with a body `offset` from the middle of the landing place in the tick before it lands. False if the walls or
    // the other crates leave no room to stand there.
    private static bool LandOn(char who, int column, Vector2 offset)
    {
        var map = Room.Replace("#...P...#", "#" + new string('.', column - 1) + "P" + new string('.', 7 - column) + "#", StringComparison.Ordinal);
        map = map[..10] + "#" + who + map[12..];
        var (world, large, _, _) = BeforeTheStack(map, new Vector2((column * 2f) + 1f, Start.Y), Tough);
        PhotoStudio.Face(world.Player, Middle(large));
        var falling = Run(world, PlayerInput.None with { Shoot = true }, Second, () => world.Props.Any(piece => piece.Fall is not null))
            .OfType<PropFalling>().Single().Fall;
        RunTicks(world, PlayerInput.None, Second, () => world.Ticks == falling.LandTick - 1);

        var enemy = world.Enemies.SingleOrDefault();
        CylinderBody Body() => enemy?.Body ?? world.Player.Body;
        bool Stuck(float slack) =>
            CharacterCollision.Overlaps(world.Level, Body().Position, Body().Radius - slack, Body().Height);

        var spot = new Vector3(falling.To.Centre.X + offset.X, 0f, falling.To.Centre.Y + offset.Y);
        if (enemy is null)
        {
            world.Player.PlaceAt(spot);
        }
        else
        {
            enemy.PlaceAt(spot);
        }

        if (Stuck(0f))
        {
            return false;
        }

        world.Tick(PlayerInput.None);

        // Issue #1737: it breaks on the body - only a bat may have flown on from under it by then - and nobody is in it.
        var broken = world.Events.OfType<PropBroken>().Where(broken => broken.Prop == falling.To && broken.PlayerId is null).ToList();
        if (enemy is not Bat || broken.Count > 0)
        {
            Assert.Single(broken);
            Assert.Empty(world.Events.OfType<PropLanded>());
        }
        else
        {
            Assert.Single(world.Events.OfType<PropLanded>());
        }

        Assert.False(Stuck(0f), $"In something at {Body().Position}, put at {spot}.");
        RunTicks(world, PlayerInput.None, Second / 4);

        Assert.False(Stuck(0.01f), $"Still in something at {Body().Position}, put at {spot}.");
        Assert.True(FlatDistance(spot, Body().Position) < (enemy is null ? 0.001f : 2f), $"Thrown from {spot} to {Body().Position}.");
        if (enemy is null)
        {
            var before = world.Player.Position;
            RunTicks(world, PlayerInput.None with { Move = new Vector2(0f, -1f) }, Second);
            Assert.True(FlatDistance(before, world.Player.Position) > 1f, $"The player cannot walk away from {before}.");
        }
        else
        {
            Assert.NotEmpty(Run(world, PlayerInput.None, 10 * Second, () => world.Player.Health < world.Player.MaxHealth || enemy.IsDead)
                .OfType<PlayerHit>());
        }

        return true;
    }

    // The blow goes north (+Z): the left of the one who struck is +X.
    [Theory]
    [InlineData("#########", 1f, 0f)]       // open: to the left
    [InlineData("left", -1f, 0f)]           // wall on the left: to the right
    [InlineData("both", 0f, 1f)]            // walls on both sides: ahead
    public void A_falling_crate_looks_for_room_beside_the_blow(string walls, float x, float z)
    {
        var centre = new Vector2(Start.X, 11f);
        var from = new Prop(PropLibrary.SmallCrate, centre.X, centre.Y, 0.7f);
        var blocks = new List<Prop>();
        if (walls is "left" or "both")
        {
            blocks.Add(new Prop(PropLibrary.LargeCrate, centre.X + 0.9f, centre.Y));
        }

        if (walls is "both")
        {
            blocks.Add(new Prop(PropLibrary.LargeCrate, centre.X - 0.9f, centre.Y));
        }

        var level = LevelParser.Parse(Room).WithProps(blocks);

        var to = PropLanding.Of(level, from, Vector3.UnitZ, 0.8f, [], [], new HashSet<(int X, int Z)>());

        Assert.Equal(centre.X + (x * 0.8f), to.Centre.X, 0.001f);
        Assert.Equal(centre.Y + (z * 0.8f), to.Centre.Y, 0.001f);
        Assert.Equal(0f, to.Foot);
    }

    [Fact]
    public void Without_room_around_it_a_crate_drops_onto_what_is_below()
    {
        // Figures all round: there is no free spot, so it comes straight down - here onto a lower crate.
        var from = new Prop(PropLibrary.SmallCrate, 9f, 11f, 1.31f);
        var level = LevelParser.Parse(Room).WithProps([new Prop(PropLibrary.MediumCrate, 9f, 11f)]);
        Vector2[] ways = [new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f)];
        var bodies = ways.Select(way => new CylinderBody(new Vector3(9f + (way.X * 0.8f), 0f, 11f + (way.Y * 0.8f)), 0.35f, 1.8f)).ToList();

        var to = PropLanding.Of(level, from, Vector3.UnitZ, 0.8f, bodies, [], new HashSet<(int X, int Z)>());

        Assert.Equal(from.Centre, to.Centre);
        Assert.Equal(PropLibrary.MediumCrate.Body.Height, to.Foot, 0.001f);
    }

    [Fact]
    public void A_crate_does_not_come_down_in_a_wall_or_a_doorway()
    {
        // A corridor along Z: no room to either side, and the cell ahead is kept free for a door.
        var level = LevelParser.Parse("###\n#P#\n#.#\n#.#\n###");
        var from = new Prop(PropLibrary.SmallCrate, 3f, 5.6f, 0.7f);

        var open = PropLanding.Of(level, from, Vector3.UnitZ, 0.8f, [], [], new HashSet<(int X, int Z)>());
        var closed = PropLanding.Of(level, from, Vector3.UnitZ, 0.8f, [], [], new HashSet<(int X, int Z)> { (1, 3) });

        Assert.Equal(6.4f, open.Centre.Y, 0.001f);
        Assert.Equal(4.8f, closed.Centre.Y, 0.001f);
    }

    [Fact]
    public void Silver_is_the_same_for_the_same_seed_in_whatever_order_they_break()
    {
        var balance = Balance.Default with
        {
            Props = Balance.Default.Props with { SilverChances = SilverChanceOfEveryKind(0.5f), SilverMin = 1, SilverMax = 9 },
        };

        var forward = SilverOfEach(balance, seed: 7, backwards: false);
        var backward = SilverOfEach(balance, seed: 7, backwards: true);
        var others = Enumerable.Range(1, 6).Select(seed => string.Join(",", SilverOfEach(balance, seed, backwards: false))).Distinct().Count();

        Assert.Equal(forward, backward);
        Assert.True(forward.Distinct().Count() > 1, "Every urn held the same.");
        Assert.True(others > 1, "Every seed gave the same silver.");
    }

    [Fact]
    public void Silver_is_in_few_of_them()
    {
        var finds = Enumerable.Range(1, 40).Sum(seed => SilverOfEach(Balance.Default, seed, backwards: false).Count(amount => amount > 0));

        var expected = 40 * 6 * Balance.Default.Props.SilverChances.Urn;
        Assert.InRange(finds, expected / 2f, expected * 1.5f);      // about one in four (issue #1814)
    }

    [Fact]
    public void The_silver_lies_where_the_prop_stood()
    {
        var balance = Balance.Default with
        {
            Props = Balance.Default.Props with { SilverChances = SilverChanceOfEveryKind(1f), SilverMin = 2, SilverMax = 2 },
        };
        var urn = new Prop(PropLibrary.Urn, Start.X, Start.Y + 1.2f);
        var world = WorldWith(balance, urn);

        var events = Swing(world, Middle(urn));

        var silver = Assert.Single(events.OfType<SilverDropped>());
        Assert.Equal(2, silver.Amount);
        Assert.Equal(urn.Centre.X, silver.Position.X, 0.001f);
        Assert.Equal(urn.Centre.Y, silver.Position.Z, 0.001f);
    }

    [Fact]
    public void Neither_a_ghoul_nor_his_blows_break_anything()
    {
        // The ghoul claws at the player from behind a table and a barrel for ten seconds.
        var table = new Prop(PropLibrary.Table, 9f, 10.6f);
        var barrel = new Prop(PropLibrary.Barrel, 10.2f, 9.3f);
        var level = LevelParser.Parse(GhoulRoom).WithProps([table, barrel]);
        var world = new GameWorld(level, balance: Tough);

        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.NotEmpty(events.OfType<PlayerHit>());
        Assert.Empty(events.OfType<PropBroken>());
        Assert.Empty(events.OfType<PropDamaged>());
        Assert.Equal([table, barrel], world.Level.Props);
    }

    [Fact]
    public void A_restart_brings_them_back_whole()
    {
        var (world, table) = Before("table");
        Swing(world, Middle(table));
        var (other, urn) = Before("urn");
        Swing(other, Middle(urn));

        Assert.Equal(PropCondition.Intact, Assert.Single(world.Restarted().Props).Condition);
        var again = other.Restarted();
        Assert.Equal([urn], again.Level.Props);
        Assert.True(Assert.Single(again.Props).IsStanding);
    }

    // The sound of a blow comes from its place: on what stays, what holds and what breaks.
    [Theory]
    [InlineData("candle stand")]
    [InlineData("table")]
    [InlineData("barrel")]
    public void A_blow_is_told_at_the_spot_it_lands_on(string name)
    {
        var (world, prop) = Before(name);

        var hit = Assert.Single(Swing(world, Middle(prop)), told => told is PropStruck or PropDamaged or PropBroken);

        var spot = hit switch
        {
            PropStruck struck => struck.Spot,
            PropDamaged damaged => damaged.Spot,
            _ => ((PropBroken)hit).Spot,
        };
        Assert.Equal(spot, hit.Place);
        Assert.InRange(Vector3.Distance(spot, PropStrike.Nearest(prop, spot)), 0f, 0.001f);
    }

    private static GameWorld WorldWith(Balance balance, params Prop[] props) =>
        new(LevelParser.Parse(Room).WithProps(props), balance: balance);

    private static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // A prop of this kind ahead of the player, its near side `distance` m away.
    private static (GameWorld World, Prop Prop) Before(string name, float distance = 1f)
    {
        var kind = Kind(name);
        var prop = new Prop(kind, Start.X, Start.Y + distance + kind.Body.HalfSize.Y);
        return (WorldWith(Balance.Default, prop), prop);
    }

    // The stack of the level format (large and medium on the floor, small on the large one) ahead of the player.
    private static (GameWorld World, Prop Large, Prop Medium, Prop Small) BeforeTheStack() =>
        BeforeTheStack(Room, Start, Balance.Default);

    private static (GameWorld World, Prop Large, Prop Medium, Prop Small) BeforeTheStack(string map, Vector2 start, Balance balance)
    {
        var large = new Prop(PropLibrary.LargeCrate, start.X - 0.36f, start.Y + 1.6f);
        var medium = new Prop(PropLibrary.MediumCrate, start.X + 0.34f, start.Y + 1.63f);
        var small = new Prop(PropLibrary.SmallCrate, start.X - 0.38f, start.Y + 1.57f, 0.7f);
        return (new GameWorld(LevelParser.Parse(map).WithProps([large, medium, small]), balance: balance), large, medium, small);
    }

    private static Vector3 Middle(Prop prop) => new(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y);

    // One press of the button for the blade, then time enough for the swing.
    private static List<GameEvent> Swing(GameWorld world, Vector3 at) => Press(world, at, PlayerInput.None with { Melee = true });

    // One press of the button for the ranged weapon, then time enough for the shot or the throw.
    private static List<GameEvent> Fire(GameWorld world, Vector3 at) => Press(world, at, PlayerInput.None with { Shoot = true });

    private static List<GameEvent> Press(GameWorld world, Vector3 at, PlayerInput press)
    {
        PhotoStudio.Face(world.Player, at);
        var events = Run(world, press, 1);
        events.AddRange(Run(world, PlayerInput.None, Second));
        return events;
    }

    private static void AssertNothingFloats(GameWorld world)
    {
        foreach (var piece in world.Props.Where(piece => piece.IsStanding))
        {
            var prop = piece.Prop;
            Assert.True(
                prop.Foot <= 0.001f || world.Level.Props.Any(other => PropStrike.RestsOn(prop, other)),
                $"The {prop.Kind.Name} floats at {prop.Foot} m.");
        }
    }

    // Six urns in a half circle, shot one after the other: the silver of each, in the order of the level.
    private static int[] SilverOfEach(Balance balance, int seed, bool backwards)
    {
        var props = Enumerable.Range(0, 6)
            .Select(i => new Prop(PropLibrary.Urn, Start.X + (3f * MathF.Cos((i + 0.5f) * MathF.PI / 6f)), Start.Y + (3f * MathF.Sin((i + 0.5f) * MathF.PI / 6f))))
            .ToList();
        var world = new GameWorld(LevelParser.Parse(Room).WithProps(props), seed, balance);
        var silver = new int[props.Count];
        foreach (var i in backwards ? Enumerable.Range(0, 6).Reverse() : Enumerable.Range(0, 6))
        {
            var events = Fire(world, Middle(props[i]));
            Assert.Equal(i, Assert.Single(events.OfType<PropBroken>()).PropId);
            silver[i] = events.OfType<SilverDropped>().Sum(dropped => dropped.Amount);
        }

        return silver;
    }
}
