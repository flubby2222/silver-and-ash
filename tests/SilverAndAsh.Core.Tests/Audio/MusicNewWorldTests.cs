using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// A new world under the running music (issue #1717): the world before has changed pieces on the stream, and the piece
/// that plays must go on where it is. One drawn frame at a time, in the order of <c>SoundPlayer.Update</c>, with the
/// real world music, mixer, director, adapter, engine and buffer model; what is checked are the samples the engine
/// writes. The level music's file says in every sample where in the file it comes from.
/// </summary>
public class MusicNewWorldTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;

    /// <summary>The frames of one block of <c>MusicStream</c> (which needs a sound library, so it is not compiled here).</summary>
    private const int Block = 4096;

    /// <summary>The left channel of the level music's file; the right one holds the tick of the file.</summary>
    private const short Marker = 16000;

    private static readonly int LoopTicks = TicksOf(MusicTrack.Catacombs);
    private static readonly Dictionary<MusicTrack, MusicSource> Files = new()
    {
        [MusicTrack.Catacombs] = new(Numbered(LoopTicks), null),
        [MusicTrack.Antechamber] = new(new PcmClip(new short[TicksOf(MusicTrack.Antechamber) * Fpt * 2]), null),
    };

    public enum Change
    {
        /// <summary>No piece change in the world before: the plan's own piece still plays.</summary>
        None,

        /// <summary>The new world comes while the level music fades back in from the antechamber's piece.</summary>
        Just,

        /// <summary>The new world comes long after the level music is back, past a whole pass of its file.</summary>
        LongAgo,
    }

    public enum NewWorld
    {
        /// <summary>A new run from the end screen, before the music has faded out.</summary>
        NewRunFromTheEndScreen,

        /// <summary>The world is replaced between two frames, the music at full volume (the way a next level would be).</summary>
        BetweenTwoFrames,
    }

    [Theory]
    [InlineData(Change.None, NewWorld.NewRunFromTheEndScreen)]
    [InlineData(Change.None, NewWorld.BetweenTwoFrames)]
    [InlineData(Change.Just, NewWorld.NewRunFromTheEndScreen)]
    [InlineData(Change.Just, NewWorld.BetweenTwoFrames)]
    [InlineData(Change.LongAgo, NewWorld.NewRunFromTheEndScreen)]
    [InlineData(Change.LongAgo, NewWorld.BetweenTwoFrames)]
    public void The_level_music_goes_on_where_it_is_when_a_new_world_begins(Change change, NewWorld way)
    {
        var game = new Game();
        game.Play(300);
        if (change != Change.None)
        {
            game.Play(600, inTheAntechamber: true);
            game.PlayUntil(() => game.World.Score.Track == MusicTrack.Catacombs);
            var back = game.World.Score.Clock.Start;
            game.PlayUntil(() => game.Engine.ContentTick >= back + 30);
            if (change == Change.LongAgo)
            {
                game.Play((100 * 60) + 17);
            }
        }

        Assert.Equal(MusicTrack.Catacombs, game.HeardPiece);
        var before = game.Written[^1];

        if (way == NewWorld.NewRunFromTheEndScreen)
        {
            game.EndScreen(30);
        }

        game.BeginNewWorld();
        game.Play(600);

        Assert.Equal(1, game.Starts);
        Assert.Equal(0, game.Engine.Jumps);
        var after = game.Written.Where(sample => sample.Frame > before.Frame).ToList();
        Assert.True(after.Count > 500 * Fpt, "the music must be heard on after the new world began");
        var worst = after.Max(sample => Math.Abs(Offset(before, sample)));
        Assert.True(worst <= 1.5, $"the music jumped by {worst / 60.0:0.00} s within its file");
    }

    /// <summary>How far (in ticks, the shorter way round the loop) <paramref name="later"/> is from where the file should be.</summary>
    private static double Offset((long Frame, int Tick) earlier, (long Frame, int Tick) later)
    {
        var expected = earlier.Tick + ((later.Frame - earlier.Frame) / (double)Fpt);
        return Math.IEEERemainder(later.Tick - expected, LoopTicks);
    }

    private static int TicksOf(MusicTrack track) => MusicPieces.InRun[track].Bars * MusicPieces.InRun[track].TicksPerBar;

    private static PcmClip Numbered(int ticks)
    {
        var samples = new short[ticks * Fpt * 2];
        for (var frame = 0; frame < ticks * Fpt; frame++)
        {
            samples[frame * 2] = Marker;
            samples[(frame * 2) + 1] = (short)(frame / Fpt);
        }

        return new PcmClip(samples);
    }

    /// <summary>
    /// What the game loop and the sound player do with the music in one drawn frame (60 a second, one tick each).
    /// <see cref="Update"/> follows <c>SoundPlayer.Update</c> line by line, <see cref="Pump"/> <c>MusicStream.Pump</c>.
    /// </summary>
    private sealed class Game
    {
        private readonly MusicMixer mixer = new();
        private readonly MusicDirector director = new();
        private readonly MusicPlanAdapter adapter = new(Rate, track => Files.GetValueOrDefault(track), MusicPieces.InRun);
        private readonly QueueModel queue = new(Rate);
        private readonly float[] block = new float[Block * 2];
        private long ticks;
        private long frames;
        private long written;
        private bool streaming;

        public MusicEngine Engine { get; } = new(Rate);

        public WorldMusic World { get; private set; } = new(Balance.Default.Music, 0);

        /// <summary>How often the stream began a piece from its first frame.</summary>
        public int Starts { get; private set; }

        /// <summary>The piece being mixed now.</summary>
        public MusicTrack HeardPiece => adapter.TrackAt(Engine.ContentTick);

        /// <summary>The written frames that hold the level music: the frame since the start and the tick of its file.</summary>
        public List<(long Frame, int Tick)> Written { get; } = [];

        private double Now => frames / 60.0;

        public void Play(int count, bool inTheAntechamber = false)
        {
            for (var i = 0; i < count; i++)
            {
                ticks++;
                World.Step(ticks, null, [], aPlayerIsInTheAntechamber: inTheAntechamber);
                Update(new MusicWish(MusicTrack.Catacombs, false), new CoreReading(ticks, 0f, World));
            }
        }

        public void PlayUntil(Func<bool> done)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.True(i < 2000, "the music never got there");
                Play(1);
            }
        }

        /// <summary>The run is over: no tick, no clock, no music wished.</summary>
        public void EndScreen(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Update(new MusicWish(MusicTrack.None, false), null);
            }
        }

        public void BeginNewWorld()
        {
            World = new WorldMusic(Balance.Default.Music, 0);
            ticks = 0;
        }

        private void Update(MusicWish wish, CoreReading? clock)
        {
            frames++;
            var plan = MusicDirector.Plans(wish, clock is not null);
            var mix = mixer.Step(director.Wished(wish, plan), 1f / 60f);
            var score = plan ? World.Score : null;
            var direction = director.Step(mix, score, clock, () => HeardPiece, Files.ContainsKey);
            if (direction.Start)
            {
                StartMusic(direction.Track, direction.Planned ? score : null, clock);
            }

            if (direction.Silent)
            {
                return;
            }

            Assert.Null(direction.Pause);
            if (direction.Rebase)
            {
                adapter.Rebase(Engine, score, director.Playing, clock!.Value, queue.Queued(Now));
            }

            var following = direction.Follow ? clock : null;
            Engine.Follow(following);
            var at = following?.Tick ?? Engine.ContentTick;
            var told = (direction.Follow && director.Planned ? score : null) ?? MusicPlanAdapter.Idle(director.Playing, adapter.StartTick);
            if (!director.Paused && adapter.Step(at, told) is { } changed)
            {
                Engine.Plan(changed);
            }

            Pump();
        }

        private void StartMusic(MusicTrack track, MusicScore? score, CoreReading? clock)
        {
            streaming = Files.ContainsKey(track);
            if (!streaming)
            {
                return;
            }

            var begin = adapter.Begin(score ?? MusicPlanAdapter.Idle(track, clock?.Tick ?? 0), clock?.Tick ?? 0, score is not null);
            Engine.Begin(begin, clock);
            queue.Start(Now);
            Starts++;
            Pump();
        }

        private void Pump()
        {
            // Two halves in the stream's buffer: a block goes in as long as one of them is free.
            while (streaming && queue.Queued(Now) <= Block)
            {
                Engine.Fill(block, Block, queue.Queued(Now));
                queue.Wrote(Block);
                for (var i = 0; i < Block; i++, written++)
                {
                    var left = block[i * 2] * 32768f;
                    if (left > Marker * 0.05f)
                    {
                        Written.Add((written, (int)MathF.Round(block[(i * 2) + 1] * 32768f / left * Marker)));
                    }
                }
            }
        }
    }
}
