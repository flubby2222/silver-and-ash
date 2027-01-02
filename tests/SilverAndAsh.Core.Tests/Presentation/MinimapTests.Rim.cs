using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The signs on the rim hold still (issue #1806): a little turn or step moves them a little, and two of them change
/// places only when their true directions cross. Making way by the nearest free place flickered, up to 21 times a
/// second.
/// </summary>
public partial class MinimapTests
{
    // How far a sign may move from one tick to the next, in pixels of the sign.
    private const float LittleStep = 6f;

    private static bool PointsTheWay(MinimapSign sign) =>
        sign is MinimapSign.Padlock or MinimapSign.Skull or MinimapSign.Teleporter or MinimapSign.SealedTeleporter;

    // Each sign that points the way is near where one like it was a tick ago, and none on the rim lies on another.
    private static void AssertHeldStill(
        IReadOnlyList<MinimapSignPlace>? before, IReadOnlyList<MinimapSignPlace> now, MinimapPlace place, string where)
    {
        var most = LittleStep * MinimapSigns.PixelSize(place);
        foreach (var sign in now.Where(sign => PointsTheWay(sign.Sign)))
        {
            if (before is not null)
            {
                var step = before.Where(old => old.Sign == sign.Sign).Min(old => Vector2.Distance(old.Middle, sign.Middle));
                Assert.True(step <= most, $"{where}: {sign.Sign} at {sign.Middle} moved {step:0.0} pixels");
            }
        }

        var onRim = now.Where(sign => sign.AtRim).ToList();
        for (var i = 0; i < onRim.Count; i++)
        {
            for (var j = i + 1; j < onRim.Count; j++)
            {
                Assert.False(Cover7(onRim[i], onRim[j], place), $"{where}: {onRim[i].Sign} on {onRim[j].Sign}");
            }
        }
    }

    // A whole turn in steps of 0.01 rad, as four counts of the mouse turn the view. Returns the ticks in which two signs that
    // point the way stand side by side on the rim: one made way for the other, or is about to.
    private static int TurnOnce(GameWorld world, MinimapPlace place, string where)
    {
        var step = new PlayerInput(Vector2.Zero, new Vector2(0.01f / ControlSettings.MouseSensitivity, 0f), false);
        IReadOnlyList<MinimapSignPlace>? before = null;
        var sideBySide = 0;
        for (var tick = 0; tick < 629; tick++)
        {
            var data = MinimapData.Of(world, world.Player)!;
            var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: true));
            AssertHeldStill(before, signs, place, $"{where}, tick {tick}");
            before = signs;
            sideBySide += TwoSideBySide(signs, place) ? 1 : 0;
            world.Look(world.Player, step);
        }

        return sideBySide;
    }

    private static bool TwoSideBySide(IReadOnlyList<MinimapSignPlace> signs, MinimapPlace place)
    {
        var onRim = signs.Where(sign => sign.AtRim && PointsTheWay(sign.Sign)).Select(sign => sign.Middle).ToList();
        // Signs that make way for each other stand the width of a sign times the root of two apart, and a raster pixel.
        var near = 11 * MinimapSigns.PixelSize(place);
        return onRim.Where((middle, i) => onRim.Skip(i + 1).Any(other => Vector2.Distance(middle, other) < near)).Any();
    }

    // All rooms on the map, all teleporters free. The review found the flicker in such a run of seed 2; since the rooms of
    // issue #1011 it is seen in this one: by the nearest free place, signs jump about 90 times in the turn.
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(854, 480)]
    public void Turning_slowly_in_a_run_no_sign_on_the_rim_jumps(int width, int height)
    {
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        var world = zero.NewRun(1, Balance.Default);
        foreach (var room in world.Rooms)
        {
            room.Discover();
        }

        foreach (var teleporter in world.Teleporters)
        {
            teleporter.Unlock();
        }

        world.Player.PlaceAt(world.Level.CellCenter(35, 69));

        var crowded = TurnOnce(world, PlaceIn(width, height), $"{width} x {height}");

        Assert.True(crowded > 0, "No two signs make way for each other on the rim - the levels have changed, and the test proves nothing here.");
    }

    // Signs almost in one line with each other, one of them well inside, a chest by the edge beside them.
    private static MinimapData Crowd(Vector2 player, float yaw)
    {
        static Vector2 At(float degrees, float cells)
        {
            var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
            return new Vector2(0.5f, 0.5f) + (new Vector2(sin, -cos) * cells);
        }

        MinimapDoor[] doors =
        [
            new([(90, 90)], At(0f, 42f), new HudColor(1, 2, 3), MapDoorMark.Skull),
            new([(91, 90)], At(-4f, 20f), new HudColor(1, 2, 3), MapDoorMark.Padlock),
        ];
        MinimapSpot[] spots =
        [
            new(MinimapSpotKind.Teleporter, At(3f, 30f)),
            new(MinimapSpotKind.SealedTeleporter, At(9f, 16f)),
            new(MinimapSpotKind.Chest, At(14f, 8.4f)),
        ];
        return MinimapData.From([(Block(-3, -3, 6, 6), MinimapFloor.Floor)], doors, spots, player, yaw);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(854, 480)]
    [InlineData(640, 480)]
    public void Turning_slowly_signs_close_together_move_evenly(int width, int height)
    {
        var place = PlaceIn(width, height);
        IReadOnlyList<MinimapSignPlace>? before = null;
        for (var tick = 0; tick < 629; tick++)
        {
            var data = Crowd(new Vector2(0.5f, 0.5f), tick * 0.01f);
            var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: true));

            AssertHeldStill(before, signs, place, $"{width} x {height}, tick {tick}");
            before = signs;
        }
    }

    // Walking across, the true directions of the signs cross one another. Only then may a sign jump.
    [Theory]
    [InlineData(1280, 720, false)]
    [InlineData(1280, 720, true)]
    [InlineData(854, 480, false)]
    [InlineData(854, 480, true)]
    public void Walking_a_sign_jumps_only_when_its_true_direction_crosses_another(int width, int height, bool rotating)
    {
        var place = PlaceIn(width, height);
        var most = LittleStep * MinimapSigns.PixelSize(place);
        var before = new Dictionary<MinimapSign, Vector2>();
        var directions = new Dictionary<MinimapSign, Vector2>();
        var (steps, pictures) = (0, 0);   // pictures in which some sign jumped

        // Twelve cells to each side, at the pace of a walk.
        for (var x = -12f; x <= 12f; x += 0.04f)
        {
            var data = Crowd(new Vector2(0.5f + x, 0.5f), 0.3f);
            var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating));
            var truth = data.Doors
                .Select(door => (Sign: door.Mark == MapDoorMark.Skull ? MinimapSign.Skull : MinimapSign.Padlock, To: door.Middle))
                .Concat(data.Spots.Select(spot => (Sign: SignFor(spot.Kind), To: spot.Place)))
                .ToDictionary(each => each.Sign, each => each.To - data.Player);
            // Two that swap may move others along with them, those that stand in a row with them.
            var crossed = directions.Count > 0 && truth.Keys.Any(first => truth.Keys.Any(second =>
                first != second && Side(directions[first], directions[second]) != Side(truth[first], truth[second])));
            var jumped = false;
            foreach (var sign in signs.Where(sign => PointsTheWay(sign.Sign)))
            {
                if (before.TryGetValue(sign.Sign, out var old) && Vector2.Distance(old, sign.Middle) > most)
                {
                    Assert.True(crossed, $"{sign.Sign} moved {Vector2.Distance(old, sign.Middle):0.0} pixels at x {x:0.00}");
                    jumped = true;
                }

                before[sign.Sign] = sign.Middle;
                steps++;
            }

            directions = truth;
            pictures += jumped ? 1 : 0;
        }

        Assert.True(steps > 2000, $"{steps} steps of signs");
        Assert.True(pictures < 12, $"jumps in {pictures} pictures");

        static bool Side(Vector2 first, Vector2 second) => (first.X * second.Y) - (first.Y * second.X) < 0f;
    }

    // Walking back from three teleporters in one line: the near one reaches the edge where the far two stand already.
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(854, 480)]
    public void A_sign_reaching_the_edge_joins_the_others_without_a_jump(int width, int height)
    {
        var place = PlaceIn(width, height);
        MinimapSpot[] spots = [.. Teleporters(2), new(MinimapSpotKind.SealedTeleporter, new Vector2(0.5f, -5.5f))];
        IReadOnlyList<MinimapSignPlace>? before = null;
        var (inside, atRim) = (false, false);
        for (var y = 0.5f; y <= 30.5f; y += 0.04f)
        {
            var data = MinimapData.From([(Block(-3, -3, 6, 6), MinimapFloor.Floor)], [], spots, new Vector2(0.5f, y), 0f);
            var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: false));

            AssertHeldStill(before, signs, place, $"{width} x {height}, y {y:0.00}");
            before = signs;
            var near = signs.Single(sign => sign.Sign == MinimapSign.SealedTeleporter);
            inside |= !near.AtRim;
            atRim |= near.AtRim;
        }

        Assert.True(inside && atRim, "the near sign goes from the map onto the rim");
    }

    // Below 48 rows the opening of the frame is narrower than a sign: the search for a free place never ended there.
    [Theory]
    [InlineData(854, 47)]
    [InlineData(854, 40)]
    [InlineData(854, 30)]
    [InlineData(60, 480)]
    [InlineData(160, 100)]
    [InlineData(1, 1)]
    public void In_a_tiny_window_the_signs_still_get_a_place(int width, int height)
    {
        var place = PlaceIn(width, height);
        var data = Hall(0f, spots: Teleporters(2));

        var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: false));

        Assert.Equal(2, signs.Count);
        Assert.All(signs, sign => Assert.True(float.IsFinite(sign.Middle.X) && float.IsFinite(sign.Middle.Y), $"{sign.Middle}"));
    }

    // Far more signs than fit side by side, all in one direction: they close up evenly all around instead of piling up.
    [Fact]
    public void A_rim_with_more_signs_than_fit_shares_it_out()
    {
        const int count = 80;
        var place = PlaceIn(640, 480);
        var data = Hall(0f, spots: Teleporters(count));

        var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: false));

        Assert.Equal(count, signs.Count);
        var (_, diagonal) = MinimapLayout.Opening(place);
        var each = 4f * (diagonal - (2f * 5.5f)) / count;
        for (var i = 0; i < count; i++)
        {
            Assert.True(signs[i].AtRim);
            for (var j = i + 1; j < count; j++)
            {
                var gap = Vector2.Abs(signs[i].Middle - signs[j].Middle);
                Assert.True(MathF.Max(gap.X, gap.Y) > 0.6f * each, $"signs {i} and {j}, {gap} apart");
            }
        }
    }

    // So many teleporters, all far north of the player and one behind the other.
    private static MinimapSpot[] Teleporters(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new MinimapSpot(MinimapSpotKind.Teleporter, new Vector2(0.5f, -40f - i)))
            .ToArray();

    private static MinimapSign SignFor(MinimapSpotKind kind) => kind switch
    {
        MinimapSpotKind.Teleporter => MinimapSign.Teleporter,
        MinimapSpotKind.SealedTeleporter => MinimapSign.SealedTeleporter,
        _ => MinimapSign.Chest,
    };
}
