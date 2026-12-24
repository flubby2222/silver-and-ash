using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Turns what is on the screen into <see cref="Danger"/>s (issue #1514): the poses of the enemies in sight (the drawn-back
/// arm, the screech, the swung chain, the charge), what flies (bolts, the hook) and what lies on the floor (shock waves,
/// the shadows of falling stones). Times and sizes come from the balancing, as far as each pose has come from the body.
/// It reads nothing of an enemy the bot does not see; its one memory is the spot a bat screeched at. The state of one run.
/// </summary>
internal sealed class FightThreats(GameWorld world, Balance balance)
{
    private readonly Dictionary<Bat, Vector3> _diveSpots = new(ReferenceEqualityComparer.Instance);

    /// <summary>The dangers of this tick for <paramref name="player"/>, who sees <paramref name="seen"/>.</summary>
    public IReadOnlyList<Danger> Read(Player player, IReadOnlyList<ITarget> seen)
    {
        var dangers = new List<Danger>();
        foreach (var enemy in seen)
        {
            Add(enemy, player, dangers);
        }

        foreach (var bolt in world.Projectiles.Where(each => Sees(player, each.Position)))
        {
            dangers.Add(Bolt(Floor(player), bolt));
        }

        if (world.Gorm is { IsDead: false } gorm)
        {
            AddGround(gorm, player, dangers);
        }

        return dangers;
    }

    // One line per kind of enemy: what its pose says is coming.
    private void Add(ITarget enemy, Player player, List<Danger> dangers)
    {
        switch (enemy)
        {
            case Ghoul ghoul:
                AddGhoul(ghoul, dangers);
                break;
            case Bat bat:
                AddDive(bat, player, dangers);
                break;
            case CryptWarden warden:
                AddWarden(warden, player, dangers);
                break;
            case Gorm gorm:
                AddGorm(gorm, player, dangers);
                break;
        }
    }

    private void AddGhoul(Ghoul ghoul, List<Danger> dangers)
    {
        if (!ghoul.IsAnnouncingBlow)
        {
            return;
        }

        // The stronger variant is drawn bigger, and its arm reaches farther.
        var reach = balance.Ghoul.HitReach * (ghoul.IsVariant ? balance.Variants.Ghoul.ReachFactor : 1f);
        var zone = new StrikeZone(Flat(ghoul.Position), reach, Flat(ghoul.Facing), Cos(balance.Ghoul.AttackHalfAngle));
        dangers.Add(new BlowDanger(zone, (1f - ghoul.WindUpProgress) * balance.Ghoul.WindUpTime));
    }

    private void AddWarden(CryptWarden warden, Player player, List<Danger> dangers)
    {
        var values = balance.CryptWarden;
        if (warden.IsAnnouncingBlow)
        {
            var zone = new StrikeZone(Flat(warden.Position), values.HitReach, Flat(warden.Facing), Cos(values.SwingHalfAngle));
            dangers.Add(new BlowDanger(zone, (1f - warden.WindUpProgress) * values.WindUpTime));
        }

        if (warden.IsAnnouncingRing)
        {
            var ring = new StrikeZone(Flat(warden.Position), warden.RingRadius, Vector2.UnitY, -1f);
            var clear = warden.Position.Y + values.RingHeight - Floor(player) + 0.1f;
            dangers.Add(new BlowDanger(ring, (1f - warden.RingProgress) * values.RingWindUpTime, clear));
        }
    }

    // A bat dives at the spot where the player stood when it screeched: the bot remembers where that was.
    private void AddDive(Bat bat, Player player, List<Danger> dangers)
    {
        if (bat.State is not (BatState.Screeching or BatState.Diving))
        {
            _diveSpots.Remove(bat);
            return;
        }

        if (!_diveSpots.TryGetValue(bat, out var spot))
        {
            spot = _diveSpots[bat] = player.Position + new Vector3(0f, player.Body.Height / 2f, 0f);
        }

        var way = spot - bat.Centre;
        var length = way.Length();
        if (length < 0.01f)
        {
            return;
        }

        var velocity = way / length * balance.Bat.DiveSpeed;
        var wait = bat.State == BatState.Screeching ? (1f - bat.ScreechProgress) * balance.Bat.ScreechTime : 0f;
        dangers.Add(new FlyerDanger(
            Flat(bat.Centre), bat.Centre.Y - Floor(player), Flat(velocity), velocity.Y, BodySizes.Bat.Radius, wait, length / balance.Bat.DiveSpeed));
    }

    private void AddGorm(Gorm gorm, Player player, List<Danger> dangers)
    {
        if (gorm.IsDead)
        {
            return;
        }

        if (gorm.State == GormState.WindingUp && gorm.Attack == GormAttack.Swing)
        {
            var wait = (1f - gorm.StateProgress) * gorm.StateSeconds;
            dangers.Add(Sweep(gorm, -balance.Gorm.SwingArc * MathF.PI / 360f, wait));
        }

        if (gorm.SwingDirection is { } chain)
        {
            var angle = MathF.Atan2(Vector3.Dot(chain, Right(gorm)), Vector3.Dot(chain, gorm.Facing));
            dangers.Add(Sweep(gorm, angle, 0f));
        }

        AddCharge(gorm, dangers);
    }

    private SweepDanger Sweep(Gorm gorm, float angle, float wait)
    {
        var (reach, low, high) = gorm.SwingArea;
        var halfArc = balance.Gorm.SwingArc * MathF.PI / 360f;
        return new SweepDanger(
            Flat(gorm.Position), Flat(gorm.Facing), Flat(Right(gorm)), angle, halfArc,
            2f * halfArc / Quicker(gorm, balance.Gorm.SwingTime), wait, reach, low, high);
    }

    private void AddCharge(Gorm gorm, List<Danger> dangers)
    {
        var values = balance.Gorm;
        var running = gorm.State == GormState.Charging;
        if (!running && !(gorm.State == GormState.WindingUp && gorm.Attack == GormAttack.Charge))
        {
            return;
        }

        // What is left of the warning before the run, however long this one is.
        var wait = running ? 0f : (1f - gorm.StateProgress) * gorm.StateSeconds;
        dangers.Add(new ChargeDanger(
            Flat(gorm.Position), Flat(gorm.Facing), values.ChargeSpeed, values.ChargeTurnRate * MathF.PI / 180f,
            values.ChargeClubReach, wait, values.ChargeRunLength / values.ChargeSpeed));
    }

    // What is on the floor or in the air round Gorm, whether the bot looks at him or not: waves, the hook, stone shadows.
    private void AddGround(Gorm gorm, Player player, List<Danger> dangers)
    {
        AddWave(gorm.Shockwave, balance.Gorm.ShockwaveRadius, dangers);
        AddWave(gorm.CrashWave, balance.Gorm.ChargeCrashRadius, dangers);
        if (gorm.Hook is { } hook && Sees(player, hook))
        {
            var way = Flat(hook - gorm.Hand);
            var direction = way.LengthSquared() > 0.01f ? Vector2.Normalize(way) : Flat(gorm.Facing);
            var left = (balance.Gorm.FarRange + 3f - way.Length()) / balance.Gorm.HookSpeed;
            dangers.Add(new FlyerDanger(
                Flat(hook), hook.Y - Floor(player), direction * balance.Gorm.HookSpeed, 0f, Gorm.HookRadius, 0f, left));
        }

        foreach (var stone in gorm.Stones.Where(each => Sees(player, each.At + new Vector3(0f, 0.1f, 0f))))
        {
            var zone = new StrikeZone(Flat(stone.At), gorm.StoneReach, Vector2.UnitY, -1f);
            dangers.Add(new BlowDanger(zone, (1f - stone.Progress) * balance.Gorm.StoneWarning));
        }
    }

    private void AddWave((Vector3 Origin, float Radius)? wave, float farthest, List<Danger> dangers)
    {
        if (wave is { } running)
        {
            dangers.Add(new WaveDanger(
                Flat(running.Origin), running.Radius, balance.Gorm.ShockwaveSpeed, farthest, balance.Gorm.ShockwaveHeight));
        }
    }

    // Heights of dangers count from the floor under the player, as those of a way do - also while it is in the air.
    private float Floor(Player player)
    {
        if (player.IsGrounded)
        {
            return player.Position.Y;
        }

        var (x, z) = Play.Cell(player.Position);
        return world.Level.CellCenter(x, z).Y;
    }

    private static FlyerDanger Bolt(float floor, Projectile bolt) => new(
        Flat(bolt.Position), bolt.Position.Y - floor, Flat(bolt.Velocity), bolt.Velocity.Y, bolt.Radius, 0f,
        bolt.TicksLeft * SimulationClock.SecondsPerTick);

    // In his second phase (after the roar) he warns and swings faster.
    private float Quicker(Gorm gorm, float seconds) => gorm.IsInPhase2 ? seconds / balance.Gorm.Phase2SpeedUp : seconds;

    // His right hand side, flat.
    private static Vector3 Right(Gorm gorm) => new(-gorm.Facing.Z, 0f, gorm.Facing.X);

    private bool Sees(Player player, Vector3 point) => LineOfSight.IsClear(world.Level, player.EyePosition, point);

    private static float Cos(float degrees) => MathF.Cos(degrees * MathF.PI / 180f);

    private static Vector2 Flat(Vector3 value) => new(value.X, value.Z);
}
