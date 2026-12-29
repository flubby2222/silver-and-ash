using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The bolts of the crossbow skeletons in the picture (issue #334): told apart from blood bolts, and stuck in the stone.</summary>
public class CrossbowBoltsTests
{
    private static readonly Vector3 Muzzle = new(5f, 1.5f, 5f);

    [Fact]
    public void Only_its_own_projectiles_are_its_own()
    {
        var bolts = new CrossbowBolts();
        Assert.True(bolts.OnEvent(new CrossbowSkeletonShot(7, Muzzle, Vector3.UnitX)));
        Assert.False(bolts.OnEvent(new ProjectileFired(1, new Vector3(9f, 1f, 9f))));     // a bat spits in the same tick
        Assert.True(bolts.OnEvent(new ProjectileFired(2, Muzzle)));
        bolts.Tick([]);

        Assert.False(bolts.OnEvent(new ProjectileImpact(1, Vector3.Zero)));
        Assert.Empty(bolts.Stuck);
        Assert.True(bolts.OnEvent(new ProjectileImpact(2, new Vector3(12f, 1.5f, 5f))));
        Assert.Single(bolts.Stuck);
        Assert.False(bolts.OnEvent(new ProjectileImpact(2, Vector3.Zero)));     // it is over
    }

    [Fact]
    public void A_bolt_that_hits_a_player_or_is_parried_does_not_stick_anywhere()
    {
        var bolts = new CrossbowBolts();
        foreach (var id in new[] { 1, 2 })
        {
            bolts.OnEvent(new CrossbowSkeletonShot(7, Muzzle, Vector3.UnitX));
            bolts.OnEvent(new ProjectileFired(id, Muzzle));
        }

        Assert.True(bolts.OnEvent(new ProjectileHitPlayer(1, 0, Muzzle)));
        Assert.True(bolts.OnEvent(new ProjectileParried(2, 0, Muzzle)));
        Assert.Empty(bolts.Stuck);
        Assert.False(bolts.OnEvent(new ProjectileHitPlayer(3, 0, Muzzle)));
    }

    [Fact]
    public void In_the_stone_only_its_point_is_hidden_and_after_a_while_it_is_gone()
    {
        var bolts = new CrossbowBolts();
        bolts.OnEvent(new CrossbowSkeletonShot(7, Muzzle, Vector3.UnitX));
        bolts.OnEvent(new ProjectileFired(1, Muzzle));
        bolts.OnEvent(new ProjectileImpact(1, new Vector3(12f, 1.5f, 5f)));
        var (point, direction) = Assert.Single(bolts.Stuck);
        var reach = Corners(point, direction).Select(corner => corner.X).ToList();
        Assert.InRange(reach.Max(), 12.08f, 12.12f);
        Assert.True(reach.Min() < 11.6f, "Most of it sticks out.");

        for (var tick = 0; tick < CrossbowBolts.SticksFor; tick++)
        {
            bolts.Tick([]);
        }

        Assert.Single(bolts.Stuck);
        bolts.Tick([]);
        Assert.Empty(bolts.Stuck);
    }

    // Issue #1443: a bolt really flies into a barrel. Issue #334, rule "Bolzen in einem Prop": it goes in the tick in which
    // the barrel is seen to break or to start falling, not in the one of the blow. To fall it stands on a crate that breaks.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_bolt_in_a_prop_goes_with_it_when_it_breaks_or_falls(bool falls)
    {
        var level = LevelParser.Parse("##########\n#P.......#\n##########");
        var foot = falls ? PropLibrary.LargeCrate.Body.Height : 0f;
        var barrel = new Prop(PropLibrary.Barrel, 11f, 3f, foot);
        var other = new Prop(PropLibrary.Barrel, 15f, 3f, foot);
        Prop[] crates = falls ? [new Prop(PropLibrary.LargeCrate, 11f, 3f), new Prop(PropLibrary.LargeCrate, 15f, 3f)] : [];
        var world = new GameWorld(level.WithProps([barrel, other, .. crates]), 1, Balance.Default);
        var origin = new Vector3(7f, foot + 0.5f, 3f);
        var bolts = new CrossbowBolts();
        bolts.OnEvent(new CrossbowSkeletonShot(7, origin, Vector3.UnitX));
        var bolt = world.Fire(origin, Vector3.UnitX, Balance.Default.CrossbowSkeleton.BoltSpeed, 1, Balance.Default.CrossbowSkeleton.BoltRadius, 4f);
        bolts.OnEvent(new ProjectileFired(bolt.Id, origin));
        for (var tick = 0; tick < 60; tick++)
        {
            world.Tick(PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                bolts.OnEvent(gameEvent);
            }
        }

        Assert.Single(bolts.Stuck);
        Assert.False(bolts.OnEvent(Gone(other)));
        Assert.Single(bolts.Stuck);
        TickUntil(SeenToGo());
        Assert.Single(bolts.Stuck);

        Assert.False(bolts.OnEvent(Gone(barrel)));
        Assert.Single(bolts.Stuck);
        var seen = SeenToGo();
        TickUntil(seen - 1);
        Assert.Single(bolts.Stuck);     // the last tick in which the barrel still stands in the picture
        TickUntil(seen);
        Assert.Empty(bolts.Stuck);

        // One blow of the blade on the prop, or on the crate it stands on.
        GameEvent Gone(Prop prop)
        {
            world.HitAtOnce(world.Props.Single(piece => piece.Prop == (falls ? crates.Single(crate => crate.Centre == prop.Centre) : prop)), 1, Vector3.UnitX);
            return falls
                ? world.Events.OfType<PropFalling>().Single(falling => falling.Fall.From == prop)
                : world.Events.OfType<PropBroken>().Single(broken => broken.Prop == prop);
        }

        long SeenToGo() => world.Ticks + PropImpact.DelayTicks(WeaponKind.SilverBlade, world.Balance)
            + (falls ? SimulationClock.SecondsToTicks(world.Balance.Props.FallDelay) : 0);

        void TickUntil(long end)
        {
            while (world.Ticks < end)
            {
                world.Tick(PlayerInput.None);
                bolts.Tick(world);
            }
        }
    }

    // Issue #1443: bolts really fly into a barrel, and the player breaks it. It stands in the picture until the weapon
    // arrives, and so long the bolts are in it. The one in the barrel beside it stays.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    [InlineData(WeaponKind.Pistol)]
    public void All_bolts_in_a_prop_go_when_it_is_seen_to_break_and_none_of_another(WeaponKind weapon)
    {
        var barrel = new Prop(PropLibrary.Barrel, 9f, 10.4f);
        var other = new Prop(PropLibrary.Barrel, 9f, 14f);
        var world = WorldWith(barrel, other);
        FightMode.GiveStartWeapon(world, weapon);
        var bolts = new CrossbowBolts();
        ShootInto(world, bolts, barrel, 0.3f, 0.6f);
        ShootInto(world, bolts, other, 0.5f);
        Assert.Equal(3, bolts.Stuck.Count());

        var broken = Strike<PropBroken>(world, bolts, barrel, weapon);
        Assert.Equal(barrel, broken.Prop);
        var seen = world.Ticks + PropImpact.DelayTicks(weapon, world.Balance);
        Assert.True(seen > world.Ticks, "The weapon arrives later, else this proves nothing.");
        while (world.Ticks < seen)
        {
            Assert.Equal(3, bolts.Stuck.Count());
            Step(world, bolts);
        }

        Assert.InRange(Assert.Single(bolts.Stuck).Point.Z, 13.9f, 14.1f);
    }

    // The blade breaks the large crate: the small one on it starts to fall a little later, and its bolt goes only then.
    [Fact]
    public void A_bolt_in_a_crate_goes_when_that_is_seen_to_fall()
    {
        var large = new Prop(PropLibrary.LargeCrate, 9f, 10.6f);
        var small = new Prop(PropLibrary.SmallCrate, 9f, 10.6f, 0.7f);
        var world = WorldWith(large, small);
        var bolts = new CrossbowBolts();
        ShootInto(world, bolts, large, 0.35f);
        ShootInto(world, bolts, small, 0.93f);
        Assert.Equal(2, bolts.Stuck.Count());

        var fall = Strike<PropFalling>(world, bolts, large, WeaponKind.SilverBlade).Fall;
        Assert.Equal(small, fall.From);
        var breaks = world.Ticks + PropImpact.DelayTicks(WeaponKind.SilverBlade, world.Balance);
        var falls = breaks + fall.DelayTicks;
        Assert.True(falls > breaks && breaks > world.Ticks);
        while (world.Ticks < falls)
        {
            Assert.Equal(world.Ticks < breaks ? 2 : 1, bolts.Stuck.Count());
            Step(world, bolts);
        }

        Assert.Empty(bolts.Stuck);
    }

    // Issue #1737: a dash is at the prop when it breaks it, so what stuck in it goes in that very tick - and what stuck in
    // the crate on top when that starts to fall. The bolt in the barrel beside them stays.
    [Fact]
    public void Bolts_go_at_once_with_what_a_dash_breaks_and_with_what_falls_from_it()
    {
        var large = new Prop(PropLibrary.LargeCrate, 9f, 10.6f);
        var small = new Prop(PropLibrary.SmallCrate, 9f, 10.6f, 0.7f);
        var other = new Prop(PropLibrary.Barrel, 9f, 14f);
        var world = WorldWith(large, small, other);
        var bolts = new CrossbowBolts();
        ShootInto(world, bolts, large, 0.35f);
        ShootInto(world, bolts, small, 0.93f);
        ShootInto(world, bolts, other, 0.5f);
        Assert.Equal(3, bolts.Stuck.Count());

        Step(world, bolts, PlayerInput.None with { Jump = true });
        Step(world, bolts);
        for (var press = ForwardDash; !world.Events.OfType<PropBroken>().Any(); press = Forward)
        {
            Assert.Equal(3, bolts.Stuck.Count());
            Assert.True(world.Ticks < 10 * SimulationClock.TicksPerSecond, "The dash broke nothing.");
            Step(world, bolts, press);
        }

        var broken = Assert.Single(world.Events.OfType<PropBroken>());
        Assert.Equal((large, (WeaponKind?)null), (broken.Prop, broken.Weapon));
        Assert.Equal(2, bolts.Stuck.Count());
        var falls = world.Ticks + world.Props[1].Fall!.Value.DelayTicks;
        Assert.True(falls > world.Ticks);
        while (world.Ticks < falls)
        {
            Assert.Equal(2, bolts.Stuck.Count());
            Step(world, bolts);
        }

        Assert.InRange(Assert.Single(bolts.Stuck).Point.Z, 13.9f, 14.1f);
    }

    [Fact]
    public void Nothing_is_left_after_a_change_of_the_level_while_the_blow_is_on_its_way()
    {
        var barrel = new Prop(PropLibrary.Barrel, 9f, 10.4f);
        var other = new Prop(PropLibrary.Barrel, 9f, 14f);
        var world = WorldWith(barrel, other);
        var bolts = new CrossbowBolts();
        ShootInto(world, bolts, barrel, 0.3f, 0.6f);
        ShootInto(world, bolts, other, 0.5f);
        Strike<PropBroken>(world, bolts, barrel, WeaponKind.SilverBlade);
        Step(world, bolts);
        Assert.Equal(3, bolts.Stuck.Count());

        // The next level has no props at all: the numbers of the old ones mean nothing there.
        Step(WorldWith(), bolts);
        Assert.Empty(bolts.Stuck);
    }

    // The player stands at (9, 9) in a room of 7 x 7 cells and looks to +Z, where the props are.
    private static GameWorld WorldWith(params Prop[] props) => new(
        LevelParser.Parse("#########\n#.......#\n#.......#\n#.......#\n#...P...#\n#.......#\n#.......#\n#.......#\n#########").WithProps(props), balance: Balance.Default);

    private static void Step(GameWorld world, CrossbowBolts bolts, PlayerInput? input = null)
    {
        world.Tick(input ?? PlayerInput.None);
        foreach (var gameEvent in world.Events)
        {
            var isItsOwn = bolts.OnEvent(gameEvent);
            Assert.False(isItsOwn && gameEvent is PropBroken or PropFalling, "What breaks concerns others too.");
        }

        bolts.Tick(world);
    }

    // One bolt at each height, from the side, until all of them stick.
    private static void ShootInto(GameWorld world, CrossbowBolts bolts, Prop prop, params float[] heights)
    {
        var values = Balance.Default.CrossbowSkeleton;
        foreach (var height in heights)
        {
            var origin = new Vector3(prop.Centre.X - 3f, height, prop.Centre.Y);
            bolts.OnEvent(new CrossbowSkeletonShot(7, origin, Vector3.UnitX));
            bolts.OnEvent(new ProjectileFired(world.Fire(origin, Vector3.UnitX, values.BoltSpeed, 1, values.BoltRadius, 4f).Id, origin));
        }

        while (world.Projectiles.Count > 0)
        {
            Step(world, bolts);
        }
    }

    // One blow or shot at the middle of the prop, up to the tick of the event it leads to.
    private static T Strike<T>(GameWorld world, CrossbowBolts bolts, Prop prop, WeaponKind weapon)
        where T : GameEvent
    {
        PhotoStudio.Face(world.Player, new Vector3(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y));
        var press = PropImpact.Swings(weapon) ? PlayerInput.None with { Melee = true } : PlayerInput.None with { Shoot = true };
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            Step(world, bolts, tick == 0 ? press : null);
            if (world.Events.OfType<T>().FirstOrDefault() is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"No {typeof(T).Name}.");
    }

    [Fact]
    public void Only_a_crossbow_bolt_draws_its_trail_and_that_from_the_first_tick()
    {
        var bolts = new CrossbowBolts();
        var bolt = new Projectile(1, Muzzle, Vector3.UnitX * 14f, 1, 0.05f, 3f) { Kind = ProjectileKind.CrossbowBolt };
        var blood = new Projectile(2, Muzzle, Vector3.UnitZ * 14f, 1, 0.1f, 3f) { Kind = ProjectileKind.BloodBolt };

        bolts.Tick([blood]);
        Assert.Equal(0, bolts.Trails.Count);
        bolts.Tick([blood, bolt]);
        Assert.Equal(1, bolts.Trails.Count);
    }

    [Theory]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0f, 0f, -1f)]
    [InlineData(-0.6f, 0.4f, 0.69282f)]
    [InlineData(0.3f, -0.9f, 0.316228f)]
    public void It_flies_with_the_point_ahead(float x, float y, float z)
    {
        var direction = Vector3.Normalize(new Vector3(x, y, z));
        var tip = Array.IndexOf([.. CrossbowSkeletonLook.Parts.Select(part => part.Name)], "bolzenspitze");
        var along = Corners(Vector3.Zero, direction).Select(corner => Vector3.Dot(corner, direction)).ToList();
        var ofTip = Corners(Vector3.Zero, direction, tip).Select(corner => Vector3.Dot(corner, direction)).ToList();
        Assert.Equal(along.Max(), ofTip.Max());
        Assert.InRange(along.Max() + along.Min(), -0.1f, 0.1f);     // its middle is where the projectile is
        Assert.All(Corners(Vector3.Zero, direction), corner => Assert.True((corner - (direction * Vector3.Dot(corner, direction))).Length() < 0.12f, "It lies along its way."));
    }

    private static IEnumerable<Vector3> Corners(Vector3 centre, Vector3 direction, int? only = null) =>
        from part in CrossbowBolts.Parts
        where only is null || part == only
        let placed = CrossbowBolts.Place(CrossbowSkeletonBones.Pivots[part], centre, direction)
        from corner in CrossbowSkeletonFilm.Corners[part]
        select placed.Of(corner);
}
