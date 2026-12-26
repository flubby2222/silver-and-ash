using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1535: stone, iron, chains, piles of wood and straw sound by their material, as accepted in the listening test
/// of issue #1523. What never breaks reports the hit for that.
/// </summary>
public class PropMaterialSoundTests
{
    private static readonly Vector2 Start = new(9f, 9f);

    private static readonly string Room = string.Join(
        '\n', "#########", "#.......#", "#.......#", "#.......#", "#...P...#", "#.......#", "#.......#", "#.......#", "#########");

    [Theory]
    [InlineData(PropMaterial.Stone, SoundKind.PropHitStone)]
    [InlineData(PropMaterial.Chain, SoundKind.PropHitStone)]
    [InlineData(PropMaterial.Iron, SoundKind.PropHitIron)]
    public void What_never_breaks_sounds_by_its_material_when_struck(PropMaterial material, SoundKind expected)
    {
        var prop = new Prop(Lasting(material), Start.X, Start.Y);

        Assert.Equal(expected, SoundBoard.KindFor(new PropStruck(0, 0, prop, Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol)));
    }

    [Theory]
    [InlineData(PropMaterial.WoodPile, SoundKind.PropBreakWoodPile)]
    [InlineData(PropMaterial.Straw, SoundKind.PropBreakStraw)]
    public void A_pile_of_wood_and_straw_break_with_their_own_sound(PropMaterial material, SoundKind expected)
    {
        var kind = new PropKind("test", "test", PropBody.Box(1.4f, 0.7f, 0.6f), PropAlignment.Free, material);
        var prop = new Prop(kind, Start.X, Start.Y);

        Assert.Equal(expected, SoundBoard.KindFor(new PropBroken(0, 0, prop, Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol)));
    }

    [Fact]
    public void Every_prop_that_stays_has_a_sound_when_struck()
    {
        Assert.All(PropLibrary.Kinds.Where(kind => !kind.Breaks), kind => Assert.NotNull(SoundBoard.KindFor(
            new PropStruck(0, 0, new Prop(kind, 0f, 0f), Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol))));
    }

    [Theory]
    [InlineData(SoundKind.PropHitStone, "treffer-stein")]
    [InlineData(SoundKind.PropHitIron, "treffer-eisen")]
    [InlineData(SoundKind.PropBreakWoodPile, "bruch-sargstapel")]
    [InlineData(SoundKind.PropBreakStraw, "bruch-stroh")]
    public void Each_material_has_its_four_takes(SoundKind kind, string name)
    {
        Assert.Equal(Enumerable.Range(1, 4).Select(take => $"{name}-{take}.wav"), SoundPack.Pack1.Variants(kind));
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade, SoundKind.Blade, SoundKind.BladeSwing)]
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeHardHit, SoundKind.AxeSwing)]
    public void A_blow_on_stone_rings_with_the_weapons_hit_when_the_blade_arrives(WeaponKind weapon, SoundKind hit, SoundKind swing)
    {
        var (world, prop) = Before(Lasting(PropMaterial.Stone));
        world.Player.EquipMelee(weapon);
        var delay = PropImpact.DelayTicks(weapon, world.Balance);

        var (events, heard) = Play(world, prop, PlayerInput.None with { Melee = true });

        var swung = Assert.Single(events, entry => entry.Event is MeleeSwung).Tick;
        Assert.Single(events, entry => entry.Event is PropStruck);
        Assert.Equal(swung + delay, Assert.Single(heard, entry => entry.Kind == SoundKind.PropHitStone).Tick);
        Assert.Equal(swung + delay, Assert.Single(heard, entry => entry.Kind == hit).Tick);
        Assert.DoesNotContain(heard, entry => entry.Kind == swing);
        Assert.Equal(PropCondition.Intact, world.Props[0].Condition);
        Assert.Equal([prop], world.Level.Props);
    }

    [Fact]
    public void A_shot_on_stone_rings_one_tick_after_it_and_leaves_its_mark()
    {
        var (world, prop) = Before(Lasting(PropMaterial.Stone));

        var (events, heard) = Play(world, prop, PlayerInput.None with { Shoot = true });

        var shot = Assert.Single(heard, entry => entry.Kind == SoundKind.Pistol).Tick;
        Assert.Equal(shot + PropImpact.ShotTicks, Assert.Single(heard, entry => entry.Kind == SoundKind.PropHitStone).Tick);
        Assert.Null(Assert.Single(events.Select(entry => entry.Event).OfType<BulletImpact>()).PropId);
        Assert.DoesNotContain(heard, entry => entry.Kind == SoundKind.Blade);
    }

    [Fact]
    public void A_thrown_knife_rings_where_it_arrives()
    {
        var (world, prop) = Before(Lasting(PropMaterial.Stone));
        world.Player.Equip(0, WeaponKind.ThrowingKnives);

        var (events, heard) = Play(world, prop, PlayerInput.None with { Shoot = true });

        var struck = events.Where(entry => entry.Event is PropStruck { Weapon: WeaponKind.ThrowingKnives }).ToList();
        Assert.NotEmpty(struck);
        Assert.Equal(struck.Select(entry => entry.Tick).Distinct(), heard.Where(entry => entry.Kind == SoundKind.PropHitStone).Select(entry => entry.Tick));
    }

    [Fact]
    public void The_candle_stand_rings_like_iron()
    {
        var (world, prop) = Before(PropLibrary.CandleStand);

        var (_, heard) = Play(world, prop, PlayerInput.None with { Melee = true });

        Assert.Single(heard, entry => entry.Kind == SoundKind.PropHitIron);
    }

    // A low stone behind a barrel: the eye does not see its near side. With the barrel gone the same blow reaches it.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void A_barrel_in_front_guards_the_stone_from_the_very_blow_that_breaks_it(bool guarded, int expected)
    {
        var low = new PropKind("slab", "slab", PropBody.Box(0.8f, 0.4f, 0.4f), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };
        var stone = new Prop(low, Start.X, Start.Y + 1.85f);
        var barrel = new Prop(PropLibrary.Barrel, Start.X, Start.Y + 1.05f);
        var world = new GameWorld(LevelParser.Parse(Room).WithProps(guarded ? [barrel, stone] : [stone]), seed: 1);

        var (events, _) = Play(world, barrel, PlayerInput.None with { Melee = true });

        Assert.Equal(guarded ? 1 : 0, events.Count(entry => entry.Event is PropBroken));
        Assert.Equal(expected, events.Count(entry => entry.Event is PropStruck));
    }

    private static PropKind Lasting(PropMaterial material) =>
        new("test", "test", PropBody.Box(0.6f, 0.6f, 1.6f), PropAlignment.Free, material) { Breaks = false };

    // A prop of this kind ahead of the player of an open room, its near side 1 m away.
    private static (GameWorld World, Prop Prop) Before(PropKind kind)
    {
        var prop = new Prop(kind, Start.X, Start.Y + 1f + kind.Body.HalfSize.Y);
        return (new GameWorld(LevelParser.Parse(Room).WithProps([prop]), seed: 1), prop);
    }

    // One press of the button while looking at the middle of `at`, then a second of the game: what happens and what is
    // heard, by the world's tick.
    private static (List<(long Tick, GameEvent Event)> Events, List<(long Tick, SoundKind Kind)> Heard) Play(
        GameWorld world, Prop at, PlayerInput press)
    {
        PhotoStudio.Face(world.Player, new Vector3(at.Centre.X, (at.Foot + at.Top) / 2f, at.Centre.Y));
        var cues = new SoundCues(1);
        var events = new List<(long Tick, GameEvent Event)>();
        var heard = new List<(long Tick, SoundKind Kind)>();
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(tick == 0 ? press : PlayerInput.None);
            events.AddRange(world.Events.Select(gameEvent => (world.Ticks, gameEvent)));
            heard.AddRange(cues.For(world, SoundPack.Pack1, SoundListener.Of(world.Player)).Select(cue => (world.Ticks, cue.Kind)));
        }

        return (events, heard);
    }
}
