using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A crypt warden that dies while it announces its light ring (issues #1546, #1566, #1608): the circle flickers out, the
/// sound of the announcement ends and nothing is healed. Over the real ticks of a world, read as the game reads them.
/// </summary>
public class CryptWardenDeathRingTests
{
    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;
    private static readonly int IntervalTicks = SimulationClock.SecondsToTicks(Values.RingInterval);
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.RingWindUpTime);
    private const float Tick = SimulationClock.SecondsPerTick;

    // Only the ring: the blow never starts (tiny reach), the warden hardly moves, the ghoul does no harm; one hit kills him.
    private static readonly Balance RingOnly = Balance.Default with
    {
        CryptWarden = Values with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f, MaxHealth = 1 },
        Ghoul = Balance.Default.Ghoul with { Speed = 0.01f, AttackDamage = 0 },
    };

    // A player in front of a warden, a hurt ghoul beside them in its ring; circle, signs and sounds read along as in the game.
    private sealed class Hall
    {
        private readonly HeldBlows _blows;
        private readonly SoundCues _sounds;
        private readonly float _toImpact;

        public Hall(WeaponKind? melee = null)
        {
            var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "...P..." : ".......")))
                .WithEnemies([(2, 4)], [], null, [(3, 4)]);
            World = new GameWorld(level, 0, RingOnly);
            if (melee is { } weapon)
            {
                World.Player.EquipMelee(weapon);
            }

            World.Player.PlaceAt(Warden.Position - new Vector3(0f, 0f, 1.5f));
            Core.Photos.PhotoStudio.Face(World.Player, Warden.Position + new Vector3(0f, 1.1f, 0f));
            World.Ghouls[0].TakeDamage(World.Ghouls[0].MaxHealth / 2, []);
            _blows = new HeldBlows(World.Player.Id);
            Hold = new HitStop(World.Player.Id, HitStopSettings.Default);
            _sounds = new SoundCues(World.Seed);
            _toImpact = HitStop.SecondsToImpact(World.Player.Melee, World.Player.MeleeCooldown.DurationTicks * Tick);
        }

        public GameWorld World { get; }

        public CryptWarden Warden => World.CryptWardens[0];

        public HitStop Hold { get; }

        public CryptWardenReactions Reactions { get; } = new();

        public CryptWardenHealSigns Signs { get; } = new();

        public List<GameEvent> Events { get; } = [];

        public List<SoundCue> Heard { get; } = [];

        public void Step(PlayerInput input)
        {
            World.Tick(input);
            Events.AddRange(World.Events);
            _blows.Read(World, _toImpact);
            foreach (var id in _blows.Doomed)
            {
                Hold.Stand(id, _toImpact);
            }

            foreach (var gameEvent in _blows.Shown)
            {
                Reactions.OnEvent(gameEvent);
            }

            foreach (var gameEvent in World.Events)
            {
                Hold.OnEvent(gameEvent, _toImpact);
                Signs.OnEvent(gameEvent);
            }

            Heard.AddRange(_sounds.For(World, _blows, SoundPack.Pack1, SoundListener.Of(World.Player)));
            Signs.Tick(World);
            Hold.Step(Tick);
            Reactions.Update(Hold);
        }

        // Steps until the announcement of the ring is half over, long after its sound has started.
        public void RunUntilAnnouncing()
        {
            for (var step = 0; step < IntervalTicks + (2 * WindUpTicks) && Warden.RingProgress < 0.9f; step++)
            {
                Step(PlayerInput.None);
            }

            Assert.True(Warden.IsAnnouncingRing, "No ring is announced.");
        }

        // Presses `input` once and steps until the warden is dead.
        public void Kill(PlayerInput input)
        {
            Step(input);
            for (var step = 0; step < SimulationClock.TicksPerSecond && !Warden.IsDead; step++)
            {
                Step(PlayerInput.None);
            }

            Assert.True(Warden.IsDead, "The warden lives.");
        }

        // The cues of the announcement: how often it started and how often it was stopped.
        public (int Started, int Stopped) Announcements() =>
            (Heard.Count(cue => cue.Kind == SoundKind.CryptWardenRingWindUp && !cue.Stop),
             Heard.Count(cue => cue.Kind == SoundKind.CryptWardenRingWindUp && cue.Stop));
    }

    // The control: nobody kills him, so the ring goes out, heals the ghoul and shows a sign.
    [Fact]
    public void Left_alone_the_ring_of_this_hall_goes_out_and_heals()
    {
        var hall = new Hall();
        hall.RunUntilAnnouncing();
        Assert.Equal(1f, hall.Reactions.RingLight(hall.Warden));

        for (var step = 0; step < WindUpTicks && !hall.Events.OfType<CryptWardenRingReleased>().Any(); step++)
        {
            hall.Step(PlayerInput.None);
        }

        Assert.Single(hall.Events.OfType<CryptWardenRingHealed>());
        Assert.Equal(1, hall.Signs.Count);
        Assert.Equal(0f, hall.Reactions.RingLight(hall.Warden));
        Assert.Equal((1, 0), hall.Announcements());
    }

    [Fact]
    public void Shot_while_announcing_the_circle_flickers_out_its_sound_ends_and_nothing_is_healed()
    {
        var hall = new Hall();
        hall.RunUntilAnnouncing();

        hall.Kill(PlayerInput.None with { Shoot = true });

        // From the tick of the death on: the flicker of the table, then nothing.
        for (var step = 0; step < WindUpTicks; step++)
        {
            var since = hall.Reactions.SinceDeath(hall.Warden.Id)!.Value;
            Assert.Equal(CryptWardenDeathLook.RingLight(since), hall.Reactions.RingLight(hall.Warden));
            Assert.Equal(step < CryptWardenDeathLook.RingTicks - 1f, since < CryptWardenDeathLook.RingTicks);
            hall.Step(PlayerInput.None);
        }

        Assert.Empty(hall.Events.OfType<CryptWardenRingReleased>());
        Assert.Empty(hall.Events.OfType<CryptWardenRingHealed>());
        Assert.Equal(0, hall.Signs.Count);
        Assert.Equal((1, 1), hall.Announcements());
        Assert.DoesNotContain(hall.Heard, cue => cue.Kind is SoundKind.CryptWardenRingRelease or SoundKind.CryptWardenRingHeal);
    }

    [Fact]
    public void The_circle_stays_whole_while_the_blow_of_the_axe_is_on_its_way_and_then_flickers()
    {
        var hall = new Hall(WeaponKind.HuntersAxe);
        hall.RunUntilAnnouncing();

        hall.Kill(PlayerInput.None with { Melee = true });

        var held = 0;
        while (hall.Reactions.StillStands(hall.Warden.Id))
        {
            Assert.Equal(1f, hall.Reactions.RingLight(hall.Warden));
            Assert.Null(hall.Reactions.SinceDeath(hall.Warden.Id));
            Assert.Equal((1, 0), hall.Announcements());
            hall.Step(PlayerInput.None);
            held++;
        }

        Assert.InRange(held, 5, 10);
        Assert.Equal(CryptWardenDeathLook.RingLight(0f), hall.Reactions.RingLight(hall.Warden));
        Assert.Equal((1, 1), hall.Announcements());
        Assert.Equal(0, hall.Signs.Count);
    }

    // The frame in which the death arrives may still be one in which he stands: then he is not drawn twice.
    [Fact]
    public void While_he_still_stands_his_death_has_not_begun_for_the_picture()
    {
        var reactions = new CryptWardenReactions();
        var hold = new HitStop(0, HitStopSettings.Default);
        hold.Stand(7, 2f * Tick);
        hold.Step(Tick);
        reactions.Update(hold);

        reactions.OnEvent(new CryptWardenDied(7));
        Assert.Null(reactions.SinceDeath(7));

        hold.Step(3f * Tick);
        reactions.Update(hold);
        Assert.Equal(2f, reactions.SinceDeath(7)!.Value, 3);
    }
}
