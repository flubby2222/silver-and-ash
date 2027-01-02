using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// A player who goes right up to Gorm and stays there, hitting with both hands in turn (issue #1877): it never steps aside
/// and never goes round him. Only after something knocked or pulled it away, or when he walked off, it walks up to him
/// again. With <c>evades</c> it jumps the hammer and dodges the chain where it stands (the dodge goes at Gorm, whose body
/// holds it); without, it takes every blow. Falling stones and the charge cannot be answered on the spot, so it takes them
/// - unless it <c>steps</c> out of a stone's circle, the one walk it allows itself. With <c>readsRaisedClub</c> the
/// reaction time to the hammer runs from the raised club (<see cref="HammerWatch"/>); without, from the rolling wave, as
/// the bot of mode "fight" reads it.
/// </summary>
internal sealed class FrontBot(
    GameWorld world, Balance balance, float reaction, bool evades, bool steps = false, bool readsRaisedClub = true)
{
    /// <summary>It walks up until this close (m, to the edge of Gorm's body).</summary>
    public const float StandEdge = 1.1f;

    /// <summary>The share of the melee range within which it swings (as <see cref="FightPolicy.MeleeShare"/>).</summary>
    private const float ReachShare = FightPolicy.MeleeShare;

    private const int RepathEvery = 15;

    // Kept between a stone's circle and the player's body when it steps out (m).
    private const float StoneRoom = 0.15f;

    private readonly FightThreats _threats = new(world, balance, reaction);
    private readonly HammerWatch _hammer = new(world, balance.Gorm, reaction);
    private readonly FightMover _mover = FightMover.From(balance.Player);
    private readonly ComboHands _hands = new();
    private bool _closing = true;
    private bool _jumped;
    private bool _dashed;
    private Vector3 _last;
    private int _still;
    private int _sidestep;
    private bool _sidestepRight;
    private int _sinceRepath = RepathEvery;
    private IReadOnlyList<Vector3> _way = [];

    /// <summary>The input of the next tick.</summary>
    public PlayerInput Next()
    {
        var player = world.Player;
        var jumped = _jumped;
        var dashed = _dashed;
        _jumped = false;
        _dashed = false;
        if (player.IsDead || world.Gorm is not { IsDead: false } gorm)
        {
            return PlayerInput.None;
        }

        var edge = Play.Distance(player.Position, gorm.Position) - BodySizes.Gorm.Radius;
        var reach = balance.Melee(player.Melee).Range * ReachShare;
        var seen = LineOfSight.IsClear(world.Level, player.EyePosition, gorm.Body.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f))
            || LineOfSight.IsClear(world.Level, player.EyePosition, gorm.Body.Position + new Vector3(0f, gorm.Body.Height * 0.9f, 0f));
        _closing = !seen || (_closing ? edge > StandEdge : edge > reach);

        var aim = FightProps.AimAt(world.Level, player.EyePosition, gorm);
        var outOfStones = steps ? OutOfStones(player, gorm, reach) : null;
        var walkTo = outOfStones ?? (_closing ? NextPoint(player, gorm.Position, seen) : (Vector3?)null);
        PhotoStudio.Face(player, seen ? aim : walkTo!.Value with { Y = player.EyePosition.Y });
        var input = PlayerInput.None;
        if (walkTo is { } point)
        {
            input = input with { Move = Walk(player, point) };
        }

        if (!gorm.Deflects)
        {
            input = _hands.Press(player, seen && edge <= reach, seen, input);
        }

        return evades ? Evade(player, gorm, input, jumped, dashed) : input;
    }

    // Jumps or dodges where it stands, when the hit is close.
    private PlayerInput Evade(Player player, Gorm gorm, PlayerInput input, bool jumped, bool dashed)
    {
        var dangers = _threats.Read(player, [gorm]).ToList();
        if (readsRaisedClub && _hammer.Read(player) is { } hammer)
        {
            dangers.Add(hammer);
        }

        if (player.IsDodging)
        {
            return input with { Move = TowardsGorm(player, gorm) };
        }

        var here = new Vector2(player.Position.X, player.Position.Z);
        var feet = player.IsGrounded ? 0f : Math.Max(0.01f, player.Position.Y - world.Level.CellAt(player.Position).FloorHeight);
        var choice = InPlace(
            dangers, _mover, here, feet, player.IsGrounded ? 0f : player.Velocity.Y,
            player.IsGrounded && player.Stamina.CanPayFor(1),
            player.IsGrounded && player.Stamina.CanPayFor(balance.Player.DodgeStaminaSegments));
        if (choice == EvadeKind.Jump && !jumped)
        {
            _jumped = true;
            return input with { Jump = true };
        }

        if (choice == EvadeKind.Dodge && !dashed)
        {
            _dashed = true;
            return input with { Move = TowardsGorm(player, gorm), Dash = true };
        }

        return input;
    }

    // Where to walk while a stone is about to fall on it: the nearest free spot outside every circle, if it can one from
    // which it still reaches him. Null without a stone over its head.
    private Vector3? OutOfStones(Player player, Gorm gorm, float reach)
    {
        var clear = gorm.StoneReach + BodySizes.Player.Radius + StoneRoom;
        var stones = gorm.Stones.Select(each => each.At).ToList();
        bool Free(Vector3 spot) => stones.All(stone => Play.Distance(spot, stone) > clear);
        if (Free(player.Position))
        {
            return null;
        }

        return (from distance in new[] { 0.5f, 1f, 1.5f, 2f, 3f }
                from turn in Enumerable.Range(0, 16)
                let angle = turn * MathF.Tau / 16f
                let spot = player.Position + (new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * distance)
                let edge = Play.Distance(spot, gorm.Position) - BodySizes.Gorm.Radius
                where edge >= BodySizes.Player.Radius && Free(spot) && FightBot.IsFreeWay(world.Level, player.Position, spot)
                orderby edge > reach, distance
                select (Vector3?)spot).FirstOrDefault();
    }

    private static Vector2 TowardsGorm(Player player, Gorm gorm) => ToMove(player, Flat(gorm.Position - player.Position));

    /// <summary>
    /// What a player who may not leave its spot does now: nothing (null), a jump or a dodge. A danger counts once it is
    /// <see cref="FightEvasion.LeadTime"/> away and one of the two gets clear of it; what neither can (a falling stone, a
    /// charge) it takes.
    /// </summary>
    internal static EvadeKind? InPlace(
        IReadOnlyList<Danger> dangers, FightMover mover, Vector2 here, float feet, float rising, bool canJump, bool canDodge)
    {
        var stand = new FightMotion(mover, here, Vector2.Zero, 0f, EvadeKind.Walk, feet, rising, 0f);
        var jump = stand with { Kind = EvadeKind.Jump };
        var dodge = stand with { Kind = EvadeKind.Dodge };
        var urgent = dangers
            .Where(each => each.HitAt(stand) <= FightEvasion.LeadTime && (each.HitAt(jump) is null || each.HitAt(dodge) is null))
            .ToList();
        if (urgent.Count == 0)
        {
            return null;
        }

        if (canJump && urgent.All(each => each.HitAt(jump) is null))
        {
            return EvadeKind.Jump;
        }

        return canDodge && urgent.Any(each => each.HitAt(dodge) is null) ? EvadeKind.Dodge : null;
    }

    // Forward along the way, with a sidestep when it stands in one place while walking (a column in the way).
    private Vector2 Walk(Player player, Vector3 point)
    {
        _still = Play.Distance(player.Position, _last) < 0.02f ? _still + 1 : 0;
        _last = player.Position;
        if (_still >= 12)
        {
            _still = 0;
            _sidestep = 30;
            _sidestepRight = !_sidestepRight;
        }

        var ahead = ToMove(player, Flat(point - player.Position));
        if (_sidestep == 0)
        {
            return ahead;
        }

        _sidestep--;
        return ahead + new Vector2(_sidestepRight ? 1f : -1f, 0f);
    }

    private Vector3 NextPoint(Player player, Vector3 goal, bool seen)
    {
        var level = world.Level;
        if (seen)
        {
            return goal;
        }

        if (_sinceRepath >= RepathEvery || _way.Count == 0)
        {
            _sinceRepath = 0;
            var from = Play.Cell(player.Position);
            _way = Pathfinder.FindPath(level, from, Play.Cell(goal)) is { } path
                ? [.. Pathfinder.Smooth(level, path, BodySizes.Player.Radius).SkipLast(1), goal]
                : [goal];
        }

        _sinceRepath++;
        while (_way.Count > 1 && Play.Distance(player.Position, _way[0]) < 0.4f)
        {
            _way = [.. _way.Skip(1)];
        }

        return _way[0];
    }

    // A flat world direction as the walk keys of a player who looks where he looks now.
    private static Vector2 ToMove(Player player, Vector2 direction)
    {
        if (direction.LengthSquared() < 1e-6f)
        {
            return Vector2.Zero;
        }

        var flat = Vector3.Normalize(new Vector3(direction.X, 0f, direction.Y));
        return new Vector2(Vector3.Dot(flat, player.View.FlatRight), Vector3.Dot(flat, player.View.FlatForward));
    }

    private static Vector2 Flat(Vector3 value) => new(value.X, value.Z);
}

/// <summary>
/// Gorm's hammer as a player reads it (issue #1877): the raised club announces it. The reaction time runs from there, not
/// from the moment the wave rolls (<see cref="FightThreats"/> only knows the wave), which on the spot in front of him
/// would be too late for any jump.
/// </summary>
internal sealed class HammerWatch(GameWorld world, GormBalance values, float reactionSeconds)
{
    // A little above the wave: the feet have to be over it, not at its height.
    private const float Room = 0.1f;

    private readonly FightReaction _reaction = new(reactionSeconds);

    /// <summary>The blow of the wave on <paramref name="player"/>, once noticed and while it has not passed; else null.</summary>
    public BlowDanger? Read(Player player)
    {
        if (world.Gorm is not { IsDead: false } gorm)
        {
            return null;
        }

        var winding = gorm.State == GormState.WindingUp && gorm.Attack == GormAttack.Hammer;
        var rolling = gorm.State == GormState.Slamming && gorm.Shockwave is not null;
        if ((!winding && !rolling) || !_reaction.Notices(gorm, ThreatKind.Wave, world.Ticks))
        {
            return null;
        }

        var origin = rolling ? gorm.Shockwave!.Value.Origin : gorm.Position;
        var travelled = rolling ? gorm.Shockwave!.Value.Radius : 0f;
        var distance = Play.Distance(player.Position, origin);
        if (rolling && distance <= travelled)
        {
            return null;
        }

        var wait = winding ? (1f - gorm.StateProgress) * gorm.StateSeconds : 0f;
        var zone = new StrikeZone(new Vector2(origin.X, origin.Z), values.ShockwaveRadius, Vector2.UnitY, -1f);
        return new BlowDanger(zone, wait + ((distance - travelled) / values.ShockwaveSpeed), values.ShockwaveHeight + Room);
    }
}
