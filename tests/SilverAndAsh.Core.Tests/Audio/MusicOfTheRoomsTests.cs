using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Audio.Mixer;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The older boss piece (<c>musik-boss</c>, issue #1254) in the rooms around the boss: it plays in the antechamber at
/// the teleporter and in the boss room before and after the fight, the level music comes back when the last player
/// has left both. Every test steps tick by tick with the values the plan really has (<see cref="Balance.Default"/>).
/// </summary>
public class MusicOfTheRoomsTests
{
    private const int Fpt = 44100 / 60;
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int CatacombsBar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
    private static readonly int OlderBar = MusicPieces.Table[MusicTrack.Antechamber].TicksPerBar;
    private static readonly MusicPiece BossPiece = MusicPieces.InRun[MusicTrack.BossFight];
    private static readonly int OutroTicks = BossPiece.Section(BossSections.Outro).Bars * BossPiece.TicksPerBar;
    private static readonly MusicSource Source = new(PcmClip.Constant(Fpt, 0.1f, 0.1f), null);

    [Fact]
    public void The_older_boss_piece_is_the_file_musik_boss_at_96_BPM_in_16_bars()
    {
        var piece = MusicPieces.Table[MusicTrack.Antechamber];

        Assert.Equal("musik-boss.ogg", piece.File);
        Assert.Equal((96, 16, 150), (piece.Bpm, piece.Bars, piece.TicksPerBar));
        Assert.Empty(piece.Sections);
        Assert.Contains("musik-boss.ogg", SoundBoard.AllFiles);
        Assert.Equal(SoundBoard.AntechamberMusicVolume, SoundBoard.MusicVolume(MusicTrack.Antechamber, Music));
    }

    [Fact]
    public void Catacombs_then_antechamber_then_boss_room_then_the_fight_then_the_victory_then_out_again()
    {
        var music = new WorldMusic(Music, 0);
        var changes = new List<MusicEntry>();
        long Step(long tick, bool bossRoom, bool antechamber, params GameEvent[] events)
        {
            music.Step(tick, null, [.. events], bossRoom, antechamber);
            changes.AddRange(music.Score.Plan.Where(entry => entry.Kind == MusicChangeKind.Track && !changes.Contains(entry)));
            return tick;
        }

        // 1. The level music plays; nothing is planned.
        for (long tick = 1; tick < 100; tick++)
        {
            Step(tick, false, false);
            Assert.Equal(MusicTrack.Catacombs, music.Score.Track);
        }

        Assert.Empty(changes);

        // 2. A player steps into the antechamber at 100: the older piece begins on the first bar of the level music at
        // least V ahead, and the level music plays until then.
        Step(100, false, true);
        var intoAntechamber = Assert.Single(changes);
        Assert.Equal(new MusicEntry((100 + V + CatacombsBar - 1) / CatacombsBar * CatacombsBar, MusicChangeKind.Track, MusicTrack.Antechamber), intoAntechamber);
        for (var tick = 101L; tick < intoAntechamber.Tick; tick++)
        {
            Step(tick, false, true);
            Assert.Equal(MusicTrack.Catacombs, music.Score.Track);
        }

        Step(intoAntechamber.Tick, false, true);
        Assert.Equal(MusicTrack.Antechamber, music.Score.Track);

        // 3. Through the door into the boss room (nobody is in the antechamber for a tick): the same piece plays on.
        for (var tick = intoAntechamber.Tick + 1; tick < intoAntechamber.Tick + 3000; tick++)
        {
            Step(tick, tick > intoAntechamber.Tick + 1000, tick <= intoAntechamber.Tick + 1000);
            Assert.Equal(MusicTrack.Antechamber, music.Score.Track);
        }

        Assert.Single(changes);

        // 4. The fight begins: the boss piece on the first bar of the older piece at least V ahead.
        var fight = intoAntechamber.Tick + 3000;
        Step(fight, true, false, new BossFightStarted());
        var intoTheFight = Assert.Single(changes, entry => entry.Track == MusicTrack.BossFight);
        Assert.Equal(0, (intoTheFight.Tick - intoAntechamber.Tick) % OlderBar);
        Assert.InRange(intoTheFight.Tick - fight, V, V + OlderBar - 1);
        for (var tick = fight + 1; tick <= intoTheFight.Tick; tick++)
        {
            Step(tick, true, false);
        }

        Assert.Equal(MusicTrack.BossFight, music.Score.Track);

        // 5. Gorm falls: the outro, and on its last tick the older piece (the player stays in the room).
        var fall = intoTheFight.Tick + 600;
        for (var tick = intoTheFight.Tick + 1; tick < fall; tick++)
        {
            Step(tick, true, false);
        }

        Step(fall, true, false, new GormDied(1), new BossFightEnded());
        var outro = music.Score.Plan.Single(entry => entry.Section == BossSections.Outro).Tick;
        var end = outro + OutroTicks;
        for (var tick = fall + 1; tick < end; tick++)
        {
            Step(tick, true, false);
            Assert.Equal(MusicTrack.BossFight, music.Score.Track);
        }

        var afterTheFight = Assert.Single(changes, entry => entry.Track == MusicTrack.Antechamber && entry.Tick > fall);
        Assert.Equal(end, afterTheFight.Tick);
        Step(end, true, false);
        Assert.Equal(MusicTrack.Antechamber, music.Score.Track);

        // 6. The player leaves the boss room (and the antechamber): the level music on a bar of the older piece.
        var leaves = end + 1000;
        for (var tick = end + 1; tick < leaves; tick++)
        {
            Step(tick, true, false);
        }

        Step(leaves, false, false);
        var out_ = Assert.Single(changes, entry => entry.Track == MusicTrack.Catacombs);
        Assert.Equal(0, (out_.Tick - end) % OlderBar);
        Assert.InRange(out_.Tick - leaves, V, V + OlderBar - 1);
    }

    [Fact]
    public void A_second_player_in_the_antechamber_keeps_the_older_piece_when_the_first_leaves_the_boss_room()
    {
        // Online co-op: one player in either room is enough.
        var music = new WorldMusic(Music, 0);
        for (long tick = 1; tick < 2000; tick++)
        {
            music.Step(tick, null, [], aPlayerIsInTheBossRoom: tick % 2 == 0, aPlayerIsInTheAntechamber: tick % 2 == 1);
        }

        Assert.Equal(MusicTrack.Antechamber, music.Score.Track);
        Assert.Empty(music.Score.Plan);
    }

    [Fact]
    public void The_pieces_are_faded_over_one_bar_of_the_piece_that_goes()
    {
        // Catacombs -> antechamber: a bar of the level music (240 ticks); antechamber -> catacombs: a bar of the older piece (150).
        var into = MusicPlanAdapter.Translate(
            MusicTrack.Catacombs, 0, [new MusicEntry(CatacombsBar, MusicChangeKind.Track, MusicTrack.Antechamber)], _ => Source, Fpt, MusicPieces.Table);
        Assert.Equal([0, CatacombsBar], into.Segments.Select(segment => segment.CrossFadeTicks).ToArray());

        var back = MusicPlanAdapter.Translate(
            MusicTrack.Antechamber, 0, [new MusicEntry(OlderBar * 4, MusicChangeKind.Track, MusicTrack.Catacombs)], _ => Source, Fpt, MusicPieces.Table);
        Assert.Equal([0, OlderBar], back.Segments.Select(segment => segment.CrossFadeTicks).ToArray());
    }

    [Fact]
    public void Phase_1_and_the_percussion_planned_for_good_end_in_a_loop_after_the_horizon_and_never_hang()
    {
        // Issue #1254: the two sections follow each other in a circle - without the horizon the plan would never end.
        var plan = MusicPlanAdapter.Translate(MusicTrack.BossFight, 0, [], _ => Source, Fpt, MusicPieces.Table);

        var bar = BossPiece.TicksPerBar;
        var segments = plan.Segments;
        // (first bar, bars) of the file: phase 1, the percussion, the loop, the percussion, the loop.
        Assert.Equal(
            [(1, 8), (35, 8), (3, 6), (35, 8), (3, 6)],
            segments.Take(5).Select(segment => ((int)(segment.FirstFrame / (bar * Fpt)) + 1, (int)(segment.Frames / (bar * Fpt)))).ToArray());
        Assert.Equal([0L, 8L * bar, 16L * bar, 22L * bar, 30L * bar], segments.Take(5).Select(segment => segment.StartTick).ToArray());
        Assert.True(segments[^1].Loops);
        Assert.All(segments.Take(segments.Count - 1), segment => Assert.False(segment.Loops));
        Assert.InRange(segments.Count, 100, 1000);
    }

    // ---- the world: the antechamber with its teleporter, then the door into the boss room ----------------------------

    [Fact]
    public void In_the_world_the_older_piece_begins_in_the_antechamber_and_plays_on_through_the_boss_door()
    {
        const string map = "#.P..#\n##..##\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#...G#";
        var world = BossDoorWorld(map);
        Assert.Equal(MusicTrack.Catacombs, world.Music.Score.Track);

        var seen = new List<MusicEntry>();
        for (var tick = 0; tick < 2 * CatacombsBar; tick++)
        {
            world.Tick(PlayerInput.None);
            seen.AddRange(world.Music.Score.Plan.Where(entry => !seen.Contains(entry)));
        }

        // The player starts in the antechamber: the first bar of the level music at least V ahead.
        Assert.Equal(MusicTrack.Antechamber, world.Music.Score.Track);
        var change = Assert.Single(seen);
        Assert.Equal(MusicTrack.Antechamber, change.Track);
        Assert.Equal(0, change.Tick % CatacombsBar);
        Assert.InRange(change.Tick, V, V + CatacombsBar);

        // Open the door and walk into the boss room until it seals: the music does not change.
        world.Tick(PlayerInput.None with { Interact = true });
        var room = world.Rooms[1];
        for (var i = 0; i < 180 && !room.IsSealed; i++)
        {
            // Forward and towards the middle of the opening, as a player aims for a door (Move.X goes to the view's right).
            var door = world.Doors[0];
            var aside = Math.Clamp((((door.BoxMin.X + door.BoxMax.X) / 2f) - world.Player.Position.X) * 2f, -1f, 1f);
            var direction = new Vector3(aside, 0f, 1f);
            var view = world.Player.View;
            world.Tick(new PlayerInput(new Vector2(Vector3.Dot(direction, view.FlatRight), Vector3.Dot(direction, view.FlatForward)), Vector2.Zero, false));
            Assert.Equal(MusicTrack.Antechamber, world.Music.Score.Track);
            Assert.Empty(world.Music.Score.Plan);
        }

        Assert.True(room.IsSealed);
        Assert.Equal(MusicTrack.Antechamber, world.Music.Score.Track);
    }

    private static GameWorld BossDoorWorld(string map)
    {
        List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => Enumerable.Range(1, 4).Select(x => (x, z))).ToList();

        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Antechamber, "antechamber", 0, 0, 6, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Boss, "boss", 0, 2, 6, 8, 1, Rows(2, 9), [(4, 9)], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South, DoorKind.Boss) { MoreCells = [(3, 1)] }];
        TeleporterPlan[] teleporters = [new(2, 0, 0, TeleporterSite.BossGate)];
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default, doors, rooms, teleporters: teleporters);
        return world;
    }
}
