using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Whip and blade never hit a body standing behind the player (issue #1044): the whip's cone has its tip far behind the eyes and is
/// wide next to the player - a bat or a crypt warden at your back must not feel it. A body entirely behind the plane through the eyes does not count. "Behind" is worked out here on its
/// own: where the body stands on the floor, seen from the player along the horizontal looking direction.
/// </summary>
public class MeleeBehindTests
{
    private static readonly Level Field = LevelParser.Parse(string.Join('\n',
        Enumerable.Range(0, 21).Select(row => row == 10 ? "..........P.........." : new string('.', 21))));

    private static readonly Vector3 Eye = new(21f, BodySizes.Player.EyeHeight, 21f);

    private static readonly Balance Still = Balance.Default with
    {
        Bat = Balance.Default.Bat with { MaxHealth = 10_000, SightRange = 0f },
        Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000, SightRange = 0f },
    };

    /// <summary>The bodies of the enemies: radius, height and the heights their feet may be at (a bat hovers).</summary>
    public static TheoryData<string, float, float, float> Bodies => new()
    {
        { "ghoul", BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f },
        { "strong ghoul", BodySizes.Ghoul.Radius * 1.3f, BodySizes.Ghoul.Height * 1.3f, 0f },
        { "crypt warden", BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, 0f },
        { "Gorm", BodySizes.Gorm.Radius, BodySizes.Gorm.Height, 0f },
        { "low bat", BodySizes.Bat.Radius, BodySizes.Bat.Height, 0.6f },
        { "bat at eye height", BodySizes.Bat.Radius, BodySizes.Bat.Height, 1.4f },
        { "high bat", BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.HoverHeight },
    };

    /// <summary>The weapons with a narrow cone and the looking tilts (degrees, up is positive) at which nothing behind may be hit.</summary>
    /// <remarks>
    /// The border is the plane through the eyes square to the looking direction; a body counts only if it is not
    /// entirely behind it. For the whip and the blade that leaves no hit on a body standing behind on the floor, at any
    /// tilt up to 70 degrees. The wide club and axe still hit bodies just beside and behind the plane, as they did before
    /// (the rule only takes hits away) - so they are not part of this test.
    /// </remarks>
    public static TheoryData<WeaponKind, int> Cases()
    {
        var data = new TheoryData<WeaponKind, int>();
        foreach (var tilt in new[] { 0, 20, -20, 45, -45, 70, -70 })
        {
            data.Add(WeaponKind.SilverBlade, tilt);
            data.Add(WeaponKind.Whip, tilt);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void No_melee_weapon_hits_a_body_behind_the_player(WeaponKind weapon, int tilt)
    {
        var values = Balance.Default.Melee(weapon);
        var direction = Looking(tilt);
        var checkedBodies = 0;

        foreach (var (_, radius, height, feet) in Bodies.Select(row => ((string)row[0], (float)row[1], (float)row[2], (float)row[3])))
        {
            foreach (var (aside, behind) in BehindPositions(radius))
            {
                var body = new CylinderBody(new Vector3(Eye.X + aside, feet, Eye.Z - behind), radius, height);
                Assert.False(MeleeStrike.Hits(Field, Eye, direction, body, values),
                    $"{weapon} at {tilt} degrees hit a body (radius {radius}, feet {feet}) {aside} m aside and {behind} m behind.");
                checkedBodies++;
            }
        }

        Assert.True(checkedBodies > 1000, "The test looked at too few positions to prove anything.");
    }

    [Fact]
    public void A_body_just_as_far_ahead_is_still_hit_by_every_weapon()
    {
        // The control for the test above: the same positions, mirrored to the front and straight ahead, are in reach.
        foreach (var weapon in new[] { WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip })
        {
            var values = Balance.Default.Melee(weapon);
            var body = new CylinderBody(new Vector3(Eye.X, 0f, Eye.Z + 1.2f), BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height);

            Assert.True(MeleeStrike.Hits(Field, Eye, Vector3.UnitZ, body, values), $"{weapon} missed a ghoul 1.2 m ahead.");
        }
    }

    [Fact]
    public void A_real_whip_swing_does_not_touch_a_bat_one_metre_behind()
    {
        var world = new GameWorld(LevelParser.Parse("B\n.\n.\nP\n.\n."), 1, Still);
        world.Player.EquipMelee(WeaponKind.Whip);
        var bat = world.Bats[0];
        bat.PlaceAt(world.Player.EyePosition - new Vector3(0f, 0.2f, 1f));

        var events = Swing(world);

        Assert.Equal(Still.Bat.MaxHealth, bat.Health);
        Assert.DoesNotContain(events, e => e is MeleePulled);
    }

    [Fact]
    public void A_real_whip_swing_does_hit_the_bat_when_it_is_in_front()
    {
        var world = new GameWorld(LevelParser.Parse("B\n.\n.\nP\n.\n."), 1, Still);
        world.Player.EquipMelee(WeaponKind.Whip);
        var bat = world.Bats[0];
        bat.PlaceAt(world.Player.EyePosition - new Vector3(0f, 0.2f, -1f));

        Swing(world);

        Assert.True(bat.Health < Still.Bat.MaxHealth, "The whip missed a bat one metre ahead - the test above would prove nothing.");
    }

    [Theory]
    [InlineData(-1.2f, true)]
    [InlineData(1.2f, false)]
    public void A_real_whip_swing_hits_a_crypt_warden_in_front_but_not_behind(float along, bool untouched)
    {
        var rows = string.Join('\n', Enumerable.Range(0, 7).Select(row => row == 3 ? "...P..." : "......."));
        var world = new GameWorld(LevelParser.Parse(rows).WithEnemies([], [], null, [(3, 1)]), 1, Still);
        world.Player.EquipMelee(WeaponKind.Whip);
        var warden = world.CryptWardens[0];
        warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, along));
        var before = warden.Health;

        Swing(world);

        Assert.Equal(untouched, warden.Health == before);
    }

    [Fact]
    public void A_swing_with_blade_parry_does_not_shatter_a_blood_bolt_behind_the_player()
    {
        var world = new GameWorld(LevelParser.Parse(".\n.\n.\nP\n.\n."), 1, Still);
        world.Player.EquipMelee(WeaponKind.Whip);
        world.Player.Take(ItemKind.BladeParry);
        var behind = world.Fire(world.Player.EyePosition - new Vector3(0f, 0f, 1f), -Vector3.UnitZ, 0.1f, 5, 0.1f, 5f);
        var ahead = world.Fire(world.Player.EyePosition + new Vector3(0f, 0f, 1f), Vector3.UnitZ, 0.1f, 5, 0.1f, 5f);

        var events = Swing(world);

        Assert.True(ahead.IsGone, "The swing did not shatter the bolt ahead - the test would prove nothing.");
        Assert.False(behind.IsGone);
        Assert.Single(events.OfType<ProjectileParried>());
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------------

    private static List<GameEvent> Swing(GameWorld world)
    {
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }

    /// <summary>The looking direction, tilted up (positive) or down by <paramref name="tilt"/> degrees, along +Z.</summary>
    private static Vector3 Looking(int tilt)
    {
        var radians = tilt * MathF.PI / 180f;
        return new Vector3(0f, MathF.Sin(radians), MathF.Cos(radians));
    }

    /// <summary>
    /// Floor positions behind the player (aside, behind in metres): further back than 1 cm, as near as the bodies can stand
    /// (player radius plus the body's radius) and out to 4 m, 0.1 m apart.
    /// </summary>
    private static IEnumerable<(float Aside, float Behind)> BehindPositions(float radius)
    {
        for (var aside = -4f; aside <= 4f; aside += 0.1f)
        {
            for (var behind = 0.01f; behind <= 4f; behind += 0.1f)
            {
                if (MathF.Sqrt(aside * aside + behind * behind) >= BodySizes.Player.Radius + radius)
                {
                    yield return (aside, behind);
                }
            }
        }
    }
}
