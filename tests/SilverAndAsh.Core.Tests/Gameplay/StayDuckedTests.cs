using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1758: after a dodge the body stands up only where there is room for it. Until then it stays ducked, walks on and
/// gets out the way it came in - with its head in no ceiling and its side in no wall. Everything runs tick by tick.
/// </summary>
public class StayDuckedTests
{
    private const float Radius = BodySizes.Player.Radius;
    private const float Height = BodySizes.Player.Height;
    private const float Ducked = BodySizes.Player.DodgeHeight;
    private const float Tolerance = 0.001f;
    private const float Sky = 15f;

    /// <summary>Where the open cells of <see cref="Tunnel"/> end and the low ones begin, along +Z.</summary>
    private const float Mouth = 10f;

    private const float TunnelMiddle = 5f;
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly int DodgeTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DodgeDuration);

    private static readonly PlayerInput JumpOnly = PlayerInput.None with { Jump = true };

    private static readonly PlayerInput Back = PlayerInput.None with { Move = new Vector2(0f, -1f) };

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    [Fact]
    public void The_dodge_off_a_step_along_the_outer_wall_ends_in_no_wall()
    {
        // The case from the issue: before, the body stood up between the step and the low ceiling and was thrown into the wall.
        var level = LevelParser.Parse("#########\n#P......#\n#.......#\n#########").WithCells(
            [(3, 1, new Cell(false, 0.5f, Cell.DefaultCeilingHeight)), (4, 1, new Cell(false, 0.25f, 2.1f))]);
        var from = new Vector3(6.0637f, 0.5f, 2.4527f);
        var player = StepHeadroomTests.Facing(level, from, from + new Vector3(0.778f, 0f, -0.627f), 0f);
        var stayedDown = 0;
        for (var tick = 0; tick < 2 * Second; tick++)
        {
            player.Tick(Forward with { Dash = tick == 0 });
            AssertFits(level, player, $"tick {tick}");
            stayedDown += player.IsDucked && !player.IsDodging ? 1 : 0;
        }

        Assert.True(stayedDown > 0, "it stood up at once - the test would prove nothing");
        Assert.Equal(Height, player.CollisionHeight);
    }

    [Fact]
    public void Under_the_hanging_pieces_of_300_generated_levels_no_head_is_in_one()
    {
        // The consoles of the bowls in Gorm's hall leave room to stand (RoomFittingsWaysTests), so a block hangs under each of
        // them at 1.7 m, where they hung before. Seeds 39 and 263 are those of the issue.
        var levelZero = new LevelZero(Templates);
        var (seeds, stayedDown) = (new HashSet<int>(), 0);
        for (var seed = 0; seed < 300; seed++)
        {
            var level = WithLowConsoles(levelZero.Build(seed, Balance.Default).Level);
            var random = new Random(seed);
            foreach (var hanging in level.Solids.Where(solid => HangsLow(level, solid)))
            {
                var under = OnTheFloor(level, Middle(hanging.Extent!.Value));
                for (var i = 0; i < 24; i++)
                {
                    var angle = i * MathF.PI / 12f;
                    var from = under + (new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * (1.2f + (3f * random.NextSingle())));
                    if (!IsFree(level, from))
                    {
                        continue;
                    }

                    seeds.Add(seed);
                    var player = StepHeadroomTests.Facing(level, from, under, 0f);
                    for (var tick = 0; tick < 50; tick++)
                    {
                        player.Tick(Forward with { Dash = tick == 0 });
                        AssertFits(level, player, $"seed {seed}, from {from} to {under}, tick {tick}");
                        stayedDown += player.IsDucked && !player.IsDodging ? 1 : 0;
                    }
                }
            }
        }

        Assert.Contains(39, seeds);
        Assert.Contains(263, seeds);
        Assert.True(seeds.Count > 20 && stayedDown > 1000, $"{seeds.Count} levels, {stayedDown} ticks down after a dodge - too few to prove anything");
    }

    [Fact]
    public void In_random_halls_of_steps_and_low_ceilings_a_body_is_in_no_wall_and_no_ceiling()
    {
        var (stayedDown, inTheAir, dashes) = (0, 0, 0);
        for (var seed = 0; seed < 400; seed++)
        {
            var random = new Random(seed);
            var level = RandomHall(random);
            var player = StepHeadroomTests.Facing(level, level.CellCenter(1, 1), level.CellCenter(4, 4), 0f);
            for (var tick = 0; tick < 15 * Second; tick++)
            {
                if (tick % 20 == 0)
                {
                    player.Look(PlayerInput.None with { Look = new Vector2(random.NextSingle() - 0.5f, 0f) * (4f / ControlSettings.MouseSensitivity) });
                }

                var wasDucked = player.IsDucked;
                player.Tick(Forward with { Dash = random.Next(12) == 0, Jump = random.Next(25) == 0 });
                AssertFits(level, player, $"seed {seed}, tick {tick}");
                stayedDown += player.IsDucked && !player.IsDodging ? 1 : 0;
                inTheAir += player.IsDucked && !player.IsDodging && !player.IsGrounded ? 1 : 0;
                dashes += wasDucked && player.IsDashing ? 1 : 0;
            }
        }

        Assert.True(stayedDown > 3000 && inTheAir > 1000 && dashes > 50, $"{stayedDown} ticks down, {inTheAir} in the air, {dashes} dashing - too few");
    }

    [Theory]
    [InlineData(0.25f, 1.95f)]   // the hall of the issue: standing fits below, but not across the edge of the step
    [InlineData(0.25f, 1.5f)]    // standing fits nowhere below
    [InlineData(0f, 1.5f)]
    [InlineData(0.4f, 1.7f)]
    public void Whoever_dodges_under_a_low_ceiling_gets_out_again_the_same_way(float step, float underside)
    {
        var level = Tunnel(step, underside);
        var entered = 0;
        for (var i = 0; i < 40; i++)
        {
            var player = InFrontOfTheTunnel(level, step, 0.4f + (i * 0.05f));
            RunChecked(level, player, Forward with { Dash = true }, 1);
            RunChecked(level, player, Forward, DodgeTicks + 5);
            RunChecked(level, player, PlayerInput.None, 3 * Second);   // the stamina is back
            if (player.Position.Z < Mouth + Radius)
            {
                continue;
            }

            entered++;
            Assert.Equal(0f, player.Position.Y);
            Assert.Equal(underside < Height, player.IsDucked);

            RunChecked(level, player, Back with { Dash = true }, 1);
            RunChecked(level, player, Back, 2 * Second);

            Assert.True(player.Position.Z < Mouth - Radius, $"start {i}: shut in at {player.Position}");
            Assert.Equal((step, Height), (player.Position.Y, player.CollisionHeight));
        }

        Assert.True(entered >= 30, $"only {entered} of 40 got in - the test would prove nothing");
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.25f)]
    [InlineData(BodySizes.Player.StepHeight)]
    public void Ducked_it_walks_in_and_out_without_another_dodge(float step)
    {
        var level = Tunnel(step, 1.5f);
        var player = DownInTheTunnel(level, step);
        var before = player.Position.Z;

        RunChecked(level, player, Forward, Second);
        Assert.Equal(before + Balance.Default.Player.MaxSpeed, player.Position.Z, 0.3f);
        Assert.True(player.IsDucked);

        RunChecked(level, player, Back, 3 * Second);
        Assert.True(player.Position.Z < Mouth - Radius, $"{player.Position}");
        Assert.False(player.IsDucked);
    }

    [Fact]
    public void Out_of_a_low_pit_deeper_than_a_step_it_jumps_ducked()
    {
        // Too high to walk up, and low enough for the ducked body that comes in over the edge.
        const float Edge = 0.55f;
        var level = Tunnel(Edge, 1.6f);
        var player = DownInTheTunnel(level, Edge);

        RunChecked(level, player, Back, Second);
        Assert.Equal((0f, true), (player.Position.Y, player.IsDucked));

        RunChecked(level, player, Back with { Jump = true }, 1);
        RunChecked(level, player, Back, Second);
        Assert.True(player.Position.Z < Mouth - Radius, $"{player.Position}");
        Assert.Equal((Edge, false), (player.Position.Y, player.IsDucked));
    }

    [Fact]
    public void Whether_there_is_room_to_stand_up_is_asked_of_a_level() =>
        Assert.Throws<ArgumentNullException>(() => CharacterCollision.HasRoomToStandUp(null!, Vector3.Zero, Radius, Ducked, Height));

    [Fact]
    public void Body_and_eyes_stay_down_and_come_up_together()
    {
        var level = Tunnel(0f, 1.5f);
        var player = DownInTheTunnel(level, 0f);
        Assert.Equal((Ducked, Ducked), (player.CollisionHeight, player.Body.Height));
        Assert.Equal(BodySizes.Player.DodgeEyeHeight, player.EyePosition.Y - player.Position.Y, Tolerance);

        while (player.IsDucked)
        {
            Assert.True(player.Position.Z > Mouth - Radius - 0.2f, $"still down at {player.Position}");
            RunChecked(level, player, Back, 1);
        }

        Assert.Equal((Height, Height), (player.CollisionHeight, player.Body.Height));
        Assert.True(player.EyePosition.Y < BodySizes.Player.EyeHeight, "the camera jumped up");
        RunChecked(level, player, Back, SimulationClock.SecondsToTicks(Balance.Default.Player.CrouchTransitionTime));
        Assert.Equal(BodySizes.Player.EyeHeight, player.EyePosition.Y - player.Position.Y, Tolerance);
    }

    [Fact]
    public void With_room_above_it_stands_up_in_the_tick_the_dodge_ends()
    {
        // Exactly as high as the body is room enough; a hair less is not.
        Assert.False(AfterADodgeUnder(Height).IsDucked);
        Assert.True(AfterADodgeUnder(Height - 0.01f).IsDucked);

        static Player AfterADodgeUnder(float underside)
        {
            // Dodging in from outside, or the body could not have been standing there.
            var level = Tunnel(0f, underside);
            var player = InFrontOfTheTunnel(level, 0f, 0.4f);
            player.Tick(ForwardDash);
            RunTicks(player, Forward, DodgeTicks - 2);
            Assert.True(player.IsDodging);
            player.Tick(Forward);
            Assert.False(player.IsDodging);
            Assert.True(player.Position.Z > Mouth + Radius);
            return player;
        }
    }

    [Fact]
    public void A_jump_from_down_there_bumps_the_ducked_head_and_comes_down_again()
    {
        var level = Tunnel(0f, 1.5f);
        var player = DownInTheTunnel(level, 0f);
        var highest = 0f;
        player.Tick(JumpOnly);
        Assert.False(player.IsGrounded);
        for (var tick = 0; tick < Second; tick++)
        {
            highest = MathF.Max(highest, player.Position.Y);
            RunChecked(level, player, PlayerInput.None, 1);
        }

        Assert.Equal(1.5f - Ducked, highest, Tolerance);
        Assert.True(player.IsGrounded && player.IsDucked);
    }

    [Fact]
    public void A_dash_from_down_there_stays_down_and_stands_up_outside()
    {
        var level = Tunnel(0f, 1.5f);
        var player = DownInTheTunnel(level, 0f);
        player.Tick(JumpOnly);
        RunChecked(level, player, PlayerInput.None, 2);

        RunChecked(level, player, Back with { Dash = true }, 1);
        Assert.True(player.IsDashing && player.IsDucked);
        RunChecked(level, player, Back, Second);

        Assert.True(player.Position.Z < Mouth - Radius, $"{player.Position}");
        Assert.False(player.IsDucked);
    }

    [Fact]
    public void The_stamina_refills_while_it_waits_down_there()
    {
        var player = DownInTheTunnel(Tunnel(0f, 1.5f), 0f);

        RunTicks(player, PlayerInput.None, 4 * Second);

        Assert.True(player.IsDucked);
        Assert.Equal(1f, player.Stamina.Fraction);
    }

    [Fact]
    public void Pulled_away_in_the_middle_of_a_dodge_it_does_not_stand_up_into_the_ceiling()
    {
        // Gorm's chain ends a dodge.
        var level = Tunnel(0f, 1.5f);
        var player = InFrontOfTheTunnel(level, 0f, 0.4f);
        RunChecked(level, player, ForwardDash, 1);
        RunChecked(level, player, Forward, DodgeTicks / 2);
        Assert.True(player.IsDodging && player.Position.Z > Mouth);

        player.PullTo(player.Position + new Vector3(0f, 0f, 3f), 0.3f);
        RunChecked(level, player, PlayerInput.None, 1);
        Assert.True(player.IsDucked && !player.IsDodging);

        player.PullTo(player.Position with { Z = 5f }, 0.5f);
        RunChecked(level, player, PlayerInput.None, Second);
        Assert.False(player.IsDucked);
    }

    [Fact]
    public void A_teleporter_puts_it_down_standing()
    {
        var player = DownInTheTunnel(Tunnel(0f, 1.5f), 0f);

        player.TeleportTo(new Vector3(TunnelMiddle, 0f, 5f));

        Assert.False(player.IsDucked);
        Assert.Equal(Height, player.CollisionHeight);
    }

    [Fact]
    public void It_stands_up_when_what_hung_over_it_is_gone_but_not_for_what_it_leans_against()
    {
        // A plate over the head and a barrel at the side, which the body touches.
        var open = Tunnel(0f, Sky);
        var barrel = new Prop(Block(1f, 1.2f), TunnelMiddle + 0.5f + Radius - 0.01f, 14f);
        var level = open.WithProps([new Prop(Block(2f, 0.3f), TunnelMiddle, 14f, foot: 1.5f), barrel]);
        var player = StepHeadroomTests.Facing(level, new Vector3(TunnelMiddle, 0f, 10.5f), new Vector3(TunnelMiddle, 0f, 20f), 0f);
        player.Tick(ForwardDash);
        while (player.IsDodging)
        {
            player.Tick(player.Position.Z < 14f ? Forward : Back);
        }

        RunChecked(level, player, PlayerInput.None, Second);
        Assert.True(player.IsDucked, $"{player.Position}");

        player.ChangeLevel(open.WithProps([barrel]));
        player.Tick(PlayerInput.None);

        Assert.False(player.IsDucked);
    }

    [Theory]
    [InlineData(0.6f, true)]
    [InlineData(1.3f, false)]   // over the ducked head, though a standing body would be hit
    public void A_bolt_hits_the_ducked_body_as_low_as_it_is(float height, bool hits)
    {
        var world = new GameWorld(Tunnel(0f, 1.5f));
        world.Player.PlaceAt(new Vector3(TunnelMiddle, 0f, Mouth - Radius - 0.4f));
        RunTicks(world, ForwardDash, 1);
        RunTicks(world, Forward, DodgeTicks + 5);
        RunTicks(world, PlayerInput.None, Second);
        Assert.True(world.Player.IsDucked && !world.Player.IsDodging);

        var bolt = Balance.Default.BloodBolt;
        world.Fire(world.Player.Position with { Y = height, Z = 24f }, -Vector3.UnitZ, bolt.Speed, bolt.Damage, radius: 0.1f, bolt.LifeTime);
        var seen = Run(world, PlayerInput.None, 3 * Second);

        Assert.Equal(hits, seen.OfType<PlayerHit>().Any());
    }

    [Fact]
    public void A_ghoul_at_the_mouth_still_hits_who_is_down_there()
    {
        var world = new GameWorld(Tunnel(0f, 1.5f, ghoul: true));
        world.Player.PlaceAt(new Vector3(TunnelMiddle, 0f, Mouth - Radius - 0.4f));
        RunTicks(world, ForwardDash, 1);
        RunTicks(world, Forward, DodgeTicks);
        RunTicks(world, Back, Second, () => world.Player.Position.Z < Mouth + 0.5f);
        Assert.True(world.Player.IsDucked && !world.Player.IsDodging);

        var seen = Run(world, PlayerInput.None, 10 * Second, () => world.Events.OfType<PlayerHit>().Any());

        Assert.Contains(seen, told => told is PlayerHit);
        Assert.True(world.Player.IsDucked);
    }

    /// <summary>In no wall, with the head in no ceiling - and down only during a dodge or where the body does not fit standing.</summary>
    private static void AssertFits(Level level, Player player, string when)
    {
        var where = $"{when}: {player.Position}, {player.CollisionHeight} m high";
        Assert.False(StepHeadroomTests.HeadIsInACeiling(level, player.Position, player.CollisionHeight), $"head in a ceiling, {where}");
        Assert.True(DepthInAWall(level, player.Position) < Tolerance, $"in a wall, {where}");
        if (player.IsDucked && !player.IsDodging)
        {
            // Down to the millimetre at the edge of what hangs there, so the circle is asked a millimetre wider than elsewhere.
            Assert.True(
                StepHeadroomTests.HeadIsInACeiling(level, player.Position, Height + (2f * Tolerance), Radius + Tolerance), $"down for nothing, {where}");
        }
    }

    // How deep the body reaches into a solid cell.
    private static float DepthInAWall(Level level, Vector3 position)
    {
        var (deepest, at) = (0f, new Vector2(position.X, position.Z));
        var (x0, z0) = Level.ToGrid(position.X, position.Z);
        for (var x = x0 - 1; x <= x0 + 1; x++)
        {
            for (var z = z0 - 1; z <= z0 + 1; z++)
            {
                if (level[x, z].IsSolid)
                {
                    var min = new Vector2(x, z) * Level.CellSize;
                    deepest = MathF.Max(deepest, Radius - Vector2.Distance(at, Vector2.Clamp(at, min, min + new Vector2(Level.CellSize))));
                }
            }
        }

        return deepest;
    }

    private static void RunChecked(Level level, Player player, PlayerInput input, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            player.Tick(input);
            AssertFits(level, player, $"tick {tick}");
        }
    }

    // Each console of the hall once more, hung at 1.7 m: the player gets under it ducked only.
    private static Level WithLowConsoles(Level level)
    {
        const float Underside = 1.7f;
        var low = level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape).Where(shape => shape.Foot > Underside).Select(shape =>
        {
            var (size, middle) = (shape.Ground.Max - shape.Ground.Min, Middle(shape.Ground));
            var block = new PropKind("block", "none", PropBody.Box(size.X, size.Y, shape.Kind.Body.Height), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };
            return new Prop(block, middle.X, middle.Y, foot: Underside);
        }).ToList();
        Assert.Equal(4, low.Count);
        return level.WithProps([.. level.Props, .. low]);
    }

    // Something a ducked body gets under, but not a standing one.
    private static bool HangsLow(Level level, ILevelSolid solid)
    {
        if (solid.Extent is not { } extent)
        {
            return false;
        }

        var under = OnTheFloor(level, Middle(extent));
        return solid.Overlaps(under, Radius, Height, BodySizes.Player.StepHeight) && !solid.Overlaps(under, Radius, Ducked, BodySizes.Player.StepHeight);
    }

    private static Vector2 Middle(GroundBox box) => (box.Min + box.Max) / 2f;

    private static bool IsFree(Level level, Vector3 place)
    {
        var (x, z) = Level.ToGrid(place.X, place.Z);
        return x > 0 && z > 0 && x < level.Width - 1 && z < level.Depth - 1 && !CharacterCollision.Overlaps(level, place, Radius + 0.01f);
    }

    private static Vector3 OnTheFloor(Level level, Vector2 point)
    {
        var (x, z) = Level.ToGrid(point.X, point.Y);
        return new Vector3(point.X, level.CellCenter(x, z).Y, point.Y);
    }

    /// <summary>
    /// Three cells wide, along +Z: open cells, the last before the <see cref="Mouth"/> with their floor at
    /// <paramref name="step"/>, then low ones on floor 0 with their ceiling at <paramref name="underside"/>.
    /// </summary>
    private static Level Tunnel(float step, float underside, bool ghoul = false)
    {
        string[] rows = ["#####", ghoul ? "#PG.#" : "#P..#", .. Enumerable.Repeat("#...#", 13), "#####"];
        var level = LevelParser.Parse(string.Join('\n', rows));
        return level.WithCells(
            from x in Enumerable.Range(0, level.Width)
            from z in Enumerable.Range(0, level.Depth)
            where !level[x, z].IsSolid
            select (x, z, z * Level.CellSize < Mouth ? new Cell(false, step, Sky) : new Cell(false, 0f, underside)));
    }

    private static Player InFrontOfTheTunnel(Level level, float step, float distance)
    {
        var from = new Vector3(TunnelMiddle, step, Mouth - Radius - distance);
        return StepHeadroomTests.Facing(level, from, from + Vector3.UnitZ, 0f);
    }

    /// <summary>After a dodge into the tunnel, well inside, with the stamina for the next one.</summary>
    private static Player DownInTheTunnel(Level level, float step)
    {
        var player = InFrontOfTheTunnel(level, step, 0.4f);
        RunChecked(level, player, ForwardDash, 1);
        RunChecked(level, player, Forward, DodgeTicks);
        RunChecked(level, player, PlayerInput.None, 2 * Second);
        Assert.True(player.IsDucked && !player.IsDodging && player.IsGrounded);
        return player;
    }

    private static PropKind Block(float size, float height) =>
        new("block", "none", PropBody.Box(size, size, height), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };

    /// <summary>8 x 8 cells, a wall here and there, steps of up to 0.5 m and every third ceiling low; the corner of the start is open.</summary>
    private static Level RandomHall(Random random)
    {
        string[] rows = [new('#', 10), "#P.......#", .. Enumerable.Repeat("#........#", 7), new('#', 10)];
        var level = LevelParser.Parse(string.Join('\n', rows));
        return level.WithCells(
            from x in Enumerable.Range(1, 8)
            from z in Enumerable.Range(1, 8)
            where x + z > 3
            let floor = 0.1f * random.Next(6)
            select (x, z, random.Next(10) == 0 ? Cell.Wall : new Cell(false, floor, floor + (random.Next(3) == 0 ? 1f + random.NextSingle() : 3f))));
    }
}
