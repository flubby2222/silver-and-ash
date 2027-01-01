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
    internal static GameWorld World(bool locked, ItemTier tier)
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

    // A chest of the plan that holds no equipment: the loot plan of the level allows no piece at all.
    private static GameWorld WorldWithEmptyChest()
    {
        var balance = Balance.Default with { Loot = Balance.Default.Loot with { PiecesPerLevelMin = 0, PiecesPerLevelMax = 0 } };
        return new GameWorld(
            LevelParser.Parse("#####\n#.P.#\n#...#\n#.#.#"), 1, balance, chests: [new ChestPlan(1, 3, 0, ItemTier.Common, false, false)]);
    }

    [Fact]
    public void An_empty_chest_raises_no_reveal_event_and_makes_no_sound()
    {
        var world = WorldWithEmptyChest();
        world.Chests[0].Open(world.Player.Position);
        var cues = new SoundCues(1);
        var heard = new List<SoundCue>();

        for (var tick = 0; tick < ChestOpening.TotalTicks(false) + 5; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.DoesNotContain(world.Events, e => e is ChestRevealStarted);
            heard.AddRange(cues.For(world, SoundPack.Default, SoundListener.Of(world.Player)));
        }

        Assert.Empty(world.EquipmentDrops);
        Assert.DoesNotContain(heard, cue => SoundBoard.IsChestReveal(cue.Kind));
    }

    [Fact]
    public void The_reveal_event_sits_on_the_chest_so_the_sound_comes_from_there()
    {
        var world = World(locked: false, ItemTier.Epic);
        var chest = world.Chests[0];
        ChestRevealStarted? started = null;

        for (var tick = 0; tick < ChestOpening.TotalTicks(false) + 2; tick++)
        {
            world.Tick(tick == 0 ? PressF : PlayerInput.None);
            started ??= world.Events.OfType<ChestRevealStarted>().FirstOrDefault();
        }

        Assert.NotNull(started);
        Assert.Equal(chest.Position, started.Place);
        Assert.Equal(chest.Id, started.ChestId);
    }

    // Two chests side by side in one room, both filled; the first is opened at tick 0, the second `gap` ticks later.
    private static GameWorld TwoChests(ItemTier first, ItemTier second)
    {
        var plans = new[] { new ChestPlan(1, 3, 0, ItemTier.Common, false, false), new ChestPlan(3, 3, 0, ItemTier.Common, false, false) };
        var world = new GameWorld(LevelParser.Parse("#####\n#.P.#\n#...#\n#...#"), 1, Balance.Default, chests: plans);
        world.FillChest(world.Chests[0], Equipment.All.First(piece => piece.Tier == first));
        world.FillChest(world.Chests[1], Equipment.All.First(piece => piece.Tier == second));
        return world;
    }

    /// <summary>Every cue of the reveal sounds (played or stopped) of each tick, the second chest opened <paramref name="gap"/> ticks after the first.</summary>
    private static (List<(int Tick, SoundCue Cue)> Heard, SoundCues Cues, GameWorld World) TwoRevealsHeard(ItemTier first, ItemTier second, int gap)
    {
        var world = TwoChests(first, second);
        var cues = new SoundCues(1);
        var heard = new List<(int, SoundCue)>();
        world.Chests[0].Open(world.Player.Position);
        for (var tick = 0; tick < gap + ChestOpening.TotalTicks(false) + 5; tick++)
        {
            if (tick == gap)
            {
                world.Chests[1].Open(world.Player.Position);
            }

            world.Tick(PlayerInput.None);
            heard.AddRange(cues.For(world, SoundPack.Default, SoundListener.Of(world.Player))
                .Where(cue => SoundBoard.IsChestReveal(cue.Kind)).Select(cue => (tick, cue)));
        }

        return (heard, cues, world);
    }

    [Theory]
    [InlineData(ItemTier.Vampiric, ItemTier.Vampiric)]
    [InlineData(ItemTier.Vampiric, ItemTier.Rare)]
    [InlineData(ItemTier.Common, ItemTier.Vampiric)]
    public void A_second_reveal_stops_the_first_and_starts_its_own_whether_the_tier_is_the_same_or_not(ItemTier first, ItemTier second)
    {
        const int gap = 90;
        var lid = ChestOpening.TotalTicks(false) - 1;

        var (heard, _, _) = TwoRevealsHeard(first, second, gap);

        // First reveal at the tick its lid is open, then at the second lid: first the stop of the old file, then the new sound.
        Assert.Equal(3, heard.Count);
        Assert.Equal((lid, false), (heard[0].Tick, heard[0].Cue.Stop));
        Assert.Equal((gap + lid, true, heard[0].Cue.File), (heard[1].Tick, heard[1].Cue.Stop, heard[1].Cue.File));
        Assert.Equal((gap + lid, false), (heard[2].Tick, heard[2].Cue.Stop));
        Assert.Equal(SoundBoard.KindFor(new ChestRevealStarted(0, second)), heard[2].Cue.Kind);
    }

    [Fact]
    public void Chests_far_apart_in_time_each_get_their_sound_and_only_a_stop_of_the_old_one_comes_with_it()
    {
        var (heard, _, _) = TwoRevealsHeard(ItemTier.Common, ItemTier.Common, 600);

        Assert.Equal([false, true, false], heard.Select(entry => entry.Cue.Stop));
        Assert.Equal(heard[0].Cue.File, heard[2].Cue.File);
    }

    [Fact]
    public void A_single_chest_never_gets_a_stop()
    {
        var heard = HeardAfterF(World(locked: false, ItemTier.Vampiric), 400);

        Assert.DoesNotContain(heard, entry => entry.Cue.Stop);
    }

    [Fact]
    public void The_reveal_sound_stands_still_with_the_world_and_ends_with_the_run()
    {
        var world = World(locked: false, ItemTier.Rare);
        var cues = new SoundCues(1);
        Assert.DoesNotContain("kiste-enthuellung-2-rare.wav", cues.PlayingChargeFiles);

        var heard = new List<SoundCue>();
        for (var tick = 0; tick < ChestOpening.TotalTicks(false) + 1; tick++)
        {
            world.Tick(tick == 0 ? PressF : PlayerInput.None);
            heard.AddRange(cues.For(world, SoundPack.Default, SoundListener.Of(world.Player)));
        }

        // On the end screen the game holds the files of PlayingChargeFiles (GameLoop.UpdateSound: sounds.Hold); the pause
        // menu holds every sound of the world, this one among them (issue #1851).
        Assert.Contains("kiste-enthuellung-2-rare.wav", cues.PlayingChargeFiles);

        var stops = cues.StopCharges();

        var stop = Assert.Single(stops, cue => SoundBoard.IsChestReveal(cue.Kind));
        Assert.Equal(("kiste-enthuellung-2-rare.wav", true), (stop.File, stop.Stop));
        Assert.Empty(cues.PlayingChargeFiles);
        Assert.Empty(cues.StopCharges());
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
