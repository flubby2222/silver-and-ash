using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1534: where the rules put Gorm's head and where it is drawn, played tick by tick through hammer (the club free
/// or stuck), swing and throw (the hook flying its whole way or stopping early), in both phases.
/// </summary>
public class GormHeadTests(ITestOutputHelper output)
{
    // The hammer's wave reaches nobody: the club sticks. / A hook that is there in a few ticks: he ends the flight early.
    private static readonly Balance NobodyHit = Tough with { Gorm = Tough.Gorm with { ShockwaveRadius = 1f } };
    private static readonly Balance QuickHook = Tough with { Gorm = Tough.Gorm with { HookSpeed = 200f } };

    private static readonly (string Name, GormAttack Attack, float Distance, Balance? Balance)[] Attacks =
    [
        ("Hammer", GormAttack.Hammer, 3f, null),
        ("Hammer stuck", GormAttack.Hammer, 3f, NobodyHit),
        ("Swing", GormAttack.Swing, 3f, null),
        ("Throw", GormAttack.Throw, 20f, null),
        ("Throw early", GormAttack.Throw, 20f, QuickHook),
    ];

    // How far the middle of the drawn head may lie from the middle the rules take, on each axis (metres): the table is
    // made of straight lines between support points (5 cm), phase 2 shares most of them with phase 1 (5 cm more).
    private const float Tolerance = 0.1f;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_every_tick_of_an_attack_the_drawn_head_is_where_the_rules_put_it(bool phase2)
    {
        var misses = new List<string>();
        var worst = 0f;
        var ticks = 0;
        foreach (var (name, attack, distance, balance) in Attacks)
        {
            GormStrikeRun.Record(attack, phase2, distance, balance, during: run =>
            {
                var sample = run.Samples[^1];
                var gorm = run.Gorm;
                if (!InAttack(gorm, attack))
                {
                    Assert.Single(gorm.ShotBodies);
                    return;
                }

                ticks++;
                var drawn = InWorld(gorm, sample.At(GormPose.Head, Drawn.HeadMiddle));
                var head = gorm.ShotBodies[1];
                var off = Vector3.Abs(drawn - (head.Position + new Vector3(0f, head.Height / 2f, 0f)));
                var most = MathF.Max(off.X, MathF.Max(off.Y, off.Z));
                worst = MathF.Max(worst, most);
                if (most > Tolerance)
                {
                    misses.Add(FormattableString.Invariant($"{name}, {gorm.State} {gorm.StateProgress:0.000} (tick {ticks}): {most:0.00} m"));
                }

                Assert.Equal(HitZone.BossHead, gorm.ZoneAt(drawn));
            });
        }

        output.WriteLine(FormattableString.Invariant($"{ticks} ticks, the farthest apart: {worst:0.000} m"));
        Assert.True(ticks > 600, $"Only {ticks} ticks of attacks.");
        Assert.Empty(misses);
    }

    // The charge is no attack that takes his head off the top of his body - neither while he winds it up and runs, nor in
    // the rest after it. A real charge of a real Gorm in phase 2 at one player far ahead.
    [Fact]
    public void In_and_after_the_charge_he_has_only_his_round_body()
    {
        var values = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };
        var rows = Enumerable.Range(0, 25).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, 3) ? 'P' : '.').ToArray()));
        var level = LevelParser.Parse(string.Join('\n', rows));
        var player = new Player(level, new Random(0), balance: values);
        var far = new Vector3(0f, 0f, values.Gorm.ChargeMinDistance + 4f);
        var gorm = new Gorm(9, player.Position + far, new Random(1), -Vector3.UnitZ, values);
        var events = new List<GameEvent>();
        gorm.TakeDamage((gorm.MaxHealth / 2) + 1, events);
        gorm.BeginPhase2(events);
        var seen = new HashSet<GormState>();

        for (var tick = 0; tick < 20 * SimulationClock.TicksPerSecond && !seen.Contains(GormState.Recovering); tick++)
        {
            player.Tick(PlayerInput.None);
            gorm.Act(level, [player], [player.Body], events);
            if (gorm.Attack == GormAttack.Charge)
            {
                seen.Add(gorm.State);
                Assert.False(GormHeadTrack.Handles(gorm.Attack, gorm.State), $"{gorm.State} of the charge.");
                Assert.Single(gorm.ShotBodies);
            }
        }

        Assert.Contains(GormState.Charging, seen);
        Assert.Contains(GormState.Recovering, seen);
    }

    // The measurement of the check of pull request #1525: rays from a player's eyes at the drawn head, from the front
    // and from 45 degrees, 4, 8 and 12 metres away. Those that see head or jaw first are to count as head at least as
    // often as they did before the new movements (89 % from the front, 69 % from 45 degrees); those that pass the head
    // by are not to count.
    [Theory]
    [InlineData(0f, 0.89f)]
    [InlineData(45f, 0.69f)]
    [InlineData(-45f, 0.69f)]
    public void A_shot_at_the_drawn_head_counts_as_head(float degrees, float least)
    {
        var tally = new SortedDictionary<string, Tally>(StringComparer.Ordinal);
        var all = new Tally();
        foreach (var (_, attack, distance, balance) in Attacks)
        {
            foreach (var phase2 in new[] { false, true })
            {
                var tick = 0;
                GormStrikeRun.Record(attack, phase2, distance, balance, during: run =>
                {
                    if (!InAttack(run.Gorm, attack) || tick++ % 2 != 0)
                    {
                        return;
                    }

                    var key = $"{attack} {run.Gorm.State}";
                    if (!tally.TryGetValue(key, out var state))
                    {
                        tally[key] = state = new Tally();
                    }

                    Measure(run.Gorm, run.Samples[^1], degrees, [4f, 8f, 12f], state, all);
                });
            }
        }

        foreach (var (key, state) in tally)
        {
            output.WriteLine($"{key}: {state}");
        }

        output.WriteLine($"all attack ticks: {all}");
        Assert.True(all.Seen > 2000, $"Only {all.Seen} rays saw the head.");
        Assert.True(all.HeadShare >= least, $"From {degrees} degrees: {all}");
        Assert.All(tally, pair => Assert.True(pair.Value.HeadShare >= least - 0.1f, $"{pair.Key} from {degrees} degrees: {pair.Value}"));
        Assert.True(all.EmptyShare <= 0.02f, $"From {degrees} degrees rays past the head count: {all}");
    }

    private static bool InAttack(Gorm gorm, GormAttack attack) =>
        gorm.Attack == attack && gorm.State is not (GormState.Walking or GormState.Roaring);

    // A point of the drawn figure (at the origin, facing +Z) where he stands in the world.
    private static Vector3 InWorld(Gorm gorm, Vector3 point) =>
        gorm.Position + (new Vector3(gorm.Facing.Z, 0f, -gorm.Facing.X) * point.X) + new Vector3(0f, point.Y, 0f) + (gorm.Facing * point.Z);

    private sealed class Tally
    {
        public int Seen;
        public int Head;
        public int Missed;
        public int Past;
        public int PastAsHead;

        public float HeadShare => Head / (float)Math.Max(1, Seen);

        public float EmptyShare => PastAsHead / (float)Math.Max(1, Past);

        public override string ToString() => FormattableString.Invariant(
            $"{100f * HeadShare:0} % head, {100f * Missed / Math.Max(1, Seen):0} % miss ({Seen} rays); past the head {100f * EmptyShare:0.0} % head ({Past} rays)");
    }

    // Rays at a grid of points round the drawn head. One "sees" the head if head or jaw is the first of the figure it
    // meets; one is "past" it if it and its neighbours Margin away meet neither.
    private static void Measure(Gorm gorm, GormStrikeRun.Sample sample, float degrees, float[] distances, params Tally[] tallies)
    {
        const float Margin = 0.15f;
        var parts = Drawn.Parts(gorm, sample);
        var head = InWorld(gorm, sample.At(GormPose.Head, Drawn.HeadMiddle));
        var towards = Vector3.Transform(gorm.Facing, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180f));
        var across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, towards));
        foreach (var distance in distances)
        {
            var eye = gorm.Position + (towards * distance) + new Vector3(0f, BodySizes.Player.EyeHeight, 0f);
            for (var column = -6; column <= 6; column++)
            {
                for (var row = -6; row <= 6; row++)
                {
                    var target = head + (across * (column * 0.1f)) + new Vector3(0f, row * 0.1f, 0f);
                    var direction = Vector3.Normalize(target - eye);
                    var seen = Drawn.First(parts, eye, direction);
                    var past = seen is not (GormPose.Head or GormPose.Jaw) && !Drawn.Near(parts, eye, target, across, Margin);
                    if (seen is not (GormPose.Head or GormPose.Jaw) && !past)
                    {
                        continue;
                    }

                    var met = gorm.ShotBodies.Select(body => Raycast.AgainstCylinder(eye, direction, body)).Min();
                    var asHead = met is { } at && gorm.ZoneAlong(eye + (direction * at), direction, 100f) == HitZone.BossHead;
                    foreach (var tally in tallies)
                    {
                        if (past)
                        {
                            tally.Past++;
                            tally.PastAsHead += asHead ? 1 : 0;
                        }
                        else
                        {
                            tally.Seen++;
                            tally.Head += asHead ? 1 : 0;
                            tally.Missed += met is null ? 1 : 0;
                        }
                    }
                }
            }
        }
    }

    // The triangles of the model, posed.
    private static class Drawn
    {
        private static readonly IReadOnlyDictionary<string, Vector3[]> Mesh =
            GlbVertices.TrianglesOfParts(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));

        public static readonly Vector3 HeadMiddle =
            (Mesh[GormPose.Head].Aggregate(Vector3.Min) + Mesh[GormPose.Head].Aggregate(Vector3.Max)) / 2f;

        public sealed record Part(string Name, Vector3[] Corners, Vector3 Min, Vector3 Max);

        public static IReadOnlyList<Part> Parts(Gorm gorm, GormStrikeRun.Sample sample) =>
            [.. GormPose.Parts.Select(part =>
            {
                var corners = Mesh[part.Name].Select(corner => InWorld(gorm, sample.At(part.Name, corner))).ToArray();
                return new Part(part.Name, corners, corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
            })];

        // The name of the part the ray meets first, or null.
        public static string? First(IReadOnlyList<Part> parts, Vector3 origin, Vector3 direction)
        {
            var nearest = float.MaxValue;
            string? first = null;
            foreach (var part in parts)
            {
                if (Meets(part, origin, direction, nearest) is { } distance)
                {
                    nearest = distance;
                    first = part.Name;
                }
            }

            return first;
        }

        // Whether a ray `margin` beside, above or below `target` meets head or jaw.
        public static bool Near(IReadOnlyList<Part> parts, Vector3 eye, Vector3 target, Vector3 across, float margin)
        {
            var heads = parts.Where(part => part.Name is GormPose.Head or GormPose.Jaw).ToList();
            for (var column = -1; column <= 1; column++)
            {
                for (var row = -1; row <= 1; row++)
                {
                    var direction = Vector3.Normalize(target + (across * (column * margin)) + new Vector3(0f, row * margin, 0f) - eye);
                    if (heads.Any(part => Meets(part, eye, direction, float.MaxValue) is not null))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static float? Meets(Part part, Vector3 origin, Vector3 direction, float within)
        {
            if (Raycast.AgainstBox(origin, direction, part.Min, part.Max) is not { } box || box >= within)
            {
                return null;
            }

            float? nearest = null;
            for (var i = 0; i + 2 < part.Corners.Length; i += 3)
            {
                if (Triangle(origin, direction, part.Corners[i], part.Corners[i + 1], part.Corners[i + 2]) is { } distance
                    && distance < (nearest ?? within))
                {
                    nearest = distance;
                }
            }

            return nearest;
        }

        // Moeller-Trumbore, both sides.
        private static float? Triangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var p = Vector3.Cross(direction, ac);
            var det = Vector3.Dot(ab, p);
            if (MathF.Abs(det) < 1e-9f)
            {
                return null;
            }

            var from = origin - a;
            var u = Vector3.Dot(from, p) / det;
            var q = Vector3.Cross(from, ab);
            var v = Vector3.Dot(direction, q) / det;
            var t = Vector3.Dot(ac, q) / det;
            return u >= 0f && v >= 0f && u + v <= 1f && t > 0f ? t : null;
        }
    }
}
