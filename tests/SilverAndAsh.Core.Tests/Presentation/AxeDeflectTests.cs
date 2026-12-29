using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1618: a blow bouncing off the roaring Gorm throws its sparks and clangs when the weapon is seen to arrive - for the
/// axe with its edge and for the silver blade with its point (issue #1583), like their hits (<see cref="HeldBlows"/>, issue #1541), for
/// every other weapon in the tick of the swing.
/// </summary>
public class AxeDeflectTests
{
    private const int TicksToImpact = 8;    // 8.4, in whole ticks, as in HeldBlowsTests
    private const int BladeTicksToImpact = 9;    // 9.17, as in BladeBlowsTests

    private static readonly Balance NoAttacks = Balance.Default with
    {
        Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
    };

    [Theory]
    [InlineData(WeaponKind.HuntersAxe, TicksToImpact)]
    [InlineData(WeaponKind.SilverBlade, BladeTicksToImpact)]
    [InlineData(WeaponKind.Club, 0)]
    [InlineData(WeaponKind.Whip, 0)]
    public void The_sparks_and_the_clang_of_a_blow_that_bounces_off_come_with_the_weapon(WeaponKind weapon, int ticksToImpact)
    {
        var world = BeforeGorm(weapon);
        world.Gorm!.BeginPhase2([]);
        var blows = new HeldBlows(world.Player.Id);
        var sounds = new SoundCues(world.Seed);
        var toImpact = HitStop.SecondsToImpact(weapon, NoAttacks.Melee(weapon).Cooldown);
        var (bounced, shown, heard) = (new List<int>(), new List<int>(), new List<int>());

        for (var tick = 0; tick < 40; tick++)
        {
            var events = Run(world, tick == 0 ? PlayerInput.None with { Melee = true } : PlayerInput.None, 1);
            blows.Read(world, toImpact);
            bounced.AddRange(events.OfType<AttackDeflected>().Select(_ => tick));
            shown.AddRange(blows.Shown.OfType<AttackDeflected>().Select(_ => tick));
            heard.AddRange(sounds.For(world, blows, SoundPack.Pack1, SoundListener.Of(world.Player))
                .Where(cue => cue.Kind == SoundKind.KnifeStoneHit).Select(_ => tick));
        }

        var at = Assert.Single(bounced);
        Assert.Equal([at + ticksToImpact], shown);
        Assert.Equal([at + ticksToImpact], heard);
    }

    [Fact]
    public void Another_players_axe_throws_its_sparks_at_once_in_this_players_picture()
    {
        var blows = new HeldBlows(0);
        var off = new AttackDeflected(7, 1, WeaponKind.HuntersAxe, Vector3.Zero, Vector3.UnitZ);

        blows.Read([off], 100, 0.14f, _ => 100);

        Assert.Equal([off], blows.Shown);
        Assert.Equal([off], blows.Heard);
    }

    [Fact]
    public void A_menu_holds_the_axe_that_will_bounce_off_like_one_that_will_hit()
    {
        // The sparks wait in ticks: without this the axe would arrive in the picture while the world stands still.
        var blows = new HeldBlows(0);

        blows.Read([new AttackDeflected(7, 0, WeaponKind.HuntersAxe, Vector3.Zero, Vector3.UnitZ)], 100, 0.14f, _ => 100);

        Assert.Equal(0f, blows.SecondsOnTheWay(0.016f, worldStands: true));
        Assert.Equal(0.016f, blows.SecondsOnTheWay(0.016f, worldStands: false));
    }

    // In Gorm's hall, the weapon in hand, in reach of him and looking at his middle.
    private static GameWorld BeforeGorm(WeaponKind weapon)
    {
        var world = GormHallWorld(balance: NoAttacks);
        EnterGormHall(world);
        world.Player.EquipMelee(weapon);
        var gorm = world.Gorm!;
        for (var tick = 0; tick < 6 * SimulationClock.TicksPerSecond && Vector3.Distance(world.Player.Position, gorm.Position) > 2.2f; tick++)
        {
            Face(world);
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }

        Face(world);
        return world;
    }

    private static void Face(GameWorld world) =>
        PhotoStudio.Face(world.Player, world.Gorm!.Position + new Vector3(0f, world.Gorm.Body.Height / 2f, 0f));
}
