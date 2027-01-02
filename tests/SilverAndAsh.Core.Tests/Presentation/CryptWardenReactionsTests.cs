using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1398: the crypt warden flashes and jerks when a weapon hits it. The tests play the fight tick by tick and feed
/// the reactions as the game does (RunEvents): the events after every tick, then the time of one frame.
/// </summary>
public class CryptWardenReactionsTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    // A world with its picture: the hit-stop and the reactions, one frame per tick.
    private sealed class Shown
    {
        private readonly HitStop _hold;

        public Shown(params (int X, int Z)[] wardens)
        {
            var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : ".......")))
                .WithEnemies([], [], null, wardens.Length == 0 ? [(3, 5)] : wardens);
            World = new GameWorld(level, 0, Balance.Default);
            _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
            Face(World.Player, World.CryptWardens[0].Position + new Vector3(0f, 1f, 0f));
        }

        public GameWorld World { get; }

        public CryptWardenReactions Reactions { get; } = new();

        public HitReaction Warden => Reactions.Of(World.CryptWardens[0].Id);

        public IReadOnlyList<CryptWardenHit> Tick(PlayerInput input)
        {
            World.Tick(input);
            var player = World.Player;
            foreach (var gameEvent in World.Events)
            {
                _hold.OnEvent(gameEvent, HitStop.SecondsToImpact(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
                Reactions.OnEvent(gameEvent);
            }

            _hold.Step(SimulationClock.SecondsPerTick);
            Reactions.Update(_hold);
            return World.Events.OfType<CryptWardenHit>().ToList();
        }

        /// <summary>Ticks with <paramref name="input"/> first, then without input, until a hit lands; returns it.</summary>
        public CryptWardenHit UntilHit(PlayerInput input)
        {
            var hits = Tick(input);
            for (var tick = 0; hits.Count == 0 && tick < 60; tick++)
            {
                hits = Tick(PlayerInput.None);
            }

            return Assert.Single(hits);
        }

        public void Wait(int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                Tick(PlayerInput.None);
            }
        }

        // How many frames in all the jerk is seen, the frame of the hit included.
        public int FramesOfTheJerk()
        {
            var frames = 0;
            while (Warden.Flinch > 0f && frames < 200)
            {
                frames++;
                Tick(PlayerInput.None);
            }

            return frames;
        }
    }

    [Fact]
    public void A_weapon_hit_makes_the_warden_flash_and_jerk()
    {
        var shown = new Shown();
        Assert.Equal(default, shown.Warden);

        shown.UntilHit(Shoot);

        Assert.True(shown.Warden.Flash > 0f);
        Assert.True(shown.Warden.Flinch > 0f);
        Assert.False(shown.Warden.Critical);
    }

    [Fact]
    public void The_flash_and_the_jerk_fade_with_the_ghouls_times()
    {
        var shown = new Shown();
        shown.UntilHit(Shoot);

        // The frame of the hit is the first one; a normal flash lasts 0.15 s (9 frames), the jerk 0.2 s (12 frames).
        shown.Wait(7);
        Assert.True(shown.Warden.Flash > 0f);
        shown.Wait(2);
        Assert.Equal(0f, shown.Warden.Flash);
        shown.Wait(1);
        Assert.True(shown.Warden.Flinch > 0f);
        shown.Wait(2);
        Assert.Equal(0f, shown.Warden.Flinch);
    }

    [Fact]
    public void A_critical_hit_flashes_longer_and_the_next_plain_one_does_not()
    {
        var shown = new Shown();

        // The warden has no weak spot, and the combo is not critical any more (issue #1593): a bonus of the pistol on the
        // body, as a boon could give it, makes the shot critical and leaves the swing plain.
        shown.World.DamageRules.Add(new ZoneBonus(Weapon.Pistol, HitZone.Body, 1.5f));
        Assert.True(shown.UntilHit(Shoot).Critical);

        Assert.True(shown.Warden.Critical);
        // 0.35 s are 21 frames, the frame of the hit included.
        shown.Wait(19);
        Assert.True(shown.Warden.Flash > 0f);
        shown.Wait(2);
        Assert.Equal(0f, shown.Warden.Flash);

        shown.Wait(60);
        Assert.False(shown.UntilHit(Melee).Critical);
        Assert.False(shown.Warden.Critical);
        Assert.True(shown.Warden.Flash > 0f);
    }

    [Fact]
    public void Burning_makes_no_flash_and_no_jerk()
    {
        var shown = new Shown();
        shown.World.ApplyStatus(shown.World.CryptWardens[0], StatusKind.CleansingFlame, shown.World.Player);

        var burns = new List<CryptWardenHit>();
        for (var tick = 0; tick < 180; tick++)
        {
            burns.AddRange(shown.Tick(PlayerInput.None));
            Assert.Equal(default, shown.Warden);
        }

        Assert.NotEmpty(burns);
        Assert.All(burns, burn => Assert.Equal(DamageKind.Burn, burn.Kind));
    }

    [Fact]
    public void Only_the_warden_that_was_hit_reacts()
    {
        var shown = new Shown((3, 5), (1, 5));

        var hit = shown.UntilHit(Shoot);

        var other = shown.World.CryptWardens.Single(warden => warden.Id != hit.WardenId);
        Assert.True(shown.Reactions.Of(hit.WardenId).Flash > 0f);
        Assert.Equal(default, shown.Reactions.Of(other.Id));
    }

    [Fact]
    public void The_hold_of_a_blade_hit_holds_the_reaction_as_well()
    {
        var shot = new Shown();
        shot.UntilHit(Shoot);
        var blade = new Shown();
        blade.UntilHit(Melee);

        // The hold starts when the blade arrives (0.15 s on, the flash is over by then, as with a ghoul) and freezes
        // what is left of the jerk for 0.06 s - three frames or more.
        Assert.True(blade.FramesOfTheJerk() >= shot.FramesOfTheJerk() + 3);
    }

    [Fact]
    public void The_jerk_tips_the_figure_back_and_is_nothing_at_rest()
    {
        Assert.Equal(Matrix4x4.Identity, default(HitReaction).Jerk);

        var head = new Vector3(0f, 2f, 0f);
        var struck = HitReaction.Struck(critical: false).Jerk;
        var feet = Vector3.Transform(Vector3.Zero, struck);

        // The figure looks along +Z: back is towards -Z, and the head goes further back than the feet.
        Assert.True(feet.Z < 0f);
        Assert.True(Vector3.Transform(head, struck).Z < feet.Z);
        Assert.True(Vector3.Transform(head, struck).Y < head.Y);
    }

    // The game has no tests with a window: these hold only WHERE the reaction is wired in.
    [Fact]
    public void The_game_reads_updates_and_draws_the_reactions()
    {
        var events = Source("RunEvents.cs");
        Assert.Contains("session.WardenReactions.OnEvent(gameEvent);", events, StringComparison.Ordinal);
        Assert.True(
            events.IndexOf("session.WardenReactions.Update(session.HitStop);", StringComparison.Ordinal)
            > events.IndexOf("session.HitStop.Step(frameSeconds);", StringComparison.Ordinal));
        Assert.Contains("DrawEnemies(session.GameWorld.CryptWardens, session.WardenReactions, session.HealSigns, viewCone, figures)", Source("WorldPainter.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_model_and_the_placeholder_both_show_the_reaction()
    {
        var views = Source(Path.Combine("Rendering", "CryptWardenViews.cs"));
        var placeholder = views.IndexOf("class PlaceholderCryptWardenView", StringComparison.Ordinal);
        var model = views[views.IndexOf("class ModelCryptWardenView", StringComparison.Ordinal)..placeholder];
        var boxes = views[placeholder..];

        Assert.Contains("reactions.Of(warden.Id)", views, StringComparison.Ordinal);
        Assert.Contains("reaction.Jerk", model, StringComparison.Ordinal);
        Assert.Contains("shader.SetFlash(", model, StringComparison.Ordinal);
        Assert.Contains("reaction.Jerk", boxes, StringComparison.Ordinal);
        Assert.Contains("reaction.Flash", boxes, StringComparison.Ordinal);
    }

    private static string Source(string file) => File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), file));

    /// <summary>Turns the player's view (through the mouse, as in the game) straight at <paramref name="point"/>.</summary>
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
