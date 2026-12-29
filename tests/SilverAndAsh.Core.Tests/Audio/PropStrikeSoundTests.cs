using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1443: which hit of the weapon is heard with a prop. One swing, one hit sound: the creature's if it struck one,
/// the hard one of the prop alone. The prop breaks audibly in any case.
/// </summary>
public class PropStrikeSoundTests
{
    private const int Ticks = 40;

    // Every recording of a weapon hitting something, and every swing: what one blow may play only one of.
    private static readonly HashSet<SoundKind> WeaponSounds =
    [
        .. SoundBoard.SwingOfHit.Keys, .. SoundBoard.SwingOfHit.Values, SoundKind.CrossbowHit, SoundKind.CrossbowHardHit,
    ];

    // The club has no hit sound of its own yet: it adds none, neither the creature's nor the prop's.
    public static TheoryData<WeaponKind, SoundKind?, bool> Blows
    {
        get
        {
            var data = new TheoryData<WeaponKind, SoundKind?, bool>();
            foreach (var reversed in new[] { false, true })
            {
                data.Add(WeaponKind.HuntersAxe, SoundKind.AxeHit, reversed);
                data.Add(WeaponKind.Whip, SoundKind.WhipHit, reversed);
                data.Add(WeaponKind.SilverBlade, SoundKind.Blade, reversed);
                data.Add(WeaponKind.Club, null, reversed);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Blows))]
    public void A_swing_that_hits_a_creature_and_a_prop_plays_only_the_hit_on_the_creature(WeaponKind weapon, SoundKind? hit, bool reversed)
    {
        var (heard, events) = Swing(weapon, withGhoul: true, reversed);

        Assert.Single(events.OfType<TargetHitBy>());
        Assert.Single(events.OfType<PropBroken>());
        SoundKind[] expected = hit is { } kind ? [kind] : [];
        Assert.Equal(expected, heard.Where(WeaponSounds.Contains));
        Assert.Single(heard, SoundKind.PropBreakLargeWood);
    }

    [Theory]
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeHardHit)]
    [InlineData(WeaponKind.Whip, SoundKind.WhipHardHit)]
    [InlineData(WeaponKind.SilverBlade, SoundKind.Blade)]
    public void A_swing_that_hits_only_a_prop_plays_the_hard_hit(WeaponKind weapon, SoundKind hit)
    {
        var (heard, events) = Swing(weapon, withGhoul: false, reversed: false);

        Assert.Empty(events.OfType<TargetHitBy>());
        Assert.Equal([hit], heard.Where(WeaponSounds.Contains));
        Assert.Single(heard, SoundKind.PropBreakLargeWood);
    }

    // Issue #1737: only a dash at the table that holds sounds like small wood breaking.
    [Theory]
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeHardHit)]
    [InlineData(WeaponKind.Whip, SoundKind.WhipHardHit)]
    [InlineData(WeaponKind.SilverBlade, SoundKind.Blade)]
    public void A_swing_at_a_table_that_holds_plays_the_hard_hit_and_no_break(WeaponKind weapon, SoundKind hit)
    {
        var (heard, events) = Swing(weapon, withGhoul: false, reversed: false, PropLibrary.Table);

        Assert.Equal(weapon, Assert.Single(events.OfType<PropDamaged>()).Weapon);
        Assert.Equal([hit], heard.Where(WeaponSounds.Contains));
        Assert.DoesNotContain(SoundKind.PropBreakSmallWood, heard);
    }

    // The creature's own sound stands for the weapon's hit on it (SoundBoard.OwnHitKinds), so for the one on the prop as well.
    [Fact]
    public void A_creature_with_a_hit_sound_of_its_own_silences_the_hit_on_the_prop_too()
    {
        var cues = new SoundCues(1);
        var heard = Kinds(cues.For([Broken(WeaponKind.HuntersAxe)], SoundPack.Pack1));
        heard.AddRange(WaitUntilJustBefore(cues, WeaponKind.HuntersAxe));

        heard.AddRange(Kinds(cues.For([new BatHit(1, 5), new TargetHitBy(1, 0, Weapon.HuntersAxe)], SoundPack.Pack1)));

        Assert.Equal([SoundKind.BatHurt, SoundKind.PropBreakLargeWood], heard.Order());
    }

    [Fact]
    public void Two_weapons_that_hit_in_the_same_tick_are_both_heard()
    {
        var cues = new SoundCues(1);
        var before = Kinds(cues.For([Broken(WeaponKind.HuntersAxe)], SoundPack.Pack1));
        before.AddRange(WaitUntilJustBefore(cues, WeaponKind.HuntersAxe));

        var heard = Kinds(cues.For([new TargetHitBy(1, 1, Weapon.Blade)], SoundPack.Pack1));

        Assert.Empty(before);
        Assert.Equal(new[] { SoundKind.Blade, SoundKind.AxeHardHit, SoundKind.PropBreakLargeWood }.Order(), heard.Order());
    }

    // The whip's hit on a creature is heard at once, the axe's on the barrel when the edge arrives.
    [Fact]
    public void A_hit_that_is_heard_at_once_leaves_another_weapons_later_one_alone()
    {
        var cues = new SoundCues(1);

        var atOnce = Kinds(cues.For([new TargetHitBy(1, 1, Weapon.Whip), Broken(WeaponKind.HuntersAxe)], SoundPack.Pack1));
        var between = WaitUntilJustBefore(cues, WeaponKind.HuntersAxe);
        var late = Kinds(cues.For([], SoundPack.Pack1));

        Assert.Equal([SoundKind.WhipHit], atOnce);
        Assert.Empty(between);
        Assert.Equal(new[] { SoundKind.AxeHardHit, SoundKind.PropBreakLargeWood }.Order(), late.Order());
    }

    // A thrown knife breaks its barrel at once, the axe of the same tick breaks another one later.
    [Fact]
    public void A_prop_that_breaks_at_once_does_not_silence_one_that_breaks_later()
    {
        var cues = new SoundCues(1);

        var atOnce = Kinds(cues.For([Broken(WeaponKind.ThrowingKnives), Broken(WeaponKind.HuntersAxe)], SoundPack.Pack1));
        WaitUntilJustBefore(cues, WeaponKind.HuntersAxe);
        var late = Kinds(cues.For([], SoundPack.Pack1));

        Assert.Equal([SoundKind.PropBreakLargeWood], atOnce);
        Assert.Contains(SoundKind.PropBreakLargeWood, late);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Of_two_props_that_break_in_the_same_tick_the_louder_one_is_heard(bool nearFirst)
    {
        var near = Broken(WeaponKind.HuntersAxe, distance: 2f);
        var far = Broken(WeaponKind.HuntersAxe, distance: 14f);

        var both = Late(nearFirst ? [near, far] : [far, near]);
        var (nearAlone, farAlone) = (Late([near]), Late([far]));

        Assert.Equal(2, both.Count);
        foreach (var kind in new[] { SoundKind.AxeHardHit, SoundKind.PropBreakLargeWood })
        {
            var volume = Assert.Single(both, cue => cue.Kind == kind).Volume;
            Assert.Equal(nearAlone.Single(cue => cue.Kind == kind).Volume, volume);
            Assert.True(volume > farAlone.Single(cue => cue.Kind == kind).Volume);
        }
    }

    private static IReadOnlyList<SoundCue> Late(GameEvent[] events)
    {
        var (cues, listener) = (new SoundCues(1), new SoundListener(0, Vector3.Zero, Vector3.UnitZ));
        Assert.Empty(cues.For(events, SoundPack.Pack1, listener, Balance.Default.Hearing));
        Assert.Empty(WaitUntilJustBefore(cues, WeaponKind.HuntersAxe));
        return cues.For([], SoundPack.Pack1, listener, Balance.Default.Hearing);
    }

    // The ticks between a blow and its impact, up to the last one before it.
    private static List<SoundKind> WaitUntilJustBefore(SoundCues cues, WeaponKind weapon)
    {
        var heard = new List<SoundKind>();
        for (var tick = 1; tick < PropImpact.DelayTicks(weapon, Balance.Default); tick++)
        {
            heard.AddRange(Kinds(cues.For([], SoundPack.Pack1)));
        }

        return heard;
    }

    private static List<SoundKind> Kinds(IEnumerable<SoundCue> cues) => [.. cues.Select(cue => cue.Kind)];

    private static PropBroken Broken(WeaponKind weapon, float distance = 1f) =>
        new(0, 0, new Prop(PropLibrary.Barrel, 0f, distance), new Vector3(0f, 0f, distance), Vector3.UnitZ, weapon)
        {
            Place = new Vector3(0f, 0f, distance),
        };

    // One swing at a barrel (or at the middle of a prop of `kind`) and, right beside it, a ghoul that survives it;
    // the sounds as the game asks for them. `reversed` hands the events of every tick over in the opposite order: which of
    // the two the rules report first must not matter.
    private static (List<SoundKind> Heard, List<GameEvent> Events) Swing(
        WeaponKind weapon, bool withGhoul, bool reversed, PropKind? kind = null)
    {
        var text = string.Join('\n', "#########", "#.......#", "#...P...#", withGhoul ? "#...G...#" : "#.......#", "#.......#", "#########");

        // The whip's lash is narrow and long: its barrel stands farther off, nearly in line with the ghoul.
        var struck = kind ?? PropLibrary.Barrel;
        var barrel = weapon == WeaponKind.Whip ? new Prop(struck, 9.7f, 8.2f) : new Prop(struck, 9.75f, 6.2f);
        var world = new GameWorld(
            LevelParser.Parse(text).WithProps([barrel]), 1,
            Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000 } });
        world.Player.EquipMelee(weapon);
        var straightAhead = world.Player.EyePosition + Vector3.UnitZ;
        PhotoStudio.Face(world.Player, kind is null ? straightAhead : new Vector3(barrel.Centre.X, barrel.Top / 2f, barrel.Centre.Y));
        var (blows, cues, heard, events) = (new HeldBlows(world.Player.Id), new SoundCues(1), new List<SoundKind>(), new List<GameEvent>());
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = tick == 0 });
            events.AddRange(world.Events);
            blows.Read(world, HitStop.SecondsToImpact(weapon, Balance.Default.Melee(weapon).Cooldown));
            var listener = SoundListener.Of(world.Player);
            var played = reversed
                ? cues.For(blows.Heard.Where(heardNow => !ReferenceEquals(heardNow, blows.SilentSwing)).Reverse(), SoundPack.Pack1, listener, world.Balance.Hearing)
                : cues.For(world, blows, SoundPack.Pack1, listener);
            heard.AddRange(Kinds(played.Where(cue => cue.Volume > 0f)));
        }

        return (heard, events);
    }
}
