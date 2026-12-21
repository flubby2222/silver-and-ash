using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1340: the reveal of a chest's contents is heard - version B2 of the listening test of issue #1310, one file per
/// tier. It starts in the tick the lid is wide open (the tick of <see cref="ChestRevealStarted"/>), so its strikes fall on the
/// ticks of <see cref="ChestRevealTiming"/>. The sound "unlocked" (F3) is in the pack but no event asks for it yet.
/// Played the way the game plays it: tick by tick, F pressed in front of a real chest, with <see cref="Balance.Default"/>.
/// </summary>
public class ChestRevealSoundTests
{
    private const int SampleRate = 44_100;
    private const int WavHeaderBytes = 44;
    private const int BytesPerSample = 2;
    private const string UnlockedFile = "kiste-freigeschaltet.wav";

    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    public static TheoryData<ItemTier, SoundKind, string> Reveals => new()
    {
        { ItemTier.Common, SoundKind.ChestRevealCommon, "kiste-enthuellung-1-common.wav" },
        { ItemTier.Rare, SoundKind.ChestRevealRare, "kiste-enthuellung-2-rare.wav" },
        { ItemTier.Epic, SoundKind.ChestRevealEpic, "kiste-enthuellung-3-epic.wav" },
        { ItemTier.Legendary, SoundKind.ChestRevealLegendary, "kiste-enthuellung-4-legendary.wav" },
        { ItemTier.Vampiric, SoundKind.ChestRevealVampiric, "kiste-enthuellung-5-vampiric.wav" },
    };

    /// <summary>
    /// The tiers a real chest can hold today: Legendary has no piece yet (issue #1305), so its sound is ready in the pack but no
    /// chest can reveal it; it joins these tests by itself with the first Legendary piece.
    /// </summary>
    public static TheoryData<ItemTier, SoundKind, string> RevealsOfPieces
    {
        get
        {
            var data = new TheoryData<ItemTier, SoundKind, string>();
            foreach (var row in Reveals.Where(row => Equipment.All.Any(piece => piece.Tier == (ItemTier)row[0])))
            {
                data.Add((ItemTier)row[0], (SoundKind)row[1], (string)row[2]);
            }

            return data;
        }
    }

    // Same corridor as in ChestOpeningFlowTests: the player in row 0, a dead ghoul in row 1, the chest in row 3.
    private static GameWorld World(bool locked, ItemTier tier)
    {
        var balance = Balance.Default with
        {
            Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
            Silver = Balance.Default.Silver with { GhoulChance = 0f, BatChance = 0f },
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = locked ? 1f : 0f },
        };
        var plan = new ChestPlan(1, 3, 0, ItemTier.Rare, locked, false);
        var world = new GameWorld(LevelParser.Parse("#P#\n#G#\n#.#\n#.#\n#.#"), 1, balance, chests: [plan]);
        world.Ghouls[0].TakeDamage(10_000, []);
        for (var tick = 0; world.Player.Position.Z < 5f; tick++)
        {
            Assert.True(tick < 3 * Second, "The player never got close to the chest.");
            world.Tick(Forward);
        }

        TestKit.Run(world, PlayerInput.None, Second / 2);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        world.FillChest(world.Chests[0], Equipment.All.First(piece => piece.Tier == tier));
        return world;
    }

    /// <summary>The reveal sounds heard (and the tick, counted from F = 0) while F is pressed once and the chest runs out.</summary>
    private static List<(int Tick, SoundCue Cue)> HeardAfterF(GameWorld world, int ticks)
    {
        var cues = new SoundCues(1);
        var heard = new List<(int, SoundCue)>();
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(tick == 0 ? PressF : PlayerInput.None);
            heard.AddRange(cues.For(world, SoundPack.Default, SoundListener.Of(world.Player))
                .Where(cue => cue.Kind is >= SoundKind.ChestRevealCommon and <= SoundKind.PieceUnlocked).Select(cue => (tick, cue)));
        }

        return heard;
    }

    private static int FileTicks(string file)
    {
        var bytes = File.ReadAllBytes(Path.Combine(RepositoryFiles.Find("assets/audio"), file));
        var seconds = (bytes.Length - WavHeaderBytes) / (double)BytesPerSample / SampleRate;
        return (int)Math.Round(seconds * SimulationClock.TicksPerSecond);
    }

    [Theory]
    [MemberData(nameof(Reveals))]
    public void The_reveal_of_each_tier_has_its_own_file_and_its_own_kind(ItemTier tier, SoundKind kind, string file)
    {
        Assert.Equal(kind, SoundBoard.KindFor(new ChestRevealStarted(1, tier)));
        Assert.Equal([file], SoundPack.Default.Variants(kind).ToArray());
    }

    [Theory]
    [MemberData(nameof(RevealsOfPieces))]
    public void The_reveal_sound_starts_in_the_tick_the_lid_is_open_for_an_unlocked_chest(ItemTier tier, SoundKind kind, string file)
    {
        var world = World(locked: false, tier);

        var heard = HeardAfterF(world, ChestOpening.TotalTicks(false) + 3);

        var reveal = Assert.Single(heard);
        Assert.Equal(ChestOpening.TotalTicks(false) - 1, reveal.Tick);
        Assert.Equal((kind, file), (reveal.Cue.Kind, reveal.Cue.File));
        Assert.True(world.Chests[0].IsLidOpen);
    }

    [Theory]
    [MemberData(nameof(RevealsOfPieces))]
    public void The_reveal_sound_of_a_locked_chest_waits_for_the_unlatching_too(ItemTier tier, SoundKind kind, string file)
    {
        var world = World(locked: true, tier);

        var heard = HeardAfterF(world, ChestOpening.TotalTicks(true) + 3);

        var reveal = Assert.Single(heard);
        Assert.Equal(ChestOpening.TotalTicks(true) - 1, reveal.Tick);
        Assert.Equal((kind, file), (reveal.Cue.Kind, reveal.Cue.File));
    }

    [Theory]
    [MemberData(nameof(Reveals))]
    public void The_reveal_sound_is_longer_than_the_reveal_so_its_last_strike_and_the_find_sound_are_not_cut_off(
        ItemTier tier, SoundKind kind, string file)
    {
        _ = kind;
        var strikes = ChestRevealTiming.StrikeCount(tier);

        // The file begins in the tick of the lid being open; its last strike is at ChestRevealTiming.StrikeTick and the
        // piece is takeable at TotalTicks; the find sound (the fanfare, 26 ticks after the strike) rings out past that.
        Assert.True(FileTicks(file) >= ChestRevealTiming.TotalTicks(tier), $"{file}: {FileTicks(file)} ticks of file, reveal {ChestRevealTiming.TotalTicks(tier)}");
        Assert.True(FileTicks(file) > ChestRevealTiming.StrikeTick(strikes) + 26);
    }

    [Fact]
    public void The_unlocked_sound_is_ready_in_the_pack_but_no_chest_plays_it_yet()
    {
        Assert.Equal([UnlockedFile], SoundPack.Default.Variants(SoundKind.PieceUnlocked).ToArray());
        Assert.Equal(1.4, FileTicks(UnlockedFile) / (double)SimulationClock.TicksPerSecond, 0.02);

        foreach (var tier in RevealsOfPieces.Select(row => (ItemTier)row[0]))
        {
            var heard = HeardAfterF(World(locked: false, tier), ChestOpening.TotalTicks(false) + ChestReveal.TotalTicks(tier) + 5);
            Assert.DoesNotContain(heard, entry => entry.Cue.Kind == SoundKind.PieceUnlocked);
        }
    }

    [Fact]
    public void The_reveal_event_comes_only_together_with_a_dropped_piece()
    {
        // No piece, nothing to reveal and nothing to hear.
        var world = World(locked: false, ItemTier.Common);
        var events = TestKit.Run(world, PressF, 1 + ChestOpening.TotalTicks(false));

        Assert.Equal(events.Count(e => e is EquipmentDropped), events.Count(e => e is ChestRevealStarted));
    }

    [Fact]
    public void The_old_sound_of_opening_still_plays_with_F_and_is_not_the_reveal()
    {
        var world = World(locked: false, ItemTier.Rare);
        var events = TestKit.Run(world, PressF, 1);

        Assert.Contains(events, e => e is ChestOpened);
        Assert.DoesNotContain(events, e => e is ChestRevealStarted);
        Assert.Equal(SoundKind.ChestOpened, SoundBoard.KindFor(new ChestOpened(1, 0)));
    }
}
