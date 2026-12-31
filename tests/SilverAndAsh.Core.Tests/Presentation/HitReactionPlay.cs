using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A ghoul in a real world, played tick by tick and drawn once per tick the way the game's view draws it (issue #1022): events (the views
/// get them from <see cref="HeldBlows"/>), hit-stop, crawl, pose, hit reaction, figure. The frames are given in the space of the ghoul as it faces in the world, so a turn of the reaction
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

    // Wide enough for the stronger ghoul to leap and run out.
    private static readonly string WideHall = string.Join('\n', Enumerable.Range(0, 17).Select(z => string.Concat(Enumerable.Range(0, 17).Select(
        x => x is 0 or 16 || z is 0 or 16 ? '#' : (x, z) == (8, 8) ? 'P' : (x, z) == (8, 12) ? 'G' : '.'))));

    private readonly HitStop _hold;
    private readonly HeldBlows _blows;
    private readonly GhoulStrikes _strikes = new();
    private readonly HitRecoils _recoils;
    private readonly GhoulStaggers _staggers = new();
    private readonly GhoulLeapSteps _leapSteps = new();

    /// <summary>Whether a hand or foot is held where it stands in its leap (issue #1581).</summary>
    public bool LeapHolds { get; private set; }

    private readonly EnemyTremble _tremble = new(Balance.Default.Tremble);
    private HitReaction _reaction;
    private (float Phase, float Crawl) _gait;

    /// <param name="unaware">The ghoul sees nobody: it lurks, facing away from the player, until it is hit.</param>
    /// <param name="staggerSeconds">Another length of the stagger than the shipped one.</param>
    /// <param name="leaps">A stronger ghoul in a wide hall, which leaps as soon as it may.</param>
    public HitReactionPlay(bool strong = false, HitRecoilProfile? profile = null, bool unaware = false, float? staggerSeconds = null, bool leaps = false)
    {
        var variant = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f };
        var balance = Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 100_000 },
            Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000, SightRange = unaware ? 0f : Balance.Default.Ghoul.SightRange },
            Variants = Balance.Default.Variants with { Ghoul = variant },
            GhoulLeap = leaps ? Balance.Default.GhoulLeap with { Chance = 1f } : Balance.Default.GhoulLeap,
            Stagger = Balance.Default.Stagger with
            {
                Light = Balance.Default.Stagger.Light with { Seconds = staggerSeconds ?? Balance.Default.Stagger.Light.Seconds },
                Heavy = Balance.Default.Stagger.Heavy with { Seconds = staggerSeconds ?? Balance.Default.Stagger.Heavy.Seconds },
            },
        };
        World = new GameWorld(LevelParser.Parse(leaps ? WideHall : Hall), 7, balance);
        Body = DyingGhoul.Of(strong);
        _recoils = new HitRecoils(profile ?? HitRecoilProfile.Ghoul);
        _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
        _blows = new HeldBlows(World.Player.Id);
        Frame();
    }

    public GameWorld World { get; }

    public Ghoul Ghoul => World.Ghouls[0];

    public DyingGhoul Body { get; }

    /// <summary>What the hit reaction adds in this frame.</summary>
    public RecoilFrame Recoil { get; private set; }

    /// <summary>What its stagger adds in this frame (issue #1089).</summary>
    public GhoulStaggerFrame Stagger { get; private set; }

    /// <summary>The parts as drawn, in the ghoul's own space (without size, turned as shown against its facing).</summary>
    public Matrix4x4[] Shown { get; private set; } = null!;

    /// <summary>The parts as they would be drawn in this frame without any reaction of the body.</summary>
    public Matrix4x4[] Unhit { get; private set; } = null!;

    /// <summary>The old jerk of a hit that the figure still has in this frame.</summary>
    public float Flinch => _reaction.EasedFlinch;

    public float Flash => _reaction.Flash;

    /// <summary>How far the whole figure is moved by its tremble (issue #1529); zero for the ordinary ghoul.</summary>
    public Vector3 Shake { get; private set; }

    /// <summary>The seconds of this frame that count for the ghoul: 0 while the hit-stop holds it.</summary>
    public float Seconds { get; private set; }

    /// <summary>The ticks from the swing of the equipped weapon to its impact.</summary>
    public int TicksToImpact => HeldBlows.TicksToImpact(SecondsToImpact);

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
    public void Struck(float fromFacing, Weapon weapon = Weapon.Pistol, float leadSeconds = 0f, PlayerInput? input = null)
    {
        World.Tick(input ?? PlayerInput.None);
        var events = new List<GameEvent>();
        Ghoul.TakeDamage(1, events, kind: DamageKinds.Of(weapon));
        var yaw = WorldYaw + fromFacing;
        var attacker = Ghoul.Position + (2f * new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)));
        foreach (var gameEvent in events)
        {
            _hold.OnEvent(gameEvent, SecondsToImpact);
            Show(gameEvent);
        }

        _recoils.Hit(Ghoul.Id, weapon, attacker, leadSeconds);
        _staggers.Hit(Ghoul.Id, weapon);
        _tremble.OnEvent(new TargetHitBy(Ghoul.Id, World.Player.Id, weapon), leadSeconds);
        Draw();
    }

    /// <summary>
    /// The player steps 1.6 m away from the ghoul, <paramref name="degrees"/> off the way it faces, and charges a blow in full; the last
    /// tick run is the one of the swing. <paramref name="shotTicksBefore"/> ticks before it a pistol bullet hits from the front.
    /// </summary>
    public void ChargedBlow(float degrees, int? shotTicksBefore = null)
    {
        var way = Vector3.Transform(Ghoul.Facing, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f));
        World.Player.PlaceAt((Ghoul.Position with { Y = World.Player.Position.Y }) + (way * 1.6f));
        var full = SimulationClock.SecondsToTicks(World.Balance.Melee(World.Player.Melee).ChargeTime) + 1;
        for (var tick = 0; tick < full; tick++)
        {
            if (full - tick == shotTicksBefore)
            {
                Struck(0f, input: PlayerInput.None with { Melee = true });
            }

            Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));
            Tick(PlayerInput.None with { Melee = true });
        }

        Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));
        Tick();
    }

    /// <summary>The player holds a full charge while the ghoul comes on, and swings as soon as <paramref name="ready"/> says so.</summary>
    public void ChargedBlowWhen(Func<Ghoul, bool> ready)
    {
        var full = SimulationClock.SecondsToTicks(World.Balance.Melee(World.Player.Melee).ChargeTime) + 1;
        for (var tick = 0; tick < 900; tick++)
        {
            Face(World.Player, Ghoul.Position + new Vector3(0f, 0.4f, 0f));
            if (tick >= full && ready(Ghoul))
            {
                Tick();
                return;
            }

            Tick(PlayerInput.None with { Melee = true });
        }

        throw new InvalidOperationException("The moment never came.");
    }

    public void ApplyStun() => World.ApplyStatus(Ghoul, StatusKind.Stun, World.Player);

    /// <summary>The longest way any corner of the model goes from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public float Farthest(Matrix4x4[] from, Matrix4x4[] to) => Enumerable.Range(0, from.Length)
        .Max(part => Body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, from[part]), Vector3.Transform(corner, to[part]))));

    public float Lowest(Matrix4x4[] frames) => Enumerable.Range(0, frames.Length).Min(part => Body.CornersAt(part, frames[part]).Min(corner => corner.Y));

    private float WorldYaw => MathF.Atan2(Ghoul.Facing.X, Ghoul.Facing.Z);

    private float SecondsToImpact =>
        HitStop.SecondsToImpact(World.Player.Melee, World.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);

    // As RunEvents reads a tick: the views get what HeldBlows shows, the hit-stop the events of the tick itself.
    private void Frame()
    {
        _blows.Read(World, SecondsToImpact);
        foreach (var enemyId in _blows.Doomed)
        {
            _hold.Stand(enemyId, SecondsToImpact);
        }

        foreach (var gameEvent in _blows.Shown)
        {
            Show(gameEvent);
        }

        foreach (var gameEvent in World.Events)
        {
            _hold.OnEvent(gameEvent, SecondsToImpact);
        }

        Draw();
    }

    private void Show(GameEvent gameEvent)
    {
        if (gameEvent is GhoulHit { Kind: DamageKind.Strike } hit)
        {
            _reaction = HitReaction.Struck(hit.Critical);
        }

        if (gameEvent is TargetHitBy by && by.TargetId == Ghoul.Id)
        {
            var lead = HitRecoils.LeadSeconds(by.Weapon, _blows.Waits(by), SecondsToImpact);
            _recoils.Hit(by.TargetId, by.Weapon, World.Player.Position, lead, _blows.CameBeforeWarning(by));
            _staggers.Hit(by.TargetId, by.Weapon);
            _tremble.OnEvent(by, lead);
        }
    }

    // As ModelGhoulView draws it.
    private void Draw()
    {
        _hold.Step(SimulationClock.SecondsPerTick);
        var seconds = _hold.SecondsFor(Ghoul.Id);
        Seconds = seconds;
        _reaction = _reaction.After(seconds, _hold.FlashSecondsFor(Ghoul.Id));
        _gait = GhoulGait.Advance(_gait.Phase, _gait.Crawl, GhoulGait.SpeedOf(Ghoul.Velocity), GhoulGait.SecondsOf(Ghoul, seconds));
        var posture = _strikes.Show(Ghoul, new GhoulMotion(Ghoul.WindUpProgress, 0f, _gait.Phase, _gait.Crawl), seconds);
        Stagger = _staggers.Show(Ghoul, WorldYaw, seconds, _hold.FrameSeconds);
        if (Stagger.Took)
        {
            _recoils.Dismiss(Ghoul.Id);
        }

        Recoil = _recoils.Show(
            Ghoul.Id, Ghoul.Position, WorldYaw, seconds, GhoulRecoilPose.Reacts(Ghoul), GhoulRecoilPose.MayTurn(Ghoul), Ghoul.IsDead,
            GhoulRecoilPose.WarningOf(Ghoul));
        if (Recoil.Took || Stagger.Took)
        {
            _reaction = _reaction with { Flinch = 0f };
        }

        _tremble.Step(SimulationClock.SecondsPerTick);
        Shake = _tremble.Show(Ghoul, Recoil.Yaw, Recoil.Took || Stagger.Took);
        _reaction = _tremble.Still(Ghoul, _reaction);

        var turns = new Matrix4x4[GhoulPose.Parts.Count];
        posture.Turns(turns);
        Unhit = Pose(turns, posture.Figure(_reaction.EasedFlinch, 0f));
        var turned = Matrix4x4.CreateRotationY(Recoil.Yaw - WorldYaw);
        GhoulRecoilBody? body = null;
        if (Recoil.Active || Stagger.Active)
        {
            var own = GhoulRecoilPose.Pose(posture, Recoil, Body.Pivots, turns, Stagger);
            _leapSteps.Forget(Ghoul.Id);
            LeapHolds = false;
            body = new GhoulRecoilBody([.. turns], own * turned);
            Shown = Pose(turns, own * turned);
        }
        else
        {
            var place = Matrix4x4.CreateScale(Ghoul.SizeScale) * Matrix4x4.CreateRotationY(Recoil.Yaw) * Matrix4x4.CreateTranslation(Ghoul.ShownPosition);
            LeapHolds = _leapSteps.Hold(Ghoul, posture, place, Body.Pivots, turns, seconds);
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
