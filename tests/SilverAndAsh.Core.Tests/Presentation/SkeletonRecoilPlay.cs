using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A crossbow skeleton in a real world, played tick by tick and its picture fed as <c>RunEvents</c> feeds it (issue #1686): the
/// events (from <see cref="HeldBlows"/>), hit-stop, the movements and hit reactions of <see cref="CrossbowSkeletonMotions"/>.
/// </summary>
internal sealed class SkeletonRecoilPlay
{
    private const string Hall = """
        .........
        .........
        .........
        ....P....
        .........
        .........
        .........
        .........
        .........
        .........
        .........
        .........
        """;

    // Behind the skeleton and beside it only wall: a player before it leaves it no way out.
    private const string DeadEnd = """
        #########
        #########
        #########
        ....P....
        ####.####
        ####.####
        ####.####
        ####.####
        ####.####
        """;

    private const float Frame = 1f / 60f;

    // The parts that hang and swing on by themselves (the jaw, the apron, its rags, the quiver, the shoulder piece) are not
    // measured: they are still swinging when the reaction is long over.
    private static readonly int[] Solid = [.. Enumerable.Range(0, CrossbowSkeletonLook.Parts.Count)
        .Where(part => CrossbowSkeletonLook.Parts[part].Name is not ("kiefer" or "schurz" or "lappen_r" or "lappen_l" or "koecher" or "schulterstueck"))];

    private readonly Told _told;
    private readonly HitStop _hold;
    private readonly HeldBlows _blows;

    /// <summary>What of a hit reaches the picture.</summary>
    public enum Told
    {
        /// <summary>Nothing: how it moves if it were never hit.</summary>
        Nothing,

        /// <summary>The hit's own event alone: the flash and the little jerk, as before the reaction.</summary>
        Hit,

        /// <summary>Who dealt it alone: the reaction without the jerk.</summary>
        Dealer,

        /// <summary>Both, as the game does.</summary>
        All,
    }

    /// <param name="told">What of a hit the picture hears.</param>
    /// <param name="pause">Seconds it stands before it spans again; long: it only stands.</param>
    /// <param name="away">How many cells behind the player's it stands.</param>
    /// <param name="deadEnd">It stands at the end of a passage one cell wide.</param>
    public SkeletonRecoilPlay(Told told = Told.All, float? pause = null, int away = 5, bool deadEnd = false)
    {
        var values = Balance.Default.CrossbowSkeleton;
        values = values with { MaxHealth = 100_000, PauseTime = pause ?? values.PauseTime };
        var balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 100_000 }, CrossbowSkeleton = values };
        var level = LevelParser.Parse(deadEnd ? DeadEnd : Hall).WithEnemies([], [], null, null, [(4, 3 + away)]);
        World = new GameWorld(level, 7, balance);
        _told = told;
        _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
        _blows = new HeldBlows(World.Player.Id);
        Motions = new CrossbowSkeletonMotions(balance.CrossbowSkeleton, CrossbowSkeletonFilm.Fall);
    }

    public GameWorld World { get; }

    public CrossbowSkeletonMotions Motions { get; }

    public CrossbowSkeleton Skeleton => World.CrossbowSkeletons[0];

    /// <summary>The parts as drawn in every frame so far.</summary>
    public List<BonePlacement[]> Frames { get; } = [];

    // Turns the world's directions into the figure's in every frame: it turns round to flee.
    private readonly List<Quaternion> _intoFigure = [];

    /// <summary>The parts as drawn now.</summary>
    public BonePlacement[] Shown => Frames[^1];

    private float SecondsToImpact =>
        HitStop.SecondsToImpact(World.Player.Melee, World.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);

    /// <summary>One tick of the world and the frame after it.</summary>
    public void Tick() => Tick(PlayerInput.None);

    /// <summary>
    /// The player shoots at its chest in this tick: the hit comes out of the world's own rules and reaches the picture
    /// through <see cref="HeldBlows"/>, as in the game. <see cref="Struck"/> hands a hit to the picture past it.
    /// </summary>
    public void Shoot()
    {
        var body = Skeleton.Body;
        PhotoStudio.Face(World.Player, body.Position + new Vector3(0f, body.Height * 0.6f, 0f));
        Tick(PlayerInput.None with { Shoot = true });
    }

    private void Tick(PlayerInput input)
    {
        World.Tick(input);
        _blows.Read(World, SecondsToImpact);
        foreach (var gameEvent in _blows.Shown)
        {
            Tell(gameEvent, World.Player.Position);
        }

        Draw();
    }

    public void Wait(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Tick();
        }
    }

    /// <summary>Ticks until the skeleton is <paramref name="ticks"/> ticks into <paramref name="state"/>.</summary>
    public void Until(CrossbowSkeletonState state, int ticks = 1)
    {
        for (var tick = 0; tick < 2000 && !(Skeleton.State == state && Skeleton.StateTicks >= ticks); tick++)
        {
            Tick();
        }

        if (Skeleton.State != state)
        {
            throw new InvalidOperationException($"The skeleton never got to {state}.");
        }
    }

    /// <summary>The player steps to so many metres before it.</summary>
    public void PlayerAt(float metres)
    {
        var way = Vector3.Normalize((World.Player.Position - Skeleton.Position) with { Y = 0f });
        World.Player.PlaceAt(Skeleton.Position + (metres * way));
    }

    /// <summary>
    /// A blow as a second player would deal it from <paramref name="degrees"/> off the skeleton's facing (0 in front): the
    /// events of a tick - the hit and what dealt it - and the frame after them.
    /// </summary>
    public void Struck(float degrees, Weapon weapon = Weapon.Pistol, float charge = 0f, int damage = 1)
    {
        World.Tick(PlayerInput.None);
        var events = new List<GameEvent>();
        Skeleton.TakeDamage(damage, events, kind: DamageKinds.Of(weapon));
        var way = Vector3.Transform(Skeleton.Facing, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f));
        foreach (var gameEvent in events.Append(new TargetHitBy(Skeleton.Id, World.Player.Id, weapon) { Charge = charge }))
        {
            Tell(gameEvent, Skeleton.Position + (2f * way));
        }

        Draw();
    }

    /// <summary>The longest way any corner of any part goes from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static float Farthest(BonePlacement[] from, BonePlacement[] to) => Solid.Where(part => from[part].IsThere && to[part].IsThere)
        .Max(part => CrossbowSkeletonFilm.Corners[part].Max(corner => Vector3.Distance(from[part].Of(corner), to[part].Of(corner))));

    /// <summary>
    /// What the reaction alone adds jumps by so much at most: the longest way a corner of this play goes away from the same
    /// corner of <paramref name="other"/> or back within the tick <paramref name="tick"/>, seen from the figure.
    /// </summary>
    public float StepAway(SkeletonRecoilPlay other, int tick) => Solid
        .Where(part => Frames[tick][part].IsThere && Frames[tick - 1][part].IsThere)
        .Max(part => CrossbowSkeletonFilm.Corners[part].Max(corner => Vector3.Distance(Off(other, tick, part, corner), Off(other, tick - 1, part, corner))));

    private Vector3 Off(SkeletonRecoilPlay other, int tick, int part, Vector3 corner) =>
        Vector3.Transform(Frames[tick][part].Of(corner) - other.Frames[tick][part].Of(corner), _intoFigure[tick]);

    // As RunEvents hands the events on.
    private void Tell(GameEvent gameEvent, Vector3 attacker)
    {
        if (gameEvent is TargetHitBy by)
        {
            if (_told is Told.Dealer or Told.All)
            {
                Motions.OnHit(by, attacker, HitRecoils.LeadSeconds(by.Weapon, _blows.Waits(by), SecondsToImpact), _blows.CameBeforeWarning(by));
            }
        }
        else if (gameEvent is not CrossbowSkeletonHit || _told is Told.Hit or Told.All)
        {
            Motions.OnEvent(gameEvent);
        }
    }

    // As RunEvents and the view draw it.
    private void Draw()
    {
        Motions.Tick(World.CrossbowSkeletons);
        _hold.Step(Frame);
        Motions.Update(_hold, Frame);
        Frames.Add([.. Motions.BonesOf(Skeleton)]);
        _intoFigure.Add(Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.Atan2(Skeleton.Facing.X, Skeleton.Facing.Z)));
    }
}
