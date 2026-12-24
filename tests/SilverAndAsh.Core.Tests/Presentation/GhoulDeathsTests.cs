using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The dying ghouls of a run as the game shows them (issue #1480). The tests play the world tick by tick and feed the deaths as the
/// game does: the events after every tick, then one frame - with the hit-stop of a real blow and the crawl the ghoul really had.
/// </summary>
public partial class GhoulDeathsTests
{
    private const int Seed = 7;

    // Ticks after death at which the body lies still; after 120 it is gone (ghoul.corpseTime).
    private const int Lying = 110;

    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    // A world with its picture: hit-stop, crawl and deaths, one frame per tick.
    private sealed class Shown
    {
        private readonly HitStop _hold;
        private readonly Dictionary<int, (float Phase, float Crawl)> _gait = [];
        private readonly GhoulStrikes _strikes = new();

        public Shown(string map, GhoulDeathTable? table, bool strong = false, int seed = Seed, IReadOnlyList<LevelDoor>? doors = null)
        {
            var variant = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f };
            var balance = Balance.Default with
            {
                Ghoul = Balance.Default.Ghoul with { MaxHealth = 1 },
                Variants = Balance.Default.Variants with { Ghoul = variant },
            };
            World = new GameWorld(LevelParser.Parse(map), seed, balance, doors);
            Deaths = new GhoulDeaths(table, seed);
            _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
        }

        public GameWorld World { get; }

        public GhoulDeaths Deaths { get; }

        public Ghoul Ghoul => World.Ghouls[0];

        /// <summary>The frames each ghoul was drawn with last.</summary>
        public Dictionary<int, Matrix4x4[]> Frames { get; } = [];

        /// <summary>Whether the hit-stop held the first ghoul in this frame.</summary>
        public bool IsHeld => _hold.SecondsFor(Ghoul.Id) == 0f;

        /// <summary>The ghouls that were drawn dead by a fall of their own in this frame.</summary>
        public HashSet<int> Falling { get; } = [];

        public void Tick(PlayerInput input)
        {
            World.Tick(input);
            Frame();
        }

        /// <summary>Kills a ghoul with one blow outside of a tick.</summary>
        public void Kill(Ghoul ghoul)
        {
            var events = new List<GameEvent>();
            ghoul.TakeDamage(1000, events);
            events.ForEach(Deaths.OnEvent);
        }

        public void Frame()
        {
            var player = World.Player;
            foreach (var gameEvent in World.Events)
            {
                _hold.OnEvent(gameEvent, HitStop.SecondsToImpact(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
                Deaths.OnEvent(gameEvent);
            }

            _hold.Step(SimulationClock.SecondsPerTick);
            Falling.Clear();
            foreach (var ghoul in World.Ghouls)
            {
                Draw(ghoul);
            }
        }

        private void Draw(Ghoul ghoul)
        {
            if (ghoul.IsGone)
            {
                Deaths.Forget(ghoul.Id);
                return;
            }

            var seconds = _hold.SecondsFor(ghoul.Id);
            var (phase, crawl) = _gait.GetValueOrDefault(ghoul.Id);
            _gait[ghoul.Id] = (phase, crawl) = GhoulGait.Advance(phase, crawl, GhoulGait.SpeedOf(ghoul.Velocity), seconds);
            var place = Matrix4x4.CreateScale(ghoul.SizeScale) *
                Matrix4x4.CreateRotationY(MathF.Atan2(ghoul.Facing.X, ghoul.Facing.Z)) *
                Matrix4x4.CreateTranslation(_hold.Shown(ghoul.Id, ghoul.ShownPosition));
            var frames = new Matrix4x4[GhoulPose.Parts.Count];
            if (!ghoul.IsDead)
            {
                var posture = _strikes.Show(ghoul, new GhoulMotion(ghoul.WindUpProgress, 0f, phase, crawl), seconds);
                var turns = new Matrix4x4[GhoulPose.Parts.Count];
                posture.Turns(turns);
                new Rig(GhoulPose.Parts, DyingGhoul.Of(ghoul.IsVariant).Pivots).Pose(turns, posture.Figure(0f, 0f) * place, frames);
                Deaths.Alive(ghoul, place, frames);
                Frames[ghoul.Id] = frames;
            }
            else if (Deaths.Pose(ghoul, ghoul.IsVariant, World.Level, place, seconds, frames))
            {
                Frames[ghoul.Id] = frames;
                Falling.Add(ghoul.Id);
            }
        }

        /// <summary>Plays until the ghoul has come close, then strikes until it is dead; returns its frames of the last frame alive.</summary>
        public Matrix4x4[] Fight()
        {
            for (var tick = 0; tick < 600; tick++)
            {
                var alive = Frames.GetValueOrDefault(Ghoul.Id);
                Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));

                // Pressed and let go again: held, the blade would be charged instead.
                Tick(tick % 2 == 0 && Vector3.Distance(World.Player.Position, Ghoul.Position) < 2.1f ? Melee : PlayerInput.None);
                if (Ghoul.IsDead)
                {
                    return alive!;
                }
            }

            throw new InvalidOperationException($"The ghoul did not die: it is at {Ghoul.Position}, the player at {World.Player.Position} with {World.Player.Health} health.");
        }
    }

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Killed_in_a_real_fight_it_falls_from_where_it_was_seen_and_comes_to_rest(bool strong)
    {
        var shown = new Shown(Hall, DyingGhoul.Table, strong);
        var alive = shown.Fight();
        var body = DyingGhoul.Of(strong);

        // Fast as it was, no corner goes farther in the frame of its death than a crawling hand does in a tick.
        Assert.Contains(shown.Ghoul.Id, shown.Falling);
        Assert.InRange(Farthest(body, alive, shown.Frames[shown.Ghoul.Id]), 0f, 0.2f);

        var held = 0;
        for (var tick = 0; tick < Lying; tick++)
        {
            var before = shown.Frames[shown.Ghoul.Id];
            shown.Tick(PlayerInput.None);
            var way = Farthest(body, before, shown.Frames[shown.Ghoul.Id]);
            Assert.InRange(way, 0f, 0.25f);
            held += shown.IsHeld ? 1 : 0;
            if (shown.IsHeld)
            {
                Assert.Equal(0f, way);
            }

            if (tick > Lying - 20)
            {
                Assert.InRange(way, 0f, 0.0005f);
            }
        }

        Assert.InRange(held, 1, 20);
        var lowest = shown.Frames[shown.Ghoul.Id].Select((frame, part) => body.CornersAt(part, frame).Min(corner => corner.Y)).Min();
        Assert.InRange(lowest, -0.01f, 0.01f);
        var trunk = shown.Frames[shown.Ghoul.Id][0].Translation.Y;
        Assert.True(trunk < alive[0].Translation.Y - 0.05f, "Its trunk has come down.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Killed_at_a_wall_it_lies_outside_of_it(int seed)
    {
        // The ghoul crawls along the wall at x = 4 m, as close to it as its round body allows.
        var shown = new Shown("#####\n#P#.#\n#.#.#\n#.#.#\n#G#.#\n#####", DyingGhoul.Table, strong: true, seed);
        var beside = (2f * Level.CellSize) - (0.4f * shown.Ghoul.SizeScale) - 0.01f;
        shown.Ghoul.PlaceAt(shown.Ghoul.Position with { X = beside });
        shown.World.Player.PlaceAt(shown.World.Player.Position with { X = beside });
        shown.Fight();
        for (var tick = 0; tick < Lying; tick++)
        {
            shown.Tick(PlayerInput.None);
        }

        Assert.Contains(shown.Ghoul.Id, shown.Falling);
        Assert.InRange(DyingGhoul.Of(true).DepthInStone(shown.World.Level, shown.Frames[shown.Ghoul.Id]), 0f, 1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_same_seed_shows_the_same_deaths_and_all_three_of_them(bool strong)
    {
        var (first, again) = (DeathsOf(strong, Seed), DeathsOf(strong, Seed));

        Assert.Equal(12, first.Count);
        Assert.Equal(first, again);
        Assert.Equal(Enum.GetValues<GhoulDeathStyle>(), first.Distinct().Order());
        Assert.NotEqual(first, DeathsOf(strong, Seed + 1));

        static List<GhoulDeathStyle> DeathsOf(bool strong, int seed)
        {
            var shown = new Shown("P.....\nGGGGGG\n......\nGGGGGG", DyingGhoul.Table, strong, seed);
            shown.Frame();
            foreach (var ghoul in shown.World.Ghouls)
            {
                shown.Kill(ghoul);
            }

            shown.Frame();
            Assert.Equal(shown.World.Ghouls.Count, shown.Falling.Count);
            return [.. shown.World.Ghouls.Select(ghoul => shown.Deaths.StyleOf(ghoul.Id)!.Value)];
        }
    }

    [Fact]
    public void Without_the_table_it_has_no_fall_and_dies_the_old_way()
    {
        var shown = new Shown(Hall, table: null);
        shown.Fight();

        Assert.True(shown.Ghoul.IsDead);
        Assert.Empty(shown.Falling);
        var frames = new Matrix4x4[GhoulPose.Parts.Count];
        Assert.False(shown.Deaths.Pose(shown.Ghoul, false, shown.World.Level, Matrix4x4.Identity, 0f, frames));
        Assert.All(frames, frame => Assert.Equal(default, frame));
    }

    [Fact]
    public void Never_seen_alive_it_dies_the_old_way()
    {
        var shown = new Shown(Hall, DyingGhoul.Table);
        shown.Kill(shown.Ghoul);
        shown.Frame();

        Assert.Empty(shown.Falling);
    }

    [Fact]
    public void Its_death_is_forgotten_when_the_body_is_gone()
    {
        var shown = new Shown(Hall, DyingGhoul.Table);
        shown.Fight();
        Assert.NotNull(shown.Deaths.StyleOf(shown.Ghoul.Id));

        for (var tick = 0; tick < 60 * 120 && !shown.Ghoul.IsGone; tick++)
        {
            shown.Tick(PlayerInput.None);
        }

        Assert.True(shown.Ghoul.IsGone);
        Assert.Null(shown.Deaths.StyleOf(shown.Ghoul.Id));
    }

    private static float Farthest(DyingGhoul body, Matrix4x4[] from, Matrix4x4[] to) => Enumerable.Range(0, from.Length)
        .Max(part => body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, from[part]), Vector3.Transform(corner, to[part]))));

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
