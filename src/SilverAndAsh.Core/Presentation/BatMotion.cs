using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How a bat is drawn in a frame (<see cref="BatMotion.Look"/>): where, in which stance and posture, how big the star in its eyes is before a
/// spit (<see cref="CounterStar"/>, 0 for none) and at which time of its trembling and shivering.
/// </summary>
public readonly record struct BatLook(Vector3 Place, BatStance Stance, BatPosture Posture, float Star, float Seconds);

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
/// <para>
/// A bat killed by a blow that has not arrived in the picture (<see cref="Doom"/>, issue #1541) hangs as it was until its death is
/// told. Then it falls the way it fell in the core, just as many ticks later: it never jumps to where the core has it by then.
/// </para>
/// </summary>
public sealed class BatMotion
{
    private readonly record struct Living(Vector3 Place, BatStance Stance, float Star);

    /// <summary>Ticks in which a broken-off cloak fades into the posture that follows.</summary>
    public const int FadeTicks = 6;

    private readonly Dictionary<int, Cloak> _cloaks = [];
    private readonly Dictionary<int, Living> _living = [];
    private readonly Dictionary<int, LateFall> _lateFalls = [];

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

    /// <summary>Takes note of a shot and of the death of a doomed bat; everything else it reads from the bats themselves.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is BatSpat spat)
        {
            CloakOf(spat.BatId).Shot = true;
        }
        else if (gameEvent is BatDied died && _lateFalls.TryGetValue(died.BatId, out var fall))
        {
            fall.Begun = true;
        }
    }

    /// <summary>
    /// Bat <paramref name="batId"/> has been killed in this tick by a blow that is still on its way in the picture: from now on it hangs as it
    /// was drawn last, until <see cref="BatDied"/> comes. Call before <see cref="Tick"/>; <paramref name="seconds"/>: the time of the wing beat.
    /// </summary>
    public void Doom(int batId, float seconds)
    {
        if (_living.TryGetValue(batId, out var last))
        {
            _lateFalls[batId] = new LateFall(new BatLook(last.Place, last.Stance, PostureOf(batId, last.Stance, seconds), last.Star, seconds));
        }
    }

    /// <summary>Once per tick of the world, after its events. <paramref name="seconds"/> drives the wing beat.</summary>
    public void Tick(IReadOnlyList<Bat> bats, float seconds)
    {
        ArgumentNullException.ThrowIfNull(bats);
        foreach (var bat in bats)
        {
            if (_lateFalls.TryGetValue(bat.Id, out var fall))
            {
                fall.Tick(bat.ShownPosition);
                if (!fall.Begun)
                {
                    continue;   // its cloak stands with it
                }
            }
            else if (!bat.IsDead)
            {
                _living[bat.Id] = new Living(bat.ShownPosition, StanceOf(bat), CounterStar.Size(bat.CounterWindow));
            }

            CloakOf(bat.Id).Tick(bat, BeatPhase(bat.Id, seconds));
        }
    }

    /// <summary>How to draw <paramref name="bat"/> at <paramref name="seconds"/>: as it is, or - killed by a blow on its way - as it was.</summary>
    public BatLook Look(Bat bat, float seconds)
    {
        ArgumentNullException.ThrowIfNull(bat);
        var fall = _lateFalls.GetValueOrDefault(bat.Id);
        return fall is { Begun: false }
            ? fall.Hanging
            : new BatLook(fall?.Place ?? bat.ShownPosition, StanceOf(bat), Posture(bat, seconds), CounterStar.Size(bat.CounterWindow, bat.IsDead), seconds);
    }

    /// <summary>The posture of <paramref name="bat"/> as it is, the wings beating at <paramref name="seconds"/>.</summary>
    public BatPosture Posture(Bat bat, float seconds)
    {
        ArgumentNullException.ThrowIfNull(bat);
        return PostureOf(bat.Id, StanceOf(bat), seconds);
    }

    private BatPosture PostureOf(int batId, BatStance stance, float seconds)
    {
        var phase = BeatPhase(batId, seconds);
        var standing = BatPose.Posture(stance, phase);
        if (!_cloaks.TryGetValue(batId, out var cloak))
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

    // The fall of a doomed bat: the places the core has it at, shown as many ticks later as the blow took to arrive.
    private sealed class LateFall(BatLook hanging)
    {
        private readonly Queue<Vector3> _places = [];

        public BatLook Hanging { get; } = hanging;

        public bool Begun { get; set; }

        public Vector3 Place { get; private set; } = hanging.Place;

        public void Tick(Vector3 place)
        {
            _places.Enqueue(place);
            if (Begun)
            {
                Place = _places.Dequeue();
            }
        }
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
