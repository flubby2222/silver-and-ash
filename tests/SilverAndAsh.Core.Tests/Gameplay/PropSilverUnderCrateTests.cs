using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1856: the crate on a broken one may find no free place and drop straight down, onto the silver that has just
/// fallen out. The silver then lies on top of it, in sight and within a jump - not inside it. The same goes for all else
/// that lies there: consumables, weapons and items.
/// </summary>
public class PropSilverUnderCrateTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly Balance Full = Balance.Default with
    {
        Props = Balance.Default.Props with { SilverChances = SilverChanceOfEveryKind(1f) with { SmallCrate = 0f } },
    };

    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };

    // A passage one cell wide with the stack at (3, 3): walls left, right and ahead, the player behind it. No way for the
    // upper crate to fly aside.
    private static (GameWorld World, Prop Small) Passage()
    {
        var large = new Prop(PropLibrary.LargeCrate, 3f, 3f);
        var small = new Prop(PropLibrary.SmallCrate, 3f, 3f, large.Top);
        var world = new GameWorld(LevelParser.Parse("###\n#.#\n#.#\n#P#\n###").WithProps([large, small]), 1, Full);
        world.Player.PlaceAt(new Vector3(3f, 0f, 4.3f));
        PhotoStudio.Face(world.Player, new Vector3(3f, 0.35f, 3f));
        return (world, small);
    }

    // Where the upper crate comes down in the open room: to the left of the blow.
    private static readonly Vector3 Side = new(7f - Full.Props.FallDistance, 0f, 5f);

    // An open room with the stack at (7, 5) and the finds given, the player behind the stack.
    private static GameWorld OpenRoom(GroundFinds finds)
    {
        var large = new Prop(PropLibrary.LargeCrate, 7f, 5f);
        var small = new Prop(PropLibrary.SmallCrate, 7f, 5f, large.Top);
        var level = LevelParser.Parse("#######\n#.....#\n#.....#\n#.....#\n#..P..#\n#######").WithProps([large, small]);
        var world = new GameWorld(level, 1, Full) { Finds = finds };
        world.Player.PlaceAt(new Vector3(7f, 0f, 6.3f));
        PhotoStudio.Face(world.Player, new Vector3(7f, 0.35f, 5f));
        return world;
    }

    // A blow at the lower crate: the upper one comes down where the find lies. Returns the height of its top.
    private static float BreakTheLower(GameWorld world)
    {
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, Second));
        var landed = Assert.Single(events.OfType<PropLanded>()).Prop;
        Assert.InRange(Vector2.Distance(new Vector2(Side.X, Side.Z), landed.Centre), 0f, 0.01f);
        return landed.Top;
    }

    // Up to a crate with a jump, and no farther: behind it is room to come down again.
    private static List<GameEvent> JumpUpTo(GameWorld world, Vector2 crate)
    {
        var events = Run(world, Forward with { Jump = true }, 1);
        for (var tick = 0; tick < Second && world.Player.Position.Z > crate.Y + 0.2f; tick++)
        {
            events.AddRange(Run(world, Forward, 1));
        }

        events.AddRange(Run(world, PlayerInput.None, Second));
        return events;
    }

    [Theory]
    [InlineData(ConsumableKind.BloodVial)]
    [InlineData(ConsumableKind.ConsecratedAmmo)]
    public void A_consumable_under_a_fallen_crate_lies_on_it_and_is_had_with_a_jump(ConsumableKind kind)
    {
        var world = OpenRoom(new GroundFinds([], [new ExhibitConsumable(kind, Side)], [], []));

        var top = BreakTheLower(world);

        Assert.Equal(Side with { Y = top }, Assert.Single(world.Pickups).Position);
        // A vial is of use to a wounded player only.
        world.Player.TakeDamage(20, []);
        world.Player.PlaceAt(new Vector3(Side.X, 0f, Side.Z + 1.3f));
        Run(world, PlayerInput.None, Second / 2);
        PhotoStudio.Face(world.Player, Side with { Y = world.Player.EyePosition.Y });
        var jump = JumpUpTo(world, new Vector2(Side.X, Side.Z));
        Assert.Equal(kind, Assert.Single(jump.OfType<PickupTaken>()).Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_weapon_or_an_item_under_a_fallen_crate_lies_on_it_and_is_taken_with_F(bool weapon)
    {
        var world = OpenRoom(weapon
            ? new GroundFinds([], [], [new ExhibitWeapon(WeaponKind.Rifle, Side)], [])
            : new GroundFinds([], [], [], [new ExhibitItem(ItemKind.HuntersEye, Side)]));

        var top = BreakTheLower(world);

        var drop = Assert.Single(world.EquipmentDrops);
        Assert.Equal(Side with { Y = top }, drop.Position);
        // From the floor beside the crate: look at it and press F.
        world.Player.PlaceAt(new Vector3(Side.X, 0f, Side.Z + 1.2f));
        Run(world, PlayerInput.None, Second / 2);
        PhotoStudio.Face(world.Player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        Run(world, PlayerInput.None with { Interact = true }, 1);
        Assert.DoesNotContain(drop, world.EquipmentDrops);
    }

    [Fact]
    public void What_lies_beside_a_crate_that_came_down_stays_on_the_floor()
    {
        // A find on every side of the place the upper crate comes down at, a hand's breadth off it, and the silver of the
        // broken crate farther along.
        Vector3[] beside = [Side - (0.4f * Vector3.UnitX), Side + (0.4f * Vector3.UnitX), Side - (0.4f * Vector3.UnitZ), Side + (0.4f * Vector3.UnitZ)];
        var world = OpenRoom(new GroundFinds(
            [], [.. beside.Select(place => new ExhibitConsumable(ConsumableKind.ConsecratedAmmo, place))], [], []));

        BreakTheLower(world);

        Assert.Equal(beside, world.Pickups.Select(pickup => pickup.Position));
        Assert.Equal(0f, Assert.Single(world.SilverPiles).Position.Y);
    }

    [Fact]
    public void A_piece_that_hovers_is_not_lifted()
    {
        var world = OpenRoom(new GroundFinds([], [], [new ExhibitWeapon(WeaponKind.Rifle, Side)], []));
        var drop = Assert.Single(world.EquipmentDrops);
        drop.BeginReveal(chestId: -1, ticks: 0);

        BreakTheLower(world);

        Assert.Equal(Side, drop.Position);
    }

    [Fact]
    public void Silver_in_flight_is_not_laid_on_a_crate_that_comes_down_in_its_way()
    {
        var (world, _) = Passage();
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        for (var tick = 0; tick < Second && world.SilverPiles.Count == 0; tick++)
        {
            events.AddRange(Run(world, PlayerInput.None, 1));
        }

        var silver = Assert.Single(world.SilverPiles);
        var through = new Vector3(3f, 0.1f, 3f);

        // On its way to the player it passes, in every tick, the very place the crate comes down at.
        for (var tick = 0; tick < Second && !events.OfType<PropLanded>().Any(); tick++)
        {
            silver.FlyTowards(through, float.MaxValue);
            events.AddRange(Run(world, PlayerInput.None, 1));
        }

        var landed = Assert.Single(events.OfType<PropLanded>()).Prop;
        Assert.True(landed.Top > through.Y && landed.Overlaps(through, 0.01f, 0.01f, 0f), "The crate misses the silver - the test would prove nothing.");
        Assert.True(silver.IsFlying);
        Assert.InRange(silver.Position.Y, 0f, through.Y);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Silver_under_a_crate_that_dropped_straight_down_lies_on_it_and_is_had_with_a_jump(bool blow)
    {
        var (world, small) = Passage();

        var events = Run(world, blow ? PlayerInput.None with { Melee = true } : PlayerInput.None with { Shoot = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, Second));

        var broken = Assert.Single(events.OfType<PropBroken>());
        Assert.Equal(PropLibrary.LargeCrate, broken.Prop.Kind);
        var landed = Assert.Single(events.OfType<PropLanded>()).Prop;
        Assert.Equal((small.Centre, 0f), (landed.Centre, landed.Foot));
        var pile = Assert.Single(events.OfType<SilverDropped>());
        Assert.Equal(new Vector3(3f, 0f, 3f), pile.Position);
        Assert.Empty(events.OfType<SilverTaken>());
        Assert.Equal(new Vector3(3f, landed.Top, 3f), Assert.Single(world.SilverPiles).Position);

        // It stays there: it does not sink into the crate again.
        Run(world, PlayerInput.None, Second);
        Assert.Equal(landed.Top, Assert.Single(world.SilverPiles).Position.Y);

        var jump = JumpUpTo(world, landed.Centre);

        Assert.Equal(pile.Amount, Assert.Single(jump.OfType<SilverTaken>()).Amount);
    }

    [Fact]
    public void Silver_on_a_crate_comes_down_to_the_floor_when_that_one_is_broken_too()
    {
        var (world, _) = Passage();
        Run(world, PlayerInput.None with { Melee = true }, 1);
        Run(world, PlayerInput.None, 2 * Second);
        var small = Assert.Single(world.Props, piece => piece.IsStanding);

        world.HitAtOnce(small, small.HitsToBreak, -Vector3.UnitZ);
        Run(world, PlayerInput.None, Second);

        Assert.Equal(0f, Assert.Single(world.SilverPiles).Position.Y);
    }
}
