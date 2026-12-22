using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Audio.Mixer;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The level music comes back after the boss fight (issue #1219, music architecture, section 5, row "Bosskampf -> Sieg"):
/// once the outro is over and no player stands in the boss room any more, <see cref="WorldMusic"/> wants the catacombs
/// again. Every test steps tick by tick with the values the plan really has (<see cref="Balance.Default"/>); the world test
/// drives the plan of a real world through <see cref="MusicPlanAdapter"/> with the piece table of the game
/// (<see cref="MusicPieces.Table"/>, whose boss piece is <see cref="MusicPieces.BossR43"/> with its sections).
/// </summary>
public class MusicAfterTheBossTests
{
    private const int Fall = 601;
    private const int Rate = 44100;
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int CatacombsBar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
    private static readonly MusicPiece BossPiece = MusicPieces.InRun[MusicTrack.BossFight];
    private static readonly int OutroTicks = BossPiece.Section(BossSections.Outro).Bars * BossPiece.TicksPerBar;

    private static readonly Balance Tough = Balance.Default with
    {
        // Issue #978: the walk after the fight keeps its timing - the faster pace of an empty level is not what is tested here.
        Player = Balance.Default.Player with { MaxHealth = 1_000_000, EmptyLevelSpeedFactor = 1f },
    };

    [Fact]
    public void A_player_who_leaves_early_waits_for_the_end_of_the_outro_then_the_catacombs_are_planned_on_a_bar()
    {
        var (music, outro) = FightEndedWithOutro();
        var end = outro + OutroTicks;

        // The player is out of the room from the fall on: nothing is wished before the outro has run out.
        var wished = (long?)null;
        for (var tick = Fall + 1; tick <= end + (2 * CatacombsBar); tick++)
        {
            music.Step(tick, null, [], aPlayerIsInTheBossRoom: false);
            if (wished is null && music.Score.Plan.Any(entry => entry.Kind == MusicChangeKind.Track))
            {
                wished = tick;
            }
        }

        // The change is planned V ticks ahead, so that it begins on the tick the outro ends - no earlier.
        Assert.Equal(end - V, wished);
        Assert.Equal(MusicTrack.Catacombs, music.Score.Track);
        Assert.Equal(new MusicClock(end, CatacombsBar, MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBeat), music.Score.Clock);
        Assert.Empty(music.Score.Plan);
    }

    [Fact]
    public void A_player_who_leaves_after_the_outro_brings_the_catacombs_back_from_that_tick_plus_V_on_a_bar_of_the_older_boss_pieces_grid()
    {
        var (music, outro) = FightEndedWithOutro();
        var end = outro + OutroTicks;
        var leaves = end + 700;
        for (var tick = Fall + 1; tick < leaves; tick++)
        {
            music.Step(tick, null, [], aPlayerIsInTheBossRoom: true);
            Assert.DoesNotContain(music.Score.Plan, entry => entry.Kind == MusicChangeKind.Track && entry.Track == MusicTrack.Catacombs);
        }

        Assert.Equal(MusicTrack.Antechamber, music.Score.Track);
        music.Step(leaves, null, [], aPlayerIsInTheBossRoom: false);

        var change = Assert.Single(music.Score.Plan);
        Assert.Equal(MusicChangeKind.Track, change.Kind);
        Assert.Equal(MusicTrack.Catacombs, change.Track);
        // The older boss piece plays since the end of the outro (issue #1254): its bars (150 ticks) are the grid now.
        var olderBar = MusicPieces.Table[MusicTrack.Antechamber].TicksPerBar;
        Assert.InRange(change.Tick - leaves, V, V + olderBar - 1);
        Assert.Equal(0, (change.Tick - end) % olderBar);
    }

    [Fact]
    public void A_player_who_stays_in_the_room_hears_the_older_boss_piece_after_the_outro()
    {
        // Issue #1254: after the outro the older boss piece takes over instead of silence; it is planned once, V ticks
        // before the outro ends, and stays.
        var (music, outro) = FightEndedWithOutro();
        var end = outro + OutroTicks;

        var changes = new List<MusicEntry>();
        for (var tick = Fall + 1; tick < end + 6000; tick++)
        {
            music.Step(tick, null, [], aPlayerIsInTheBossRoom: true);
            changes.AddRange(music.Score.Plan.Where(entry => entry.Kind == MusicChangeKind.Track && !changes.Contains(entry)));
            Assert.Equal(tick < end ? MusicTrack.BossFight : MusicTrack.Antechamber, music.Score.Track);
        }

        var change = Assert.Single(changes);
        Assert.Equal((MusicTrack.Antechamber, end), (change.Track, change.Tick));
        Assert.Empty(music.Score.Plan);
    }

    [Fact]
    public void In_a_world_a_player_who_stays_in_the_boss_room_hears_the_older_boss_piece_after_the_outro()
    {
        // Issue #1254: instead of silence the older boss piece (96 BPM) plays on from the end of the outro, in a loop.
        var run = new WorldRun();
        run.EndTheFight();
        var end = run.OutroBegins + OutroTicks;

        run.TickUntil(PlayerInput.None, world => world.Ticks >= end + 3600);

        Assert.True(run.InTheBossRoom());
        Assert.Equal(MusicTrack.Antechamber, run.World.Music.Score.Track);
        Assert.Empty(run.World.Music.Score.Plan);
        Assert.DoesNotContain(run.Plans.Last().Segments, segment => segment.Base == run.Catacombs.Base && segment.StartTick > end);
        var older = run.Plans.Last().Segments.Single(segment => segment.Base == run.Boss.Base && segment.StartTick == end);
        Assert.True(older.Loops);
        Assert.Equal(MusicPieces.BossR43.TicksPerBar, older.CrossFadeTicks);
    }

    [Fact]
    public void In_a_world_the_catacombs_come_back_through_the_adapter_with_the_pieces_of_the_game_after_a_player_leaves()
    {
        var run = new WorldRun();
        run.EndTheFight();
        var end = run.OutroBegins + OutroTicks;
        run.TickUntil(PlayerInput.None, world => world.Ticks >= end + 120);
        Assert.Equal(MusicTrack.Antechamber, run.World.Music.Score.Track);

        // The player walks out of the boss room, back through the door they came in by.
        run.WalkOut();
        var leftAt = run.World.Ticks;
        // (The doorway still counts as the boss room's, issue #1254: the player walks on into the start room.)
        run.TickUntil(PlayerInput.None with { Move = new Vector2(0f, -1f) }, world => world.Music.Score.Track == MusicTrack.Catacombs);

        // The plan wished the change at the tick the player left, V ticks ahead at the least and on a bar of the boss grid.
        var change = Assert.Single(run.Entries, entry => entry.Kind == MusicChangeKind.Track && entry.Track == MusicTrack.Catacombs);
        Assert.InRange(change.Tick - leftAt, V, V + BossPiece.TicksPerBar);
        Assert.Equal(change.Tick, run.World.Ticks);
        var plan = run.Plans.Last();
        var back = plan.Segments.Single(segment => segment.Base == run.Catacombs.Base && segment.StartTick == change.Tick);
        // The older boss piece (96 BPM) plays when the player leaves: the cross-fade is one of its bars, 150 ticks.
        Assert.Equal(MusicPieces.Table[MusicTrack.Antechamber].TicksPerBar, back.CrossFadeTicks);
        Assert.True(back.Loops);
    }

    private static (WorldMusic Music, long Outro) FightEndedWithOutro()
    {
        var music = new WorldMusic(Music, 0);
        for (var tick = 1; tick < 10; tick++)
        {
            music.Step(tick, null, []);
        }

        music.Step(10, null, [new BossFightStarted()]);
        for (var tick = 11; tick < Fall; tick++)
        {
            music.Step(tick, null, []);
        }

        music.Step(Fall, null, [new GormDied(1), new BossFightEnded()]);
        var outro = music.Score.Plan.Single(entry => entry.Section == BossSections.Outro).Tick;
        Assert.Equal(MusicTrack.BossFight, music.Score.Track);
        return (music, outro);
    }

    /// <summary>A hall world with a player who walked in, stepped the way the game steps the world, its music and the adapter.</summary>
    private sealed class WorldRun
    {
        private readonly List<MusicEntry> _entries = [];

        public WorldRun()
        {
            World = GormHallWorld(balance: Tough);
            Catacombs = new MusicSource(PcmClip.Constant(Rate, 0.25f, 0.25f), null);
            Boss = new MusicSource(PcmClip.Constant(Rate, 0.5f, 0.5f), null);
            Adapter = new MusicPlanAdapter(Rate, track => track == MusicTrack.Catacombs ? Catacombs : Boss, MusicPieces.Table);
            Plans.Add(Adapter.Begin(World.Music.Score, World.Ticks));
        }

        public GameWorld World { get; }

        public MusicSource Catacombs { get; }

        /// <summary>The source of every other piece (the boss piece and the older boss piece).</summary>
        public MusicSource Boss { get; }

        public List<MixPlan> Plans { get; } = [];

        /// <summary>Every entry the world's plan has had so far.</summary>
        public IReadOnlyList<MusicEntry> Entries => _entries;

        public long OutroBegins => Entries.First(entry => entry.Section == BossSections.Outro).Tick;

        private MusicPlanAdapter Adapter { get; }

        public bool InTheBossRoom() => World.Rooms[1].Cells.Contains(Level.ToGrid(World.Players[0].Position.X, World.Players[0].Position.Z));

        /// <summary>Walks into the hall until the boss piece plays, kills Gorm and ticks until the fight has ended.</summary>
        public void EndTheFight()
        {
            EnterGormHall(World);
            TickUntil(PlayerInput.None, world => world.Music.Score.Track == MusicTrack.BossFight);
            World.Gorm!.TakeDamage(World.Gorm.Health, []);
            TickUntil(PlayerInput.None, world => world.Events.Any(e => e is BossFightEnded));
        }

        /// <summary>
        /// The player walks out of the hall by the door: a column stands in the way in the middle, so a step aside, down
        /// the hall, back to the middle and through the door (Move.X = 1 goes towards smaller X, Move.Y = -1 back).
        /// </summary>
        public void WalkOut()
        {
            TickUntil(PlayerInput.None with { Move = new Vector2(1f, 0f) }, world => world.Players[0].Position.X <= 5f);
            TickUntil(PlayerInput.None with { Move = new Vector2(0f, -1f) }, world => world.Players[0].Position.Z <= 10f);
            TickUntil(PlayerInput.None with { Move = new Vector2(-1f, 0f) }, world => world.Players[0].Position.X >= 7f);
            TickUntil(PlayerInput.None with { Move = new Vector2(0f, -1f) }, _ => !InTheBossRoom());
        }

        /// <summary>Ticks (at most two minutes) until <paramref name="done"/> holds; the adapter follows each tick.</summary>
        public void TickUntil(PlayerInput input, Func<GameWorld, bool> done)
        {
            for (var i = 0; i < 120 * SimulationClock.TicksPerSecond && !done(World); i++)
            {
                World.Tick(input);
                _entries.AddRange(World.Music.Score.Plan.Where(entry => !_entries.Contains(entry)));
                if (Adapter.Step(World.Ticks, World.Music.Score) is { } changed)
                {
                    Plans.Add(changed);
                }
            }

            Assert.True(done(World), $"The world never came there: tick {World.Ticks}, player at {World.Players[0].Position}, gorm {World.Gorm?.Position} dead {World.Gorm?.IsDead}.");
        }
    }
}
