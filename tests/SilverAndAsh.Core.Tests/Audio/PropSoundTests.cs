using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>Issue #1443: the sounds of props that break, taken from the listening test of issue #1458.</summary>
public class PropSoundTests
{
    private static readonly Vector2 Start = new(9f, 9f);

    public static TheoryData<string, SoundKind> Kinds => new()
    {
        { "barrel", SoundKind.PropBreakLargeWood },
        { "table", SoundKind.PropBreakLargeWood },
        { "large crate", SoundKind.PropBreakLargeWood },
        { "medium crate", SoundKind.PropBreakSmallWood },
        { "small crate", SoundKind.PropBreakSmallWood },
        { "chair", SoundKind.PropBreakSmallWood },
        { "bucket", SoundKind.PropBreakSmallWood },
        { "urn", SoundKind.PropBreakClay },
        { "jug", SoundKind.PropBreakClay },
        { "pumpkin", SoundKind.PropBreakSoft },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_breaking_prop_sounds_by_what_it_is_made_of(string name, SoundKind expected)
    {
        var prop = new Prop(Kind(name), Start.X, Start.Y);

        Assert.Equal(expected, SoundBoard.KindFor(new PropBroken(0, 0, prop, Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol)));
    }

    [Fact]
    public void Every_prop_that_breaks_has_a_sound_and_the_stone_and_iron_ones_need_none()
    {
        Assert.All(PropLibrary.Kinds.Where(kind => kind.Breaks), kind => Assert.NotNull(SoundBoard.KindFor(
            new PropBroken(0, 0, new Prop(kind, 0f, 0f), Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol))));
    }

    [Fact]
    public void Each_take_has_four_files()
    {
        foreach (var kind in new[]
        {
            SoundKind.PropBreakLargeWood, SoundKind.PropBreakSmallWood, SoundKind.PropBreakClay, SoundKind.PropBreakSoft,
        })
        {
            Assert.Equal(4, SoundPack.Pack1.Variants(kind).Length);
        }
    }

    [Fact]
    public void A_blow_is_heard_when_the_blade_arrives_with_the_blade_hit_and_no_swing()
    {
        var (world, cues, prop) = Before("barrel");
        var delay = PropImpact.DelayTicks(WeaponKind.SilverBlade, world.Balance);

        var heard = Heard(world, cues, prop, PlayerInput.None with { Melee = true });

        var swung = Assert.Single(heard, entry => entry.Swung).Tick;
        Assert.DoesNotContain(heard, entry => entry.Kind == SoundKind.BladeSwing);
        Assert.Equal(swung + delay, Assert.Single(heard, entry => entry.Kind == SoundKind.PropBreakLargeWood).Tick);
        Assert.Equal(swung + delay, Assert.Single(heard, entry => entry.Kind == SoundKind.Blade).Tick);
    }

    [Fact]
    public void A_shot_is_heard_breaking_one_tick_after_it()
    {
        var (world, cues, prop) = Before("urn");

        var heard = Heard(world, cues, prop, PlayerInput.None with { Shoot = true });

        var shot = Assert.Single(heard, entry => entry.Kind == SoundKind.Pistol).Tick;
        Assert.Equal(shot + PropImpact.ShotTicks, Assert.Single(heard, entry => entry.Kind == SoundKind.PropBreakClay).Tick);
    }

    [Fact]
    public void A_blow_that_only_damages_the_table_sounds_like_the_weapons_hit()
    {
        var (world, cues, prop) = Before("table");

        var heard = Heard(world, cues, prop, PlayerInput.None with { Melee = true });

        Assert.Equal(PropCondition.Damaged, world.Props[0].Condition);
        Assert.Single(heard, entry => entry.Kind == SoundKind.Blade);
        Assert.DoesNotContain(heard, entry => entry.Kind == SoundKind.PropBreakLargeWood);
    }

    // As the game asks for the sounds: the hit on the creature waits for the edge (HeldBlows, issue #1541), the one on the
    // prop as well. One swing, one hit sound - and the barrel still breaks audibly.
    [Theory]
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeHit, SoundKind.AxeSwing)]
    [InlineData(WeaponKind.SilverBlade, SoundKind.Blade, SoundKind.BladeSwing)]
    public void A_swing_that_hits_a_creature_and_a_prop_sounds_the_hit_once(WeaponKind weapon, SoundKind hit, SoundKind swing)
    {
        var text = string.Join('\n', "#########", "#.......#", "#...P...#", "#...G...#", "#.......#", "#########");
        var barrel = new Prop(PropLibrary.Barrel, Start.X + 0.75f, 5f + 1.2f);
        var world = new GameWorld(
            LevelParser.Parse(text).WithProps([barrel]), 1, Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000 } });
        world.Player.EquipMelee(weapon);
        PhotoStudio.Face(world.Player, world.Player.EyePosition + Vector3.UnitZ);
        var (blows, cues, heard, events) = (new HeldBlows(world.Player.Id), new SoundCues(1), new List<SoundKind>(), new List<GameEvent>());
        for (var tick = 0; tick < 14; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = tick == 0 });
            events.AddRange(world.Events);
            blows.Read(world, HitStop.SecondsToImpact(weapon, Balance.Default.Melee(weapon).Cooldown));
            heard.AddRange(cues.For(world, blows, SoundPack.Pack1, SoundListener.Of(world.Player)).Where(cue => cue.Volume > 0f).Select(cue => cue.Kind));
        }

        Assert.Single(events.OfType<TargetHitBy>());
        Assert.Single(events.OfType<PropBroken>());
        Assert.Single(heard, kind => kind == hit);
        Assert.Single(heard, kind => kind == SoundKind.PropBreakLargeWood);
        Assert.DoesNotContain(swing, heard);
    }

    [Fact]
    public void The_same_take_never_comes_twice_in_a_row()
    {
        var cues = new SoundCues(1);
        var prop = new Prop(PropLibrary.Barrel, Start.X, Start.Y);
        var files = new List<string>();
        for (var i = 0; i < 40; i++)
        {
            files.AddRange(cues.For([new PropBroken(0, 0, prop, Vector3.Zero, Vector3.UnitZ, WeaponKind.Pistol)], SoundPack.Pack1)
                .Select(cue => cue.File));
            for (var wait = 0; wait < SimulationClock.TicksPerSecond; wait++)
            {
                files.AddRange(cues.For([], SoundPack.Pack1).Select(cue => cue.File));
            }
        }

        Assert.Equal(40, files.Count);
        Assert.All(files.Zip(files.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.Equal(4, files.Distinct().Count());
    }

    private static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // A prop of this kind ahead of the player of an open room, its near side 1 m away.
    private static (GameWorld World, SoundCues Cues, Prop Prop) Before(string name)
    {
        var text = string.Join('\n', "#########", "#.......#", "#.......#", "#.......#", "#...P...#", "#.......#", "#.......#", "#########");
        var kind = Kind(name);
        var prop = new Prop(kind, Start.X, Start.Y + 1f + kind.Body.HalfSize.Y);
        var world = new GameWorld(LevelParser.Parse(text).WithProps([prop]), seed: 1);
        return (world, new SoundCues(1), prop);
    }

    // One press of the button, then a second of the game: what is heard, by the world's tick.
    private static List<(long Tick, SoundKind? Kind, bool Swung)> Heard(GameWorld world, SoundCues cues, Prop prop, PlayerInput press)
    {
        PhotoStudio.Face(world.Player, new Vector3(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y));
        var heard = new List<(long Tick, SoundKind? Kind, bool Swung)>();
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(tick == 0 ? press : PlayerInput.None);
            if (world.Events.OfType<MeleeSwung>().Any())
            {
                heard.Add((world.Ticks, null, true));
            }

            heard.AddRange(cues.For(world, SoundPack.Pack1, SoundListener.Of(world.Player))
                .Select(cue => ((long Tick, SoundKind? Kind, bool Swung))(world.Ticks, cue.Kind, false)));
        }

        return heard;
    }
}
