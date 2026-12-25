using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1582: the mix the human chose ("version B" of its listening test). Gorm, the reveal of a chest and the boss
/// music stand out - their files are louder (tools/audio/lautstaerke.py; the boss music by bossmusik-1591/bauen.py) - and
/// everything else plays 4 dB lower. Two
/// groups, not a value per sound.
/// </summary>
public class LoudnessGroupTests
{
    /// <summary>-4 dB as a factor, the value of the accepted probe.</summary>
    private const float FourDecibelsDown = 0.631f;

    private const float Tolerance = 1e-5f;

    /// <summary>The files the accepted probe made louder, named as its groups name them (design/proben/audio/laut-1582/bauen.py).</summary>
    private static bool IsLouderFile(string file) =>
        file.StartsWith("p1-gorm-", StringComparison.Ordinal)
        || file.StartsWith("kiste-enthuellung-", StringComparison.Ordinal)
        || file == "kiste-freigeschaltet.wav";

    [Fact]
    public void Every_sound_of_pack_1_is_in_the_group_of_its_files_so_a_new_one_cannot_be_forgotten()
    {
        Assert.All(Enum.GetValues<SoundKind>(), kind =>
        {
            var files = SoundPack.Pack1.Variants(kind);
            var louder = files.Count(IsLouderFile);
            Assert.True(louder == 0 || louder == files.Length, $"{kind} mixes louder files with others");
            Assert.Equal(louder > 0 ? 1f : FourDecibelsDown, SoundBoard.VolumeOf(kind), Tolerance);
        });
    }

    [Fact]
    public void Everything_else_is_four_decibels_down()
    {
        Assert.Equal(-4.0, 20.0 * Math.Log10(SoundBoard.RestVolume), 2);
        Assert.Equal(SoundBoard.RestVolume, SoundBoard.SoundVolume);
        Assert.Equal(FourDecibelsDown, Balance.Default.Well.WaterVolume, Tolerance);
    }

    [Theory]
    [InlineData(MusicTrack.Title, 0.8f * FourDecibelsDown)]
    [InlineData(MusicTrack.Catacombs, FourDecibelsDown)]
    [InlineData(MusicTrack.Merchant, FourDecibelsDown)]
    [InlineData(MusicTrack.Antechamber, FourDecibelsDown)]
    [InlineData(MusicTrack.BossFight, 1.99f)]
    public void Only_the_boss_music_is_not_turned_down(MusicTrack track, float volume) =>
        Assert.Equal(volume, SoundBoard.MusicVolume(track), Tolerance);

    [Fact]
    public void A_planned_boss_piece_keeps_its_volume_over_the_quieter_stream_of_the_run()
    {
        // While the world plans the music the stream has the catacombs' volume and the boss piece brings the ratio with it:
        // the product is what is heard, and it is the boss volume of balance.json as before.
        var heard = SoundBoard.MusicVolume(MusicTrack.Catacombs) * MusicMixer.PlannedGain(MusicTrack.BossFight, Balance.Default.Music);

        Assert.Equal(Balance.Default.Music.BossVolume, heard, Tolerance);
    }

    [Theory]
    [InlineData(WeaponKind.Rifle, "gewehr-schuss.wav")]
    [InlineData(WeaponKind.Blunderbuss, "donnerbuechse-schuss.wav")]
    public void A_player_who_fires_a_long_gun_is_heard_with_its_own_shot(WeaponKind weapon, string file)
    {
        // Issue #1565, played tick by tick: the shot's event of the world, the cue of the pack the game starts with.
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n."), 1, Balance.Default);
        world.Player.Equip(0, weapon);
        var cues = new SoundCues(1);
        var heard = new List<SoundCue>();

        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && heard.Count == 0; tick++)
        {
            world.Tick(PlayerInput.None with { Shoot = true });
            heard.AddRange(cues.For(world.Events, SoundPack.Default, SoundListener.Of(world.Player), world.Balance.Hearing)
                .Where(cue => cue.File == file));
        }

        var shot = Assert.Single(heard);
        Assert.Equal(FourDecibelsDown, shot.Volume, Tolerance);
    }

    [Fact]
    public void Gorm_is_heard_at_full_volume_and_a_step_of_a_player_four_decibels_below()
    {
        var cues = new SoundCues(1).For([new GormSlammed(9), new PlayerJumped(0)], SoundPack.Default);

        Assert.Equal(1f, Assert.Single(cues, cue => cue.Kind == SoundKind.GormSlam).Volume, Tolerance);
        Assert.Equal(FourDecibelsDown, Assert.Single(cues, cue => cue.Kind == SoundKind.Jump).Volume, Tolerance);
    }
}
