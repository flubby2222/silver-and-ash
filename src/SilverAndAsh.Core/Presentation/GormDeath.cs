using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Gorm's death as Astra animated it (issue #1264, 3b0518f9; built in with issue #1530), as pure computation: he is hit,
/// his club slips out of his hand, he drops to his knees and pitches forward onto his face. Every tick is worked out from
/// the numbers of the sample and the outer corners of his model (<see cref="GormDeathBody"/>): the knees roll on the floor
/// without sliding, torso, head and arms come down until they touch it. The frames are in the figure's own space (x side,
/// y up, z forward, metres), one per body part in the order of <see cref="GormPose.Parts"/> - corner relative to the
/// pivot -> figure. How he gets from the pose he died in into the fall is <see cref="GormDeathPlay"/>'s, how far he
/// slides out of the stone <see cref="GormCorpse.Slide"/>'s -
/// the rule his loot keeps clear of him by, so that he is drawn where it says he lies.
/// </summary>
public static class GormDeath
{
    /// <summary>Lying dead, the chain runs from his fist to the floor and on this far (metres), in <see cref="DragDirection"/> ...</summary>
    public const float DragLength = 1.1f;

    /// <summary>The tick in which he lies still; from then on the pose holds.</summary>
    public const int LastTick = 102;

    /// <summary>The tick in which the club leaves his hand.</summary>
    public const int ReleaseTick = 24;

    /// <summary>
    /// The tick by which the way out of the stone is taken: when he is on his knees, before trunk and head come down
    /// (<see cref="SlideShare"/>).
    /// </summary>
    public const int SlideTicks = 39;

    private const int Torso = 0;
    private const int Head = 1;
    private const int Jaw = 2;
    private const int ClubArm = 3;
    private const int ClubForearm = 4;
    private const int Club = 5;
    private const int ChainArm = 6;
    private const int ChainForearm = 7;
    private const int ChainWrap = 8;
    private const int ClubThigh = 9;
    private const int ClubShin = 10;
    private const int ChainThigh = 11;
    private const int ChainShin = 12;

    // The club flies for the first ticks after he let go (metres per second: out to his side and forward) ...
    private const float ClubOut = 4.25f;
    private const float ClubForward = 1.45f;
    private const float ClubDrift = 19f / 60f;

    // ... drops, and turns flat while it does.
    private const float ClubDrop = 0.7f;
    private const float ClubGravity = 4.9f;
    private const float ClubFlatLift = 16f;
    private const float ClubFlatAt = 43f;

    // The head sits a little lower and farther back on the torso than at rest, so the neck stays closed.
    private static readonly Vector3 HeadTuck = new(0f, -0.047f, -0.034f);

    /// <summary>... out to the chain's side and forward, in the figure's space (also how the chain lies while he rests).</summary>
    public static Vector3 DragDirection { get; } = Vector3.Normalize(new Vector3(-0.5f, 0f, 0.85f));

    // How far the knees have rolled forward, per tick: the shins turn on their lowest corner.
    private static readonly float[] KneeForward = Roll();

    // Where the club is when he lets go of it, and how its arm is turned then.
    private static readonly (Vector3 Place, float Spread, float Lift) Release = AtRelease();

    // Every tick of the fall, worked out once: it is the same in every death.
    private static readonly Matrix4x4[][] Ticks = [.. Enumerable.Range(0, LastTick + 1).Select(Animated)];

    /// <summary>The frames of his body parts <paramref name="tick"/> ticks after death (held from <see cref="LastTick"/> on).</summary>
    public static void Frames(int tick, Span<Matrix4x4> frames)
    {
        if (frames.Length != GormPose.BodyPartCount)
        {
            throw new ArgumentException($"Gorm's body has {GormPose.BodyPartCount} parts.", nameof(frames));
        }

        Ticks[Math.Clamp(tick, 0, LastTick)].CopyTo(frames);
    }

    /// <summary>How much of the way out is taken <paramref name="ticks"/> ticks after death, 0..1: softly, in by <see cref="SlideTicks"/>.</summary>
    public static float SlideShare(float ticks) => GhoulDeathRoom.Share(ticks * GhoulDeathRoom.PushTicks / SlideTicks);

    /// <summary>The height of the lowest corner of the part <paramref name="part"/> in <paramref name="frame"/>.</summary>
    public static float Low(int part, in Matrix4x4 frame)
    {
        var points = GormDeathBody.Points[part];
        var low = float.MaxValue;
        for (var i = 0; i < points.Length; i++)
        {
            var p = points[i];
            low = MathF.Min(low, (p.X * frame.M12) + (p.Y * frame.M22) + (p.Z * frame.M32) + frame.M42);
        }

        return low;
    }

    private static Matrix4x4[] Animated(int t)
    {
        var frames = new Matrix4x4[GormPose.BodyPartCount];
        Posed(t, frames);
        if (t > ReleaseTick)
        {
            frames[Club] = FlyingClub(t);
        }

        return frames;
    }

    // Everything but the flight of the club; also returns how far the club arm is spread and lifted.
    private static (float Spread, float Lift) Posed(int t, Span<Matrix4x4> frames)
    {
        var bend = MathF.Pow(Linear(t, 9f, 39f), 1.8f);
        Legs(t, 90f * bend, (22f * bend) - (6f * Smooth(t, 39f, 46f)) - (52f * Smooth(t, 46f, 81f)), frames);
        UpperBody(t, bend, frames);

        var club = Arm(t, true, frames);
        Arm(t, false, frames);
        frames[Club] = Child(Club, ClubForearm, Matrix4x4.Identity, frames[ClubForearm]);
        return club;
    }

    // Both shins stand on their lowest corner with the knees rolled forward; the thighs go from the knees back to the hips.
    private static void Legs(int t, float shin, float thigh, Span<Matrix4x4> frames)
    {
        var shinTurn = Matrix4x4.CreateRotationX(Radians(shin));
        var height = -Low(ClubShin, shinTurn);
        foreach (var (lower, upper) in new[] { (ClubShin, ClubThigh), (ChainShin, ChainThigh) })
        {
            var knee = new Vector3(GormDeathBody.Pivots[lower].X, height, KneeForward[t]);
            frames[lower] = shinTurn * Matrix4x4.CreateTranslation(knee);
            frames[upper] = Matrix4x4.CreateTranslation(GormDeathBody.Pivots[upper] - GormDeathBody.Pivots[lower])
                * Matrix4x4.CreateRotationX(Radians(-thigh)) * Matrix4x4.CreateTranslation(knee);
        }
    }

    // Torso, head and jaw: hit back, then pitching forward - no further than until one of them touches the floor.
    private static void UpperBody(int t, float bend, Span<Matrix4x4> frames)
    {
        var hit = 1f - MathF.Pow(1f - Linear(t, 0f, 7f), 3f);
        var tipping = Linear(t, 49f, 83f);
        var pitch = (-7f * hit) + (25f * bend) + (8f * Smooth(t, 39f, 50f)) + (68f * tipping * tipping)
            - (3f * Smooth(t, 83f, 89f)) + (4f * Smooth(t, 89f, 98f));
        var neck = (16f * hit) - (25f * Smooth(t, 12f, 39f)) - (15f * Smooth(t, 39f, 47f)) + (23f * Smooth(t, 47f, 81f))
            - (15f * Smooth(t, 81f, 96f));
        var jaw = 10f + (26f * hit) - (20f * Smooth(t, 12f, 96f));
        var landing = Linear(t, 74f, 81f);
        var bounce = Linear(t, 86f, 96f);
        var gap = (0.05f * (1f - (landing * landing))) + (0.085f * (Smooth(t, 81f, 86f) - (bounce * bounce)));
        var hips = frames[ClubThigh].Translation + GormDeathBody.Pivots[Torso] - GormDeathBody.Pivots[ClubThigh];
        var turned = Matrix4x4.CreateRotationY(Radians(-12f * Smooth(t, 22f, 96f))) * Matrix4x4.CreateRotationX(Radians(-neck));

        float Height(float angle, Span<Matrix4x4> into)
        {
            into[Torso] = Matrix4x4.CreateRotationX(Radians(angle)) * Matrix4x4.CreateTranslation(hips);
            var head = Child(Head, Torso, turned, into[Torso]);
            head.Translation += Vector3.TransformNormal(HeadTuck, into[Torso]);
            into[Head] = head;
            into[Jaw] = Child(Jaw, Head, Matrix4x4.CreateRotationX(Radians(jaw)), head);
            return MathF.Min(Low(Torso, into[Torso]) + gap, MathF.Min(Low(Head, into[Head]), Low(Jaw, into[Jaw]))) - gap;
        }

        var (free, blocked) = (-10f, pitch);
        if (Height(blocked, frames) >= 0f)
        {
            return;
        }

        for (var i = 0; i < 24; i++)
        {
            var middle = (free + blocked) / 2f;
            (free, blocked) = Height(middle, frames) >= 0f ? (middle, blocked) : (free, middle);
        }

        Height(free, frames);
    }

    // One arm, turned in the figure's space (the torso does not turn it): it spreads out, and as far as it must so that
    // it stays on top of the floor.
    private static (float Spread, float Lift) Arm(int t, bool club, Span<Matrix4x4> frames)
    {
        var (upper, lower, side) = club ? (ClubArm, ClubForearm, 1f) : (ChainArm, ChainForearm, -1f);
        var hit = 1f - MathF.Pow(1f - Linear(t, 0f, 7f), 3f);
        var lift = 7f - (27f * Smooth(t, 10f, 51f)) - (15f * Smooth(t, 52f, 82f));
        var flex = 26f + (12f * hit) - (24f * Smooth(t, 10f, 53f)) + (28f * Smooth(t, 54f, 92f));
        var spread = 14f + ((club ? 32f : 19f) * Smooth(t, 9f, 55f)) + (11f * Smooth(t, 55f, 81f));
        var round = (club ? 32f : 18f) * Smooth(t, 25f, 79f);
        var settled = Linear(t, 79f, LastTick - (club ? 4 : 0));
        var air = 0.08f * (1f - (settled * settled));
        var shoulder = Child(upper, Torso, Matrix4x4.Identity, frames[Torso]).Translation;

        float Height(float angle, Span<Matrix4x4> into)
        {
            into[upper] = Matrix4x4.CreateRotationX(Radians(-lift)) * Matrix4x4.CreateRotationZ(Radians(side * angle))
                * Matrix4x4.CreateRotationY(Radians(side * round)) * Matrix4x4.CreateTranslation(shoulder);
            into[lower] = Child(lower, upper, Matrix4x4.CreateRotationX(Radians(-flex)), into[upper]);
            var low = MathF.Min(Low(upper, into[upper]), Low(lower, into[lower]));
            if (!club)
            {
                into[ChainWrap] = into[lower];
                low = MathF.Min(low, Low(ChainWrap, into[ChainWrap]));
            }

            return low - air;
        }

        var (free, blocked) = (100f, spread);
        if (Height(blocked, frames) < 0f)
        {
            for (var i = 0; i < 24; i++)
            {
                var middle = (free + blocked) / 2f;
                (free, blocked) = Height(middle, frames) >= 0f ? (middle, blocked) : (free, middle);
            }

            spread = free;
            Height(spread, frames);
        }
        else
        {
            spread = blocked;
        }

        return (spread, lift + flex);
    }

    private static Matrix4x4 FlyingClub(int t)
    {
        var seconds = (t - ReleaseTick) / (float)SimulationClock.TicksPerSecond;
        var flat = Smooth(t, ReleaseTick, ClubFlatAt);
        var turn = Matrix4x4.CreateRotationX(Radians(-Release.Lift + ((Release.Lift - ClubFlatLift) * flat)))
            * Matrix4x4.CreateRotationZ(Radians(Release.Spread * (1f - flat)));
        var place = Release.Place;
        place.X += ClubOut * MathF.Min(seconds, ClubDrift);
        place.Z += ClubForward * MathF.Min(seconds, ClubDrift);
        place.Y = MathF.Max(-Low(Club, turn), place.Y - (ClubDrop * seconds) - (ClubGravity * seconds * seconds));
        turn.Translation = place;
        return turn;
    }

    private static (Vector3 Place, float Spread, float Lift) AtRelease()
    {
        Span<Matrix4x4> frames = stackalloc Matrix4x4[GormPose.BodyPartCount];
        var (spread, lift) = Posed(ReleaseTick, frames);
        return (frames[Club].Translation, spread, lift);
    }

    private static float[] Roll()
    {
        var forward = new float[LastTick + 1];
        var (z, last) = (GormDeathBody.Pivots[ClubShin].Z, 0f);
        for (var t = 0; t <= LastTick; t++)
        {
            var shin = 90f * MathF.Pow(Linear(t, 9f, 39f), 1.8f);
            const int steps = 12;
            for (var step = 0; step < steps; step++)
            {
                var from = float.Lerp(last, shin, step / (float)steps);
                var to = float.Lerp(last, shin, (step + 1) / (float)steps);
                var middle = Matrix4x4.CreateRotationX(Radians((from + to) / 2f));
                var sole = GormDeathBody.Points[ClubShin].MinBy(p => Vector3.Transform(p, middle).Y);
                z += Vector3.Transform(sole, Matrix4x4.CreateRotationX(Radians(from))).Z
                    - Vector3.Transform(sole, Matrix4x4.CreateRotationX(Radians(to))).Z;
            }

            (forward[t], last) = (z, shin);
        }

        return forward;
    }

    // A part turned around its pivot, hung on its parent at the offset of the model.
    private static Matrix4x4 Child(int part, int parent, Matrix4x4 turn, Matrix4x4 frame) =>
        turn * Matrix4x4.CreateTranslation(GormDeathBody.Pivots[part] - GormDeathBody.Pivots[parent]) * frame;

    // 0 before `from`, 1 after `to`, straight between.
    private static float Linear(float t, float from, float to) => Math.Clamp((t - from) / (to - from), 0f, 1f);

    private static float Smooth(float t, float from, float to)
    {
        var u = Linear(t, from, to);
        return u * u * (3f - (2f * u));
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
