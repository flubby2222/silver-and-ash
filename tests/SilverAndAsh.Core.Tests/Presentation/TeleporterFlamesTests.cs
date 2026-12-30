using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

// Issue #1575: the moving cold flames in the fire bowls of the teleporter.
public class TeleporterFlamesTests
{
    private static readonly Vector3 Eye = new(0f, 1.6f, 3f);

    private static IReadOnlyList<FlameBox> Flames(TeleporterState state, long ticks = 0, Vector3 facing = default) =>
        TeleporterFlames.Of(Vector3.Zero, facing, state, ticks, Eye);

    [Fact]
    public void A_dormant_teleporter_has_no_flame()
    {
        Assert.Empty(Flames(TeleporterState.Dormant));
        Assert.NotEmpty(Flames(TeleporterState.Active));
    }

    // The places in the code follow the model: under every flame lies the bowl of a mirror.
    [Theory]
    [InlineData("teleporter_unlocked.glb")]
    [InlineData("teleporter_in_use.glb")]
    public void Every_flame_stands_in_a_bowl_of_the_model(string file)
    {
        var body = GlbVertices.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{file}")))["body"];

        Assert.Equal(3, TeleporterFlames.Feet.Count);
        Assert.All(TeleporterFlames.Feet, foot =>
        {
            // The rim of the bowl: six corners 0.135 m round the middle of the flame, just above its foot.
            var rim = body.Where(corner =>
                MathF.Abs(Vector2.Distance(new(corner.X, corner.Z), new(foot.X, foot.Z)) - 0.135f) < 0.02f
                && corner.Y > foot.Y - 0.02f && corner.Y < foot.Y + 0.05f);
            Assert.True(rim.Select(corner => (MathF.Round(corner.X, 2), MathF.Round(corner.Z, 2))).Distinct().Count() >= 6, $"no bowl under {foot}");
        });
    }

    [Fact]
    public void The_flames_stand_in_the_bowls_and_higher_while_in_use()
    {
        var active = Flames(TeleporterState.Active);
        var inUse = Flames(TeleporterState.InUse);

        Assert.All(TeleporterFlames.Feet, foot =>
        {
            // Sparks are left out: only the boxes near the bowl, up to the height of the sprite.
            float Top(IReadOnlyList<FlameBox> boxes, float height) => boxes
                .Where(box => Vector2.Distance(new(box.Centre.X, box.Centre.Z), new(foot.X, foot.Z)) < 0.2f)
                .Where(box => box.Height is null && box.Centre.Y < foot.Y + height + 0.05f)
                .Max(box => box.Centre.Y) - foot.Y;

            var low = Top(active, TeleporterFlames.ActiveHeight);
            var high = Top(inUse, TeleporterFlames.InUseHeight);
            Assert.InRange(low, 0.25f, TeleporterFlames.ActiveHeight + 0.05f);
            Assert.True(high > low + 0.1f, $"in use {high}, active {low}");
        });
    }

    [Fact]
    public void The_flames_turn_and_move_with_their_teleporter()
    {
        var position = new Vector3(8f, 1f, -4f);
        var facing = new Vector3(1f, 0f, 0f);
        var eye = position + new Vector3(3f, 1.6f, 0f);

        var turned = TeleporterFlames.Of(position, facing, TeleporterState.Active, 0, eye);

        // Looking along +X, the tall mirror at the back of the model stands to the west.
        var tall = turned.Where(box => box.Height is null).MaxBy(box => box.Centre.Y);
        Assert.True(tall.Centre.X < position.X - 0.5f, $"{tall.Centre}");
        Assert.InRange(tall.Centre.Z - position.Z, -0.2f, 0.2f);
        Assert.All(turned, box => Assert.True(box.Centre.Y > position.Y + 2f, $"{box.Centre}"));
    }

    [Fact]
    public void The_flames_move_with_the_ticks_of_the_world_and_with_nothing_else()
    {
        Assert.Equal(Flames(TeleporterState.Active, 7), Flames(TeleporterState.Active, 7));
        Assert.NotEqual(Flames(TeleporterState.Active, 0), Flames(TeleporterState.Active, FlameLook.TicksPerFrame));
    }

    [Theory]
    [InlineData(TeleporterState.Active)]
    [InlineData(TeleporterState.InUse)]
    public void The_flames_are_cold_in_colours_of_the_palette(TeleporterState state)
    {
        (byte, byte, byte)[] cold = [TeleporterFlames.Core, TeleporterFlames.Rim, TeleporterFlames.Tip];

        Assert.All(Enumerable.Range(0, 60), ticks => Assert.All(Flames(state, ticks), box => Assert.Contains(box.Colour, cold)));
        Assert.All(cold, colour => Assert.True(colour.Item3 > colour.Item1, $"{colour} is not cold"));
    }

    // Issue #1808: between two states the flames grow and fall instead of jumping.
    [Fact]
    public void The_flames_grow_as_the_silver_clears_and_stand_up_as_the_way_opens()
    {
        var heights = Enumerable.Range(0, TeleporterOpenings.Open + 1).Select(TeleporterFlames.HeightAt).ToList();

        Assert.Equal(0f, heights[0]);
        Assert.Equal(TeleporterFlames.ActiveHeight, heights[TeleporterOpenings.Clear]);
        Assert.Equal(TeleporterFlames.InUseHeight, heights[TeleporterOpenings.Open]);
        Assert.Equal(heights.Order(), heights);
        Assert.All(heights.Zip(heights.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 0f, 0.05f));
    }

    [Fact]
    public void A_flame_half_grown_is_a_smaller_flame_without_sparks()
    {
        // The sprite repeats with its frames; a spark has a longer round. So what does not repeat is a spark.
        const int Loop = FlameLook.FrameCount * FlameLook.TicksPerFrame;
        static IReadOnlyList<FlameBox> At(int stage, long ticks) => TeleporterFlames.Of(Vector3.Zero, default, stage, ticks, Eye);
        static float Reach(IEnumerable<FlameBox> boxes) => boxes.Max(box => box.Centre.Y);

        const int Half = TeleporterOpenings.WakeTicks / 2;
        var round = Enumerable.Range(0, FlameLook.TicksPerSparkRound).ToList();
        var fullSprites = At(TeleporterOpenings.Clear, 0).Intersect(At(TeleporterOpenings.Clear, Loop)).ToList();

        Assert.Empty(At(0, 0));
        Assert.NotEmpty(At(Half, 0));
        Assert.True(Reach(At(Half, 0)) < Reach(fullSprites) - 0.1f, $"half {Reach(At(Half, 0))}, full {Reach(fullSprites)}");
        Assert.All(round, ticks => Assert.Equal(At(Half, ticks), At(Half, ticks + Loop)));
        Assert.All(round, ticks => Assert.NotEqual(At(TeleporterOpenings.Clear, ticks), At(TeleporterOpenings.Clear, ticks + Loop)));
    }

    [Theory]
    [InlineData(TeleporterState.Active)]
    [InlineData(TeleporterState.InUse)]
    public void At_the_stage_of_a_state_the_flames_are_those_of_the_state(TeleporterState state)
    {
        Assert.Equal(Flames(state, 17), TeleporterFlames.Of(Vector3.Zero, default, TeleporterOpenings.StageFor(state), 17, Eye));
    }
}
