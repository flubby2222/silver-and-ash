using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// How the fight bot moves in a fight (issue #1514): round its target (<see cref="FightCircle"/>) and out of the way of
/// what is coming (<see cref="FightThreats"/> reads it, <see cref="FightEvasion"/> chooses). Stamina goes only into
/// getting out of the way: a jump for a wave or the warden's ring, a dodge where walking does not get clear.
/// </summary>
internal sealed partial class FightBot
{
    // With a ranged weapon the bot circles this far out (m, to the edge of the body): beyond FightPolicy.KeepAway.
    private const float RangedCircle = 6f;

    // With a melee weapon it circles at this share of the distance its attack starts from.
    private const float MeleeCircleShare = 0.9f;

    // The bodies never come closer than their two radii; this much more room is kept in the circle.
    private const float BodyRoom = 0.15f;

    // An open spot: this far (m) in that many directions is looked at.
    private const float OpenProbe = 1.5f;

    private const int OpenDirections = 8;

    private static readonly float[] FreeSteps = [0.5f, 1f, 2f, 3f, 4f, 5f];

    private readonly FightThreats _threats;
    private readonly FightMover _mover;
    private readonly CircleCourse _course = new();
    private Vector2? _lastEvasion;
    private Vector2 _dodgeWay;
    private bool _mayDodge;
    private bool _pressedJump;
    private bool _pressedDash;

    /// <summary>How often the way round was turned so far, by rule.</summary>
    public CircleTurns CircleTurns => _course.Turns;

    // Waiting (to reload) with an enemy in sight: the bot keeps going round it.
    private PlayerInput Hold(Player player, ITarget? target, bool reload)
    {
        var input = PlayerInput.None with { Reload = reload };
        if (target is null)
        {
            return input;
        }

        PhotoStudio.Face(player, FightProps.AimAt(_world.Level, player.EyePosition, target));
        return Circle(player, target, input);
    }

    // Adds the step round the target to an input whose view is on the target already.
    private PlayerInput Circle(Player player, ITarget target, PlayerInput input)
    {
        var here = Flat(player.Position);
        var at = Flat(target.Body.Position);
        var preferred = CircleDistance(target);
        var side = _course.Next(
            _world.Ticks, here, at, preferred, end => IsFree(player, end), end => Openness(player, end), FrontOf(target));
        if (side == 0)
        {
            return input;
        }

        return input with { Move = ToMove(player, FightCircle.Direction(here, at, preferred, side)) };
    }

    // How far from the middle of the target the circle runs.
    private float CircleDistance(ITarget target)
    {
        var bodies = target.Body.Radius + BodySizes.Player.Radius + BodyRoom;
        var wanted = _isRanged
            ? RangedCircle
            : FightPolicy.AttackDistance(false, _reach) * MeleeCircleShare;
        return MathF.Max(bodies, target.Body.Radius + wanted);
    }

    // Where a target looks whose front is guarded: the crypt warden takes little from there.
    private static Vector2? FrontOf(ITarget target) => target is CryptWarden warden ? Flat(warden.Facing) : null;

    // The last word on an input: gets out of the way of what is coming, if what the input does would be hit.
    private PlayerInput Evade(Player player, PlayerInput input)
    {
        var jumped = _pressedJump;
        var dashed = _pressedDash;
        _pressedJump = false;
        _pressedDash = false;
        if (player.IsDodging)
        {
            // A dodge goes where the player walks: the walk keys stay on the way it was started for.
            return input with { Move = ToMove(player, _dodgeWay) };
        }

        var dangers = _threats.Read(player, _memory.Seen);
        if (dangers.Count == 0 || player.IsDead)
        {
            _lastEvasion = null;
            return input;
        }

        var view = ViewFor(player, input, dangers);
        var choice = FightEvasion.Choose(view);
        _lastEvasion = choice?.Direction;
        if (choice is not { } evasion)
        {
            return input;
        }

        var canDodge = CanDodge(player) && !dashed;

        // Nothing gets clear: where the policy wants a dodge, it still goes the way the retreat chose.
        if (!evasion.Safe && _mayDodge && canDodge)
        {
            _pressedDash = true;
            _dodgeWay = DodgeWay(view.Intent, evasion.Direction, Flat(player.View.FlatForward));
            return input with { Move = ToMove(player, _dodgeWay), Dash = true };
        }

        // A button held from the tick before does nothing: it has to be pressed anew.
        _pressedJump = evasion.Kind == EvadeKind.Jump && !jumped;
        _pressedDash = evasion.Kind == EvadeKind.Dodge && !dashed;
        _dodgeWay = evasion.Direction;
        return input with { Move = ToMove(player, evasion.Direction), Jump = _pressedJump, Dash = _pressedDash };
    }

    // A dodge without a walking direction would go forward, at the enemy: it goes the way the bot wanted, else the best
    // way found, else back.
    internal static Vector2 DodgeWay(Vector2 intent, Vector2 found, Vector2 forward) =>
        intent != Vector2.Zero ? intent : found != Vector2.Zero ? found : -forward;

    private EvasionView ViewFor(Player player, PlayerInput input, IReadOnlyList<Danger> dangers)
    {
        var view = player.View;
        var walk = (view.FlatRight * input.Move.X) + (view.FlatForward * input.Move.Y);
        var intent = walk.LengthSquared() > 0.01f ? Vector2.Normalize(Flat(walk)) : Vector2.Zero;
        var foes = _memory.Seen.Where(each => DistanceTo(player, each) < PushRange).Select(FoeOf).ToList();
        var feet = player.IsGrounded ? 0f : Math.Max(0.01f, player.Position.Y - FloorUnder(player));
        var free = new Dictionary<Vector2, float>(); // Each way is asked for walk, jump and dodge: worked out once.
        return new EvasionView(
            _mover, Flat(player.Position), intent, dangers,
            direction => free.TryGetValue(direction, out var known) ? known : free[direction] = FreeDistance(player, direction, foes),
            end => Openness(player, end), foes, _lastEvasion,
            player.IsGrounded && player.Stamina.CanPayFor(1), CanDodge(player),
            feet, player.IsGrounded ? 0f : player.Velocity.Y, Flat(player.Velocity));
    }

    private bool CanDodge(Player player) =>
        player.IsGrounded && !player.IsDodging && player.Stamina.CanPayFor(_balance.Player.DodgeStaminaSegments);

    private float FloorUnder(Player player)
    {
        var (x, z) = Play.Cell(player.Position);
        return _world.Level.CellCenter(x, z).Y;
    }

    // How far the way is free in a direction: as far as the last of the steps that can be walked straight and does not
    // lead into a body - nobody walks through an enemy.
    private float FreeDistance(Player player, Vector2 direction, IReadOnlyList<Foe> foes)
    {
        var free = 0f;
        foreach (var step in FreeSteps)
        {
            var here = Flat(player.Position);
            if (!IsFree(player, here + (direction * step)) || foes.Any(foe => RunsInto(here, direction, step, foe)))
            {
                break;
            }

            free = step;
        }

        return free;
    }

    internal static bool RunsInto(Vector2 here, Vector2 direction, float distance, Foe foe)
    {
        var towards = Vector2.Dot(foe.Position - here, direction);
        return towards > 0f
            && Vector2.Distance(here + (direction * MathF.Min(distance, towards)), foe.Position) < foe.Radius + BodySizes.Player.Radius;
    }

    // How many of the ways round a spot are open: 8 in the middle of a hall, fewer at a wall, fewest in a corner. Only
    // the cells a little and farther out are looked at - cheap enough to ask for every way the bot weighs.
    private float Openness(Player player, Vector2 spot)
    {
        var open = 0;
        for (var i = 0; i < OpenDirections; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / OpenDirections);
            var away = new Vector2(sin, cos);
            open += IsGround(player, spot + (away * (OpenProbe / 2f))) && IsGround(player, spot + (away * OpenProbe)) ? 1 : 0;
        }

        return open;
    }

    // Floor the player could stand on from where he is: a cell inside the level, no wall, no step up, no prop.
    private bool IsGround(Player player, Vector2 spot)
    {
        var level = _world.Level;
        var (x, z) = Level.ToGrid(spot.X, spot.Y);
        return level.IsInside(x, z) && !level[x, z].IsSolid && level.CellCenter(x, z).Y <= player.Position.Y + BodySizes.Player.StepHeight
            && !FightProps.Fill(level, spot, player.Position.Y);
    }

    // A flat world direction as the walk keys of a player who looks where he looks now.
    private static Vector2 ToMove(Player player, Vector2 direction)
    {
        var flat = new Vector3(direction.X, 0f, direction.Y);
        return new Vector2(Vector3.Dot(flat, player.View.FlatRight), Vector3.Dot(flat, player.View.FlatForward));
    }

    private static Vector2 Flat(Vector3 value) => new(value.X, value.Z);
}
