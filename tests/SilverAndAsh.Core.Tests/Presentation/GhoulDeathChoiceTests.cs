using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Which death a ghoul dies (issue #1480): by chance from the seed of the run, never the same three times in a row.</summary>
public class GhoulDeathChoiceTests
{
    private const int Deaths = 60;

    [Fact]
    public void The_same_seed_gives_the_same_deaths() =>
        Assert.All(Enumerable.Range(0, 200), seed => Assert.Equal(Draw(seed), Draw(seed)));

    [Fact]
    public void Another_seed_gives_other_deaths() =>
        Assert.True(Enumerable.Range(0, 200).Select(seed => string.Join(' ', Draw(seed))).Distinct().Count() == 200);

    [Fact]
    public void Never_the_same_death_three_times_in_a_row_but_twice() =>
        Assert.All(Enumerable.Range(0, 200).Select(Draw), deaths =>
        {
            Assert.DoesNotContain(Enumerable.Range(2, Deaths - 2), i => deaths[i] == deaths[i - 1] && deaths[i] == deaths[i - 2]);
            Assert.Contains(Enumerable.Range(1, Deaths - 1), i => deaths[i] == deaths[i - 1]);
        });

    [Fact]
    public void All_three_deaths_come_about_equally_often()
    {
        var deaths = Enumerable.Range(0, 200).SelectMany(Draw).ToList();

        Assert.All(Enum.GetValues<GhoulDeathStyle>(), style =>
            Assert.InRange(deaths.Count(death => death == style) / (float)deaths.Count, 0.30f, 0.37f));
    }

    private static GhoulDeathStyle[] Draw(int seed)
    {
        var choice = new GhoulDeathChoice(seed);
        return [.. Enumerable.Range(0, Deaths).Select(_ => choice.Next())];
    }
}
