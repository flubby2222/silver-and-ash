using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The blow of the ghoul and the rest after it as the game shows them (issue #1481). The world is played tick by tick and drawn once
/// per tick, as the view does it: hit-stop, crawl, pose, jerk of a hit, death. "Jump" is the longest way any corner of the model goes
/// from one frame to the next, measured on the figure itself (so walking does not count).
/// </summary>
public class GhoulStrikesTests
{
    // The wind-up lasts 30 ticks: the arms are all the way up at tick 25, from tick 26 on they come down, at tick 30 the blow lands.
    private const int Raised = 25;
    private const int Blow = 30;

    // The blow itself is the fastest movement (the probe: 57 and 62 cm); a pose that breaks off has to stay below it.
    private const float FastestBlow = 0.65f;
    private const float FastestBreakOff = 0.45f;
    private const float FastestFall = 0.25f;

    // Coming up after the kill: a hard cut to the rest would move 22 cm (the stronger one 29 cm) in one tick, so the limit lies below both.
    private const float FastestRise = 0.1f;

    // Let go after a hit held it: in the first tick still (almost) where it stood, and never in a hurry while it catches up.
    private const float StillStanding = 0.02f;
    private const float FastestCatchUp = 0.15f;

    // Lower than this a claw counts as on the floor.
    private const float OnFloor = 0.02f;

    // How far the flames on the arms may stand from the model (issue #1502): in each phase on average (on the ordinary ghoul 7 cm), and
    // the farthest one of them at any moment (on the ordinary ghoul 14 cm; the stronger one is drawn 1.3 times as big).
    private const float FlamesByTheArms = 0.09f;
    private const float FarthestFlameByTheArms = 0.23f;

    // The flames of the table of a ghoul that the upper arms and forearms carry, and those of its head and back.
    private static readonly int[] ArmFlames = [3, 4, 6, 7, 8, 9, 10, 11, 12, 13];
    private static readonly (int Flame, string Part)[] HeadAndBackFlames =
        [(0, GhoulPose.Head), (1, GhoulPose.Torso), (2, GhoulPose.Torso), (5, GhoulPose.Torso), (14, GhoulPose.Torso), (15, GhoulPose.Torso)];

    // The rows of the rest before the one at rest, and how high the hand the ghoul puts back is in each of six of them (the probe): the
    // right hand from row 24 on, the left one from row 28 on. The other rows have both claws on the floor.
    private const int RestRows = 36;
    private static readonly float[] HandLift = [0.033f, 0.059f, 0.073f, 0.073f, 0.059f, 0.033f];

    private const string Hall = """
        #########
        #.......#
        #...P...#
        #.......#
        #.......#
        #...G...#
        #.......#
        #.......#
        #########
        """;

    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private sealed class Played
    {
        private readonly HitStop _hold;
        private readonly GhoulDeaths _deaths;
        private HitReaction _reaction;
        private (float Phase, float Crawl) _gait;

        public Played(bool strong, int ghoulHealth = 1000, int playerHealth = 100, int seed = 7)
        {
            var variant = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f };
            var balance = Balance.Default with
            {
                Player = Balance.Default.Player with { MaxHealth = playerHealth },
                Ghoul = Balance.Default.Ghoul with { MaxHealth = ghoulHealth },
                Variants = Balance.Default.Variants with { Ghoul = variant },
            };
            World = new GameWorld(LevelParser.Parse(Hall), 7, balance);
            Body = DyingGhoul.Of(strong);
            _deaths = new GhoulDeaths(DyingGhoul.Table, seed);
            _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
            Frame();
        }

        public GameWorld World { get; }

        public Ghoul Ghoul => World.Ghouls[0];

        public DyingGhoul Body { get; }

        public GhoulStrikes Strikes { get; } = new();

        /// <summary>The pose of this frame.</summary>
        public GhoulPosture Posture { get; private set; } = null!;

        /// <summary>The parts of this frame on the figure itself (no place, no jerk of a hit).</summary>
        public Matrix4x4[] Figure { get; private set; } = null!;

        /// <summary>The parts of this frame in the world, as drawn.</summary>
        public Matrix4x4[] Drawn { get; private set; } = null!;

        /// <summary>Ticks since the wind-up began (0 in its first frame), or -1 before the first one.</summary>
        public int Since { get; private set; } = -1;

        public float Jump { get; private set; }

        public float WorldJump { get; private set; }

        public int Hits { get; private set; }

        /// <summary>The seconds of this frame that count for the ghoul: 0 while a hit holds it.</summary>
        public float Seconds { get; private set; }

        /// <summary>What the view hands to the flames and the frost that sit on its body.</summary>
        public GhoulMotion Gait => new(0f, 0f, _gait.Phase, _gait.Crawl) { Shown = Strikes.ShownOf(Ghoul.Id) };

        /// <summary>The height of the higher of the two claws.</summary>
        public float Claws => MathF.Max(Lowest(GhoulPose.ForearmLeft), Lowest(GhoulPose.ForearmRight));

        public void Tick(PlayerInput? input = null)
        {
            World.Tick(input ?? PlayerInput.None);
            Since = Since >= 0 ? Since + 1 : Ghoul.State == GhoulState.WindingUp ? 0 : -1;
            Frame();
        }

        /// <summary>Plays until the ghoul is <paramref name="since"/> ticks into its first blow.</summary>
        public void PlayTo(int since)
        {
            for (var tick = 0; tick < 600 && Since < since; tick++)
            {
                Tick();
            }

            Assert.Equal(since, Since);
        }

        /// <summary>Faces the ghoul and strikes at it, pressed and let go again (held, the blade would be charged instead).</summary>
        public void Fight(int tick)
        {
            Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));
            Tick(tick % 2 == 0 && Vector3.Distance(World.Player.Position, Ghoul.Position) < 2.1f ? Melee : PlayerInput.None);
        }

        /// <summary>Faces the ghoul and presses the melee button for one tick.</summary>
        public void Swing()
        {
            Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));
            Tick(Melee);
        }

        public void Stun() => World.ApplyStatus(Ghoul, StatusKind.Stun, World.Player);

        /// <summary>Kills the ghoul with one blow outside of a tick.</summary>
        public void Kill()
        {
            var events = new List<GameEvent>();
            Ghoul.TakeDamage(100000, events);
            events.ForEach(_deaths.OnEvent);
        }

        public float Lowest(string part) => Lowest(part, Figure);

        public float Lowest(string part, Matrix4x4[] figure)
        {
            var index = GhoulPose.Parts.Select(rig => rig.Name).ToList().IndexOf(part);
            return Body.CornersAt(index, figure[index]).Min(corner => corner.Y);
        }

        /// <summary>The figure as the state of the ghoul has it right now, nothing held or faded.</summary>
        public Matrix4x4[] Live()
        {
            var posture = GhoulStrike.Posture(Ghoul, new GhoulMotion(Ghoul.WindUpProgress, 0f, 0f, 0f));
            return FramesOf(posture, posture.Figure(0f, 0f));
        }

        public float LowestDrawn() => Enumerable.Range(0, Drawn.Length).Min(part => Body.CornersAt(part, Drawn[part]).Min(corner => corner.Y));

        /// <summary>The parts of the figure in this pose.</summary>
        public Matrix4x4[] FramesOf(GhoulPosture posture, Matrix4x4 figure)
        {
            var (turns, frames) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
            posture.Turns(turns);
            new Rig(GhoulPose.Parts, Body.Pivots).Pose(turns, figure, frames);
            return frames;
        }

        public float Farthest(Matrix4x4[] from, Matrix4x4[] to) => Enumerable.Range(0, from.Length)
            .Max(part => Body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, from[part]), Vector3.Transform(corner, to[part]))));

        private void Frame()
        {
            var player = World.Player;
            foreach (var gameEvent in World.Events)
            {
                _hold.OnEvent(gameEvent, HitStop.SecondsToImpact(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
                _deaths.OnEvent(gameEvent);
                if (gameEvent is GhoulHit { Kind: DamageKind.Strike } hit)
                {
                    (_reaction, Hits) = (HitReaction.Struck(hit.Critical), Hits + 1);
                }
            }

            _hold.Step(SimulationClock.SecondsPerTick);
            var seconds = Seconds = _hold.SecondsFor(Ghoul.Id);
            _reaction = _reaction.After(seconds);
            _gait = GhoulGait.Advance(_gait.Phase, _gait.Crawl, GhoulGait.SpeedOf(Ghoul.Velocity), seconds);
            Posture = Strikes.Show(Ghoul, new GhoulMotion(Ghoul.WindUpProgress, 0f, _gait.Phase, _gait.Crawl), seconds);
            var place = Matrix4x4.CreateScale(Ghoul.SizeScale) *
                Matrix4x4.CreateRotationY(MathF.Atan2(Ghoul.Facing.X, Ghoul.Facing.Z)) *
                Matrix4x4.CreateTranslation(_hold.Shown(Ghoul.Id, Ghoul.ShownPosition));
            var figure = FramesOf(Posture, Posture.Figure(0f, 0f));
            var drawn = FramesOf(Posture, Posture.Figure(_reaction.EasedFlinch, 0f) * place);
            if (!Ghoul.IsDead)
            {
                _deaths.Alive(Ghoul, place, drawn);
            }
            else
            {
                Assert.True(_deaths.Pose(Ghoul, Ghoul.IsVariant, World.Level, place, seconds, drawn), "It falls by a death of its own.");
            }

            Jump = Figure is null ? 0f : Farthest(Figure, figure);
            WorldJump = Drawn is null ? 0f : Farthest(Drawn, drawn);
            (Figure, Drawn) = (figure, drawn);
        }

        private static void Face(Player player, Vector3 point)
        {
            var direction = Vector3.Normalize(point - player.EyePosition);
            player.Look(PlayerInput.None with
            {
                Look = new Vector2(
                    -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                    -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
            });
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_claws_come_down_from_tick_26_and_hit_the_floor_in_the_tick_the_player_is_hurt(bool strong)
    {
        var played = new Played(strong);
        played.PlayTo(0);
        var health = played.World.Player.Health;
        var claws = new Dictionary<int, float>();
        while (played.Since < Blow)
        {
            Assert.Equal(health, played.World.Player.Health);
            claws[played.Since] = played.Claws;
            played.Tick();
        }

        Assert.True(played.World.Player.Health < health, "The blow lands 30 ticks after it was begun.");
        Assert.InRange(played.Claws, -OnFloor, OnFloor);

        // All the way up at tick 25, then down faster and faster, and not on the floor before the blow lands.
        Assert.True(claws[Raised] > 1f, $"Raised high: {claws[Raised]} m.");
        Assert.All(claws.Keys.Where(tick => tick < Raised), tick => Assert.True(claws[tick] < claws[Raised]));
        for (var tick = Raised + 1; tick < Blow; tick++)
        {
            Assert.True(claws[tick] < claws[tick - 1], $"Coming down at tick {tick}.");
            Assert.True(claws[tick] > 0.25f, $"Not down yet at tick {tick}: {claws[tick]} m.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_lies_open_for_the_rest_and_is_back_at_rest_when_the_rest_ends(bool strong)
    {
        var played = new Played(strong);
        played.PlayTo(Blow);
        Assert.Equal(GhoulState.Recovering, played.Ghoul.State);
        Assert.Equal(0f, played.Ghoul.RecoverProgress);
        Assert.InRange(played.Posture.SpreadLeft, 20f, 90f);
        Assert.InRange(played.Posture.SpreadRight, 20f, 90f);
        Assert.InRange(played.Posture.Forward, 0.05f, 0.15f);

        var ticks = 0;
        while (played.Ghoul.State == GhoulState.Recovering)
        {
            var progress = played.Ghoul.RecoverProgress;
            var row = GhoulPosture.Recovering(progress, strong);
            Assert.Equal(0f, played.Farthest(played.Figure, played.FramesOf(row, row.Figure(0f, 0f))), 0.001f);
            played.Tick();
            ticks++;
            Assert.True(ticks < 100);
            if (played.Ghoul.State == GhoulState.Recovering)
            {
                Assert.True(played.Ghoul.RecoverProgress > progress);
            }
        }

        Assert.Equal((int)MathF.Round(Balance.Default.Ghoul.RecoverTime * SimulationClock.TicksPerSecond), ticks);
        Assert.Equal(0f, played.Ghoul.RecoverProgress);
        Assert.InRange(played.Posture.SpreadLeft, -0.1f, 0.1f);
        Assert.InRange(played.Posture.Forward, -0.001f, 0.001f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Through_a_fight_with_hits_no_corner_goes_farther_in_a_tick_than_in_the_blow_itself(bool strong)
    {
        var played = new Played(strong);
        var (blows, state, fastest) = (0, played.Ghoul.State, 0f);
        for (var tick = 0; tick < 200; tick++)
        {
            played.Fight(tick);
            Assert.InRange(played.Jump, 0f, FastestBlow);
            fastest = MathF.Max(fastest, played.Jump);
            blows += state != GhoulState.Recovering && played.Ghoul.State == GhoulState.Recovering ? 1 : 0;
            state = played.Ghoul.State;
        }

        Assert.True(blows >= 2, $"Blows: {blows}.");
        Assert.True(played.Hits >= 2, $"Hits: {played.Hits}.");
        Assert.True(fastest > 0.4f, "The blow itself was seen.");
    }

    [Theory]
    [InlineData(false, 10)]
    [InlineData(false, 24)]
    [InlineData(false, 27)]
    [InlineData(false, 29)]
    [InlineData(true, 10)]
    [InlineData(true, 24)]
    [InlineData(true, 27)]
    [InlineData(true, 29)]
    public void A_stun_that_breaks_off_the_blow_lets_the_arms_sink_without_a_jump(bool strong, int at)
    {
        var played = new Played(strong);
        played.PlayTo(at);
        var health = played.World.Player.Health;
        played.Stun();
        for (var tick = 0; tick < GhoulStrikes.FadeTicks + 4; tick++)
        {
            played.Tick();
            Assert.Equal(GhoulState.Chasing, played.Ghoul.State);
            Assert.InRange(played.Jump, 0f, FastestBreakOff);
        }

        Assert.Equal(health, played.World.Player.Health);
        var rest = GhoulStrike.Posture(played.Ghoul, new GhoulMotion(0f, 0f, 0f, 0f));
        Assert.Equal(0f, played.Farthest(played.Figure, played.FramesOf(rest, rest.Figure(0f, 0f))), 0.02f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_the_blow_that_kills_its_prey_it_comes_up_without_a_jump(bool strong)
    {
        var played = new Played(strong, playerHealth: 1);
        played.PlayTo(Blow);
        Assert.True(played.World.Player.IsDead);
        for (var tick = 0; tick < GhoulStrikes.FadeTicks + 4; tick++)
        {
            played.Tick();
            Assert.Equal(GhoulState.Lurking, played.Ghoul.State);
            Assert.InRange(played.Jump, 0f, FastestRise);
        }

        Assert.Equal(0f, played.Posture.SpreadLeft, 0.001f);
    }

    // A hit in the rest holds the picture (issue #1019) while the rest goes on in Core: early, while it settles between its arms,
    // and late, when it puts its hands back.
    [Theory]
    [InlineData(false, WeaponKind.SilverBlade, 24)]
    [InlineData(false, WeaponKind.SilverBlade, 46)]
    [InlineData(false, WeaponKind.HuntersAxe, 24)]
    [InlineData(false, WeaponKind.HuntersAxe, 46)]
    [InlineData(true, WeaponKind.SilverBlade, 24)]
    [InlineData(true, WeaponKind.SilverBlade, 46)]
    [InlineData(true, WeaponKind.HuntersAxe, 24)]
    [InlineData(true, WeaponKind.HuntersAxe, 46)]
    public void A_hit_in_the_rest_holds_the_pose_still_and_it_catches_up_without_a_jump(bool strong, WeaponKind weapon, int at)
    {
        var played = new Played(strong);
        played.World.Player.EquipMelee(weapon);
        played.PlayTo(at - 1);
        played.Swing();

        var (held, stood) = (0, played.Figure);
        for (var tick = 0; tick < 30 && !(held > 0 && played.Seconds > 0f); tick++)
        {
            stood = played.Figure;
            played.Tick();
            if (played.Seconds == 0f)
            {
                held++;
                Assert.Equal(GhoulState.Recovering, played.Ghoul.State);
                Assert.Equal(0f, played.Jump, 0.0001f);
            }
        }

        Assert.True(held >= 2, $"Held for {held} ticks.");

        // Let go: the rest is far ahead of the picture by now, and the picture does not jump after it.
        var behind = played.Farthest(stood, played.Live());
        Assert.True(behind > 0.1f, $"Behind by {behind} m.");
        Assert.InRange(played.Jump, 0f, StillStanding);
        for (var tick = 0; tick < GhoulStrikes.FadeTicks + 8; tick++)
        {
            played.Tick();
            Assert.InRange(played.Jump, 0f, FastestCatchUp);
        }

        Assert.Equal(0f, played.Farthest(played.Figure, played.Live()), 0.02f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_row_of_the_rest_has_claws_and_feet_where_the_probe_put_them(bool strong)
    {
        var played = new Played(strong);
        for (var row = 0; row < RestRows; row++)
        {
            var posture = GhoulPosture.Recovering(row / (float)RestRows, strong);
            var figure = played.FramesOf(posture, posture.Figure(0f, 0f));
            var right = row is >= 24 and < 30 ? HandLift[row - 24] : 0f;
            var left = row is >= 28 and < 34 ? HandLift[row - 28] : 0f;

            Assert.InRange(played.Lowest(GhoulPose.ForearmLeft, figure), left - 0.012f, left + 0.012f);
            Assert.InRange(played.Lowest(GhoulPose.ForearmRight, figure), right - 0.012f, right + 0.012f);
            Assert.InRange(played.Lowest(GhoulPose.ShinLeft, figure), -0.025f, -0.005f);
            Assert.InRange(played.Lowest(GhoulPose.ShinRight, figure), -0.025f, -0.005f);
        }
    }

    // Head and jaw do not show in claws and feet. A row that is off stands out against the rows before and after it.
    [Fact]
    public void Head_and_jaw_go_from_row_to_row_without_a_kink()
    {
        var head = GhoulPose.Parts.Select(rig => rig.Name).ToList().IndexOf(GhoulPose.Head);
        var jaw = GhoulPose.Parts.Select(rig => rig.Name).ToList().IndexOf(GhoulPose.Jaw);
        Func<GhoulPosture, float>[] columns = [p => p.Lift(head), p => p.Lift(jaw), p => p.Sway.HeadYaw, p => p.Sway.HeadRoll];
        var rows = Enumerable.Range(0, RestRows + 1).Select(row => GhoulPosture.Recovering(row / (float)RestRows, strong: false)).ToList();
        foreach (var column in columns)
        {
            for (var row = 1; row < RestRows; row++)
            {
                var kink = column(rows[row]) - ((column(rows[row - 1]) + column(rows[row + 1])) / 2f);
                Assert.InRange(kink, -6f, 6f);
            }
        }
    }

    /// <summary>Each death, in the raised arms, in the blow, in the tick it lands and in the rest.</summary>
    public static TheoryData<GhoulDeathStyle, bool, int> DeathsInTheBlow()
    {
        var data = new TheoryData<GhoulDeathStyle, bool, int>();
        foreach (var style in Enum.GetValues<GhoulDeathStyle>())
        {
            foreach (var strong in new[] { false, true })
            {
                foreach (var at in new[] { 24, 28, Blow, Blow + 8, Blow + 27 })
                {
                    data.Add(style, strong, at);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(DeathsInTheBlow))]
    public void Killed_in_the_blow_or_in_the_rest_it_falls_from_that_pose_without_a_jump(GhoulDeathStyle style, bool strong, int at)
    {
        var seed = Enumerable.Range(0, 100).First(candidate => new GhoulDeathChoice(candidate).Next() == style);
        var played = new Played(strong, seed: seed);
        played.PlayTo(at);
        played.Kill();
        for (var tick = 0; tick < 110; tick++)
        {
            played.Tick();
            Assert.InRange(played.WorldJump, 0f, FastestFall);
        }

        Assert.InRange(played.WorldJump, 0f, 0.0005f);
        Assert.InRange(played.LowestDrawn(), -0.01f, 0.01f);
    }

    [Fact]
    public void What_sits_on_its_body_follows_the_pose_that_is_drawn()
    {
        var played = new Played(strong: false);
        played.PlayTo(24);
        played.Stun();
        played.Tick();

        // The arms have only begun to sink: a point on a claw is where the picture has it, not where the state alone would put it.
        var claw = new Vector3(-0.35f, 0.05f, 0.3f);
        var gait = new GhoulMotion(0f, 0f, 0f, 0f);
        var drawn = GhoulBody.Of(played.Ghoul, gait with { Shown = played.Strikes.ShownOf(played.Ghoul.Id) }).Carry(claw, GhoulBody.ForearmLeft);
        var byState = GhoulBody.Of(played.Ghoul, gait).Carry(claw, GhoulBody.ForearmLeft);

        Assert.True(drawn.Y - byState.Y > 0.5f, $"Drawn at {drawn.Y} m, by its state at {byState.Y} m.");
    }

    // Issue #1502: the stronger ghoul is drawn bigger, and its flames stood where the arms of the ordinary one would be.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_flames_on_its_arms_stay_by_the_model_while_it_comes_winds_up_strikes_and_rests(bool strong)
    {
        var played = new Played(strong);
        var distances = new Dictionary<string, List<float>>();
        var rested = false;
        for (var tick = 0; tick < 600 && !(rested && played.Ghoul.State != GhoulState.Recovering); tick++)
        {
            played.Tick();

            // Set alight again as soon as a fire has burnt out, so it is measured in every tick.
            if (!played.Ghoul.Status.Has(StatusKind.CleansingFlame))
            {
                Assert.True(played.World.ApplyStatus(played.Ghoul, StatusKind.CleansingFlame, played.World.Player));
            }

            rested |= played.Ghoul.State == GhoulState.Recovering;
            var phase = played.Since switch { < 0 => "comes", <= Raised => "winds up", <= Blow => "strikes", _ => "rests" };
            var readout = Assert.Single(EnemyStatusReadout.Of(played.World, _ => played.Gait));
            var corners = Enumerable.Range(0, played.Drawn.Length).SelectMany(part => played.Body.CornersAt(part, played.Drawn[part])).ToArray();
            if (!distances.TryGetValue(phase, out var seen))
            {
                distances[phase] = seen = [];
            }

            seen.AddRange(ArmFlames.Select(flame => corners.Min(corner => Vector3.Distance(corner, readout.FlameSpots[flame].Foot))));
        }

        Assert.Equal(["comes", "winds up", "strikes", "rests"], distances.Keys);
        Assert.All(distances, phase =>
        {
            Assert.True(phase.Value.Average() <= FlamesByTheArms, $"While it {phase.Key}: {phase.Value.Average()} m from the model on average.");
            Assert.True(phase.Value.Max() <= FarthestFlameByTheArms, $"While it {phase.Key}: a flame {phase.Value.Max()} m from the model.");
        });
    }

    // Issue #1502: the same place of the body as on the ordinary ghoul, carried by the drawn parts of the stronger one's own model.
    [Fact]
    public void The_frost_and_the_flames_of_head_and_back_of_the_strong_ghoul_sit_where_its_drawn_parts_carry_them()
    {
        var ordinary = new Played(strong: false).Ghoul;
        var forward = Vector3.Normalize(ordinary.Facing with { Y = 0f });
        var right = Vector3.Cross(Vector3.UnitY, forward);
        Vector3 Own(Vector3 point) => new(Vector3.Dot(point - ordinary.ShownPosition, right), point.Y - ordinary.ShownPosition.Y, Vector3.Dot(point - ordinary.ShownPosition, forward));
        var rods = FrostCore.Of(ordinary);
        var flames = FlamePlacement.Of(ordinary);

        var played = new Played(strong: true);
        var names = GhoulPose.Parts.Select(rig => rig.Name).ToList();
        Vector3 Carried(Vector3 place, string part)
        {
            var index = names.IndexOf(part);
            return Vector3.Transform(Own(place) - played.Body.Pivots[index], played.Drawn[index]);
        }

        var (ticks, worst) = (0, 0f);
        for (; ticks < 600 && played.Since < Blow + 30; ticks++)
        {
            played.Tick();
            var cores = FrostCore.Of(played.Ghoul, played.Gait);
            foreach (var (index, part) in new[] { (0, GhoulPose.Torso), (1, GhoulPose.Head) })
            {
                Assert.Equal(rods[index].Radius * played.Ghoul.SizeScale, cores[index].Radius, 0.0001f);
                worst = MathF.Max(worst, Vector3.Distance(Carried(rods[index].From, part), cores[index].From));
                worst = MathF.Max(worst, Vector3.Distance(Carried(rods[index].To, part), cores[index].To));
            }

            var spots = FlamePlacement.Of(played.Ghoul, played.Gait);
            foreach (var (flame, part) in HeadAndBackFlames)
            {
                worst = MathF.Max(worst, Vector3.Distance(Carried(flames[flame].Foot, part), spots[flame].Foot));
            }
        }

        Assert.Equal(Blow + 30, played.Since);
        Assert.True(worst < 0.02f, $"A rod end or flame lies {worst} m from where its part carries it.");
    }

    // A hit just before the blow holds the picture (issue #1019); the claws still hit the floor in the tick that hurts.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_hit_just_before_the_blow_does_not_leave_the_claws_in_the_air(bool strong)
    {
        var held = 0;
        for (var at = 14; at <= Blow; at++)
        {
            var played = new Played(strong);
            played.World.Player.EquipMelee(WeaponKind.HuntersAxe);
            played.PlayTo(at - 1);
            played.Swing();
            for (var tick = 0; tick < 40 && !played.World.Events.OfType<GhoulStruck>().Any(); tick++)
            {
                played.Tick();
            }

            Assert.Single(played.World.Events.OfType<GhoulStruck>());
            Assert.True(MathF.Abs(played.Claws) <= OnFloor, $"Struck at tick {at}: the claws are {played.Claws} m up in the tick of the blow.");
            held += played.Seconds == 0f ? 1 : 0;
        }

        Assert.True(held > 0, "No blow landed while a hit held the ghoul.");
    }
}
