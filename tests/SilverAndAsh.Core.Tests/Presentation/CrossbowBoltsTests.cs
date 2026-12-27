using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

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

    // Issue #1443: a bolt really flies into a barrel.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_bolt_in_a_prop_goes_with_it_when_it_breaks_or_falls(bool falls)
    {
        var level = LevelParser.Parse("##########\n#P.......#\n##########");
        var barrel = new Prop(PropLibrary.Barrel, 11f, 3f, 0f);
        var other = new Prop(PropLibrary.Barrel, 15f, 3f, 0f);
        var world = new GameWorld(level.WithProps([barrel, other]), 1, Balance.Default);
        var origin = new Vector3(7f, 0.5f, 3f);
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
        Assert.False(bolts.OnEvent(Gone(barrel)));
        Assert.Empty(bolts.Stuck);

        GameEvent Gone(Prop prop) => falls
            ? new PropFalling(0, new PropFall(prop, prop, 0, 1, 2))
            : new PropBroken(0, 0, prop, origin, Vector3.UnitX, WeaponKind.Club);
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
