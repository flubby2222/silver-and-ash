using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Keeps the hands and feet of leaping ghouls on the floor (issue #1581): the table is made for one distance to the target, but the ghoul leaps
/// from nearer and farther, bows onto its line and is pushed. So a hand or foot that carries stays on the spot on which it was set down, and
/// what that adds to the pose fades out once it is lifted. One object per picture.
/// </summary>
public sealed class GhoulLeapSteps
{
    // What a lifted hand or foot was off fades out over so many ticks.
    private const float FadeTicks = 6f;

    // Farther off than this (metres in the figure's own size) it was not a step but a push: it is set down anew.
    private const float Farthest = 0.35f;

    // Going over from a leap that broke off into the crawl, no hand or foot gets deeper than this under the floor (metres).
    private const float Deepest = 0.02f;

    // Elbows and knees stay at least this high (metres), unless the pose has them lower already.
    private const float JointClear = 0.085f;

    private readonly Dictionary<int, Step[]> _steps = [];

    /// <summary>
    /// Changes <paramref name="turns"/> of the pose <paramref name="posture"/> so that what carries stands still. Returns false if it changed
    /// nothing. Call once per frame and ghoul.
    /// </summary>
    /// <param name="ghoul">The ghoul.</param>
    /// <param name="posture">The pose shown.</param>
    /// <param name="place">Size, facing and place of the figure in the world.</param>
    /// <param name="pivots">Those of the model drawn.</param>
    /// <param name="turns">The turns of the parts in <paramref name="posture"/>.</param>
    /// <param name="seconds">The seconds of this frame that count for it.</param>
    public bool Hold(
        Ghoul ghoul, GhoulPosture posture, Matrix4x4 place, IReadOnlyList<Vector3> pivots, Span<Matrix4x4> turns, float seconds)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        ArgumentNullException.ThrowIfNull(posture);
        ArgumentNullException.ThrowIfNull(pivots);
        var leaps = ghoul is { IsDead: false, State: GhoulState.Leaping };
        if ((!leaps && !_steps.ContainsKey(ghoul.Id)) || !Matrix4x4.Invert(place, out var back))
        {
            return false;
        }

        if (!_steps.TryGetValue(ghoul.Id, out var steps))
        {
            _steps[ghoul.Id] = steps = [new(), new(), new(), new()];
        }

        var figure = posture.Figure(0f, 0f);
        var torso = GhoulLimbs.TorsoFrame(turns, figure, pivots);
        var changed = false;
        for (var i = 0; i < steps.Length; i++)
        {
            var (upper, lower, arm) = GhoulLimbs.All[i];
            var parent = arm ? torso : figure;
            var frame = GhoulLimbs.LowerFrame(turns[upper], turns[lower], upper, lower, parent, arm, pivots);
            var at = Vector3.Transform(GhoulLimbs.Contact(i), frame);
            var off = steps[i].Next(at, leaps && Carries(ghoul.Leap!, i), place, back, seconds * SimulationClock.TicksPerSecond / FadeTicks);
            off.Y += Sunk(ghoul, Vector3.Transform(at + off, place).Y);
            if (off.Length() > 1e-4f)
            {
                var clear = MathF.Min(JointClear, frame.Translation.Y);
                GhoulLimbs.Reach(turns, GhoulLimbs.All[i], GhoulLimbs.Contact(i), at + off, posture.Lift(lower), parent, clear, pivots);
                changed = true;
            }
        }

        if (!leaps && !changed)
        {
            _steps.Remove(ghoul.Id);
        }

        return changed;
    }

    /// <summary>Forgets the ghoul <paramref name="ghoulId"/>: its body is gone.</summary>
    public void Forget(int ghoulId) => _steps.Remove(ghoulId);

    // How much (in the figure's own size) a hand or foot at the height `y` is too deep in the floor. Torn out of the air, dead or alive, it has
    // no floor under it: its feet hang down as the pose has them.
    private static float Sunk(Ghoul ghoul, float y) => ghoul.Leap is { IsFalling: true }
        ? 0f
        : MathF.Max(0f, ghoul.ShownPosition.Y - Deepest - y) / ghoul.SizeScale;

    // Hand on the left, on the right, foot on the left, on the right; mirrored, the twin carries.
    private static bool Carries(GhoulLeap leap, int limb) =>
        leap.Phase != GhoulLeapPhase.TurningBack
        && GhoulLeapTable.Stands[leap.IsMirrored ? limb ^ 1 : limb].Any(stand => leap.Ticks >= stand.From && leap.Ticks <= stand.To);

    private sealed class Step
    {
        private Vector3? _spot;    // in the world, while it carries
        private Vector3 _off;      // what it is off the pose, in the figure's own space
        private Vector3 _liftedOff;
        private float _faded = 1f;

        public Vector3 Next(Vector3 at, bool carries, Matrix4x4 place, Matrix4x4 back, float fade)
        {
            if (carries)
            {
                // Where the pose has it: what it was off since it was last lifted has faded out by now.
                _spot ??= Vector3.Transform(at, place);
                _off = Vector3.Transform(_spot.Value, back) - at;
                if (_off.Length() > Farthest)
                {
                    (_spot, _off) = (Vector3.Transform(at, place), Vector3.Zero);
                }

                (_liftedOff, _faded) = (_off, 0f);
                return _off;
            }

            _spot = null;
            _faded = MathF.Min(1f, _faded + fade);
            _off = _liftedOff * (1f - HitRecoilProfile.Smooth(_faded));
            return _off;
        }
    }
}
