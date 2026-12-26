using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1443: which props a swing reaches - within the range and the angle of the weapon, in front of the eyes and not
/// through a wall -, where it lands on them, and which one of a stack it takes.
/// </summary>
public class PropStrikeTests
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

    private const int Second = SimulationClock.TicksPerSecond;

    // Low enough to look straight at the side of a barrel; every swing here goes along +Z.
    private static readonly Vector3 Eye = new(6f, 0.6f, 3f);

    public static TheoryData<WeaponKind> MeleeWeapons => new(WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip);

    [Theory]
    [MemberData(nameof(MeleeWeapons))]
    public void What_the_swing_is_aimed_at_is_hit_up_to_the_range(WeaponKind weapon)
    {
        var range = Balance.Default.Melee(weapon).Range;
        static Prop CrateAt(float distance) => new(PropLibrary.LargeCrate, Eye.X, Eye.Z + distance + PropLibrary.LargeCrate.Body.HalfSize.Y);

        Assert.True(Reaches(weapon, CrateAt(range - 0.02f), out var spot));
        AssertNear(Eye + new Vector3(0f, 0f, range - 0.02f), spot);
        Assert.False(Reaches(weapon, CrateAt(range + 0.02f), out _));
    }

    // Looking down at the front of a crate: the blow lands there and not at the edge, which is closer to the eyes.
    [Theory]
    [MemberData(nameof(MeleeWeapons))]
    public void It_lands_where_it_was_aimed(WeaponKind weapon)
    {
        var crate = new Prop(PropLibrary.LargeCrate, 6f, 4.35f);
        var eye = new Vector3(6f, 1.6f, 3f);
        var aim = new Vector3(6f, 0.3f, 4f);

        Assert.True(PropStrike.Reaches(LevelWith(crate), eye, aim - eye, crate, Balance.Default.Melee(weapon), out var spot));

        AssertNear(aim, spot);
    }

    [Theory]
    [MemberData(nameof(MeleeWeapons))]
    public void Beside_the_line_of_sight_the_range_counts_too(WeaponKind weapon)
    {
        var blade = Balance.Default.Melee(weapon);

        AssertCone(weapon, blade.Angle * 0.3f, blade.Range - 0.02f, reached: true);
        AssertCone(weapon, blade.Angle * 0.3f, blade.Range + 0.02f, reached: false);
    }

    [Theory]
    [MemberData(nameof(MeleeWeapons))]
    public void Beside_the_line_of_sight_the_angle_of_the_weapon_counts(WeaponKind weapon)
    {
        var blade = Balance.Default.Melee(weapon);

        AssertCone(weapon, (blade.Angle / 2f) - 0.5f, blade.Range * 0.95f, reached: true);
        AssertCone(weapon, (blade.Angle / 2f) + 0.5f, blade.Range * 0.95f, reached: false);
    }

    // The cone begins behind the eyes; what lies in that part of it stands behind the one who strikes.
    [Theory]
    [InlineData(0.05f, true)]
    [InlineData(-0.05f, false)]
    public void Nothing_behind_the_eyes_is_hit_however_wide_the_swing(float ahead, bool reached)
    {
        var spot = Eye + new Vector3(1f, 0f, ahead);

        var barrel = BarrelBehind(spot);
        var halfCircle = Balance.Default.HuntersAxe with { Range = 2f, Angle = 180f };

        Assert.Equal(reached, PropStrike.Reaches(LevelWith(barrel), Eye, Vector3.UnitZ, barrel, halfCircle, out _));
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Whip)]
    public void No_swing_goes_through_a_wall(WeaponKind weapon)
    {
        // The wall is one cell (4 to 6), the barrel right behind it, 2.15 m from the eyes: within reach by itself.
        var blade = Balance.Default.Melee(weapon) with { Range = 3f };
        var barrel = new Prop(PropLibrary.Barrel, 6.05f + PropLibrary.Barrel.Body.HalfSize.X, 3f);
        var eye = new Vector3(3.9f, 0.6f, 3f);
        bool Through(string map) => PropStrike.Reaches(
            LevelParser.Parse(map).WithProps([barrel]), eye, Vector3.UnitX, barrel, blade, out _);

        Assert.False(Through("#####\n#P#.#\n#####"));
        Assert.True(Through("#####\n#P..#\n#####"));
    }

    // The same in play, with the blade: one swing, the crate at the end of its range measured from the eyes.
    [Theory]
    [InlineData(-0.05f, 0f, true)]
    [InlineData(0.05f, 0f, false)]          // too far
    [InlineData(-0.5f, 80f, false)]         // too far to the side
    [InlineData(-0.5f, 180f, false)]        // behind the back
    public void A_swing_breaks_the_crate_only_within_reach(float beyond, float degreesAside, bool breaks)
    {
        var range = Balance.Default.Blade.Range + beyond;
        var eye = new GameWorld(LevelParser.Parse(Room)).Player.EyePosition;
        var kind = PropLibrary.LargeCrate;
        var down = eye.Y - kind.Body.Height;
        var crate = new Prop(kind, eye.X, eye.Z + MathF.Sqrt((range * range) - (down * down)) + kind.Body.HalfSize.Y);
        var world = new GameWorld(LevelWith(crate));

        var way = Vector3.Transform(Middle(crate) - eye, Matrix4x4.CreateRotationY(degreesAside * MathF.PI / 180f));
        var events = Swing(world, eye + way);

        Assert.Single(events.OfType<MeleeSwung>());
        Assert.Equal(breaks ? 1 : 0, events.OfType<PropBroken>().Count());
        Assert.Equal(breaks ? 0 : 1, world.Level.Props.Count);
    }

    // Aimed at the edge of a table, right below the urn at its end: by angle the middle of the urn is closer than the
    // middle of the table, but the line of sight meets the table.
    [Fact]
    public void Of_a_stack_it_takes_the_one_it_is_aimed_at()
    {
        var table = new Prop(PropLibrary.Table, 9.4f, 10.4f);
        var urn = new Prop(PropLibrary.Urn, table.Ground.Min.X + 0.2f, table.Ground.Min.Y + 0.2f, table.Top);
        var world = new GameWorld(LevelWith(table, urn));
        var eye = world.Player.EyePosition;
        var aim = new Vector3(urn.Centre.X, table.Top - 0.05f, table.Ground.Min.Y);
        var way = Vector3.Normalize(aim - eye);
        Assert.Null(PropStrike.AimedAt(eye, way, urn));
        Assert.True(PropStrike.Reaches(world.Level, eye, way, urn, Balance.Default.Blade, out _), "The urn is out of reach.");
        Assert.True(
            Vector3.Dot(way, Vector3.Normalize(Middle(urn) - eye)) > Vector3.Dot(way, Vector3.Normalize(Middle(table) - eye)),
            "The table is closer by angle, too - the test would prove nothing.");

        var events = Swing(world, aim);

        Assert.Equal(table, Assert.Single(events.OfType<PropDamaged>()).Prop);
        Assert.Empty(events.OfType<PropBroken>());
    }

    // Aimed past the stack, at the height of one of the two: it takes that one.
    [Theory]
    [InlineData("large crate")]
    [InlineData("small crate")]
    public void Aimed_past_a_stack_it_takes_the_closer_one(string name)
    {
        var (world, large, small) = Stack(new Vector2(0.6f, 0f));
        var aimed = name == large.Kind.Name ? large : small;
        var eye = world.Player.EyePosition;
        var past = Middle(aimed) - new Vector3(0.6f, 0f, 0f);
        foreach (var prop in new[] { large, small })
        {
            Assert.Null(PropStrike.AimedAt(eye, Vector3.Normalize(past - eye), prop));
            Assert.True(PropStrike.Reaches(world.Level, eye, past - eye, prop, Balance.Default.Blade, out _), $"The {prop.Kind.Name} is out of reach.");
        }

        var broken = Swing(world, past).OfType<PropBroken>().Select(e => e.Prop);

        Assert.Equal([aimed], broken);
    }

    [Fact]
    public void One_swing_breaks_two_beside_each_other_in_the_order_of_the_level()
    {
        var world = new GameWorld(LevelWith(new Prop(PropLibrary.Barrel, 9.4f, 10.4f), new Prop(PropLibrary.Barrel, 8.6f, 10.4f)));

        var events = Swing(world, new Vector3(9f, 0.8f, 10.4f));

        Assert.Equal([0, 1], events.OfType<PropBroken>().Select(broken => broken.PropId));
    }

    // A knife and a blow of the blade in the same tick: it breaks once and gives its silver once.
    [Fact]
    public void A_knife_and_a_blow_in_the_same_tick_break_it_only_once()
    {
        var alone = ThrowAndSwing(null).Single(tick => tick.Events.OfType<PropBroken>().Any());
        Assert.Equal(WeaponKind.ThrowingKnives, alone.Events.OfType<PropBroken>().Single().Weapon);

        var together = 0;
        for (var press = 1; press <= alone.Tick; press++)
        {
            var ticks = ThrowAndSwing(press);
            if (ticks.Single(tick => tick.Events.OfType<MeleeSwung>().Any()).Tick != alone.Tick)
            {
                continue;
            }

            together++;
            var all = ticks.SelectMany(tick => tick.Events).ToList();
            Assert.Single(all.OfType<PropBroken>());
            Assert.Equal(2, Assert.Single(all.OfType<SilverDropped>()).Amount);
            Assert.Equal(alone.Tick, ticks.Single(tick => tick.Events.OfType<PropBroken>().Any()).Tick);
        }

        Assert.True(together > 0, "Blow and knife never came in the same tick - the test would prove nothing.");
    }

    // Throws a knife at an urn in tick 0 and presses the button for the blade in tick `press`: the events of every tick.
    private static List<(int Tick, List<GameEvent> Events)> ThrowAndSwing(int? press)
    {
        var balance = Balance.Default with { Props = Balance.Default.Props with { SilverChance = 1f, SilverMin = 2, SilverMax = 2 } };
        var urn = new Prop(PropLibrary.Urn, 9f, 11f);
        var world = new GameWorld(LevelWith(urn), balance: balance);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        PhotoStudio.Face(world.Player, Middle(urn));
        var ticks = new List<(int Tick, List<GameEvent> Events)>();
        for (var tick = 0; tick < Second; tick++)
        {
            world.Tick(PlayerInput.None with { Shoot = tick == 0, Melee = tick == press });
            ticks.Add((tick, [.. world.Events]));
        }

        return ticks;
    }

    // A barrel whose closest point to the eyes lies `distance` m from them and `degrees` off the axis, seen from the tip
    // of the cone. The line of sight itself misses it.
    private static void AssertCone(WeaponKind weapon, float degrees, float distance, bool reached)
    {
        var behind = Balance.Default.Melee(weapon).ConeStartBehind;
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        var fromTip = (behind * cos) + MathF.Sqrt((distance * distance) - (behind * behind * sin * sin));
        var spot = Eye + new Vector3(fromTip * sin, 0f, (fromTip * cos) - behind);
        var barrel = BarrelBehind(spot);
        Assert.True(spot.Z > Eye.Z, "Behind the eyes - this is about the cone.");
        Assert.Null(PropStrike.AimedAt(Eye, Vector3.UnitZ, barrel));

        Assert.Equal(reached, Reaches(weapon, barrel, out var landed));
        AssertNear(spot, landed);
    }

    // The barrel that has this point of its side closest to the eyes.
    private static Prop BarrelBehind(Vector3 spot)
    {
        var centre = spot + (Vector3.Normalize(spot - Eye) * PropLibrary.Barrel.Body.HalfSize.X);
        return new Prop(PropLibrary.Barrel, centre.X, centre.Z);
    }

    private static bool Reaches(WeaponKind weapon, Prop prop, out Vector3 spot) =>
        PropStrike.Reaches(LevelWith(prop), Eye, Vector3.UnitZ, prop, Balance.Default.Melee(weapon), out spot);

    // A large crate ahead of the player with a small one on it, moved by `offset`.
    private static (GameWorld World, Prop Large, Prop Small) Stack(Vector2 offset)
    {
        var large = new Prop(PropLibrary.LargeCrate, 9f + offset.X, 10.4f + offset.Y);
        var small = new Prop(PropLibrary.SmallCrate, 9f + offset.X, 10.4f + offset.Y, large.Top);
        return (new GameWorld(LevelWith(large, small)), large, small);
    }

    private static Level LevelWith(params Prop[] props) => LevelParser.Parse(Room).WithProps(props);

    private static Vector3 Middle(Prop prop) => new(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y);

    // One press of the button for the blade, then time enough for the swing.
    private static List<GameEvent> Swing(GameWorld world, Vector3 at)
    {
        PhotoStudio.Face(world.Player, at);
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, Second / 2));
        return events;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 0.001f, $"Lands at {actual} instead of {expected}.");
}
