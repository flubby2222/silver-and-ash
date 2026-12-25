using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #854: the teleporters are heard - waking ("A horn with glimmer") and a journey ("B crystal pull", the departure
/// where the traveller stood and the arrival where they land), the takes the human chose in the listening test of issue
/// #476. Played the way the game plays it: tick by tick from the world's events, with <see cref="Balance.Default"/>.
/// </summary>
public class TeleporterSoundTests
{
    private const string UnlockFile = "teleporter-freischalten.wav";
    private const string DepartureFile = "teleporter-abreise.wav";
    private const string ArrivalFile = "teleporter-ankunft.wav";
    private const int Bystander = 7;
    private const int SampleRate = 44_100;
    private const float Tolerance = 1e-5f;
    private const double GameLevelDb = -5.0;

    // A hall without rooms: teleporter 0 under the player's start, 1 three cells further south, 2 aside in a corner.
    private const string Hall = "#####\n#.P.#\n#...#\n#...#\n#...#\n#...#\n#####";

    private static readonly TeleporterPlan[] HallTeleporters =
    [
        new(2, 1, 0, TeleporterSite.Start),
        // Open towards the start, where the player comes from: the mirrors are solid (issue #1611).
        new(2, 4, 0, TeleporterSite.Start) { Facing = new Vector2(0f, -1f) },
        new(1, 5, 0, TeleporterSite.Start),
    ];

    private static readonly PlayerInput Forward = new(new Vector2(0f, 1f), Vector2.Zero, false);

    private static GameWorld HallWorld() =>
        new(LevelParser.Parse(Hall), 1, Balance.Default, teleporters: HallTeleporters);

    private static bool IsTeleporterSound(SoundCue cue) =>
        cue.Kind is SoundKind.TeleporterUnlocked or SoundKind.TeleporterDeparture or SoundKind.TeleporterArrival;

    // Every teleporter sound the game would play for the player of the world this tick, in the order of the ticks.
    private static List<(int Tick, SoundCue Cue)> HeardWhile(GameWorld world, SoundCues cues, PlayerInput input, int ticks, ref int tick)
    {
        var heard = new List<(int, SoundCue)>();
        for (var i = 0; i < ticks; i++, tick++)
        {
            world.Tick(input);
            var now = tick;
            heard.AddRange(cues.For(world.Events, SoundPack.Pack1, SoundListener.Of(world.Player), world.Balance.Hearing)
                .Where(IsTeleporterSound).Select(cue => (now, cue)));
        }

        return heard;
    }

    [Fact]
    public void The_waking_and_each_end_of_a_journey_ask_for_their_own_sound()
    {
        Assert.Equal(SoundKind.TeleporterUnlocked, SoundBoard.KindFor(new TeleporterUnlocked(0, 0, Vector3.Zero)));
        Assert.Equal(SoundKind.TeleporterDeparture, SoundBoard.KindFor(new PlayerTeleported(0, 1, 2, Vector3.Zero, Vector3.One)));
        Assert.Equal(SoundKind.TeleporterArrival, SoundBoard.KindFor(new PlayerArrived(0, 2)));
    }

    [Fact]
    public void Pack_1_has_a_file_for_each_and_the_old_pack_none()
    {
        Assert.Equal([UnlockFile], SoundPack.Pack1.Variants(SoundKind.TeleporterUnlocked).ToArray());
        Assert.Equal([DepartureFile], SoundPack.Pack1.Variants(SoundKind.TeleporterDeparture).ToArray());
        Assert.Equal([ArrivalFile], SoundPack.Pack1.Variants(SoundKind.TeleporterArrival).ToArray());
        Assert.True(SoundPack.Old.Variants(SoundKind.TeleporterUnlocked).IsEmpty);
        Assert.True(SoundPack.Old.Variants(SoundKind.TeleporterDeparture).IsEmpty);
        Assert.True(SoundPack.Old.Variants(SoundKind.TeleporterArrival).IsEmpty);
        Assert.All([UnlockFile, DepartureFile, ArrivalFile], file => Assert.Contains(file, SoundBoard.SoundFiles));
    }

    [Fact]
    public void Walking_onto_teleporters_plays_the_waking_once_for_each_and_never_again()
    {
        var world = HallWorld();
        var cues = new SoundCues(world.Seed);
        var tick = 0;

        // The player starts on teleporter 0 (wakes in the first tick), walks on to teleporter 1 and over it.
        var heard = HeardWhile(world, cues, Forward, 240, ref tick);

        Assert.True(world.Teleporters[1].IsUnlocked, "the walk never reached teleporter 1 - the test would prove nothing");
        Assert.Equal([UnlockFile, UnlockFile], heard.Select(entry => entry.Cue.File).ToArray());
        Assert.Equal(0, heard[0].Tick);
        Assert.True(heard[1].Tick > heard[0].Tick);

        // Standing at the teleporter it wakes: full volume, in the middle.
        Assert.All(heard, entry =>
        {
            Assert.Equal(SoundKind.TeleporterUnlocked, entry.Cue.Kind);
            Assert.Equal(SoundBoard.SoundVolume, entry.Cue.Volume, Tolerance);
            Assert.Equal(0f, entry.Cue.Pan, Tolerance);
        });
    }

    [Fact]
    public void A_waking_sounds_at_the_teleporter_not_where_the_player_happens_to_stand()
    {
        var world = HallWorld();
        world.Tick(PlayerInput.None); // teleporter 0 wakes under the player

        // Walk on until teleporter 1 wakes: the player's feet are then at the edge of its radius, not at its middle.
        TeleporterUnlocked? waking = null;
        for (var tick = 0; tick < 240 && waking is null; tick++)
        {
            world.Tick(Forward);
            waking = world.Events.OfType<TeleporterUnlocked>().SingleOrDefault();
        }

        Assert.NotNull(waking);
        Assert.Equal(world.Teleporters[1].Id, waking.TeleporterId);
        Assert.Equal(world.Teleporters[1].Position, waking.Place);
        Assert.True(Vector3.Distance(world.Player.Position, waking.Place!.Value) > 0.05f, "the player stands in the middle of the teleporter - the test would prove nothing");
    }

    // Walks to teleporter 1 (0 and 1 awake) and stops on it.
    private static (GameWorld World, SoundCues Cues) OnSecondTeleporter(ref int tick)
    {
        var world = HallWorld();
        var cues = new SoundCues(world.Seed);
        while (!world.Teleporters[1].IsUnlocked && tick < 240)
        {
            HeardWhile(world, cues, Forward, 1, ref tick);
        }

        Assert.True(world.Teleporters[1].IsUnlocked, "the walk never reached teleporter 1 - the test would prove nothing");
        return (world, cues);
    }

    [Fact]
    public void A_journey_plays_the_departure_and_the_arrival_in_the_tick_of_the_travel_and_nothing_before_or_after()
    {
        var tick = 0;
        var (world, cues) = OnSecondTeleporter(ref tick);
        var travelAt = tick;

        var before = HeardWhile(world, cues, PlayerInput.None, 5, ref tick);
        var journey = HeardWhile(world, cues, PlayerInput.None with { TeleportTo = 0 }, 1, ref tick);
        var after = HeardWhile(world, cues, PlayerInput.None, 2 * SimulationClock.TicksPerSecond, ref tick);

        Assert.Empty(before);
        Assert.Empty(after);
        Assert.Equal([DepartureFile, ArrivalFile], journey.Select(entry => entry.Cue.File).ToArray());
        Assert.All(journey, entry => Assert.Equal(travelAt + 5, entry.Tick));

        // The traveller hears both in the middle at full volume, wherever the other end lies (the departure is 6 m behind them).
        Assert.All(journey, entry =>
        {
            Assert.Equal(SoundBoard.SoundVolume, entry.Cue.Volume, Tolerance);
            Assert.Equal(0f, entry.Cue.Pan, Tolerance);
        });
    }

    [Fact]
    public void The_traveller_owns_both_ends_of_the_journey_and_another_player_does_not()
    {
        var tick = 0;
        var (world, cues) = OnSecondTeleporter(ref tick);
        HeardWhile(world, cues, PlayerInput.None with { TeleportTo = 0 }, 1, ref tick);

        var departure = Assert.Single(world.Events.OfType<PlayerTeleported>());
        var arrival = Assert.Single(world.Events.OfType<PlayerArrived>());

        Assert.Null(Hearing.PlaceFor(departure, world.Player.Id));
        Assert.Null(Hearing.PlaceFor(arrival, world.Player.Id));
        Assert.Equal(departure.Place, Hearing.PlaceFor(departure, Bystander));
        Assert.Equal(arrival.Place, Hearing.PlaceFor(arrival, Bystander));
    }

    [Fact]
    public void A_refused_journey_stays_silent()
    {
        var tick = 0;
        var (world, cues) = OnSecondTeleporter(ref tick);

        // Teleporter 2 was never stepped on: still locked, so the travel is refused.
        Assert.False(world.Teleporters[2].IsUnlocked);
        var heard = HeardWhile(world, cues, PlayerInput.None with { TeleportTo = 2 }, 1, ref tick);

        Assert.DoesNotContain(world.Events, e => e is PlayerTeleported or PlayerArrived);
        Assert.Empty(heard);
    }

    [Fact]
    public void Another_player_hears_the_departure_where_it_was_and_the_arrival_where_it_is()
    {
        var tick = 0;
        var (world, _) = OnSecondTeleporter(ref tick);
        var from = world.Teleporters[1].Position;
        var to = world.Teleporters[0].Position;

        world.Tick(PlayerInput.None with { TeleportTo = 0 });
        var journey = world.Events.ToList();
        Assert.Equal(from, Assert.Single(journey.OfType<PlayerTeleported>()).Place);
        Assert.Equal(to, Assert.Single(journey.OfType<PlayerArrived>()).Place);

        // A bystander 1 m beside the place the traveller left: the departure at full volume, the arrival 6 m away, quieter.
        var besideFrom = new SoundListener(Bystander, from + new Vector3(1f, 1.6f, 0f), Vector3.UnitZ);
        var nearDeparture = new SoundCues(1).For(journey, SoundPack.Pack1, besideFrom, world.Balance.Hearing)
            .Where(IsTeleporterSound).ToDictionary(cue => cue.Kind);
        Assert.Equal(SoundBoard.SoundVolume, nearDeparture[SoundKind.TeleporterDeparture].Volume, Tolerance);
        Assert.True(nearDeparture[SoundKind.TeleporterArrival].Volume is > 0f and < SoundBoard.SoundVolume);

        // And the other way round beside the place they landed.
        var besideTo = new SoundListener(Bystander, to + new Vector3(1f, 1.6f, 0f), Vector3.UnitZ);
        var nearArrival = new SoundCues(1).For(journey, SoundPack.Pack1, besideTo, world.Balance.Hearing)
            .Where(IsTeleporterSound).ToDictionary(cue => cue.Kind);
        Assert.Equal(SoundBoard.SoundVolume, nearArrival[SoundKind.TeleporterArrival].Volume, Tolerance);
        Assert.True(nearArrival[SoundKind.TeleporterDeparture].Volume is > 0f and < SoundBoard.SoundVolume);

        // Out of range of both: silence.
        var far = new SoundListener(Bystander, from + new Vector3(world.Balance.Hearing.Range + 10f, 1.6f, 0f), Vector3.UnitZ);
        Assert.DoesNotContain(new SoundCues(1).For(journey, SoundPack.Pack1, far, world.Balance.Hearing), IsTeleporterSound);
    }

    [Fact]
    public void Another_player_hears_a_teleporter_wake_from_where_it_stands()
    {
        var world = HallWorld();
        world.Tick(PlayerInput.None);
        var waking = Assert.Single(world.Events.OfType<TeleporterUnlocked>());
        Assert.Equal(world.Teleporters[0].Position, waking.Place);

        var hearing = world.Balance.Hearing;
        var ears = waking.Place!.Value + new Vector3((hearing.NearDistance + hearing.Range) / 2f, 0f, 0f);
        var heard = Assert.Single(
            new SoundCues(1).For(world.Events, SoundPack.Pack1, new SoundListener(Bystander, ears, Vector3.UnitZ), hearing),
            IsTeleporterSound);

        Assert.Equal(UnlockFile, heard.File);
        Assert.True(heard.Volume is > 0f and < SoundBoard.SoundVolume, $"volume {heard.Volume}");
        Assert.Equal(hearing.MaxPan, heard.Pan, Tolerance); // looking along +Z the right is -X: the teleporter is on the right
    }

    [Theory]
    [InlineData(UnlockFile, 2.1f, 2.2f)]
    [InlineData(DepartureFile, 1.25f, 1.35f)]
    [InlineData(ArrivalFile, 1.15f, 1.25f)]
    public void The_files_are_mono_16_bit_of_the_chosen_length_and_end_in_silence(string file, float minSeconds, float maxSeconds)
    {
        var wav = GrateSoundTests.ReadWav(Path.Combine(RepositoryFiles.Find("assets/audio"), file));

        Assert.Equal(1, wav.Channels);
        Assert.Equal(16, wav.BitsPerSample);
        Assert.Equal(SampleRate, wav.SampleRate);
        Assert.InRange(wav.Samples.Length / (float)SampleRate, minSeconds, maxSeconds);

        // Rule 1 of the audio bible, technical frame: the peak keeps a dB of room (-1 dBFS) ...
        var peak = wav.Samples.Max(sample => Math.Abs((int)sample)) / 32768f;
        Assert.True(peak is > 0.1f and <= 0.891f, $"peak {peak}");

        // ... and rule 7: no sound ends cut off - the peak of the last 50 ms is at most -50 dBFS.
        var lastPeak = wav.Samples[^(SampleRate / 20)..].Max(sample => Math.Abs((int)sample)) / 32768f;
        Assert.True(lastPeak <= MathF.Pow(10f, -50f / 20f), $"peak of the last 50 ms {lastPeak}");
    }

    [Theory]
    [InlineData(UnlockFile, "freischalten-a-horn-glimmen.wav")]
    [InlineData(DepartureFile, "reise-b-kristall-sog-abreise.wav")]
    [InlineData(ArrivalFile, "reise-b-kristall-sog-ankunft.wav")]
    public void The_files_are_the_takes_the_human_chose_5_dB_quieter(string file, string chosenTake)
    {
        // The human accepted the probe (issue #476) with "4-6 dB quieter than the probe" for the game: exactly 5.0 dB here.
        var inGame = GrateSoundTests.ReadWav(Path.Combine(RepositoryFiles.Find("assets/audio"), file));
        var take = GrateSoundTests.ReadWav(Path.Combine(RepositoryFiles.Find("design/proben/audio/teleporter-436"), chosenTake));
        var factor = Math.Pow(10.0, GameLevelDb / 20.0);

        Assert.Equal(take.SampleRate, inGame.SampleRate);
        Assert.Equal(take.Samples.Length, inGame.Samples.Length);
        for (var i = 0; i < take.Samples.Length; i++)
        {
            var wanted = take.Samples[i] * factor;
            Assert.True(Math.Abs(inGame.Samples[i] - wanted) <= 0.5 + 1e-6, $"sample {i}: {inGame.Samples[i]} instead of {wanted}");
        }
    }
}
