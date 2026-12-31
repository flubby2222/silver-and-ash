using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The wound of the crypt warden (issue #1802) counts where it is drawn: the rules' torso against the one of the picture, tick by
/// tick through everything he does, and rays from a player's eye at the drawn triangles against the zone the rules give a shot.
/// </summary>
public class WardenWoundPictureTests(ITestOutputHelper output)
{
    private const int Torso = 0;

    // The longest hit-stop of a blow, in whole ticks (HitStop: up to 0.115 s).
    private const int HoldTicks = 7;

    private static readonly IReadOnlyDictionary<string, Vector3[]> Wound = GlbVertices.TrianglesOfParts(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenWoundLook.FileName)));
    private static readonly IReadOnlyDictionary<string, Vector3[]> Figure = GlbVertices.TrianglesOfParts(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenLook.FileName)));

    /// <summary>What he does, and the ticks of it to look at.</summary>
    public static TheoryData<string> Films => ["guard", "blow", "ring", "call", "call broken off", "shot", "rifle", "blade", "heavy axe", "whip", "knives", "shot from behind", "axe from behind", "shot while he draws back", "enemy flown into him"];

    [Fact]
    public void The_joints_the_rules_know_are_those_of_the_model()
    {
        Assert.Equal(WardenRecoilPlay.Pivots.Length, WardenWound.RestJoints.Count);
        for (var part = 0; part < WardenRecoilPlay.Pivots.Length; part++)
        {
            Assert.True(Vector3.Distance(WardenRecoilPlay.Pivots[part], WardenWound.RestJoints[part]) < 0.0005f, $"{CryptWardenLook.Parts[part].Name}: {WardenRecoilPlay.Pivots[part]}");
        }

        // The add-on hangs on the pivot of the torso.
        Assert.All(GlbScene.Read(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenWoundLook.FileName))), part => Assert.Equal(WardenWound.RestJoints[Torso], part.Pivot));
    }

    [Theory]
    [MemberData(nameof(Films))]
    public void The_wound_of_the_rules_goes_with_the_drawn_one(string film)
    {
        var (farthest, sum, frames, way, behind) = (0f, 0f, 0, 0f, 0f);
        Vector3? rest = null;
        var ruled = new List<Vector3>();
        foreach (var play in Play(film))
        {
            var drawn = Vector3.Transform(WardenWound.Middle, Drawn(play)[Torso]);
            var apart = Vector3.Distance(drawn, play.Warden.WoundMiddle);
            var own = Vector3.Transform(WardenWound.Middle, Drawn(play)[Torso] * Inverse(Place(play.Warden)));
            ruled.Add(Vector3.Transform(play.Warden.WoundMiddle, Inverse(Place(play.Warden))));
            behind = MathF.Max(behind, OffTheWay(own, ruled.TakeLast(HoldTicks + 1).ToList()));
            rest ??= own;
            way = MathF.Max(way, Vector3.Distance(own, rest.Value));
            (farthest, sum, frames) = (MathF.Max(farthest, apart), sum + apart, frames + 1);
        }

        output.WriteLine($"{film}: {frames} Bilder, Wunde wandert {way * 100f:0.0} cm, Abstand Regel zu Bild im Mittel {sum / frames * 100f:0.00} cm, hoechstens {farthest * 100f:0.0} cm; neben dem Weg der letzten {HoldTicks} Ticks hoechstens {behind * 100f:0.00} cm");

        // The hit-stop of the player who struck holds his own picture for a moment (the axe, the whip): then it shows where the wound
        // was at most so many ticks ago. Only the recoil holds: while he takes his staff back at the same time (the axe from behind),
        // the picture shows a mix of both that the rules never had. Everywhere else both are the same.
        Assert.True(behind < (film == "axe from behind" ? 0.04f : 0.01f), $"{film}: {behind} m off its way");
        if (!film.Contains("axe", StringComparison.Ordinal) && film is not ("whip" or "blade"))
        {
            Assert.True(farthest < 0.001f, $"{film}: {farthest} m");
        }
    }

    // How far a point is from the way through the others.
    private static float OffTheWay(Vector3 point, List<Vector3> way)
    {
        var nearest = Vector3.Distance(point, way[^1]);
        for (var i = 1; i < way.Count; i++)
        {
            var step = way[i] - way[i - 1];
            var share = step.LengthSquared() < 1e-12f ? 0f : Math.Clamp(Vector3.Dot(point - way[i - 1], step) / step.LengthSquared(), 0f, 1f);
            nearest = MathF.Min(nearest, Vector3.Distance(point, way[i - 1] + (share * step)));
        }

        return nearest;
    }

    [Theory]
    [MemberData(nameof(Films))]
    public void What_a_player_sees_glow_is_what_he_hits(string film)
    {
        var (glowing, taken, counted, beside, farthest) = (0, 0, 0, 0, 0f);
        var warded = 0;
        var frame = 0;
        foreach (var play in Play(film))
        {
            if (frame++ % 9 != 0)
            {
                continue;
            }

            var triangles = Triangles(play);
            warded += Look(play, triangles, 55f).Concat(Look(play, triangles, -55f)).Count(ray => ray.Glows);
            foreach (var degrees in new[] { 120f, 150f, 180f, 210f, 240f })
            {
                var rays = Look(play, triangles, degrees);
                glowing += rays.Count(ray => ray.Glows);
                taken += rays.Count(ray => ray.Glows && ray.Counts);
                counted += rays.Count(ray => ray.Counts);
                foreach (var miss in rays.Where(ray => ray.Counts && !ray.Wound && rays.Any(other => other.Wound)))
                {
                    beside++;
                    farthest = MathF.Max(farthest, rays.Where(ray => ray.Wound).Min(ray => Vector2.Distance(ray.At, miss.At)));
                }
            }
        }

        output.WriteLine($"{film}: {glowing} Strahlen auf der Glut, davon {100f * taken / glowing:0.0} % Treffer; {counted} Trefferstrahlen, {100f * beside / counted:0} % neben der gezeichneten Wunde (Rand, Rippen, Pfahl, Glut), hoechstens {farthest * 100f:0} cm daneben; {warded} Strahlen sehen die Glut von schraeg vorn (55 Grad), wo die Ruestung abwehrt");
        Assert.True(glowing > 100, "Seen at all - else the test proves nothing.");
        Assert.True(taken >= 0.97f * glowing, $"{film}: {taken} of {glowing}");

        // Three rays of the net to the side and one up: beside the edge of the hollow, never a hand further.
        Assert.True(farthest < 0.16f, $"{film}: {farthest}");
    }

    [Theory]
    [MemberData(nameof(Films))]
    public void From_before_his_chest_no_look_counts_whatever_he_does(string film)
    {
        // His chest turns away from where he goes when he draws back; whom he faces with his armour, that is the guard's business
        // (CryptWardenWoundTests).
        var frame = 0;
        foreach (var play in Play(film))
        {
            if (frame++ % 9 != 0)
            {
                continue;
            }

            foreach (var degrees in new[] { -60f, -30f, 0f, 30f, 60f })
            {
                var chest = play.Warden.ChestFacing;
                var turned = degrees + ((MathF.Atan2(chest.X, chest.Z) - MathF.Atan2(play.Warden.Facing.X, play.Warden.Facing.Z)) * 180f / MathF.PI);
                Assert.DoesNotContain(Look(play, [], turned), ray => ray.Counts);
            }
        }
    }

    private readonly record struct Ray(Vector2 At, bool Glows, bool Wound, bool Counts);

    // From three metres away and the height of a player's eyes, degrees off his front: a net of rays over the glow and round it.
    private static List<Ray> Look(WardenRecoilPlay play, List<(Vector3 A, Vector3 B, Vector3 C, int What)> triangles, float degrees)
    {
        var warden = play.Warden;
        var eye = warden.ShownPosition + new Vector3(0f, 1.6f, 0f) + (3f * Vector3.Transform(warden.Facing, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f)));
        var middle = Vector3.Transform(WardenWound.Middle, Drawn(play)[Torso]);
        var ahead = Vector3.Normalize(middle - eye);
        var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY));
        var up = Vector3.Cross(right, ahead);
        var near = triangles.Where(triangle => Vector3.Cross(((triangle.A + triangle.B + triangle.C) / 3f) - eye, ahead).Length() < 0.8f).ToList();
        var rays = new List<Ray>();
        for (var y = -6; y <= 6; y++)
        {
            for (var x = -6; x <= 6; x++)
            {
                var at = new Vector2(x, y) * 0.05f;
                var direction = Vector3.Normalize(middle + (at.X * right) + (at.Y * up) - eye);
                var (nearest, seen) = (float.MaxValue, 0);
                foreach (var (a, b, c, what) in near)
                {
                    if (Meets(eye, direction, a, b, c) is { } distance && distance < nearest)
                    {
                        (nearest, seen) = (distance, what);
                    }
                }

                // As GameWorld.FirePellet asks it.
                var counts = Raycast.AgainstCylinder(eye, direction, warden.Body) is { } body
                    && warden.ZoneAlong(eye + (direction * body), direction, 20f) == HitZone.Wound;
                rays.Add(new Ray(at, seen == 2, seen > 0, counts));
            }
        }

        return rays;
    }

    private static float? Meets(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
    {
        var (ab, ac) = (b - a, c - a);
        var p = Vector3.Cross(direction, ac);
        var det = Vector3.Dot(ab, p);
        if (MathF.Abs(det) < 1e-9f)
        {
            return null;
        }

        var s = origin - a;
        var u = Vector3.Dot(s, p) / det;
        var q = Vector3.Cross(s, ab);
        var v = Vector3.Dot(direction, q) / det;
        return u >= 0f && v >= 0f && u + v <= 1f && Vector3.Dot(ac, q) / det is > 0f and var distance ? distance : null;
    }

    // What: 0 the figure, 1 the edge, the ribs and the stake of the wound, 2 its glow.
    private static List<(Vector3 A, Vector3 B, Vector3 C, int What)> Triangles(WardenRecoilPlay play)
    {
        var drawn = Drawn(play);
        var all = new List<(Vector3, Vector3, Vector3, int)>();
        for (var part = 0; part < drawn.Length; part++)
        {
            Add(Figure[CryptWardenLook.Parts[part].Name], drawn[part], 0);
        }

        Add(Wound[CryptWardenWoundLook.Mark], drawn[Torso], 1);
        Add(Wound[CryptWardenWoundLook.Core], drawn[Torso], 2);
        return all;

        void Add(Vector3[] corners, Matrix4x4 frame, int what)
        {
            for (var i = 0; i < corners.Length; i += 3)
            {
                all.Add((Vector3.Transform(corners[i], frame), Vector3.Transform(corners[i + 1], frame), Vector3.Transform(corners[i + 2], frame), what));
            }
        }
    }

    // As ModelCryptWardenView draws him.
    private static Matrix4x4[] Drawn(WardenRecoilPlay play)
    {
        var frames = new Matrix4x4[CryptWardenLook.Parts.Count];
        CryptWardenSwing.Pose(play.Reactions.FilmOf(play.Warden), WardenRecoilPlay.Pivots, frames);
        WardenRecoilPose.Apply(play.Recoil, WardenRecoilPlay.Pivots, frames);
        var place = play.Recoil.Under(play.Reactions.Of(play.Warden.Id)).Jerk * Place(play.Warden);
        return [.. frames.Select(frame => frame * place)];
    }

    private static Matrix4x4 Place(CryptWarden warden) =>
        Matrix4x4.CreateRotationY(MathF.Atan2(warden.Facing.X, warden.Facing.Z)) * Matrix4x4.CreateTranslation(warden.ShownPosition);

    private static Matrix4x4 Inverse(Matrix4x4 matrix) => Matrix4x4.Invert(matrix, out var inverse) ? inverse : throw new InvalidOperationException();

    // Every film in a real world; the play is handed out after every tick of the part that matters.
    private static IEnumerable<WardenRecoilPlay> Play(string film)
    {
        var play = new WardenRecoilPlay(blows: film is "blow" or "ring" or "shot while he draws back" || film.EndsWith("behind", StringComparison.Ordinal), calls: film.StartsWith("call", StringComparison.Ordinal));
        var ticks = 60;
        switch (film)
        {
            case "blow":
                play.Until(CryptWardenState.WindingUp);
                ticks = 160;
                break;
            case "ring":
                play.Until(CryptWardenState.WindingUpRing);
                ticks = 130;
                break;
            case "call":
                play.Until(CryptWardenState.WindingUpSummon);
                ticks = 200;
                break;
            case "call broken off":
                play.Until(CryptWardenState.WindingUpSummon);
                for (var tick = 0; tick < 70; tick++)
                {
                    play.Tick();
                    yield return play;
                }

                play.World.ApplyStatus(play.Warden, StatusKind.Stun, play.World.Player);
                break;
            case "shot":
                play.Attack();
                break;
            case "shot while he draws back":
                // He takes no pose then: only the jerk shows.
                play.Until(CryptWardenState.WindingUp);
                play.Attack();
                break;
            case "rifle":
                play.World.Player.Equip(0, WeaponKind.Rifle);
                play.Attack();
                break;
            case "knives":
                play.World.Player.Equip(0, WeaponKind.ThrowingKnives);
                play.Attack();
                break;
            case "blade":
                play.World.Player.PlaceAt(play.Warden.Position + (1.6f * play.Warden.Facing));
                play.Swing();
                break;
            case "heavy axe":
                play.World.Player.PlaceAt(play.Warden.Position + (1.6f * play.Warden.Facing));
                play.World.Player.EquipMelee(WeaponKind.HuntersAxe);
                play.Swing(held: 60);
                break;
            case "whip":
                play.World.Player.EquipMelee(WeaponKind.Whip);
                play.Swing();
                break;
            case "shot from behind":
            case "axe from behind":
                // He does not turn while he recovers from his blow.
                play.Until(CryptWardenState.Recovering);
                play.World.Player.PlaceAt(play.Warden.Position - (1.6f * play.Warden.Facing));
                if (film.StartsWith("axe", StringComparison.Ordinal))
                {
                    play.World.Player.EquipMelee(WeaponKind.HuntersAxe);
                    play.Swing();
                }
                else
                {
                    play.Attack();
                }

                ticks = 50;
                break;
            case "enemy flown into him":
                play.Warden.Wound.Jolted();
                play.Reactions.OnEvent(new CryptWardenHit(play.Warden.Id, 1));
                break;
        }

        yield return play;
        for (var tick = 0; tick < ticks; tick++)
        {
            play.Tick();
            yield return play;
        }
    }
}
