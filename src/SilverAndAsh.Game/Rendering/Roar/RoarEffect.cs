using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>Where and how a roar starts: Gorm's feet and the way he faces, the player he roars at, the ceiling over the hall.</summary>
internal readonly record struct RoarSpawn(Vector3 Foot, Vector3 Facing, Vector3 Target, float Ceiling, int Seed);

/// <summary>
/// One ring of the pressure wave in the room: its centre (on the way from the mouth along his looking direction), that direction,
/// its radius, how far it has travelled, its depth along the way (all metres) and how old it is (0 new, 1 gone).
/// </summary>
internal readonly record struct RoarRing(Vector3 Centre, Vector3 Axis, float Radius, float Distance, float Thickness, float Life);

/// <summary>One piece of falling dust, chip or wave dust: where it is, how big (metres) and which step of the stone ramp it has.</summary>
internal readonly record struct RoarDebris(Vector3 Position, float Size, int StoneStep);

/// <summary>
/// The time course of the roar of Gorm (issue #1240), without a window: it knows when each ring leaves his mouth and how
/// large it is, where each piece of dust is and how hard the camera trembles. The views read it and draw
/// (<see cref="RoarPass"/>); nothing here is random except through the seed of <see cref="RoarSpawn"/>, and nothing reaches the
/// rules. Roars are kept in a list, so a new one never cuts an old one short; no more than
/// <see cref="MostRings"/> rings are kept, the newest first when there are more.
/// </summary>
internal sealed class RoarEffect
{
    /// <summary>No more than this many rings are drawn at a time.</summary>
    public const int MostRings = 8;

    /// <summary>The longest life of one piece of debris in ticks (dust 70 to 110, chips 70 plus 14 lying, wave dust 40).</summary>
    public const float LongestDebrisTicks = 110f;

    // Stone steps of the ramp (hauptpalette.json "Stein"): dust, chips and the dust waves at the feet get lighter to darker with age.
    private static readonly int[] DustSteps = [13, 12, 10, 8];
    private static readonly int[] ChipSteps = [14, 12, 10];
    private static readonly int[] WaveSteps = [12, 10, 8, 6];

    private const float TickSeconds = 1f / 60f;

    // How long the shake takes to die down once the roar has stopped (Gorm dead or the state cut short).
    internal const float ShakeFadeSeconds = 0.25f;

    // A stop within this many seconds before the planned end counts as the end (the state leaves the roar on a tick).
    private const float EarlyEndSlack = 0.05f;
    private const float FloorBounce = 0.05f;

    private readonly List<Running> _roars = [];

    /// <summary>The strength of the camera shake: 0 = the camera stands still, 1 = full (the setting of issue #1030 will set it).</summary>
    public float ShakeStrength { get; set; } = 1f;

    /// <summary>True while a roar is running.</summary>
    public bool Active => _roars.Count > 0;

    /// <summary>The rings alive now, oldest roar first.</summary>
    public IReadOnlyList<RoarRing> Rings { get; private set; } = [];

    /// <summary>The dust and chips alive now, for drawing.</summary>
    public IReadOnlyList<RoarDebris> Debris { get; private set; } = [];

    /// <summary>The profile of the first running roar, if one runs (the drawing reads the widths from it).</summary>
    public RoarProfile? Profile => _roars.Count == 0 ? null : _roars[0].Profile;

    /// <summary>The mouth of the first running roar (where the rings start), if one runs.</summary>
    public Vector3? Mouth => _roars.Count == 0 ? null : _roars[0].Mouth;

    /// <summary>Starts a roar with <paramref name="profile"/>; its first moment is the next <see cref="Update"/>.</summary>
    public void Start(RoarProfile profile, RoarSpawn spawn)
    {
        ArgumentNullException.ThrowIfNull(profile);
        // The wave runs at the player he roars at, not along the way his body happens to point: it comes towards you.
        var flat = new Vector3(spawn.Target.X - spawn.Foot.X, 0f, spawn.Target.Z - spawn.Foot.Z);
        if (flat.LengthSquared() < 1e-2f)
        {
            flat = new Vector3(spawn.Facing.X, 0f, spawn.Facing.Z);
        }

        var facing = flat.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(flat);
        var roar = new Running(profile, spawn with { Facing = facing }, new Random(spawn.Seed));
        roar.Mouth = MouthAt(roar, 0f);
        roar.Build();
        _roars.Add(roar);
        Refresh();
    }

    /// <summary>
    /// Moves every roar on by <paramref name="seconds"/>; <paramref name="foot"/> is where Gorm stands now, if he is still there
    /// (the mouth follows him; without him it stays where it was). <paramref name="roaring"/> is whether he still roars: once
    /// he does not (he charges, he is dead), the rings that are still near him are gone at once, so the effect never covers
    /// him when the charge begins; those further out run on (<see cref="RoarProfile.ClearOfGormRadius"/>).
    /// </summary>
    public void Update(float seconds, Vector3? foot, bool roaring = true)
    {
        foreach (var roar in _roars)
        {
            roar.Age += MathF.Max(0f, seconds);
            roar.Release(!roaring && roar.Age > 0.1f);
            if (foot is { } now)
            {
                roar.Spawn = roar.Spawn with { Foot = now };
            }

            roar.Mouth = MouthAt(roar, roar.Age);
            roar.HoldOrigins();
        }

        _roars.RemoveAll(roar => roar.Age >= roar.Profile.TotalSeconds);
        Refresh();
    }

    /// <summary>
    /// The turn of the camera by the roars as (right, up) in radians - add it to the looking direction, like the jolt of a hit.
    /// A quick shake that dies down with the root of the time left, times <see cref="ShakeStrength"/>: exactly zero at 0.
    /// </summary>
    public Vector2 Shake()
    {
        var strength = Math.Clamp(ShakeStrength, 0f, 1f);
        var turn = Vector2.Zero;
        if (strength <= 0f)
        {
            return turn;
        }

        foreach (var roar in _roars)
        {
            var age = roar.Age - roar.Profile.ShakeStart;
            if (age < 0f || age > roar.Profile.ShakeSeconds || roar.StoppedAt < roar.Profile.ShakeStart)
            {
                continue;
            }

            var amplitude = roar.Profile.ShakeRadians * strength * roar.ShakeFade * MathF.Sqrt(MathF.Max(0f, 1f - (age / roar.Profile.ShakeSeconds)));
            turn += new Vector2(MathF.Sin(age * 41f), MathF.Sin(age * 57f)) * amplitude;
        }

        return turn;
    }

    /// <summary>The rings of one roar at <paramref name="age"/> seconds - the one place the ring arithmetic lives (tested).</summary>
    public static IEnumerable<RoarRing> RingsAt(RoarProfile profile, Vector3 mouth, Vector3 axis, float age, IReadOnlyList<Vector3?>? origins = null, float? stoppedAt = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        for (var i = 0; i < profile.RingStarts.Count; i++)
        {
            var ringAge = age - profile.RingStarts[i];
            if (ringAge < 0f || ringAge >= profile.RingSeconds || profile.RingStarts[i] > stoppedAt)
            {
                continue;
            }

            var life = ringAge / profile.RingSeconds;
            var distance = 0.3f + (profile.RingSpeed * ringAge * (1f - (0.3f * life)));
            var radius = profile.RingStartRadius + (profile.RingSpread * distance);
            // A ring runs on from the place where it left the mouth; it does not move with Gorm when he walks on.
            var origin = origins is not null && i < origins.Count && origins[i] is { } fixedAt ? fixedAt : mouth;
            yield return new RoarRing(origin + (axis * distance), axis, radius, distance, profile.RingThickness * (1f - (0.6f * life)), life);
        }
    }

    private static Vector3 MouthAt(Running roar, float age)
    {
        var profile = roar.Profile;
        var rise = profile.RiseSeconds <= 0f ? 1f : Math.Clamp((age - profile.ShakeStart) / profile.RiseSeconds, 0f, 1f);
        rise = rise * rise * (3f - (2f * rise));
        var height = profile.MouthRest.Height + ((profile.MouthUp.Height - profile.MouthRest.Height) * rise);
        var forward = profile.MouthRest.Forward + ((profile.MouthUp.Forward - profile.MouthRest.Forward) * rise);
        return roar.Spawn.Foot + new Vector3(0f, height, 0f) + (roar.Spawn.Facing * forward);
    }

    private void Refresh()
    {
        var rings = new List<RoarRing>();
        var debris = new List<RoarDebris>();
        foreach (var roar in _roars)
        {
            rings.AddRange(RingsAt(roar.Profile, roar.Mouth, roar.Spawn.Facing, roar.Age, roar.Origins, roar.StoppedAt)
                .Where(ring => !roar.Released || ring.Distance >= roar.Profile.ClearOfGormRadius));
            roar.AddDebris(debris);
        }

        Rings = rings.Count > MostRings ? rings.GetRange(rings.Count - MostRings, MostRings) : rings;
        Debris = debris;
    }

    // One piece of debris: its whole way is worked out at the start, one position per tick, so a frame only looks it up.
    private sealed class Piece(int start, int life, int hold, float size, int[] steps, List<Vector3> track)
    {
        public int Start => start;

        public bool TryAt(float age, out RoarDebris debris)
        {
            var tick = (int)MathF.Floor((age / TickSeconds)) - start;
            debris = default;
            if (tick < 0 || tick >= life + hold)
            {
                return false;
            }

            var fraction = (float)tick / (life + hold);
            var step = steps[Math.Min((int)(fraction * steps.Length), steps.Length - 1)];
            debris = new RoarDebris(track[Math.Min(tick, life - 1)], size, step);
            return true;
        }
    }

    private sealed class Running(RoarProfile profile, RoarSpawn spawn, Random random)
    {
        private readonly List<Piece> _pieces = [];

        public RoarProfile Profile { get; } = profile;

        public RoarSpawn Spawn { get; set; } = spawn;

        public float Age { get; set; }

        public bool Released { get; private set; }

        // The age at which the roar stopped (null while it runs): no ring is born after it, no piece begins, the shake fades.
        public float? StoppedAt { get; private set; }

        public float ShakeFade => StoppedAt is { } at ? Math.Clamp(1f - ((Age - at) / ShakeFadeSeconds), 0f, 1f) : 1f;

        public void Release(bool stopped)
        {
            if (!stopped || Released)
            {
                return;
            }

            // Every stop releases: the rings near Gorm are gone (he charges, he is dead).
            Released = true;

            // The planned end (Gorm leaves the roar after its time) is no cut: shake and dust run out in full. Only an earlier stop is.
            if (Age >= Profile.RoarSeconds - EarlyEndSlack)
            {
                return;
            }

            StoppedAt = Age;
            var tick = (int)MathF.Floor(Age / TickSeconds);
            _pieces.RemoveAll(piece => piece.Start > tick);
        }

        public Vector3 Mouth { get; set; }

        // Where each ring left the mouth (null until it starts).
        public Vector3?[] Origins { get; } = new Vector3?[profile.RingStarts.Count];

        public void HoldOrigins()
        {
            for (var i = 0; i < Origins.Length; i++)
            {
                if (Origins[i] is null && Age >= Profile.RingStarts[i])
                {
                    Origins[i] = Mouth;
                }
            }
        }

        public void AddDebris(List<RoarDebris> into)
        {
            foreach (var piece in _pieces)
            {
                if (piece.TryAt(Age, out var debris))
                {
                    into.Add(debris);
                }
            }
        }

        // The pieces, as the trial piece rolled them: dust from the whole ceiling over the way between the player and Gorm,
        // chips that fall fast and bounce, dust waves that run out from his feet.
        public void Build()
        {
            var from = (int)(Profile.DebrisFrom * 60f);
            var span = (int)((Profile.DebrisTo - Profile.DebrisFrom) * 60f);
            var along = Spawn.Foot - Spawn.Target;
            along.Y = 0f;
            var distance = along.Length();
            var ahead = distance < 1e-3f ? Vector3.UnitZ : along / distance;
            var side = new Vector3(-ahead.Z, 0f, ahead.X);
            var floor = Spawn.Foot.Y;

            for (var k = 0; k < Profile.Dust; k++)
            {
                var spot = Ceiling(ahead, side, distance, 0.1f);
                var velocity = new Vector3(Between(-0.15f, 0.15f), -0.3f, Between(-0.1f, 0.1f));
                _pieces.Add(Fall(from + (int)(span * random.NextDouble()), random.Next(70, 110), 0, Pick(0.16f, 0.22f, 0.28f), DustSteps, spot, velocity, 0.9f, 0.03f, 0f, floor));
            }

            for (var k = 0; k < Profile.Chips; k++)
            {
                var spot = Ceiling(ahead, side, distance, 0.4f);
                var velocity = new Vector3(Between(-0.3f, 0.3f), 0f, Between(-0.2f, 0.2f));
                _pieces.Add(Fall(from + (int)(span * random.NextDouble()), 70, 14, Pick(0.12f, 0.16f), ChipSteps, spot, velocity, 9.5f, 0f, 0.25f, floor));
            }

            foreach (var wave in Profile.FloorWaves)
            {
                for (var k = 0; k < 30; k++)
                {
                    var angle = 2f * MathF.PI * (k + Between(-0.3f, 0.3f)) / 30f;
                    var speed = Between(4.2f, 5.2f);
                    var velocity = new Vector3(MathF.Cos(angle) * speed, 0.7f, MathF.Sin(angle) * speed);
                    _pieces.Add(Fall((int)(wave * 60f), 40, 0, 0.24f, WaveSteps, Spawn.Foot + new Vector3(0f, 0.1f, 0f), velocity, 1.8f, 0.05f, 0f, floor));
                }
            }
        }

        private Vector3 Ceiling(Vector3 ahead, Vector3 side, float distance, float below)
        {
            var reach = Between(3f, distance + 6f);
            var lateral = Between(-7f, 7f);
            var at = Spawn.Target + (ahead * reach) + (side * lateral);
            return new Vector3(at.X, Spawn.Ceiling - below, at.Z);
        }

        private float Between(float low, float high) => low + ((high - low) * (float)random.NextDouble());

        private float Pick(params float[] sizes) => sizes[random.Next(sizes.Length)];

        private static Piece Fall(int start, int life, int hold, float size, int[] steps, Vector3 position, Vector3 velocity, float gravity, float drag, float bounce, float floor)
        {
            var track = new List<Vector3>(life);
            var p = position;
            var v = velocity;
            for (var tick = 0; tick < life; tick++)
            {
                track.Add(p);
                v = (v * (1f - drag)) + (new Vector3(0f, -gravity, 0f) * TickSeconds);
                p += v * TickSeconds;
                if (p.Y < floor + FloorBounce)
                {
                    p.Y = floor + FloorBounce;
                    v = new Vector3(v.X * 0.5f, MathF.Abs(v.Y) * bounce, v.Z * 0.5f);
                }
            }

            return new Piece(start, life, hold, size, steps, track);
        }
    }
}
