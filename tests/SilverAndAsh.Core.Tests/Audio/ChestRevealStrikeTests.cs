using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1640: the reveal sound of a chest strikes with the picture. The strikes are baked into the files, so the files
/// are read: around every strike of <see cref="ChestRevealTiming"/> the loudest tick is the one of the strike.
/// </summary>
public class ChestRevealStrikeTests
{
    private const int WavHeaderBytes = 44;
    private const int SamplesPerTick = 44_100 / SimulationClock.TicksPerSecond;
    private const int SearchTicks = 12;
    private const int StepsPerTick = 5;

    [Theory]
    [InlineData(ItemTier.Common, "kiste-enthuellung-1-common.wav")]
    [InlineData(ItemTier.Rare, "kiste-enthuellung-2-rare.wav")]
    [InlineData(ItemTier.Epic, "kiste-enthuellung-3-epic.wav")]
    [InlineData(ItemTier.Legendary, "kiste-enthuellung-4-legendary.wav")]
    [InlineData(ItemTier.Vampiric, "kiste-enthuellung-5-vampiric.wav")]
    public void Every_strike_of_the_file_falls_on_its_tick_of_the_reveal(ItemTier tier, string file)
    {
        var bytes = File.ReadAllBytes(Path.Combine(RepositoryFiles.Find("assets/audio"), file));
        var samples = new short[(bytes.Length - WavHeaderBytes) / sizeof(short)];
        Buffer.BlockCopy(bytes, WavHeaderBytes, samples, 0, samples.Length * sizeof(short));

        for (var strike = 1; strike <= ChestRevealTiming.StrikeCount(tier); strike++)
        {
            var tick = ChestRevealTiming.StrikeTick(strike);
            var loudest = Enumerable.Range((tick - SearchTicks) * StepsPerTick, 2 * SearchTicks * StepsPerTick)
                .MaxBy(step => Energy(samples, step * SamplesPerTick / StepsPerTick)) / (double)StepsPerTick;

            Assert.InRange(loudest - tick, -1.0, 1.0);
        }
    }

    /// <summary>The energy of one tick of the file from <paramref name="start"/> on.</summary>
    private static double Energy(short[] samples, int start) =>
        samples.Skip(start).Take(SamplesPerTick).Sum(sample => (double)sample * sample);
}
