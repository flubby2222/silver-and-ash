using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1709: a step on which the head would be in a ceiling is a wall - for every way a body moves. Every way runs tick
/// by tick from many starting distances, once at the step and once at a real wall in the same place.
/// </summary>
public class StepHeadroomTests
{
    private const float Radius = BodySizes.Player.Radius;
    private const float Height = BodySizes.Player.Height;
    private const float StepHeight = BodySizes.Player.StepHeight;

    private const float Rise = 0.25f;

    /// <summary>The underside of the ceiling from the issue: a body fits below it on the floor, but not on the step.</summary>
    private const float Underside = 1.95f;

    private const float StepStart = 12f;
    private const float Middle = 15f;
    private const float Tolerance = 0.001f;

    /// <summary>Where the two steps of <see cref="TwoSteps"/> meet: a little beside the middle of a player who walks straight on.</summary>
    private const float Seam = Middle + 0.1f;

    /// <summary>Starting distances between the front of the body and the step: every centimetre.</summary>
    private const int Distances = 130;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    /// <summary>Where the low ceiling is.</summary>
    public enum Low
    {
        /// <summary>A solid hanging over the step, flush with its edge.</summary>
        SolidOverTheStep,

        /// <summary>A solid hanging over the step and the 1.5 m before it.</summary>
        SolidFromBeforeTheStep,

        /// <summary>The cells before and over the step, which is a solid.</summary>
        Cells,

        /// <summary>Only the cells before the step, which is a cell with a higher floor.</summary>
        CellsBeforeAStepOfCells,
    }

    /// <summary>How the player moves at the step.</summary>
    public enum Way
    {
        Walk,
        Jump,
        Dash,
        DashDown,
        Dodge,
    }

    /// <summary>
    /// The ways of a standing body. A dodge gets onto these steps ducked and stays down there until there is room (issue
    /// #1758, see <see cref="StayDuckedTests"/>); its wall is a step too low for the ducked body.
    /// </summary>
    private static readonly Way[] UprightWays = [Way.Walk, Way.Jump, Way.Dash, Way.DashDown];

    public static TheoryData<Low, Way, float> Everything()
    {
        var data = new TheoryData<Low, Way, float>();
        foreach (var low in Enum.GetValues<Low>())
        {
            foreach (var way in UprightWays)
            {
                data.Add(low, way, 0f);
                data.Add(low, way, 40f);
            }
        }

        return data;
    }

    public static TheoryData<Low, Way> BothCeilings()
    {
        var data = new TheoryData<Low, Way>();
        foreach (var way in UprightWays)
        {
            data.Add(Low.SolidFromBeforeTheStep, way);
            data.Add(Low.Cells, way);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Everything))]
    public void A_step_without_headroom_is_a_wall(Low low, Way way, float degreesAside)
    {
        var (atTheStep, atAWall) = (Hall(low, Underside, wall: false), Hall(low, Underside, wall: true));
        var stopped = 0;
        for (var i = 0; i < Distances; i++)
        {
            var distance = 0.003f + (i * 0.01f);
            var (player, twin) = (Start(atTheStep, distance, degreesAside), Start(atAWall, distance, degreesAside));
            for (var tick = 0; tick < 60; tick++)
            {
                player.Tick(InputOf(way, tick));
                twin.Tick(InputOf(way, tick));

                var where = FormattableString.Invariant($"from {distance:0.000} m, tick {tick}: at {player.Position}, at a wall {twin.Position}");
                Assert.True(Vector3.Distance(player.Position, twin.Position) < Tolerance, where);
                Assert.False(IsInSomething(atTheStep, player), where);
            }

            stopped += player.Position.Z + Radius > StepStart - Tolerance ? 1 : 0;
        }

        Assert.True(stopped > Distances / 4, $"only {stopped} ways reached the step - the test would prove nothing");
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(40f)]
    public void A_step_without_headroom_for_the_ducked_body_is_a_wall_for_a_dodge(float degreesAside)
    {
        const float TooLow = Rise + BodySizes.Player.DodgeHeight - 0.01f;
        var (atTheStep, atAWall) = (Hall(Low.SolidOverTheStep, TooLow, wall: false), Hall(Low.SolidOverTheStep, TooLow, wall: true));
        var stopped = 0;
        for (var i = 0; i < Distances; i++)
        {
            var distance = 0.003f + (i * 0.01f);
            var (player, twin) = (Start(atTheStep, distance, degreesAside), Start(atAWall, distance, degreesAside));
            for (var tick = 0; tick < 60; tick++)
            {
                player.Tick(InputOf(Way.Dodge, tick));
                twin.Tick(InputOf(Way.Dodge, tick));

                var where = FormattableString.Invariant($"from {distance:0.000} m, tick {tick}: at {player.Position}, at a wall {twin.Position}");
                Assert.True(Vector3.Distance(player.Position, twin.Position) < Tolerance, where);
                Assert.False(IsInSomething(atTheStep, player), where);
            }

            stopped += player.Position.Z + Radius > StepStart - Tolerance ? 1 : 0;
        }

        Assert.True(stopped > Distances / 4, $"only {stopped} ways reached the step - the test would prove nothing");
    }

    [Theory]
    [InlineData(Way.Walk)]
    [InlineData(Way.Jump)]
    [InlineData(Way.Dash)]
    [InlineData(Way.DashDown)]
    [InlineData(Way.Dodge)]
    public void With_room_for_the_head_the_step_is_climbed_as_under_the_open_sky(Way way)
    {
        // Low enough to matter if the headroom were reckoned too strictly, but nobody jumps against it: only the ways
        // along the floor and the jump that has come down again are compared.
        var (low, open) = (Hall(Low.SolidOverTheStep, Rise + Height + 0.01f, wall: false), Hall(Low.SolidOverTheStep, 15f, wall: false));
        for (var i = 0; i < Distances; i++)
        {
            var distance = 0.003f + (i * 0.01f);
            var (player, twin) = (Start(low, distance, 0f), Start(open, distance, 0f));
            for (var tick = 0; tick < 90; tick++)
            {
                player.Tick(InputOf(way, tick));
                twin.Tick(InputOf(way, tick));
                Assert.False(IsInSomething(low, player), $"from {distance} m, tick {tick}: {player.Position}");
                if (way is Way.Walk or Way.Dodge)
                {
                    Assert.Equal(twin.Position, player.Position);
                }
            }

            Assert.Equal(Rise, player.Position.Y);
            Assert.True(player.Position.Z > StepStart, $"from {distance} m: {player.Position}");
        }
    }

    [Theory]
    [InlineData(0.25f, 2.05f, true, true)]
    [InlineData(0.25f, 2.05f, false, true)]
    [InlineData(0.3f, 2.1f, true, true)]
    [InlineData(0.3f, 2.1f, false, true)]
    [InlineData(0.3f, 2.0999f, true, false)]
    [InlineData(0.3f, 2.0999f, false, false)]
    [InlineData(StepHeight, 2.3f, false, true)]
    public void A_gap_as_high_as_the_body_is_climbed_or_not_but_never_throws_it_about(float rise, float underside, bool asSolid, bool climbs)
    {
        var level = Hall(asSolid ? Low.SolidFromBeforeTheStep : Low.Cells, underside, wall: false, rise);
        var player = Start(level, 0.5f, 0f);
        for (var tick = 0; tick < 60; tick++)
        {
            var before = player.Position;
            player.Tick(Forward);

            Assert.InRange(player.Position.Z - before.Z, -Tolerance, 0.15f);
            Assert.Equal(before.X, player.Position.X, Tolerance);
        }

        Assert.Equal(climbs ? rise : 0f, player.Position.Y);
        Assert.Equal(climbs, player.Position.Z > StepStart);
    }

    [Theory]
    [InlineData(Low.SolidFromBeforeTheStep, 4f, 4.3f, 6.1f)]
    [InlineData(Low.Cells, 4f, 4.3f, 6.1f)]
    [InlineData(Low.CellsBeforeAStepOfCells, 4f, 4.3f, 6.1f)]
    [InlineData(Low.Cells, 5.5f, 5.55f, 7.35f)]
    public void On_an_upper_floor_rounding_does_not_let_it_onto_a_step_without_headroom(Low low, float ground, float step, float underside)
    {
        // Higher up floats are coarser: the gap is a hair lower than the body, yet "ceiling minus height" is the step itself.
        Assert.True(underside - step < Height && underside - Height >= step, "these heights prove nothing");
        var player = Start(Hall(low, underside, wall: false, rise: step, ground), 0.5f, 0f, ground);
        for (var tick = 0; tick < 60; tick++)
        {
            player.Tick(Forward);

            Assert.Equal(ground, player.Position.Y);
            Assert.True(player.Position.Z + Radius < StepStart + Tolerance, $"tick {tick}: {player.Position}");
        }

        Assert.Equal(StepStart - Radius, player.Position.Z, Tolerance);
    }

    [Theory]
    [InlineData(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height)]
    [InlineData(BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height)]
    [InlineData(BodySizes.Gorm.Radius, BodySizes.Gorm.Height)]
    public void Enemies_on_the_floor_keep_to_it_too(float radius, float height)
    {
        Assert.Equal((0f, false), WalkedOver(height + 0.15f));
        Assert.Equal((Rise, true), WalkedOver(height + Rise + 0.01f));

        (float Feet, bool Over) WalkedOver(float underside)
        {
            var level = Hall(Low.SolidFromBeforeTheStep, underside, wall: false);
            var steering = new EnemySteering(radius, height, Balance.Default.Player.Gravity, repathTicks: 30);
            var (position, velocity) = (new Vector3(Middle, 0f, StepStart - radius - 0.5f), Vector3.Zero);
            for (var tick = 0; tick < 60; tick++)
            {
                (position, velocity) = steering.Walk(level, position, velocity, new Vector3(1f, 0f, 3f), []);
                Assert.True(position.Y + height <= underside, $"tick {tick}: {position}");
            }

            return (position.Y, position.Z + radius > StepStart + Tolerance);
        }
    }

    [Fact]
    public void Of_two_steps_reached_at_once_the_one_with_headroom_is_climbed()
    {
        // The feet get up to 0.2 m under this ceiling: onto the first step, not onto the second right behind it.
        var level = Hall(Low.SolidFromBeforeTheStep, 2f, wall: false, rise: 0.3f);
        level = level.WithProps([.. level.Props, Block(0.15f, 0f, StepStart - 0.1f, StepStart)]);
        var reached = new Vector3(Middle, 0f, StepStart - Radius + 0.05f);

        var (beside, _) = CharacterCollision.Move(level, reached, Vector3.Zero, Radius, SimulationClock.SecondsPerTick);
        var (stands, _, grounded) = Settle(level, reached);

        Assert.Equal(StepStart - Radius, beside.Z, Tolerance);
        Assert.Equal((0.15f, true), (stands.Y, grounded));
    }

    [Theory]
    [MemberData(nameof(BothCeilings))]
    public void Between_two_steps_without_headroom_a_player_is_stopped_by_both(Low low, Way way)
    {
        // Most of the body meets the lower step, only its side the corner of the higher one. Pushed out of the higher one
        // alone it would still be over the lower one, where the head has no room either.
        var (atTheSteps, atAWall) = (TwoSteps(low, Underside), Hall(low, Underside, wall: true));
        var stopped = 0;
        for (var i = 0; i < Distances; i++)
        {
            var distance = 0.003f + (i * 0.01f);
            var (player, twin) = (Start(atTheSteps, distance, 0f), Start(atAWall, distance, 0f));
            for (var tick = 0; tick < 60; tick++)
            {
                player.Tick(InputOf(way, tick));
                twin.Tick(InputOf(way, tick));

                var where = FormattableString.Invariant($"from {distance:0.000} m, tick {tick}: at {player.Position}, at a wall {twin.Position}");
                Assert.True(Vector3.Distance(player.Position, twin.Position) < Tolerance, where);
                Assert.False(HeadIsInACeiling(atTheSteps, player.Position, player.CollisionHeight), where);
            }

            stopped += player.Position.Z + Radius > StepStart - Tolerance ? 1 : 0;
        }

        Assert.True(stopped > Distances / 4, $"only {stopped} ways reached the steps - the test would prove nothing");
    }

    [Theory]
    [InlineData(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, Low.SolidFromBeforeTheStep)]
    [InlineData(BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, Low.SolidFromBeforeTheStep)]
    [InlineData(BodySizes.Gorm.Radius, BodySizes.Gorm.Height, Low.SolidFromBeforeTheStep)]
    [InlineData(BodySizes.Gorm.Radius, BodySizes.Gorm.Height, Low.Cells)]
    public void Between_two_steps_without_headroom_an_enemy_is_stopped_by_both(float radius, float height, Low low)
    {
        var level = TwoSteps(low, height + 0.15f);
        var steering = new EnemySteering(radius, height, Balance.Default.Player.Gravity, repathTicks: 30);
        var (position, velocity) = (new Vector3(Middle - 0.5f, 0f, StepStart - radius - 0.5f), Vector3.Zero);
        for (var tick = 0; tick < 60; tick++)
        {
            (position, velocity) = steering.Walk(level, position, velocity, new Vector3(1f, 0f, 3f), []);

            Assert.Equal(0f, position.Y);
            Assert.True(position.Z + radius < StepStart + Tolerance, $"tick {tick}: {position}");
        }

        Assert.Equal(StepStart - radius, position.Z, Tolerance);
        Assert.True(position.X > Seam, $"{position} - it slides along both steps");
    }

    [Theory]
    [InlineData(Rise + BodySizes.Player.DodgeHeight - 0.01f, 0f)]
    [InlineData(Rise + BodySizes.Player.DodgeHeight + 0.01f, Rise)]
    [InlineData(Underside, Rise)]
    public void Stepping_up_ducked_counts_the_room_for_the_ducked_body(float underside, float feet)
    {
        // Issue #1758: it stays down up there until there is room, so it needs none to stand up.
        var reached = new Vector3(Middle, 0f, StepStart - Radius + 0.05f);

        var stepped = CharacterCollision.StepUp(
            Hall(Low.SolidFromBeforeTheStep, underside, wall: false), reached, Radius, BodySizes.Player.DodgeHeight, StepHeight);

        Assert.Equal(reached with { Y = feet }, stepped);
    }

    [Theory]
    [InlineData(Height, 15f)]
    [InlineData(BodySizes.Player.DodgeHeight, 1.5f)]   // ducked where nobody can stand: the floor it is on is no step either
    public void Where_no_step_lacks_headroom_it_is_pushed_out_only_once(float height, float underside)
    {
        // Between two pillars closer together than the body is wide, each pushes it towards the other: a second round of
        // pushing would leave it somewhere else. A flier never looks for steps, so among pillars it moves the same way.
        var pillar = new PropKind("pillar", "none", PropBody.Round(0.5f, 1.4f), PropAlignment.Free, PropMaterial.Stone);
        var level = Hall(Low.SolidFromBeforeTheStep, underside, wall: false, rise: 0f);
        level = level.WithProps([.. level.Props, new Prop(pillar, Middle - 0.6f, StepStart + 1f), new Prop(pillar, Middle + 0.6f, StepStart + 1f)]);
        var (walker, flier) = (new Vector3(Middle + 0.05f, 0f, StepStart), new Vector3(Middle + 0.05f, 0f, StepStart));
        var wedged = 0;
        for (var tick = 0; tick < 60; tick++)
        {
            (walker, _) = Move(walker, StepHeight);
            (flier, _) = Move(flier, float.PositiveInfinity);

            Assert.Equal(flier, walker);
            wedged += CharacterCollision.Overlaps(level, walker, Radius - Tolerance, height) ? 1 : 0;
        }

        Assert.True(wedged > 10, $"wedged between the pillars in {wedged} ticks only - the test would prove nothing");

        (Vector3 Position, Vector3 Velocity) Move(Vector3 position, float stepHeight) => CharacterCollision.Move(
            level, position, new Vector3(0f, 0f, 5f), Radius, SimulationClock.SecondsPerTick, height, stepHeight);
    }

    [Theory]
    [InlineData(Low.SolidOverTheStep)]
    [InlineData(Low.CellsBeforeAStepOfCells)]
    public void What_only_falls_is_not_lifted_onto_it_either(Low low)
    {
        // Loot and the dead fall without a move sideways, so nothing has pushed them out of the step before.
        var over = new Vector3(Middle, 0f, StepStart - Radius + 0.05f);

        Assert.Equal((over, true), (Settle(Hall(low, Underside, wall: false), over).Position, Settle(Hall(low, Underside, wall: false), over).Grounded));
    }

    [Fact]
    public void Ducked_under_a_ceiling_lower_than_the_standing_body_the_floor_still_carries_it()
    {
        // 1.2 m: high enough for the ducked body only. The step beside it is a wall, the floor it is on is not.
        var level = Hall(Low.SolidFromBeforeTheStep, 1.2f, wall: false, rise: 0f);
        level = level.WithProps([.. level.Props, new Prop(Stone(1f, 1f, Rise), Middle + Radius + 0.45f, StepStart + 1f)]);
        var reached = new Vector3(Middle, 0f, StepStart + 1f);

        var (beside, _) = CharacterCollision.Move(
            level, reached, Vector3.Zero, Radius, SimulationClock.SecondsPerTick, BodySizes.Player.DodgeHeight);
        var (stands, _, grounded) = CharacterCollision.MoveVertically(
            level, beside, Vector3.Zero, Radius, BodySizes.Player.DodgeHeight, Balance.Default.Player.Gravity, SimulationClock.SecondsPerTick);

        Assert.True(Vector3.Distance(reached with { X = Middle - 0.05f }, stands) < Tolerance, $"{stands}");
        Assert.True(grounded);
    }

    [Theory]
    [InlineData(Underside, 0f)]
    [InlineData(Underside + 0.2f, Rise)]
    public void A_box_is_such_a_step_too(float underside, float feet)
    {
        var level = Hall(Low.SolidOverTheStep, underside, wall: false, rise: 0f);
        IReadOnlyList<BoxBody> boxes = [new BoxBody(new Vector3(2f, 0f, StepStart), new Vector3(28f, Rise, 20f))];
        var reached = new Vector3(Middle, 0f, StepStart - Radius + 0.05f);

        var (beside, _) = CharacterCollision.Move(level, reached, Vector3.Zero, Radius, SimulationClock.SecondsPerTick, boxes: boxes);

        Assert.Equal(feet > 0f ? reached.Z : StepStart - Radius, beside.Z, Tolerance);
        Assert.Equal(feet, Settle(level, reached, boxes).Position.Y);
    }

    [Fact]
    public void A_flier_still_passes_any_floor_whatever_the_ceiling()
    {
        // It does not step up, so no floor can be too high for its head - also not one with less room than the bat below
        // the ceiling of the cells before it.
        var level = Hall(Low.CellsBeforeAStepOfCells, Underside, wall: false, rise: Underside - (BodySizes.Bat.Height / 2f));
        var bat = new Vector3(Middle, 1.4f, StepStart - 1f);
        for (var tick = 0; tick < 60; tick++)
        {
            (bat, _) = CharacterCollision.Move(
                level, bat, new Vector3(0f, 0f, 3f), BodySizes.Bat.Radius, SimulationClock.SecondsPerTick, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
        }

        Assert.Equal(StepStart + 2f, bat.Z, 0.01f);
    }

    [Fact]
    public void In_300_generated_levels_no_head_is_in_a_ceiling()
    {
        // The rooms have no steps and no low ceilings yet, so each level gets some, in cells that are free all around. The
        // player goes at them in every way, and at the props that are there anyway.
        var levelZero = new LevelZero(Templates);
        var (stopped, climbed) = (0, 0);
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var level = levelZero.Build(seed, Balance.Default).Level;
            var free = FreeCells(level);
            Assert.NotEmpty(free);
            var places = Enumerable.Range(0, 5).Select(_ => free[random.Next(free.Count)]).Distinct().ToList();
            var steps = places.Select(place => (Place: place, Rise: 0.05f + (0.35f * random.NextSingle()), Room: 0.02f + (0.5f * random.NextSingle()))).ToList();
            level = level.WithProps([.. level.Props, .. steps.SelectMany(step => new[]
            {
                new Prop(Stone(1f, 1f, step.Rise), step.Place.X, step.Place.Z),
                new Prop(Stone(1f, 1.4f, 0.3f), step.Place.X, step.Place.Z + (0.6f * (random.NextSingle() - 0.5f)), foot: Height + step.Room),
            })]);

            foreach (var (place, rise, room) in steps)
            {
                foreach (var way in Enum.GetValues<Way>())
                {
                    var angle = random.NextSingle() * 2f * MathF.PI;
                    var from = place - (new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * 1.6f);
                    var player = Facing(level, from, place, way is Way.DashDown ? -0.3f : 0f);
                    for (var tick = 0; tick < 45; tick++)
                    {
                        player.Tick(InputOf(way, tick));
                        Assert.False(HeadIsInACeiling(level, player.Position, player.CollisionHeight), $"seed {seed}, {way} at the step at {place} ({rise} m, room {room} m), tick {tick}: {player.Position}");
                        climbed += player.Position.Y == rise ? 1 : 0;
                        stopped += player.IsGrounded && player.Position.Y == 0f && room < rise && Touches(place, player.Position) ? 1 : 0;
                    }
                }
            }
        }

        Assert.True(stopped > 1000 && climbed > 1000, $"stopped in {stopped} ticks, on a step in {climbed} - the test would prove too little");
    }

    [Fact]
    public void A_head_counts_as_in_a_ceiling_below_a_solid_or_a_cell_but_not_beside_something_on_the_floor()
    {
        var below = new Vector3(Middle, 0f, StepStart + 2f);
        foreach (var low in new[] { Low.SolidOverTheStep, Low.Cells })
        {
            var level = Hall(low, Underside, wall: false, rise: 0f);
            Assert.False(HeadIsInACeiling(level, below, Height));
            Assert.True(HeadIsInACeiling(level, below with { Y = Rise }, Height));
        }

        // Pressed 2 cm into the side of a barrel, as between a wall and the barrel: no matter of the head.
        var barrel = Hall(Low.Cells, 15f, wall: false, rise: 0f).WithProps([new Prop(Stone(1f, 1f, 1f), Middle, StepStart)]);
        var beside = new Vector3(Middle, 0f, StepStart - 0.5f - Radius + 0.02f);
        Assert.True(CharacterCollision.Overlaps(barrel, beside, Radius));
        Assert.False(HeadIsInACeiling(barrel, beside, Height));
    }

    // Right at the side of the step, 1 m wide and deep.
    private static bool Touches(Vector3 place, Vector3 position)
    {
        var beyond = Vector2.Max(Vector2.Zero, Vector2.Abs(new Vector2(position.X - place.X, position.Z - place.Z)) - new Vector2(0.5f));
        return beyond.Length() < Radius + 0.01f;
    }

    /// <summary>The middles of all cells without a wall in the cells around them and without a solid within reach.</summary>
    internal static List<Vector3> FreeCells(Level level)
    {
        var free = new List<Vector3>();
        for (var x = 1; x < level.Width - 1; x++)
        {
            for (var z = 1; z < level.Depth - 1; z++)
            {
                var middle = level.CellCenter(x, z);
                if (Enumerable.Range(0, 9).All(i => !level[x - 1 + (i % 3), z - 1 + (i / 3)].IsSolid)
                    && !level.Solids.Any(solid => solid.Covers(new Vector2(middle.X, middle.Z), 1f, 1f)))
                {
                    free.Add(middle);
                }
            }
        }

        return free;
    }

    // Asked with a millimetre to spare: a body at a wall or right under a ceiling is not in it.
    private static bool IsInSomething(Level level, Player player) =>
        CharacterCollision.Overlaps(level, player.Position, Radius - Tolerance, player.CollisionHeight - Tolerance, StepHeight);

    /// <summary>
    /// True if something that begins above the feet reaches down below the head: a solid that is in the way of the body, but
    /// not of its lowest millimetre, or a cell with too low a ceiling. What stands on the floor beside the body does not count.
    /// </summary>
    internal static bool HeadIsInACeiling(Level level, Vector3 feet, float height, float within = Radius - Tolerance)
    {
        return level.Solids.Any(solid => solid.Overlaps(feet, within, height - Tolerance, StepHeight) && !solid.Overlaps(feet, within, Tolerance, StepHeight))
            || CharacterCollision.FloorAndCeiling(level, feet, within, height: 0f, float.PositiveInfinity).Ceiling < feet.Y + height - Tolerance;
    }

    private static PlayerInput InputOf(Way way, int tick) => way switch
    {
        Way.Jump => Forward with { Jump = tick % 40 == 0 },
        Way.Dash or Way.DashDown when tick == 0 => PlayerInput.None with { Jump = true },
        Way.Dash when tick < 3 => PlayerInput.None,
        Way.DashDown when tick < 8 => PlayerInput.None,
        Way.Dash => Forward with { Dash = tick == 3 },
        Way.DashDown => Forward with { Dash = tick == 8 },
        Way.Dodge => Forward with { Dash = tick == 0 },
        _ => Forward,
    };

    private static (Vector3 Position, Vector3 Velocity, bool Grounded) Settle(Level level, Vector3 position, IReadOnlyList<BoxBody>? boxes = null) =>
        CharacterCollision.MoveVertically(
            level, position, Vector3.Zero, Radius, Height, Balance.Default.Player.Gravity, SimulationClock.SecondsPerTick, boxes);

    private static Player Start(Level level, float distance, float degreesAside, float ground = 0f)
    {
        var from = new Vector3(Middle, ground, StepStart - Radius - distance);
        var (sin, cos) = MathF.SinCos(degreesAside * MathF.PI / 180f);
        return Facing(level, from, from + new Vector3(sin, 0f, cos), 0f);
    }

    /// <summary>A player standing at <paramref name="from"/> who looks at <paramref name="to"/>, and up by <paramref name="up"/> (radians).</summary>
    internal static Player Facing(Level level, Vector3 from, Vector3 to, float up)
    {
        var player = new Player(level, new Random(0));
        player.PlaceAt(from);
        var way = to - from;
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(-MathF.Atan2(way.X, way.Z), -up) / ControlSettings.MouseSensitivity,
        });
        player.Tick(PlayerInput.None);
        Assert.True(player.IsGrounded);
        return player;
    }

    /// <summary>
    /// 30 x 28 m, 20 m high, with a step (or a wall) from <see cref="StepStart"/> on and a ceiling of that
    /// <paramref name="underside"/> as <paramref name="low"/> says. The player looks along +Z. All heights count from 0, also
    /// that of the step (<paramref name="rise"/>) where the floor before it is at <paramref name="ground"/>.
    /// </summary>
    private static Level Hall(Low low, float underside, bool wall, float rise = Rise, float ground = 0f)
    {
        const float Sky = 20f;
        var ofCells = low is Low.CellsBeforeAStepOfCells;
        var cells = new Cell[15, 14];
        for (var x = 0; x < 15; x++)
        {
            for (var z = 0; z < 14; z++)
            {
                var isStep = z * Level.CellSize >= StepStart;
                cells[x, z] = x is 0 or 14 || z is 0 or 13 || (ofCells && isStep && wall) ? Cell.Wall
                    : ofCells ? (isStep ? new Cell(false, rise, Sky) : new Cell(false, ground, underside))
                    : new Cell(false, ground, low is Low.Cells && z * Level.CellSize >= StepStart - 4f ? underside : Sky);
            }
        }

        var solids = new List<Prop>();
        if (!ofCells && (wall || rise > ground))
        {
            solids.Add(Block((wall ? underside : rise) - ground, ground, StepStart, 26f));
        }

        if (low is Low.SolidOverTheStep or Low.SolidFromBeforeTheStep)
        {
            // High enough that nobody jumps onto it.
            solids.Add(Block(4f, underside, low is Low.SolidOverTheStep ? StepStart : StepStart - 1.5f, 26f));
        }

        return new Level(cells, 7, 5).WithProps(solids);
    }

    /// <summary>The hall with two steps side by side instead of one, 0.2 m and 0.35 m high; they meet at the <see cref="Seam"/>.</summary>
    private static Level TwoSteps(Low low, float underside)
    {
        var level = Hall(low, underside, wall: false, rise: 0f);
        return level.WithProps([.. level.Props,
            new Prop(Stone(Seam - 2f, 14f, 0.2f), (2f + Seam) / 2f, StepStart + 7f),
            new Prop(Stone(28f - Seam, 14f, 0.35f), (Seam + 28f) / 2f, StepStart + 7f)]);
    }

    /// <summary>A block across the whole hall, from one Z to the other.</summary>
    private static Prop Block(float height, float foot, float fromZ, float toZ) =>
        new(Stone(26f, toZ - fromZ, height), Middle, (fromZ + toZ) / 2f, foot);

    private static PropKind Stone(float width, float depth, float height) =>
        new("stone", "none", PropBody.Box(width, depth, height), PropAlignment.Free, PropMaterial.Stone);
}
