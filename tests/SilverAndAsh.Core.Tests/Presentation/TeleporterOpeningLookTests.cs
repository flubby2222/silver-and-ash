using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

// Issue #1808: the rule that puts the textures between two models together, texel by texel.
public class TeleporterOpeningLookTests
{
    // How far a texel is on its way: it may only ever go up as the teleporter opens - then nothing flickers.
    private static int Rank(TeleporterTexel texel) => texel switch
    {
        TeleporterTexel.Blind => 0,
        TeleporterTexel.Clear => 1,
        TeleporterTexel.Edge => 2,
        TeleporterTexel.EdgeSoft => 3,
        TeleporterTexel.Way => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(texel)),
    };

    private static IEnumerable<(float Height, float Order, float Dot)> Samples() =>
        from height in Enumerable.Range(0, 11).Select(i => i / 10f)
        from order in Enumerable.Range(0, 101).Select(i => i / 100f)
        from x in Enumerable.Range(0, 16)
        select (height, order, TeleporterOpeningLook.Dot(x % 4, x / 4));

    [Fact]
    public void Every_texel_only_moves_forward_as_the_teleporter_opens()
    {
        Assert.All(Samples(), texel =>
        {
            var glass = Enumerable.Range(0, TeleporterOpenings.Open + 1)
                .Select(stage => Rank(TeleporterOpeningLook.Glass(stage, texel.Height, texel.Order, texel.Dot))).ToList();
            var stone = Enumerable.Range(0, TeleporterOpenings.Open + 1)
                .Select(stage => Rank(TeleporterOpeningLook.Stone(stage, texel.Dot))).ToList();
            Assert.Equal(glass.Order(), glass);
            Assert.Equal(stone.Order(), stone);
        });
    }

    [Theory]
    [InlineData(0, TeleporterTexel.Blind)]
    [InlineData(TeleporterOpenings.Clear, TeleporterTexel.Clear)]
    [InlineData(TeleporterOpenings.Open, TeleporterTexel.Way)]
    public void At_the_stage_of_a_state_every_texel_shows_that_model(int stage, TeleporterTexel shown)
    {
        Assert.All(Samples(), texel => Assert.Equal(shown, TeleporterOpeningLook.Glass(stage, texel.Height, texel.Order, texel.Dot)));
        Assert.All(Samples(), texel => Assert.Equal(shown, TeleporterOpeningLook.Stone(stage, texel.Dot)));
    }

    [Fact]
    public void The_way_opens_from_the_door_outwards_behind_a_bright_edge()
    {
        var half = TeleporterOpenings.Clear + (TeleporterOpenings.OpenTicks / 2);
        var reach = (float)(TeleporterOpenings.OpenTicks / 2) / TeleporterOpenings.OpenTicks;

        Assert.Equal(TeleporterTexel.Way, TeleporterOpeningLook.Glass(half, 0.5f, 0.1f, 0.5f));
        Assert.Equal(TeleporterTexel.Edge, TeleporterOpeningLook.Glass(half, 0.5f, reach - 0.01f, 0.5f));
        Assert.Equal(TeleporterTexel.EdgeSoft, TeleporterOpeningLook.Glass(half, 0.5f, reach - TeleporterOpeningLook.EdgeWidth - 0.01f, 0.5f));
        Assert.Equal(TeleporterTexel.Clear, TeleporterOpeningLook.Glass(half, 0.5f, reach + 0.01f, 0.5f));
    }

    [Fact]
    public void Blind_silver_clears_from_the_top_down()
    {
        var early = TeleporterOpenings.WakeTicks / 3;

        Assert.Equal(TeleporterTexel.Clear, TeleporterOpeningLook.Glass(early, 1f, 0.5f, 0.2f));
        Assert.Equal(TeleporterTexel.Blind, TeleporterOpeningLook.Glass(early, 0f, 0.5f, 0.2f));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(1.16f)]
    public void The_arches_start_in_the_door_and_grow_like_those_painted_on_the_glass(float stretch)
    {
        var middle = 1.10f * stretch;

        Assert.InRange(TeleporterOpeningLook.ArchOrder(0f, middle, stretch), 0f, 0.001f);

        // The side of the outermost painted arch (0.285 x 0.84 m), the foot of the second one (0.60).
        Assert.Equal(0.84f, TeleporterOpeningLook.ArchOrder(0.285f * 0.84f, middle, stretch), 0.001f);
        Assert.Equal(0.60f, TeleporterOpeningLook.ArchOrder(0f, middle - (0.80f * stretch * 0.60f), stretch), 0.001f);

        // And never smaller further out, up or down.
        foreach (var (across, up) in new[] { (1f, 0f), (0f, 1f), (0f, -1f), (0.7f, 0.7f) })
        {
            var sizes = Enumerable.Range(0, 30).Select(i => TeleporterOpeningLook.ArchOrder(across * i * 0.01f, middle + (up * i * 0.04f), stretch)).ToList();
            Assert.Equal(sizes.Order(), sizes);
        }
    }

    // The glass of the model, corner by corner: every point lies on its own mirror.
    [Fact]
    public void Every_corner_of_the_glass_is_found_on_its_mirror()
    {
        var glass = GlbVertices.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/teleporter_unlocked.glb")))[TeleporterLook.Crystal];

        var found = glass.Select(TeleporterOpeningLook.OnGlass).ToList();

        Assert.All(found, place =>
        {
            Assert.InRange(MathF.Abs(place.Across), 0f, 0.27f);
            Assert.InRange(place.Up, 0.35f, 0.30f + (1.95f * place.Stretch));
        });
        Assert.Equal([1f, 1.16f], found.Select(place => place.Stretch).Distinct().Order().ToArray());
        Assert.Equal(glass.Length / 3, found.Count(place => place.Stretch > 1f));
    }
}
