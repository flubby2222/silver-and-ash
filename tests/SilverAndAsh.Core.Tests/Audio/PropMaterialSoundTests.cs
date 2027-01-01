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
    [InlineData(PropMaterial.Cloth, SoundKind.PropBreakStraw)]   // the nearest there is (issue #1531)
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

    // Issue #1475: until the straw bed breaks, a hit on it sounds like straw that breaks (provisional). A piece of straw that
    // does break gives that sound once, for the break alone - never a second time for the blow.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_blow_on_straw_sounds_once_whether_it_breaks_or_stays(bool breaks)
    {
        var (world, prop) = Before(Lasting(PropMaterial.Straw) with { Breaks = breaks });

        var (events, heard) = Play(world, prop, PlayerInput.None with { Melee = true });

        Assert.Equal(breaks ? 0 : 1, events.Count(entry => entry.Event is PropStruck));
        Assert.Equal(breaks ? 1 : 0, events.Count(entry => entry.Event is PropBroken));
        Assert.Single(heard, entry => entry.Kind == SoundKind.PropBreakStraw);
        Assert.Single(heard, entry => entry.Kind == SoundKind.Blade);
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
    [InlineData(WeaponKind.Whip, SoundKind.WhipHardHit, SoundKind.WhipSwing)]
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

    // Issue #1443, one swing, one hit: with a creature in the same blow only the creature is heard, not the weapon on the stone
    // and not the stone. The club has no hit sound of its own, so nothing stands in for the stone's.
    [Theory]
    [InlineData(WeaponKind.SilverBlade, SoundKind.Blade, false)]
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeHit, false)]
    [InlineData(WeaponKind.Whip, SoundKind.WhipHit, false)]
    [InlineData(WeaponKind.Club, null, true)]
    public void A_swing_that_hits_a_creature_too_leaves_the_stone_silent(WeaponKind weapon, SoundKind? onCreature, bool stoneRings)
    {
        var (heard, events) = SwingAtStoneAndGhoul(weapon);

        Assert.Single(events.OfType<TargetHitBy>());
        Assert.Single(events.OfType<PropStruck>());
        SoundKind[] expected = onCreature is { } hit ? [hit] : [];
        Assert.Equal(expected, heard.Where(kind => SoundBoard.SwingOfHit.ContainsKey(kind)));
        Assert.Equal(stoneRings ? 1 : 0, heard.Count(kind => kind == SoundKind.PropHitStone));
    }

    // Only the swing is one: the pellet of the same tick has its own sound on the stone, whatever the axe has just hit.
    [Fact]
    public void A_shot_on_stone_rings_although_a_swing_of_the_same_tick_hits_a_creature()
    {
        var cues = new SoundCues(1);
        var prop = new Prop(Lasting(PropMaterial.Stone), Start.X, Start.Y);
        var shot = new PropStruck(0, 0, prop, Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol);

        Assert.Empty(cues.For([shot], SoundPack.Pack1));
        // The shot is heard one tick later (PropImpact.ShotTicks), in the tick the axe hits the creature.
        var heard = cues.For([new TargetHitBy(1, 0, Weapon.HuntersAxe)], SoundPack.Pack1).Select(cue => cue.Kind);

        Assert.Equal(new[] { SoundKind.AxeHit, SoundKind.PropHitStone }.Order(), heard.Order());
    }

    // One swing at a low stone and, right beside it, a ghoul that survives it; the sounds as the game asks for them.
    private static (List<SoundKind> Heard, List<GameEvent> Events) SwingAtStoneAndGhoul(WeaponKind weapon)
    {
        var text = string.Join('\n', "#########", "#.......#", "#...P...#", "#...G...#", "#.......#", "#########");

        // The whip's lash is narrow and long: its stone stands farther off, nearly in line with the ghoul.
        var (x, y) = weapon == WeaponKind.Whip ? (9.7f, 8.2f) : (9.75f, 6.2f);
        var stone = new Prop(Lasting(PropMaterial.Stone), x, y);
        var world = new GameWorld(
            LevelParser.Parse(text).WithProps([stone]), 1,
            Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000 } });
        world.Player.EquipMelee(weapon);
        PhotoStudio.Face(world.Player, world.Player.EyePosition + Vector3.UnitZ);
        var (blows, cues, heard, events) = (new HeldBlows(world.Player.Id), new SoundCues(1), new List<SoundKind>(), new List<GameEvent>());
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = tick == 0 });
            events.AddRange(world.Events);
            blows.Read(world, HitStop.SecondsToImpact(weapon, Balance.Default.Melee(weapon).Cooldown));
            heard.AddRange(cues.For(world, blows, SoundPack.Pack1, SoundListener.Of(world.Player)).Where(cue => cue.Volume > 0f).Select(cue => cue.Kind));
        }

        return (heard, events);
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
