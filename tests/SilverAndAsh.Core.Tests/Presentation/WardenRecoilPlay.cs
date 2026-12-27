using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A crypt warden in a real world, played tick by tick and drawn once per tick as the game draws it (issue #1686): events
/// (the reactions get them from <see cref="HeldBlows"/>), hit-stop, the pose of its blow, the hit reaction. The frames are
/// given in the warden's own space, so walking and turning do not show in them.
/// </summary>
internal sealed class WardenRecoilPlay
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
        """;

    private static readonly byte[] Model = File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenLook.FileName));

    private readonly HitStop _hold;
    private readonly HeldBlows _blows;

    /// <param name="blows">It comes on and strikes, and swells its ring; else it only stands where it was put.</param>
    /// <param name="calls">It stands in a sealed room and calls its ghouls after a second (issue #1567).</param>
    /// <param name="front">The share of a hit from the front that gets through (1: no armour).</param>
    public WardenRecoilPlay(bool blows = false, bool picture = true, float? front = null, bool calls = false)
    {
        var values = Balance.Default.CryptWarden;
        values = values with { MaxHealth = 100_000, FrontDamageFactor = front ?? values.FrontDamageFactor };
        if (!blows)
        {
            values = values with { Speed = 0.001f, AttackReach = 0.1f, HitReach = 0.1f, RingTriggerRange = 0f };
        }

        values = calls ? values with { SummonInterval = 1f } : values;
        var balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 100_000 }, CryptWarden = values };
        var level = LevelParser.Parse(Hall).WithEnemies([], [], null, [(4, 5)]);
        var floor = (from x in Enumerable.Range(0, level.Width) from z in Enumerable.Range(0, level.Depth) select (x, z)).ToList();
        PlacedRoom[] rooms = calls ? [new(0, RoomKind.Combat, "test", 0, 0, level.Width, level.Depth, 0, floor, [], [])] : [];
        World = new GameWorld(level, 7, balance, rooms: rooms);
        Picture = picture;
        _hold = new HitStop(World.Player.Id, HitStopSettings.Default);
        _blows = new HeldBlows(World.Player.Id);

        // It notices the player and turns to him; then it stands.
        for (var tick = 0; tick < 5; tick++)
        {
            Tick();
        }
    }

    /// <summary>The pivots of the model's parts, in the order of <see cref="CryptWardenLook.Parts"/>.</summary>
    public static Vector3[] Pivots { get; } = ReadPivots();

    /// <summary>The corners of the model's parts around their pivots, in the same order.</summary>
    public static Vector3[][] Corners { get; } = [.. CryptWardenLook.Parts.Select(part => GlbVertices.Read(Model)[part.Name])];

    public GameWorld World { get; }

    public bool Picture { get; }

    public CryptWardenReactions Reactions { get; } = new();

    public CryptWarden Warden => World.CryptWardens[0];

    /// <summary>What the hit reaction adds in this frame.</summary>
    public WardenRecoil Recoil { get; private set; }

    /// <summary>The parts as drawn, the old jerk included.</summary>
    public Matrix4x4[] Shown { get; private set; } = null!;

    /// <summary>The parts as they would be drawn in this frame without any reaction of the body.</summary>
    public Matrix4x4[] Unhit { get; private set; } = null!;

    public float Flinch => Recoil.Under(Reactions.Of(Warden.Id)).Flinch;

    public float Flash => Recoil.Under(Reactions.Of(Warden.Id)).Flash;

    public HitStop Hold => _hold;

    private float SecondsToImpact =>
        HitStop.SecondsToImpact(World.Player.Melee, World.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);

    /// <summary>One tick of the world and the frame after it.</summary>
    public void Tick(PlayerInput? input = null)
    {
        World.Tick(input ?? PlayerInput.None);
        _blows.Read(World, SecondsToImpact);
        foreach (var enemyId in _blows.Doomed)
        {
            _hold.Stand(enemyId, SecondsToImpact);
        }

        foreach (var gameEvent in _blows.Shown)
        {
            Show(gameEvent, World.Player.Position);
        }

        foreach (var gameEvent in World.Events)
        {
            _hold.OnEvent(gameEvent, SecondsToImpact);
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

    /// <summary>Ticks until the warden is in <paramref name="state"/>.</summary>
    public void Until(CryptWardenState state)
    {
        for (var tick = 0; tick < 2000 && Warden.State != state; tick++)
        {
            Tick();
        }

        if (Warden.State != state)
        {
            throw new InvalidOperationException($"The warden never got to {state}.");
        }
    }

    /// <summary>
    /// A blow as a second player would deal it from <paramref name="degrees"/> off the warden's facing (0 in front): the
    /// events of a tick - the hit and what dealt it - and the frame after them.
    /// </summary>
    public void Struck(float degrees, Weapon weapon = Weapon.Pistol, float charge = 0f, int damage = 1)
    {
        World.Tick(PlayerInput.None);
        var events = new List<GameEvent>();
        Warden.TakeDamage(damage, events, kind: DamageKinds.Of(weapon));
        var way = Vector3.Transform(Warden.Facing, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f));
        var by = new TargetHitBy(Warden.Id, World.Player.Id, weapon) { Charge = charge };
        _hold.OnEvent(by, SecondsToImpact);
        foreach (var gameEvent in events.Append(by))
        {
            Show(gameEvent, Warden.Position + (2f * way));
        }

        Draw();
    }

    /// <summary>Faces the warden and fires or strikes for one tick.</summary>
    public void Attack(bool melee = false)
    {
        var to = Warden.Position + new Vector3(0f, 1.3f, 0f) - World.Player.EyePosition;
        World.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(to.X, to.Z) - World.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) - World.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
        Tick(melee ? PlayerInput.None with { Melee = true } : PlayerInput.None with { Shoot = true });
    }

    /// <summary>
    /// Faces the warden, holds the melee key for <paramref name="held"/> ticks and lets go; the last tick run is the one of
    /// the swing.
    /// </summary>
    public void Swing(int held = 1)
    {
        for (var tick = 0; tick < held; tick++)
        {
            Attack(melee: true);
        }

        Tick();
    }

    /// <summary>The longest way any corner of the parts <paramref name="parts"/> (all by default) goes from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static float Farthest(Matrix4x4[] from, Matrix4x4[] to, params int[] parts) => (parts.Length > 0 ? parts : Enumerable.Range(0, from.Length))
        .Max(part => Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, from[part]), Vector3.Transform(corner, to[part]))));

    /// <summary>The height of the lowest corner of the figure.</summary>
    public static float Lowest(Matrix4x4[] frames) =>
        Enumerable.Range(0, frames.Length).Min(part => Corners[part].Min(corner => Vector3.Transform(corner, frames[part]).Y));

    private static Vector3[] ReadPivots()
    {
        var pivots = GlbScene.Read(Model).ToDictionary(part => part.Name, part => part.Pivot);
        return [.. CryptWardenLook.Parts.Select(part => pivots[part.Name])];
    }

    // As RunEvents hands the events on.
    private void Show(GameEvent gameEvent, Vector3 attacker)
    {
        if (!Picture)
        {
            return;
        }

        Reactions.OnEvent(gameEvent);
        if (gameEvent is TargetHitBy by)
        {
            var lead = HitRecoils.LeadSeconds(by.Weapon, _blows.Waits(by), SecondsToImpact);
            Reactions.OnHit(by, attacker, lead);
        }
    }

    // As DrawEnemies and ModelCryptWardenView draw it.
    private void Draw()
    {
        _hold.Step(SimulationClock.SecondsPerTick);
        Reactions.Update(_hold);
        Recoil = Picture ? Reactions.RecoilOf(Warden) : default;
        var unhit = new Matrix4x4[CryptWardenLook.Parts.Count];
        CryptWardenSwing.Pose(CryptWardenSwing.TickOf(Warden), Pivots, unhit);
        var shown = (Matrix4x4[])unhit.Clone();
        WardenRecoilPose.Apply(Recoil, Pivots, shown);
        var jerk = Recoil.Under(Reactions.Of(Warden.Id)).Jerk;
        Unhit = unhit;
        Shown = [.. shown.Select(frame => frame * jerk)];
    }
}
