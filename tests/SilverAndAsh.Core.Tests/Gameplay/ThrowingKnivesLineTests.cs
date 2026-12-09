using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Where a knife's line meets a target and how the knives of a world are counted (issue #905: survivors of the Stryker
/// run over ThrownKnife.cs). The knives are driven directly, the way the world calls them once a tick.
/// </summary>
public class ThrowingKnivesLineTests
{
    private static readonly RangedBalance Knives = Balance.Default.ThrowingKnives;
    private static readonly ThrownBalance Flight = Balance.Default.KnifeFlight;
    private static readonly float Step = Flight.Speed * SimulationClock.SecondsPerTick;

    /// <summary>A target of freely placed bodies: what a knife can hit is exactly these.</summary>
    private sealed class Shape(int id, params CylinderBody[] bodies) : ITarget
    {
        public int Id { get; } = id;

        public bool IsHittable => true;

        public CylinderBody Body => bodies[0];

        public IReadOnlyList<CylinderBody> ShotBodies => bodies;

        public HitZone ZoneAt(Vector3 point) => HitZone.Body;

        public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike) => damage;
    }

    [Fact]
    public void Knives_get_ascending_different_numbers()
    {
        var level = LevelParser.Parse("P\n.\n.");
        var thrower = new Player(level, new Random(0));
        var knives = new ThrownKnives();

        var ids = Enumerable.Range(0, 3)
            .Select(_ => knives.Throw(thrower, WeaponKind.ThrowingKnives, thrower.EyePosition, Vector3.UnitZ, Flight, Knives.Range).Id)
            .ToList();

        Assert.Equal(ids.OrderBy(id => id), ids);
        Assert.Equal(3, ids.Distinct().Count());
        Assert.Equal(ids, knives.Flying.Select(knife => knife.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_target_of_two_bodies_on_the_line_is_met_at_the_nearer_one(bool fartherFirst)
    {
        var near = new CylinderBody(new Vector3(0f, 0f, 3f), 0.5f, 1.8f);
        var far = new CylinderBody(new Vector3(0f, 0f, 6f), 0.5f, 1.8f);
        var target = new Shape(0, fartherFirst ? [far, near] : [near, far]);
        var origin = new Vector3(0f, 0.9f, 0f);

        var distance = ThrownKnives.DistanceTo(target, origin, Vector3.UnitZ);

        Assert.Equal(Raycast.AgainstCylinder(origin, Vector3.UnitZ, near)!.Value, distance!.Value);
        Assert.True(distance < Raycast.AgainstCylinder(origin, Vector3.UnitZ, far)!.Value);
    }

    // A point on the surface of a body counts as inside it (the rule "a knife that starts in a body hits it at once"
    // reaches the surface): a knife that a target has just touched is not flown through.
    [Fact]
    public void A_point_on_the_rim_of_a_body_is_inside_it()
    {
        var body = new CylinderBody(new Vector3(1f, 0f, 3f), 0.5f, 1.8f);
        var rim = new Vector3(1.5f, 0.9f, 3f);

        Assert.Equal(0f, ThrownKnives.DistanceTo(new Shape(0, body), rim, Vector3.UnitX));
        Assert.Null(ThrownKnives.DistanceTo(new Shape(0, body), rim + new Vector3(0.01f, 0f, 0f), Vector3.UnitX));
    }

    [Fact]
    public void A_point_at_the_height_of_the_feet_is_inside_the_body()
    {
        var body = new CylinderBody(new Vector3(1f, 0.25f, 3f), 0.5f, 1.8f);
        var feet = new Vector3(1f, body.Position.Y, 3f);

        Assert.Equal(0f, ThrownKnives.DistanceTo(new Shape(0, body), feet, Vector3.UnitX));
        Assert.Null(ThrownKnives.DistanceTo(new Shape(0, body), feet - new Vector3(0f, 0.01f, 0f), Vector3.UnitX));
    }

    [Fact]
    public void A_point_at_the_height_of_the_head_is_inside_the_body()
    {
        var body = new CylinderBody(new Vector3(1f, 0.25f, 3f), 0.5f, 1.75f);
        var top = new Vector3(1f, body.Position.Y + body.Height, 3f);

        Assert.Equal(0f, ThrownKnives.DistanceTo(new Shape(0, body), top, Vector3.UnitX));
        Assert.Null(ThrownKnives.DistanceTo(new Shape(0, body), top + new Vector3(0f, 0.01f, 0f), Vector3.UnitX));
    }

    [Fact]
    public void A_knife_whose_range_ends_exactly_at_a_target_hits_it()
    {
        var level = LevelParser.Parse("P\n.\n.\n.\n.");
        var thrower = new Player(level, new Random(0));
        var origin = thrower.EyePosition;
        var target = new Shape(0, new CylinderBody(new Vector3(origin.X, 0f, origin.Z + 0.1f + 0.5f), 0.5f, 2.5f));
        var reach = ThrownKnives.DistanceTo(target, origin, Vector3.UnitZ)!.Value;
        Assert.True(reach > 0f && reach < Step, "The target must lie within the stretch of the first tick.");

        bool Hits(float range, out List<GameEvent> events)
        {
            var knives = new ThrownKnives();
            events = [];
            knives.Throw(thrower, WeaponKind.ThrowingKnives, origin, Vector3.UnitZ, Flight, range);
            knives.Move(level, [target], (_, _, _) => true, events);
            return events.OfType<KnifeStuck>().Any(stuck => stuck.TargetId == target.Id);
        }

        Assert.True(Hits(reach, out _));
        Assert.False(Hits(MathF.BitDecrement(reach), out var events));
        Assert.DoesNotContain(events, e => e is KnifeStuck);
    }
}
