using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How every bat of a run stands, for drawing: the wing beat, the stance of what it is doing and on top of them the
/// "cloak" before a spit (<see cref="BatCloakPose"/>, issue #1482). The core only says how far the warning is
/// (<see cref="Bat.SpitWindUpProgress"/>) and drops it at the shot, so the opening of the cloak after the shot is
/// counted here. It reads the world and changes nothing in it.
/// <para>
/// Every tick of the world: the events first (<see cref="OnEvent"/>), then <see cref="Tick"/>. A warning that breaks
/// off - a stun, the death of the bat or of its prey - or that gives way to a screech or a dive does not stop with a
/// jump: the last posture of the cloak fades into the new one within <see cref="FadeTicks"/>.
/// </para>
/// </summary>
public sealed class BatMotion
{
    /// <summary>Ticks in which a broken-off cloak fades into the posture that follows.</summary>
    public const int FadeTicks = 6;

    private readonly Dictionary<int, Cloak> _cloaks = [];

    /// <summary>The pose stance of <paramref name="bat"/>.</summary>
    public static BatStance StanceOf(Bat bat)
    {
        ArgumentNullException.ThrowIfNull(bat);
        return bat.IsDead || bat.State == BatState.Diving ? BatStance.Diving
            : bat.State == BatState.Screeching ? BatStance.Screeching
            : BatStance.Hovering;
    }

    /// <summary>Where in its wing beat bat <paramref name="batId"/> is after <paramref name="seconds"/> (radians).</summary>
    public static float BeatPhase(int batId, float seconds) =>
        (seconds * BatPose.WingBeatsPerSecond * 2f * MathF.PI) + batId;

    /// <summary>Takes note of a shot; everything else it reads from the bats themselves.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is BatSpat spat)
        {
            CloakOf(spat.BatId).Shot = true;
        }
    }

    /// <summary>Once per tick of the world, after its events. <paramref name="seconds"/> drives the wing beat.</summary>
    public void Tick(IReadOnlyList<Bat> bats, float seconds)
    {
        ArgumentNullException.ThrowIfNull(bats);
        foreach (var bat in bats)
        {
            CloakOf(bat.Id).Tick(bat, BeatPhase(bat.Id, seconds));
        }
    }

    /// <summary>The posture of <paramref name="bat"/> to draw, the wings beating at <paramref name="seconds"/>.</summary>
    public BatPosture Posture(Bat bat, float seconds)
    {
        ArgumentNullException.ThrowIfNull(bat);
        var phase = BeatPhase(bat.Id, seconds);
        var standing = BatPose.Posture(StanceOf(bat), phase);
        if (!_cloaks.TryGetValue(bat.Id, out var cloak))
        {
            return standing;
        }

        return cloak.Phase switch
        {
            CloakPhase.Spitting => BatCloakPose.At(cloak.PoseTick, cloak.StartPhase, phase),
            CloakPhase.Fading => BatPosture.Blend(
                standing, cloak.Frozen, 1f - BatCloakPose.Smooth((float)cloak.FadeElapsed / FadeTicks)),
            _ => standing,
        };
    }

    private Cloak CloakOf(int id)
    {
        if (!_cloaks.TryGetValue(id, out var cloak))
        {
            cloak = new Cloak();
            _cloaks[id] = cloak;
        }

        return cloak;
    }

    private enum CloakPhase
    {
        None,
        Spitting,
        Fading,
    }

    private sealed class Cloak
    {
        public bool Shot { get; set; }

        public CloakPhase Phase { get; private set; }

        public float PoseTick { get; private set; }

        public float StartPhase { get; private set; }

        public BatPosture Frozen { get; private set; }

        public int FadeElapsed { get; private set; }

        public void Tick(Bat bat, float beatPhase)
        {
            var shot = Shot;
            Shot = false;
            var interrupted = StanceOf(bat) != BatStance.Hovering || Stun.Holds(bat.Status);
            var warning = bat.SpitWindUpProgress;
            if (Phase == CloakPhase.Fading && ++FadeElapsed >= FadeTicks)
            {
                Phase = CloakPhase.None;
            }

            if (shot)
            {
                // The shot is the last picture of the closed cloak - also when the bat screeches in the same tick.
                Show(BatCloakPose.ShotTick, beatPhase);
            }
            else if (!interrupted && warning > 0f)
            {
                Show(warning * BatCloakPose.ShotTick, beatPhase);
                return;
            }
            else if (Phase == CloakPhase.Spitting && !interrupted && PoseTick >= BatCloakPose.ShotTick)
            {
                PoseTick++;
                if (PoseTick >= BatCloakPose.EndTick)
                {
                    Phase = CloakPhase.None;
                }

                return;
            }
            else if (Phase == CloakPhase.Spitting)
            {
                interrupted = true;   // the warning is gone without a shot
            }

            if (interrupted && Phase == CloakPhase.Spitting)
            {
                Frozen = BatCloakPose.At(PoseTick, StartPhase, beatPhase);
                Phase = CloakPhase.Fading;
                FadeElapsed = 0;
            }
        }

        private void Show(float poseTick, float beatPhase)
        {
            if (Phase != CloakPhase.Spitting)
            {
                StartPhase = beatPhase - (poseTick * BatCloakPose.BeatPerTick);
                Phase = CloakPhase.Spitting;
            }

            PoseTick = poseTick;
        }
    }
}
