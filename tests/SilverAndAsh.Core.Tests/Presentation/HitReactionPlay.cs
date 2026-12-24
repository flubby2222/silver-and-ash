using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A ghoul in a real world, played tick by tick and drawn once per tick the way the game's view draws it (issue #1022): events, hit-stop,
/// crawl, pose, hit reaction, figure. The frames are given in the space of the ghoul as it faces in the world, so a turn of the reaction
/// shows, and walking does not.
/// </summary>
internal sealed class HitReactionPlay
{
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

    private readonly HitStop _hold;
    private readonly GhoulStrikes _strikes = new();
    private readonly HitRecoils _recoils;
    private readonly EnemyTremble _tremble = new(Balance.Default.Tremble);
    private HitReaction _reaction;
    private (float Phase, float Crawl) _gait;

    public HitReactionPlay(bool strong = false, HitRecoilProfile? profile = null)
    {
        var variant = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f };
        var balance = Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 100_000 },
            Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 },
            Variants = Balance.Default.Variants with { Ghoul = variant },
        };
        World = new GameWorld(LevelParser.Parse(Hall), 7, balance);
        Body = DyingGhoul.Of(strong);
        _recoils = new HitRecoils(profile ?? HitRecoilProfile.Ghoul);
        _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
        Frame();
    }

    public GameWorld World { get; }

    public Ghoul Ghoul => World.Ghouls[0];

    public DyingGhoul Body { get; }

    /// <summary>What the hit reaction adds in this frame.</summary>
    public RecoilFrame Recoil { get; private set; }

    /// <summary>The parts as drawn, in the ghoul's own space (without size, turned as shown against its facing).</summary>
    public Matrix4x4[] Shown { get; private set; } = null!;

    /// <summary>The parts as they would be drawn in this frame without any reaction of the body.</summary>
    public Matrix4x4[] Unhit { get; private set; } = null!;

    /// <summary>The old jerk of a hit that the figure still has in this frame.</summary>
    public float Flinch => _reaction.EasedFlinch;

    public float Flash => _reaction.Flash;

    /// <summary>How far the whole figure is moved by its tremble (issue #1529); zero for the ordinary ghoul.</summary>
    public Vector3 Shake { get; private set; }

    /// <summary>What the view hands to the flames and the frost on its body.</summary>
    public GhoulMotion Gait { get; private set; }

    /// <summary>One tick of the world and the frame after it.</summary>
    public void Tick(PlayerInput? input = null)
    {
        World.Tick(input ?? PlayerInput.None);
        Frame();
    }

    /// <summary>Ticks until the ghoul is in <paramref name="state"/>.</summary>
    public void Until(GhoulState state)
    {
        for (var tick = 0; tick < 900 && Ghoul.State != state; tick++)
        {
            Tick();
        }

        if (Ghoul.State != state)
        {
            throw new InvalidOperationException($"The ghoul never got to {state}.");
        }
    }

    /// <summary>Faces the ghoul and fires or strikes for one tick.</summary>
    public void Attack(bool melee = false)
    {
        Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));
        Tick(melee ? PlayerInput.None with { Melee = true } : PlayerInput.None with { Shoot = true });
    }

    /// <summary>
    /// A blow as a second player would deal it from <paramref name="fromFacing"/> radians off the ghoul's facing (0 in front, pi behind):
    /// the events of a tick - the hit and what dealt it - and the frame after them.
    /// </summary>
    public void Struck(float fromFacing, Weapon weapon = Weapon.Pistol, float leadSeconds = 0f)
    {
        World.Tick(PlayerInput.None);
        var events = new List<GameEvent>();
        Ghoul.TakeDamage(1, events, kind: DamageKinds.Of(weapon));
        var yaw = WorldYaw + fromFacing;
        var attacker = Ghoul.Position + (2f * new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)));
        foreach (var gameEvent in events)
        {
            Read(gameEvent);
        }

        _recoils.Hit(Ghoul.Id, weapon, attacker, leadSeconds);
        _tremble.OnEvent(new TargetHitBy(Ghoul.Id, World.Player.Id, weapon), leadSeconds);
        Draw();
    }

    public void ApplyStun() => World.ApplyStatus(Ghoul, StatusKind.Stun, World.Player);

    /// <summary>The longest way any corner of the model goes from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public float Farthest(Matrix4x4[] from, Matrix4x4[] to) => Enumerable.Range(0, from.Length)
        .Max(part => Body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, from[part]), Vector3.Transform(corner, to[part]))));

    public float Lowest(Matrix4x4[] frames) => Enumerable.Range(0, frames.Length).Min(part => Body.CornersAt(part, frames[part]).Min(corner => corner.Y));

    private float WorldYaw => MathF.Atan2(Ghoul.Facing.X, Ghoul.Facing.Z);

    private void Frame()
    {
        foreach (var gameEvent in World.Events)
        {
            Read(gameEvent);
        }

        Draw();
    }

    // As RunEvents reads them.
    private void Read(GameEvent gameEvent)
    {
        var player = World.Player;
        var cooldown = player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick;
        _hold.OnEvent(gameEvent, HitStop.SecondsToImpact(player.Melee, cooldown));
        if (gameEvent is GhoulHit { Kind: DamageKind.Strike } hit)
        {
            _reaction = HitReaction.Struck(hit.Critical);
        }

        if (gameEvent is TargetHitBy by && by.TargetId == Ghoul.Id)
        {
            var lead = HitStopSettings.IsMelee(by.Weapon) ? HitStop.SecondsToImpact(player.Melee, cooldown) : 0f;
            _recoils.Hit(by.TargetId, by.Weapon, player.Position, lead);
            _tremble.OnEvent(by, lead);
        }
    }

    // As ModelGhoulView draws it.
    private void Draw()
    {
        _hold.Step(SimulationClock.SecondsPerTick);
        var seconds = _hold.SecondsFor(Ghoul.Id);
        _reaction = _reaction.After(seconds);
        _gait = GhoulGait.Advance(_gait.Phase, _gait.Crawl, GhoulGait.SpeedOf(Ghoul.Velocity), seconds);
        var posture = _strikes.Show(Ghoul, new GhoulMotion(Ghoul.WindUpProgress, 0f, _gait.Phase, _gait.Crawl), seconds);
        Recoil = _recoils.Show(
            Ghoul.Id, Ghoul.Position, WorldYaw, seconds, GhoulRecoilPose.Reacts(Ghoul), !Stun.Holds(Ghoul.Status), Ghoul.IsDead);
        if (Recoil.Took)
        {
            _reaction = _reaction with { Flinch = 0f };
        }

        _tremble.Step(SimulationClock.SecondsPerTick);
        Shake = _tremble.Show(Ghoul, Recoil.Yaw);
        if (_tremble.Trembles(Ghoul))
        {
            _reaction = _reaction with { Flinch = 0f };
        }

        var turns = new Matrix4x4[GhoulPose.Parts.Count];
        posture.Turns(turns);
        Unhit = Pose(turns, posture.Figure(_reaction.EasedFlinch, 0f));
        var turned = Matrix4x4.CreateRotationY(Recoil.Yaw - WorldYaw);
        GhoulRecoilBody? body = null;
        if (Recoil.Active)
        {
            var own = GhoulRecoilPose.Pose(posture, Recoil, Body.Pivots, turns);
            body = new GhoulRecoilBody([.. turns], own * turned);
            Shown = Pose(turns, own * turned);
        }
        else
        {
            Shown = Pose(turns, posture.Figure(_reaction.EasedFlinch, 0f) * turned);
        }

        Gait = new GhoulMotion(0f, 0f, _gait.Phase, _gait.Crawl) { Shown = _strikes.ShownOf(Ghoul.Id), Recoil = body };
    }

    private Matrix4x4[] Pose(Matrix4x4[] turns, Matrix4x4 figure)
    {
        var frames = new Matrix4x4[GhoulPose.Parts.Count];
        new Rig(GhoulPose.Parts, Body.Pivots).Pose(turns, figure, frames);
        return frames;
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
