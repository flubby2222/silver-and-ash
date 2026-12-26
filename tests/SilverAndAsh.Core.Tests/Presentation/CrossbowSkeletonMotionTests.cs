using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The movements of the crossbow skeleton in the game (issue #334), measured on the corners of the real model while it
/// really acts. The three weak points of the accepted film (issue #1538) have their own checks: the jolt when the bolt is
/// put in and in the turn round, the cloth that stuck through the legs, and the hit that was hardly to be seen.
/// </summary>
public class CrossbowSkeletonMotionTests
{
    // How much the way of a corner may change from one tick to the next, in metres. The film of issue #1538 had 0.269 at the
    // left forearm when the bolt was put in and up to 0.4 where something strikes home.
    private const float Smooth = 0.28f;
    private const float Struck = 0.42f;

    // The film of issue #1538 had 0.025.
    private const float ClothThrough = 0.01f;

    private static readonly string[] Names = [.. CrossbowSkeletonLook.Parts.Select(part => part.Name)];

    public static TheoryData<string> Scenes() => new(Films.Keys);

    // What it does in the game, one film each: played once, read by several tests.
    private static readonly Dictionary<string, Lazy<CrossbowSkeletonFilm>> Films = new()
    {
        ["lurks"] = new(() => new CrossbowSkeletonFilm(20, 20, new(20f, 0f, 30f), new(1f, 0f, 1f), Vector3.UnitZ).Go(400)),
        ["shoots"] = new(() => Duel().Go(400)),
        ["walks up"] = new(() => new CrossbowSkeletonFilm(20, 20, new(20f, 0f, 30f), new(20f, 0f, 15.5f)).Go(300)),
        ["is chased"] = new(() => new CrossbowSkeletonFilm(30, 30, new(30f, 0f, 20f), new(30f, 0f, 12f)).Go(150).Go(400, 3f).Go(200)),
        ["is cornered"] = new(() => new CrossbowSkeletonFilm(8, 8, new(14.8f, 0f, 14.8f), new(12.8f, 0f, 12.8f)).Go(120).PlayerTo(new(7f, 0f, 7f)).Go(200)),
        ["breaks off early"] = new(() => BreaksOffAt(10)),
        ["breaks off while it spans"] = new(() => BreaksOffAt(20)),
        ["breaks off with the bolt in its hand"] = new(() => BreaksOffAt(43)),
        ["breaks off while it aims"] = new(() => BreaksOffAt(56)),
    };

    [Fact]
    public void The_joints_are_those_of_the_model()
    {
        var file = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{CrossbowSkeletonLook.FileName}"))).ToDictionary(part => part.Name);
        Assert.Equal(Names.Length, CrossbowSkeletonBones.Pivots.Count);
        for (var i = 0; i < Names.Length; i++)
        {
            Assert.True(Vector3.Distance(file[Names[i]].Pivot, CrossbowSkeletonBones.Pivots[i]) < 0.0005f, $"{Names[i]}: {file[Names[i]].Pivot} in the file, {CrossbowSkeletonBones.Pivots[i]} here.");
        }
    }

    [Fact]
    public void At_rest_every_part_stands_as_in_the_file()
    {
        var bones = new BonePlacement[Names.Length];
        var missing = CrossbowSkeletonBones.Solve(
            CrossbowSkeletonActs.Ready, new(CrossbowSkeletonBones.Pivots[CrossbowSkeletonBones.FootLeft], 0f, 0f),
            new(CrossbowSkeletonBones.Pivots[CrossbowSkeletonBones.FootRight], 0f, 0f), bones);
        Assert.Equal(0f, missing, 0.001f);
        foreach (var part in Enumerable.Range(0, Names.Length).Where(part => Names[part] is not ("sehne_r" or "sehne_l" or "bolzen")))
        {
            foreach (var corner in CrossbowSkeletonFilm.Corners[part])
            {
                Assert.True(Vector3.Distance(bones[part].Of(corner), corner + CrossbowSkeletonBones.Pivots[part]) < 0.003f, $"{Names[part]} stands {bones[part]}.");
            }
        }
    }

    [Fact]
    public void Its_scenes_show_every_state()
    {
        var seen = Films.Values.SelectMany(film => film.Value.Frames).Select(frame => frame.State).ToHashSet();
        Assert.Equal(Enum.GetValues<CrossbowSkeletonState>().ToHashSet(), seen);
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Nothing_jumps(string scene) => AssertSmooth(Films[scene].Value.Frames);

    [Theory]
    [MemberData(nameof(Scenes))]
    public void A_foot_that_carries_weight_stays_where_it_is(string scene)
    {
        var frames = Films[scene].Value.Frames;
        for (var t = 1; t < frames.Count; t++)
        {
            for (var foot = 0; foot < 2; foot++)
            {
                if (frames[t].Feet[foot].Stands && frames[t - 1].Feet[foot].Stands)
                {
                    Assert.True(Vector3.Distance(frames[t].Feet[foot].Ankle, frames[t - 1].Feet[foot].Ankle) < 0.0005f, $"Foot {foot} slides at tick {t} ({Tick(frames[t])}).");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void No_limb_is_too_short_and_nothing_sinks_into_the_floor(string scene)
    {
        foreach (var frame in Films[scene].Value.Frames)
        {
            Assert.True(frame.Missing < 0.005f, $"{frame.Missing:F3} m are missing at {Tick(frame)}.");
            var lowest = Enumerable.Range(0, Names.Length).Where(part => frame.Bones[part].IsThere).Min(part => CrossbowSkeletonFilm.Corners[part].Min(corner => frame.Bones[part].Of(corner).Y));
            Assert.True(lowest > -0.015f, $"{lowest:F3} m at {Tick(frame)}.");
        }
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void No_leg_bone_sticks_through_the_cloth(string scene)
    {
        foreach (var frame in Films[scene].Value.Frames)
        {
            foreach (var (cloth, outwards) in new[] { ("schurz", Vector3.UnitZ), ("lappen_r", -Vector3.UnitX), ("lappen_l", Vector3.UnitX) })
            {
                var through = Through(frame.Bones, Array.IndexOf(Names, cloth), outwards);
                Assert.True(through < ClothThrough, $"{through * 1000f:F0} mm through {cloth} at {Tick(frame)}.");
            }
        }
    }

    [Fact]
    public void The_bolt_comes_from_the_quiver_into_the_groove()
    {
        var frames = Films["shoots"].Value.Frames.Where(frame => frame.State == CrossbowSkeletonState.Announcing).Take(60).ToList();
        var bolt = Array.IndexOf(Names, "bolzen");
        var first = frames.FindIndex(frame => frame.Bones[bolt].IsThere);
        Assert.InRange(first, 30, 45);
        Assert.All(frames.Skip(first), frame => Assert.True(frame.Bones[bolt].IsThere));
        Assert.True(Middle(frames[first]).Y > 1.2f, "It starts at the shoulder, where the quiver is.");

        // At the end it lies on the crossbow and moves with it.
        var (bow, last) = (Array.IndexOf(Names, "armbrust"), frames[^1]);
        Assert.True(Quaternion.Dot(last.Bones[bolt].Turn, last.Bones[bow].Turn) is > 0.9999f or < -0.9999f);
        var lies = CrossbowSkeletonBones.Pivots[bolt] - CrossbowSkeletonBones.Pivots[bow];
        Assert.True(Vector3.Distance(last.Bones[bow].Of(lies), last.Bones[bolt].Place) < 0.002f);

        static Vector3 Middle(CrossbowSkeletonFilm.Frame frame) => frame.Bones[14].Of(CrossbowBolts.Middle - CrossbowSkeletonBones.Pivots[14]);
    }

    [Fact]
    public void After_the_shot_the_crossbow_is_empty_and_the_string_loose()
    {
        var frames = Films["shoots"].Value.Frames;
        var shot = frames.FindIndex(frame => frame.Events.OfType<CrossbowSkeletonShot>().Any());
        Assert.True(frames[shot - 1].Bones[14].IsThere);
        Assert.False(frames[shot].Bones[14].IsThere);

        // Drawn, half the string is longer than loose: it reaches back to the nut.
        Assert.True(frames[shot - 1].Bones[12].Stretch.X > 1.05f);
        Assert.Equal(1f, frames[shot + 20].Bones[12].Stretch.X, 0.005f);
    }

    [Fact]
    public void When_it_breaks_off_the_bolt_falls_to_the_floor_and_stays_there()
    {
        var frames = Films["breaks off while it aims"].Value.Frames;
        var broke = frames.FindIndex(frame => frame.State == CrossbowSkeletonState.BreakingOff);
        var fall = frames.Skip(broke).TakeWhile(frame => frame.Bones[14].IsThere).Select(frame => frame.Bones[14].Place).ToList();
        Assert.InRange(fall.Count, 60, 100);
        Assert.InRange(fall[^1].Y, 0f, 0.05f);
        Assert.Equal(fall[^20], fall[^1]);
        for (var i = 1; i < fall.Count; i++)
        {
            Assert.True(fall[i].Y <= fall[i - 1].Y + 0.0001f);
        }
    }

    [Theory]
    [InlineData(CrossbowSkeletonState.Ready)]
    [InlineData(CrossbowSkeletonState.Announcing)]
    [InlineData(CrossbowSkeletonState.Settling)]
    public void A_hit_is_plain_to_see_and_does_not_jump(CrossbowSkeletonState state)
    {
        CrossbowSkeletonFilm Until() => Duel().Go(400, until: frame => frame.State == state && frame.StateTicks == 20 && frame.Position.Z > 0f);
        var calm = Until().Go(40).Frames;
        var hit = Until().Hit(1).Go(40).Frames;
        Assert.Equal(calm.Select(frame => frame.State), hit.Select(frame => frame.State));     // it goes on with what it does

        var skull = Array.IndexOf(Names, "schaedel");
        var thrown = calm.Zip(hit).Max(pair => Vector3.Distance(Highest(pair.First), Highest(pair.Second)));
        Assert.True(thrown > 0.2f, $"The skull is only thrown {thrown:F2} m.");
        Assert.True(Vector3.Distance(Highest(calm[^1]), Highest(hit[^1])) < 0.02f, "It is over.");

        // Most of that way is the chest's: the skull itself is thrown back on its neck as well.
        var nod = calm.Zip(hit).Max(pair => Degrees(OnTheChest(pair.First), OnTheChest(pair.Second)));
        Assert.True(nod > 25f, $"The skull only nods by {nod:F0} degrees.");
        AssertSmooth(hit, hitAt: [calm.Count - 40]);

        Vector3 Highest(CrossbowSkeletonFilm.Frame frame) => frame.Bones[skull].Of(new Vector3(0f, 0.12f, 0.05f));

        Quaternion OnTheChest(CrossbowSkeletonFilm.Frame frame) =>
            Quaternion.Conjugate(frame.Bones[Array.IndexOf(Names, "brust")].Turn) * frame.Bones[skull].Turn;

        static float Degrees(Quaternion a, Quaternion b) => 2f * MathF.Acos(MathF.Min(1f, MathF.Abs(Quaternion.Dot(a, b)))) * 180f / MathF.PI;
    }

    [Fact]
    public void Several_hits_in_a_row_do_not_make_it_jump() =>
        AssertSmooth(Duel().Go(80).Hit(1).Go(6).Hit(1).Go(6).Hit(1).Go(60).Hit(1).Go(60).Frames, hitAt: [80, 86, 92, 152]);

    [Fact]
    public void It_falls_apart_out_of_its_last_posture_and_lies_as_the_table_says()
    {
        var frames = Duel().Go(50).Hit(9999).Go(SkeletonEnd).Frames;
        var dies = 50;
        AssertSmooth(frames, dies + 3);
        for (var part = 0; part < Names.Length; part++)
        {
            Assert.True(!frames[dies].Bones[part].IsThere || Vector3.Distance(frames[dies].Bones[part].Place, frames[dies - 1].Bones[part].Place) < 0.15f, $"{Names[part]} jumps.");
        }

        // At the end the parts lie flat on the floor, where it fell, and rest.
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        for (var part = 0; part < Names.Length; part++)
        {
            var lies = CrossbowSkeletonFilm.Fall.At(CrossbowSkeletonFilm.Fall.Ticks - 1, part);
            Assert.True(Vector3.Distance(Vector3.Transform(lies.Place, turn) + frames[^1].Position, frames[^1].Bones[part].Place) < 0.01f, $"{Names[part]} lies elsewhere.");
            Assert.InRange(frames[^1].Bones[part].Place.Y, -0.01f, 0.4f);
        }

        Assert.Equal(frames[^2].Bones, frames[^1].Bones);
    }

    [Fact]
    public void Shot_while_it_runs_away_it_does_not_stand_up_straight_before_it_falls()
    {
        var film = new CrossbowSkeletonFilm(30, 30, new(30f, 0f, 20f), new(30f, 0f, 12f))
            .Go(400, 3f, until: frame => frame.State == CrossbowSkeletonState.Evading && frame.StateTicks == 40);
        var dies = film.Frames.Count;
        Assert.Equal(CrossbowSkeletonState.Evading, film.Frames[^1].State);
        var frames = film.Hit(9999).Go(SkeletonEnd).Frames;
        AssertSmooth(frames, dies + 3);

        var skull = Array.IndexOf(Names, "schaedel");
        var risen = frames.Skip(dies).Max(frame => frame.Bones[skull].Place.Y) - frames[dies - 1].Bones[skull].Place.Y;
        Assert.True(risen < 0.2f, $"Its skull rises by {risen:F2} m.");
    }

    [Fact]
    public void A_table_that_is_none_is_refused()
    {
        var table = File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{SkeletonFall.FileName}"));
        Assert.Equal(91, SkeletonFall.Read(table).Ticks);
        Assert.Throws<InvalidDataException>(() => SkeletonFall.Read([]));
        Assert.Throws<InvalidDataException>(() => SkeletonFall.Read("GLB1"u8));
        Assert.Throws<InvalidDataException>(() => SkeletonFall.Read(table.AsSpan(0, table.Length - 1)));
        Assert.Throws<InvalidDataException>(() => SkeletonFall.Read(table.AsSpan(0, 200)));
        table[4]--;
        Assert.Throws<InvalidDataException>(() => SkeletonFall.Read(table));
    }

    private const int SkeletonEnd = 110;

    private static CrossbowSkeletonFilm Duel() => new(20, 20, new(20f, 0f, 20f), new(20f, 0f, 12f));

    // A player suddenly stands before it in that tick of its spanning.
    private static CrossbowSkeletonFilm BreaksOffAt(int tick) => new CrossbowSkeletonFilm(30, 30, new(30f, 0f, 20f), new(30f, 0f, 12f))
        .Go(200, 0f, frame => frame.State == CrossbowSkeletonState.Announcing && frame.StateTicks == tick).PlayerTo(new(30f, 0f, 16.5f)).Go(150);

    // Where something strikes home: the foot in the stirrup, the string that locks, the recoil, the shot given up, the start of running away.
    private static bool StrikesHome(CrossbowSkeletonFilm.Frame frame) => frame.State switch
    {
        CrossbowSkeletonState.Announcing => frame.StateTicks is (>= 11 and <= 16) or (>= 30 and <= 35),
        CrossbowSkeletonState.Settling => frame.StateTicks < 7,
        CrossbowSkeletonState.BreakingOff => true,
        CrossbowSkeletonState.Evading => frame.StateTicks < 4,
        _ => false,
    };

    private static void AssertSmooth(IReadOnlyList<CrossbowSkeletonFilm.Frame> frames, int? until = null, params int[] hitAt)
    {
        for (var t = 2; t < (until ?? frames.Count); t++)
        {
            var most = StrikesHome(frames[t]) || hitAt.Any(at => t >= at && t < at + 8) ? Struck : Smooth;
            for (var part = 0; part < Names.Length; part++)
            {
                var (now, before, beforeThat) = (frames[t].Bones[part], frames[t - 1].Bones[part], frames[t - 2].Bones[part]);
                if (!now.IsThere || !before.IsThere || !beforeThat.IsThere)
                {
                    continue;
                }

                var jolt = CrossbowSkeletonFilm.Corners[part].Max(corner => (now.Of(corner) - (2f * before.Of(corner)) + beforeThat.Of(corner)).Length());
                Assert.True(jolt < most, $"{Names[part]} jolts by {jolt * 1000f:F0} mm at tick {t} ({Tick(frames[t])}).");
            }
        }
    }

    // How far a leg bone stands out in front of the cloth, in metres: seen along `outwards`, over the area the cloth covers.
    private static float Through(BonePlacement[] bones, int cloth, Vector3 outwards)
    {
        var across = outwards.Z != 0f ? Vector3.UnitX : Vector3.UnitZ;
        var triangles = CrossbowSkeletonFilm.Triangles[cloth];
        var back = Quaternion.Conjugate(bones[cloth].Turn);
        var worst = -1f;
        foreach (var leg in new[] { "oberschenkel_r", "schienbein_r", "oberschenkel_l", "schienbein_l" }.Select(name => Array.IndexOf(Names, name)))
        {
            var corners = CrossbowSkeletonFilm.Triangles[leg];
            for (var i = 0; i < corners.Length; i++)
            {
                var next = corners[(i / 3 * 3) + ((i + 1) % 3)];
                foreach (var corner in new[] { corners[i], (corners[i] + next) / 2f })
                {
                    var point = Vector3.Transform(bones[leg].Of(corner) - bones[cloth].Place, back);
                    if (Outermost(triangles, new Vector2(Vector3.Dot(point, across), point.Y), across, outwards) is { } outside)
                    {
                        worst = MathF.Max(worst, Vector3.Dot(point, outwards) - outside);
                    }
                }
            }
        }

        return worst;
    }

    // The outer side of the cloth at this place; null beside it.
    private static float? Outermost(Vector3[] triangles, Vector2 at, Vector3 across, Vector3 outwards)
    {
        float? outermost = null;
        for (var i = 0; i < triangles.Length; i += 3)
        {
            var (a, b, c) = (Flat(triangles[i]), Flat(triangles[i + 1]), Flat(triangles[i + 2]));
            var area = ((b.Y - c.Y) * (a.X - c.X)) + ((c.X - b.X) * (a.Y - c.Y));
            if (MathF.Abs(area) < 1e-8f)
            {
                continue;
            }

            var u = (((b.Y - c.Y) * (at.X - c.X)) + ((c.X - b.X) * (at.Y - c.Y))) / area;
            var v = (((c.Y - a.Y) * (at.X - c.X)) + ((a.X - c.X) * (at.Y - c.Y))) / area;
            if (u >= 0f && v >= 0f && u + v <= 1f)
            {
                var here = (u * Vector3.Dot(triangles[i], outwards)) + (v * Vector3.Dot(triangles[i + 1], outwards)) + ((1f - u - v) * Vector3.Dot(triangles[i + 2], outwards));
                outermost = MathF.Max(outermost ?? here, here);
            }
        }

        return outermost;

        Vector2 Flat(Vector3 corner) => new(Vector3.Dot(corner, across), corner.Y);
    }

    private static string Tick(CrossbowSkeletonFilm.Frame frame) => $"{frame.State} {frame.StateTicks}";
}
