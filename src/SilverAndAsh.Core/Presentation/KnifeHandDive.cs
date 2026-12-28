using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The hand with the throwing knives as it is drawn (issue #1751): <see cref="KnifeHandMotion"/> at the tick of
/// <see cref="KnifeHandClock"/>, and the way down and up again when a reload is broken off after the new knives came. A
/// dodge takes them back in the magazine at once, and the HUD says so; the hand still carries them until it is below the
/// picture, and comes up with the ones that are really left. A reload that starts while the hand is still on its way
/// from the one before goes down from where the hand is.
/// </summary>
public sealed class KnifeHandDive
{
    // The ticks of the way from the hand at rest down out of the picture (less from further down) and of the way up again.
    private const float DownTicks = 11f;
    private const float UpTicks = 12f;

    // A throw on the way does not wait: the hand goes over into it in these ticks.
    private const float ThrowTicks = 6f;

    private enum Way
    {
        None,
        Down,
        Up,
    }

    private Way _way;
    private KnifeHandRow _from;         // where the way began
    private float _left;                // the share of the way still to go, 1..0
    private float _ticks = 1f;          // the length of the way
    private KnifeStock? _carried;       // the knives the hand keeps until it is down, whatever the magazine has
    private bool _reloading;
    private float _progress;
    private float _weight;

    /// <summary>The posture of the hand, as of the last <see cref="Step"/>.</summary>
    public KnifeHandRow Row { get; private set; } = KnifeHandMotion.Rest;

    /// <summary>The knives in the hand, as of the last <see cref="Step"/>.</summary>
    public KnifeStock Stock { get; private set; } = new(true, 0);

    /// <summary>The reload ran to its end, or another weapon is in the hand: nothing to bring down.</summary>
    public void Reset() => (_way, _carried, _reloading, _weight) = (Way.None, null, false, 0f);

    /// <summary>
    /// A knife leaves the hand: the one it held is gone. Still up with knives the magazine no longer has, the hand throws and
    /// takes them down after the throw. Already more than half way down it goes on down, leaves them there and comes up into the
    /// throw: it never brings back more knives than there are.
    /// </summary>
    public void Throw()
    {
        // Dodge and throw between two frames: no step saw the reload break off.
        if (_reloading && _progress >= KnifeHandMotion.RefilledAt)
        {
            _carried = Stock;
            BeginDive();
        }

        _reloading = false;
        _carried = _carried is { } carried ? carried with { Holds = false } : null;
        if (_way != Way.None && (_carried is null || Row.Shift.Y > KnifeHandMotion.Down.Shift.Y / 2f))
        {
            Begin(Way.Up, ThrowTicks);
        }
    }

    /// <summary>Lets the time of one frame pass.</summary>
    /// <param name="magazine">The magazine of the knives in the hand.</param>
    /// <param name="tick">The tick of the throw's table (<see cref="KnifeHandClock.Tick"/>).</param>
    /// <param name="reload">How far the reload is, or was when it was broken off (<see cref="ReloadMotion.Progress"/>).</param>
    /// <param name="weight">How strongly the reload is shown (<see cref="KnifeHandClock.ReloadWeight"/>).</param>
    /// <param name="frameSeconds">The time of the frame.</param>
    public void Step(Magazine magazine, float tick, float reload, float weight, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(magazine);
        Follow(magazine);
        _weight = weight;

        // The end of a way is drawn once before anything changes there.
        if (_left <= 0f)
        {
            Arrive(magazine);
        }
        else
        {
            _left = MathF.Max(0f, _left - (frameSeconds * SimulationClock.TicksPerSecond / _ticks));
        }

        // After a throw the rest of the carried knives goes where the next knife is taken.
        if (_way != Way.Down && _carried is not null && tick >= KnifeHandMotion.NextKnifeAt)
        {
            _carried = null;
            if (magazine.Rounds == 0)
            {
                Begin(Way.Up, UpTicks);
            }
        }

        var to = _way == Way.Down
            ? KnifeHandMotion.Down
            : KnifeHandMotion.Posture(_carried is null ? magazine.Rounds : Math.Max(magazine.Rounds, 1), tick, reload, weight);
        Row = _way == Way.None ? to : KnifeHandRow.Lerp(to, _from, KnifeHandMotion.Smooth(_left));
        Stock = _carried ?? KnifeHandMotion.Stock(magazine, tick);
    }

    // A reload that was broken off, one that starts, or both between two frames.
    private void Follow(Magazine magazine)
    {
        var anew = magazine.IsReloading && magazine.ReloadProgress < _progress;
        var brokenOff = _reloading && (!magazine.IsReloading || anew);
        var starts = magazine.IsReloading && (!_reloading || anew);
        if (brokenOff && _way != Way.Down && _progress >= KnifeHandMotion.RefilledAt)
        {
            _carried = Stock;
            BeginDive();
        }
        else if (starts && _way != Way.Down && (_way == Way.Up || _weight > 0f || _carried is not null))
        {
            // On this way too the hand keeps what it shows: the next knife after a throw is taken below the picture.
            _carried ??= Stock;
            Begin(Way.Down, DownTicks);
        }

        _reloading = magazine.IsReloading;
        _progress = magazine.IsReloading ? magazine.ReloadProgress : 0f;
    }

    // Down, the hand has the knives of the magazine. It waits there for the new ones of a reload, or comes up.
    private void Arrive(Magazine magazine)
    {
        if (_way == Way.Down)
        {
            var thrown = _carried is { Holds: false };
            _carried = null;
            if (!magazine.IsReloading)
            {
                Begin(Way.Up, thrown ? ThrowTicks : UpTicks);
            }
            else if (magazine.ReloadProgress >= KnifeHandMotion.RefilledAt)
            {
                _way = Way.None;
            }
        }
        else
        {
            _way = Way.None;
        }
    }

    // Down from where the hand is: the lower it is already, the shorter.
    private void BeginDive() =>
        Begin(Way.Down, DownTicks * MathF.Min(1f, (Row.Shift.Y - KnifeHandMotion.Down.Shift.Y) / -KnifeHandMotion.Down.Shift.Y));

    private void Begin(Way way, float ticks)
    {
        _from = _way == Way.Down && _left <= 0f ? KnifeHandMotion.Down : Row;
        (_way, _left, _ticks) = (way, 1f, MathF.Max(1f, ticks));
    }
}
