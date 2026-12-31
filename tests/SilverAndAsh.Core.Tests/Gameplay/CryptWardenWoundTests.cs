using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The weak spot of the crypt warden (issue #1802): a hit into the open wound on his back is critical, everything else on him is
/// as before, and a hit on his armoured front says so. Every attack is a player's own: aimed by the view, dealt by a tick of the world.
/// </summary>
public class CryptWardenWoundTests
{
    private static readonly Balance Sturdy = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 100_000 },
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 100_000 },
    };

    private static readonly WeaponKind[] AllGuns = [WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives];
    private static readonly WeaponKind[] AllBlades = [WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip];

    public static TheoryData<WeaponKind> Guns => [.. AllGuns];

    public static TheoryData<WeaponKind> Blades => [.. AllBlades];

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_into_the_wound_is_critical_and_one_into_the_back_beside_it_is_not(WeaponKind gun)
    {
        var (wound, _) = Shoot(gun, 180f, warden => warden.WoundMiddle);

        // At his feet: the pellets of the blunderbuss spread, and one of them may well find the wound from a shot at his back.
        var (back, _) = Shoot(gun, 180f, warden => warden.Position + new Vector3(0f, 0.3f, 0f));

        Assert.Contains(wound, hit => hit.Critical);
        Assert.NotEmpty(back);
        Assert.DoesNotContain(back, hit => hit.Critical);
        Assert.True(wound.Max(hit => hit.Damage) > back.Max(hit => hit.Damage));
    }

    [Fact]
    public void The_wound_is_worth_as_much_as_a_shot_in_the_head_of_another_enemy()
    {
        var (wound, _) = Shoot(WeaponKind.Pistol, 180f, warden => warden.WoundMiddle);
        var head = DamageRules.Standard(Sturdy).Calculate(new Hit(Weapon.Pistol, HitZone.Head, Sturdy.Pistol.Damage));

        Assert.True(head.IsCritical);
        Assert.Equal(head.Amount, Assert.Single(wound).Damage);
    }

    [Theory]
    [MemberData(nameof(Blades))]
    public void A_blow_aimed_at_the_wound_is_critical_and_one_aimed_below_it_is_not(WeaponKind blade)
    {
        var (wound, _) = Strike(blade, 180f, warden => warden.WoundMiddle);
        var (below, _) = Strike(blade, 180f, warden => warden.Position + new Vector3(0f, 0.9f, 0f));

        Assert.True(Assert.Single(wound).Critical);
        Assert.False(Assert.Single(below).Critical);
        Assert.True(wound[0].Damage > below[0].Damage);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(45f)]
    [InlineData(-45f)]
    public void From_the_front_nothing_gets_to_the_wound_through_his_body(float degrees)
    {
        foreach (var gun in AllGuns)
        {
            var (hits, events) = Shoot(gun, degrees, warden => warden.WoundMiddle);

            Assert.NotEmpty(hits);
            Assert.DoesNotContain(hits, hit => hit.Critical);
            Assert.Equal(hits.Count, events.OfType<HitGuarded>().Count());
        }

        foreach (var blade in AllBlades)
        {
            var (hits, events) = Strike(blade, degrees, warden => warden.WoundMiddle);

            Assert.False(Assert.Single(hits).Critical);
            Assert.Single(events.OfType<HitGuarded>());
        }
    }

    [Fact]
    public void When_his_chest_is_turned_farthest_the_armour_still_covers_the_wound_from_the_front()
    {
        // Drawing back he turns his back halfway to a player who stands at the edge of his front: there is a line into the wound, the armour says no.
        var lines = 0;
        foreach (var (ticks, degrees) in from step in Enumerable.Range(4, 8) from side in new[] { 59f, -59f } select (5 * step, side))
        {
            foreach (var melee in new[] { false, true })
            {
                var distance = melee ? 1.6f : 2.5f;
                var look = new Rig(Sturdy, degrees, distance, ticks);
                var (eye, middle) = (look.World.Player.EyePosition, look.Warden.WoundMiddle);
                var across = Vector3.Normalize(Vector3.Cross(middle - eye, Vector3.UnitY));
                foreach (var offset in Enumerable.Range(-8, 17).Select(step => step * 0.025f * across).Where(offset => Zone(look.Warden, eye, middle + offset, melee) == HitZone.Wound))
                {
                    lines++;
                    var rig = new Rig(Sturdy, degrees, distance, ticks);
                    var events = melee ? rig.Strike(WeaponKind.SilverBlade, warden => warden.WoundMiddle + offset) : rig.Shoot(WeaponKind.Pistol, _ => middle + offset);

                    Assert.False(Assert.Single(events.OfType<CryptWardenHit>()).Critical);
                    Assert.Single(events.OfType<HitGuarded>());
                }
            }
        }

        Assert.True(lines > 0, "No line into the wound from the front: the test proves nothing.");
    }

    // Where the rules see a hit from here, without the armour.
    private static HitZone Zone(CryptWarden warden, Vector3 eye, Vector3 at, bool melee)
    {
        var way = Vector3.Normalize(at - eye);
        return melee ? warden.ZoneOfBlow(eye, way)
            : Raycast.AgainstCylinder(eye, way, warden.Body) is { } body ? warden.ZoneAlong(eye + (body * way), way, 20f) : HitZone.Body;
    }

    [Theory]
    [InlineData(80f)]
    [InlineData(-80f)]
    public void From_his_side_his_armour_does_not_help_him_but_the_wound_is_out_of_reach_too(float degrees)
    {
        var (hits, events) = Shoot(WeaponKind.Pistol, degrees, warden => warden.WoundMiddle);

        var hit = Assert.Single(hits);
        Assert.False(hit.Critical);
        Assert.Equal(Sturdy.Pistol.Damage, hit.Damage);
        Assert.Empty(events.OfType<HitGuarded>());
    }

    [Fact]
    public void Without_his_armour_a_shot_from_the_front_still_does_not_fly_through_him_into_the_wound()
    {
        // The guard alone would hold it off: this is the wound's own rule, that it is hit only from behind.
        var bare = Sturdy with { CryptWarden = Sturdy.CryptWarden with { FrontDamageFactor = 1f } };

        var (shot, events) = Shoot(WeaponKind.Rifle, 0f, warden => warden.WoundMiddle, bare);
        var (blow, _) = Strike(WeaponKind.SilverBlade, 0f, warden => warden.WoundMiddle, bare);

        Assert.False(Assert.Single(shot).Critical);
        Assert.False(Assert.Single(blow).Critical);
        Assert.Empty(events.OfType<HitGuarded>());
    }

    [Fact]
    public void His_head_is_no_weak_spot()
    {
        var (hits, _) = Shoot(WeaponKind.Pistol, 180f, warden => warden.Position + new Vector3(0f, 2.05f, 0f));

        Assert.False(Assert.Single(hits).Critical);
    }

    [Fact]
    public void The_stake_beside_the_wound_does_not_belong_to_it()
    {
        // The stake sticks out up to his shoulder, well above the glow.
        var (hits, _) = Shoot(WeaponKind.Pistol, 180f, warden => warden.WoundMiddle + new Vector3(0f, 0.3f, 0f));

        Assert.False(Assert.Single(hits).Critical);
    }

    [Fact]
    public void A_hit_on_the_front_says_where_it_was_warded_off_and_by_whom()
    {
        var (hits, events) = Shoot(WeaponKind.Pistol, 0f, warden => warden.Position + new Vector3(0f, 1.3f, 0f));

        var guarded = Assert.Single(events.OfType<HitGuarded>());
        Assert.Equal(WeaponKind.Pistol, guarded.Weapon);
        Assert.Equal(1.3f, guarded.Point.Y, 0.1f);
        Assert.Equal(hits[0].WardenId, guarded.TargetId);
        Assert.True(BulletStrikes.IsSparks(guarded));
        Assert.Null(SilverAndAsh.Core.Audio.SoundBoard.KindFor(guarded));
    }

    [Fact]
    public void The_sparks_fly_from_his_front_towards_the_one_who_struck()
    {
        foreach (var melee in new[] { false, true })
        {
            var rig = new Rig(Sturdy, 0f, 1.8f);
            var events = melee ? rig.Strike(WeaponKind.Club, warden => warden.WoundMiddle) : rig.Shoot(WeaponKind.Pistol, warden => warden.WoundMiddle);

            var guarded = Assert.Single(events.OfType<HitGuarded>());
            var toPlayer = Vector3.Normalize((rig.World.Player.Position - rig.Warden.Position) with { Y = 0f });
            Assert.True(Vector3.Dot(guarded.Normal, toPlayer) > 0.9f);
            Assert.Equal(rig.Warden.Body.Radius, Vector3.Dot(guarded.Point - rig.Warden.Position, toPlayer), 0.03f);
        }
    }

    [Fact]
    public void How_far_beside_the_wound_a_blow_may_be_aimed_is_a_number_of_the_balance()
    {
        static Balance With(float margin) => Sturdy with { CryptWarden = Sturdy.CryptWarden with { WoundBlowMargin = margin } };
        var beside = new Vector3(0f, -(WardenWound.Size.Y / 2f) - 0.1f, 0f);

        Assert.False(Assert.Single(Strike(WeaponKind.SilverBlade, 180f, warden => warden.WoundMiddle + beside, With(0f)).Hits).Critical);
        Assert.True(Assert.Single(Strike(WeaponKind.SilverBlade, 180f, warden => warden.WoundMiddle + beside, With(0.2f)).Hits).Critical);

        // A shot knows no margin.
        Assert.False(Assert.Single(Shoot(WeaponKind.Pistol, 180f, warden => warden.WoundMiddle + beside, With(0.2f)).Hits).Critical);
    }

    [Fact]
    public void A_wall_between_shot_and_wound_keeps_the_wound()
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Sturdy);
        warden.Wound.Tick(warden);
        var point = new Vector3(0f, warden.WoundMiddle.Y, -warden.Body.Radius);

        // The shot meets his body and flies on for so many metres until there is stone.
        Assert.Equal(HitZone.Wound, warden.ZoneAlong(point, Vector3.UnitZ, 5f));
        Assert.Equal(HitZone.Body, warden.ZoneAlong(point - new Vector3(0f, 0f, 1f), Vector3.UnitZ, 0.1f));
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade, true)]
    [InlineData(WeaponKind.HuntersAxe, true)]
    [InlineData(WeaponKind.Whip, false)]
    public void The_sparks_of_a_guarded_blow_come_when_its_hit_shows(WeaponKind blade, bool later)
    {
        const float SecondsToImpact = 0.1f;
        var rig = new Rig(Sturdy, 0f, 1.6f);
        var held = new HeldBlows(rig.World.Player.Id);
        rig.World.Player.EquipMelee(blade);
        long? hit = null, sparks = null;
        for (var tick = 0; tick < 20; tick++)
        {
            rig.World.Tick(PlayerInput.None with { Melee = tick == 0 });
            held.Read(rig.World, SecondsToImpact);
            hit ??= held.Shown.OfType<CryptWardenHit>().Any() ? tick : null;
            sparks ??= held.Shown.Any(BulletStrikes.IsSparks) ? tick : null;
        }

        Assert.NotNull(hit);
        Assert.Equal(hit, sparks);
        Assert.Equal(later, hit >= HeldBlows.TicksToImpact(SecondsToImpact));
    }

    [Fact]
    public void A_guarded_hit_throws_sparks_where_it_struck()
    {
        var strikes = new BulletStrikes();
        var guarded = Assert.Single(Shoot(WeaponKind.Pistol, 0f, warden => warden.Position + new Vector3(0f, 1.1f, 0f)).Events.OfType<HitGuarded>());

        strikes.OnEvent(guarded);

        var strike = Assert.Single(strikes.Strikes);
        Assert.True(strike.SparksOnly);
        Assert.Equal(guarded.Point, strike.Point);
        Assert.Equal(guarded.Normal, strike.Normal);
    }

    [Fact]
    public void Only_the_crypt_warden_has_a_wound()
    {
        ITarget ghoul = new Ghoul(1, Vector3.Zero, balance: Sturdy);

        Assert.Equal(HitZone.Body, ghoul.ZoneOfBlow(new Vector3(0f, 1.6f, -1.5f), Vector3.UnitZ));
    }

    private static (List<CryptWardenHit> Hits, List<GameEvent> Events) Shoot(WeaponKind gun, float degrees, Func<CryptWarden, Vector3> at, Balance? balance = null)
    {
        var events = new Rig(balance ?? Sturdy, degrees, 2.5f).Shoot(gun, at);
        return (events.OfType<CryptWardenHit>().ToList(), events);
    }

    private static (List<CryptWardenHit> Hits, List<GameEvent> Events) Strike(WeaponKind blade, float degrees, Func<CryptWarden, Vector3> at, Balance? balance = null)
    {
        var events = new Rig(balance ?? Sturdy, degrees, 1.6f).Strike(blade, at);
        return (events.OfType<CryptWardenHit>().ToList(), events);
    }

    /// <summary>A warden drawing back for his blow - he does not turn then - and a player who has got to <c>degrees</c> off his front.</summary>
    private sealed class Rig
    {
        public Rig(Balance balance, float degrees, float distance, int ticks = 10)
        {
            var hall = string.Join('\n', Enumerable.Range(0, 11).Select(row => row == 4 ? ".....P....." : "..........."));
            World = new GameWorld(LevelParser.Parse(hall).WithEnemies([], [], null, [(5, 5)]), 3, balance);
            RunUntil(World, PlayerInput.None, 60, world => world.CryptWardens[0].State == CryptWardenState.WindingUp);
            RunTicks(World, PlayerInput.None, ticks);
            var way = Vector3.Transform(Warden.Facing, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f));
            World.Player.PlaceAt(Warden.Position + (distance * way));
        }

        public GameWorld World { get; }

        public CryptWarden Warden => World.CryptWardens[0];

        public List<GameEvent> Shoot(WeaponKind gun, Func<CryptWarden, Vector3> at)
        {
            World.Player.Equip(0, gun);
            Aim(at(Warden));

            // A thrown knife is on its way for some ticks.
            return Run(World, PlayerInput.None with { Shoot = true }, 1).Concat(Run(World, PlayerInput.None, 12)).ToList();
        }

        public List<GameEvent> Strike(WeaponKind blade, Func<CryptWarden, Vector3> at)
        {
            World.Player.EquipMelee(blade);
            var events = new List<GameEvent>();
            foreach (var input in new[] { PlayerInput.None with { Melee = true }, PlayerInput.None })
            {
                Aim(at(Warden));
                World.Tick(input);
                events.AddRange(World.Events);
            }

            return events;
        }

        private void Aim(Vector3 at)
        {
            var player = World.Player;
            var to = at - player.EyePosition;
            var yaw = MathF.IEEERemainder(MathF.Atan2(to.X, to.Z) - player.View.YawRadians, MathF.Tau);
            var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) - player.View.PitchRadians;
            player.Look(PlayerInput.None with { Look = new Vector2(-yaw, -pitch) / ControlSettings.MouseSensitivity });
        }
    }
}
