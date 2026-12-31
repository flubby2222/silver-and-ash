using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>Issue #831: sounds that follow themselves quickly ring out instead of cutting each other off.</summary>
public class SoundVoicesTests
{
    [Fact]
    public void A_knife_on_stone_has_a_voice_for_every_stone_one_knife_can_meet()
    {
        // Every ricochet and the stone that keeps the knife play the same sound, a few ticks apart.
        var stones = Balance.Default.KnifeFlight.Ricochets + 1;

        Assert.True(SoundVoices.Of(SoundKind.KnifeStoneHit) >= stones, $"{SoundVoices.Of(SoundKind.KnifeStoneHit)} voices for {stones} stones");
    }

    [Fact]
    public void Every_other_sound_keeps_its_one_voice()
    {
        // Issue #1559 gives the spanning of the crossbow skeleton voices of its own (two skeletons at once), issue #1567 the
        // call of the crypt warden (two wardens of a level may call one after the other), issue #1581 the leap of the
        // stronger ghoul.
        SoundKind[] several =
        [
            SoundKind.KnifeStoneHit, SoundKind.CrossbowSkeletonWindUp, SoundKind.CryptWardenSummonWindUp, SoundKind.GhoulLeapAnnounced,
        ];

        foreach (var kind in Enum.GetValues<SoundKind>().Where(kind => !several.Contains(kind)))
        {
            Assert.Equal(1, SoundVoices.Of(kind));
        }
    }

    [Fact]
    public void Sounds_in_a_row_take_the_voices_in_turn_so_none_is_cut_off_before_all_others_were_used()
    {
        foreach (var voices in (int[])[2, 3, SoundVoices.Of(SoundKind.KnifeStoneHit)])
        {
            var last = -1;
            var played = new List<int>();
            for (var hit = 0; hit < 3 * voices; hit++)
            {
                last = SoundVoices.Next(last, voices);
                played.Add(last);
            }

            Assert.All(played, voice => Assert.InRange(voice, 0, voices - 1));
            for (var start = 0; start + voices <= played.Count; start++)
            {
                Assert.Equal(voices, played.Skip(start).Take(voices).Distinct().Count());
            }
        }
    }

    [Fact]
    public void A_sound_with_one_voice_always_plays_on_it()
    {
        Assert.Equal(0, SoundVoices.Next(-1, 1));
        Assert.Equal(0, SoundVoices.Next(0, 1));
        Assert.Equal(0, SoundVoices.Next(5, 0));
    }
}
