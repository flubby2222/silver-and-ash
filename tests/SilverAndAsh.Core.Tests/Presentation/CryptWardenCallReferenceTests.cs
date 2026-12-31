using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The film of the call (issue #1567) stays as it is drawn on the pictures the verdict is given on: at its keys, between them
/// - there the slopes of the curves and the tremor count, too - and where a broken call gives way. If the picture is changed
/// on purpose, these numbers change with it.
/// </summary>
public class CryptWardenCallReferenceTests
{
    // Head, the bones and hands of both arms, the lantern: enough to feel the trunk, both elbows and the way the staff points.
    private static readonly string[] Parts = ["head", "forearm_l", "hand_l", "forearm_r", "hand_r", "lantern"];

    // A point off the pivot of a part, so that its turn shows as well as its place.
    private static readonly Vector3 Point = new(0.2f, 0.2f, 0.2f);

    // Written down from the code on 2026-12-30 (the picture of commit 846bdc7c4): where that point of each part is, in metres.
    private static readonly Dictionary<WardenFilm, Vector3[]> Reference = new()
    {
        [new(12f, 0f, 0f)] = [new(0.3066f, 2.1355f, 0.3996f), new(-0.3805f, 1.5508f, 0.4500f), new(-0.3722f, 1.3572f, 0.7468f), new(1.0104f, 1.5186f, 0.2305f), new(1.0959f, 1.3673f, 0.6502f), new(1.2107f, 2.1216f, 0.7955f)],
        [new(50f, 0f, 0f)] = [new(0.7388f, 1.9560f, 0.1305f), new(0.2336f, 1.5678f, 0.4744f), new(0.5051f, 1.6043f, 0.6992f), new(1.3550f, 1.2363f, -0.5533f), new(1.6269f, 1.2995f, -0.0049f), new(2.2840f, 1.6648f, -0.1999f)],
        [new(63f, 0f, 0f)] = [new(-0.2971f, 1.9745f, 0.7357f), new(-0.8292f, 1.1229f, 0.1206f), new(-0.9205f, 0.7879f, 0.0499f), new(-0.0179f, 1.7240f, 1.1350f), new(-0.1212f, 1.5210f, 1.6388f), new(-0.7794f, 1.8063f, 1.9364f)],
        [new(90f, 0f, 0f)] = [new(-0.4018f, 1.7655f, 0.7674f), new(-0.8612f, 1.0039f, 0.0050f), new(-0.9593f, 0.6810f, -0.1033f), new(-0.0592f, 1.5392f, 1.0267f), new(-0.2252f, 1.3073f, 1.5251f), new(-0.9781f, 1.4514f, 1.6501f)],
        [new(0f, 5f, 1f)] = [new(0.2000f, 2.1304f, 0.4445f), new(-0.4972f, 1.4913f, 0.2903f), new(-0.5112f, 1.2276f, 0.5267f), new(0.9043f, 1.5343f, 0.2977f), new(0.9290f, 1.3300f, 0.6676f), new(0.9441f, 2.0704f, 0.9015f)],
        [new(0f, 10f, 1f)] = [new(0.2000f, 2.0445f, 0.5471f), new(-0.5174f, 1.4582f, 0.2372f), new(-0.5272f, 1.1646f, 0.4355f), new(0.9383f, 1.5511f, 0.2448f), new(0.9712f, 1.2928f, 0.6177f), new(1.0110f, 1.9895f, 0.9586f)],
        [new(0f, 16f, 1f)] = [new(0.2000f, 1.9023f, 0.6595f), new(-0.5366f, 1.4341f, 0.2031f), new(-0.5322f, 1.1138f, 0.3547f), new(0.9541f, 1.5735f, 0.2211f), new(0.9967f, 1.2635f, 0.5749f), new(1.0627f, 1.9110f, 0.9985f)],
        [new(0f, 22f, 1f)] = [new(0.2000f, 1.8035f, 0.7196f), new(-0.5505f, 1.4105f, 0.2009f), new(-0.5390f, 1.0712f, 0.3026f), new(0.9571f, 1.5943f, 0.2436f), new(1.0229f, 1.2491f, 0.5467f), new(1.1069f, 1.8660f, 1.0110f)],
        [new(0f, 31f, 1f)] = [new(0.2000f, 1.9590f, 0.5892f), new(-0.5857f, 1.5640f, 0.0453f), new(-0.6102f, 1.3598f, 0.3339f), new(0.9531f, 1.8063f, 0.1435f), new(1.1095f, 1.5573f, 0.6231f), new(1.0684f, 2.2201f, 1.0258f)],
        [new(0f, 40f, 1f)] = [new(0.2000f, 2.1581f, 0.3347f), new(-0.6575f, 1.6067f, 0.1564f), new(-0.7023f, 1.7307f, 0.4854f), new(0.9157f, 2.0283f, 0.0401f), new(1.1303f, 2.1090f, 0.6437f), new(0.8921f, 2.7880f, 0.9360f)],
        [new(0f, 46f, 1f)] = [new(0.2000f, 2.2418f, 0.1543f), new(-0.6380f, 1.8264f, 0.1975f), new(-0.7077f, 2.0946f, 0.4185f), new(0.7303f, 2.1458f, -0.1250f), new(1.0048f, 2.5641f, 0.2919f), new(0.6488f, 3.2216f, 0.5019f)],
        [new(0f, 52f, 1f)] = [new(0.2000f, 2.2767f, 0.0427f), new(-0.5694f, 2.0573f, 0.1945f), new(-0.6981f, 2.3658f, 0.3122f), new(0.5689f, 2.2547f, -0.1750f), new(0.8704f, 2.7527f, -0.0050f), new(0.3949f, 3.3524f, 0.1271f)],
        [new(0f, 57f, 1f)] = [new(0.2000f, 2.2580f, 0.1010f), new(-0.5845f, 2.0316f, 0.2240f), new(-0.7171f, 2.3358f, 0.3486f), new(0.5870f, 2.2378f, -0.1456f), new(0.8858f, 2.7287f, 0.0261f), new(0.3951f, 3.3149f, 0.1633f)],
        [new(0f, 62f, 1f)] = [new(0.2000f, 2.2364f, 0.1588f), new(-0.6004f, 1.9987f, 0.2497f), new(-0.7334f, 2.2990f, 0.3827f), new(0.6055f, 2.2171f, -0.1190f), new(0.9045f, 2.7026f, 0.0565f), new(0.4084f, 3.2829f, 0.1989f)],
        [new(0f, 80f, 1f)] = [new(0.2023f, 2.2375f, 0.1527f), new(-0.5979f, 2.0006f, 0.2464f), new(-0.7298f, 2.3018f, 0.3786f), new(0.6028f, 2.2167f, -0.1224f), new(0.9011f, 2.7048f, 0.0521f), new(0.4067f, 3.2868f, 0.1941f)],
        [new(0f, 91f, 1f)] = [new(0.2040f, 2.2393f, 0.1435f), new(-0.5945f, 2.0109f, 0.2451f), new(-0.7306f, 2.3119f, 0.3734f), new(0.5997f, 2.2197f, -0.1260f), new(0.9005f, 2.7075f, 0.0442f), new(0.4088f, 3.2919f, 0.1850f)],
        [new(0f, 104f, 1f)] = [new(0.1830f, 2.2458f, 0.1278f), new(-0.5932f, 1.9952f, 0.2276f), new(-0.7084f, 2.3049f, 0.3556f), new(0.5872f, 2.2242f, -0.1369f), new(0.8859f, 2.7173f, 0.0356f), new(0.3983f, 3.3052f, 0.1767f)],
        [new(0f, 108f, 1f)] = [new(0.2208f, 2.2522f, 0.0858f), new(-0.5788f, 2.0458f, 0.2123f), new(-0.7184f, 2.3514f, 0.3253f), new(0.5856f, 2.2245f, -0.1612f), new(0.8864f, 2.7233f, -0.0048f), new(0.4044f, 3.3185f, 0.1239f)],
        [new(0f, 114f, 1f)] = [new(0.2000f, 2.2802f, -0.0149f), new(-0.5604f, 2.0640f, 0.1341f), new(-0.6688f, 2.3890f, 0.2246f), new(0.5518f, 2.2433f, -0.2291f), new(0.8472f, 2.7612f, -0.0844f), new(0.3771f, 3.3704f, 0.0208f)],
        [new(0f, 116f, 1f)] = [new(0.1874f, 2.2843f, -0.0260f), new(-0.5607f, 2.0689f, 0.1275f), new(-0.6697f, 2.3951f, 0.2131f), new(0.5493f, 2.2518f, -0.2352f), new(0.8495f, 2.7655f, -0.0941f), new(0.3807f, 3.3762f, 0.0083f)],
        [new(0f, 118f, 1f)] = [new(0.1911f, 2.2837f, -0.0260f), new(-0.5593f, 2.0648f, 0.1258f), new(-0.6639f, 2.3920f, 0.2131f), new(0.5475f, 2.2484f, -0.2361f), new(0.8440f, 2.7662f, -0.0931f), new(0.3753f, 3.3768f, 0.0095f)],
        [new(0f, 120f, 1f)] = [new(0.2000f, 2.2824f, -0.0260f), new(-0.5578f, 2.0679f, 0.1263f), new(-0.6648f, 2.3942f, 0.2141f), new(0.5489f, 2.2445f, -0.2364f), new(0.8437f, 2.7643f, -0.0935f), new(0.3749f, 3.3750f, 0.0090f)],
        [new(0f, 122f, 1f)] = [new(0.2000f, 2.2288f, 0.2071f), new(-0.6550f, 1.7416f, 0.1524f), new(-0.6378f, 2.0250f, 0.3646f), new(0.6876f, 2.1302f, -0.1577f), new(0.9226f, 2.6145f, 0.2238f), new(0.5990f, 3.2983f, 0.3997f)],
        [new(0f, 124f, 1f)] = [new(0.2000f, 2.0550f, 0.5478f), new(-0.6795f, 1.5000f, 0.1076f), new(-0.5947f, 1.6055f, 0.4351f), new(0.9277f, 2.0305f, 0.0548f), new(0.9587f, 2.1654f, 0.7516f), new(0.7147f, 2.8605f, 0.9974f)],
        [new(0f, 126f, 1f)] = [new(0.2000f, 1.8134f, 0.7869f), new(-0.6594f, 1.5645f, 0.1048f), new(-0.5349f, 1.3806f, 0.3810f), new(0.9182f, 1.8503f, 0.2834f), new(0.8611f, 1.7427f, 0.8836f), new(0.6875f, 2.4732f, 1.0822f)],
        [new(0f, 129f, 1f)] = [new(0.2000f, 1.5275f, 0.9577f), new(-0.6252f, 1.3227f, 0.3680f), new(-0.4773f, 1.0207f, 0.4799f), new(0.8836f, 1.5557f, 0.6465f), new(0.7245f, 1.3394f, 0.9752f), new(0.6058f, 2.0994f, 1.0825f)],
        [new(0f, 132f, 1f)] = [new(0.2000f, 1.5900f, 0.9248f), new(-0.6176f, 1.3355f, 0.3499f), new(-0.4773f, 1.0349f, 0.4745f), new(0.8843f, 1.5650f, 0.6425f), new(0.7265f, 1.3497f, 0.9739f), new(0.6092f, 2.1097f, 1.0826f)],
        [new(0f, 136f, 1f)] = [new(0.2000f, 1.6949f, 0.8631f), new(-0.6041f, 1.3556f, 0.3225f), new(-0.4770f, 1.0584f, 0.4677f), new(0.8804f, 1.5804f, 0.6350f), new(0.7316f, 1.3654f, 0.9707f), new(0.6175f, 2.1254f, 1.0828f)],
        [new(0f, 146f, 1f)] = [new(0.2000f, 1.7312f, 0.8446f), new(-0.6018f, 1.3677f, 0.3114f), new(-0.4694f, 1.0764f, 0.4638f), new(0.8819f, 1.5702f, 0.6259f), new(0.7431f, 1.3534f, 0.9535f), new(0.6320f, 2.1134f, 1.0687f)],
        [new(0f, 156f, 1f)] = [new(0.2000f, 1.7626f, 0.8259f), new(-0.5974f, 1.3827f, 0.2974f), new(-0.4575f, 1.1012f, 0.4611f), new(0.8910f, 1.5580f, 0.5995f), new(0.7646f, 1.3414f, 0.9214f), new(0.6596f, 2.1014f, 1.0422f)],
        [new(0f, 168f, 1f)] = [new(0.2000f, 1.9133f, 0.6986f), new(-0.5496f, 1.4229f, 0.2629f), new(-0.4452f, 1.1661f, 0.4837f), new(0.9089f, 1.5565f, 0.4999f), new(0.8143f, 1.3574f, 0.8579f), new(0.7367f, 2.1174f, 0.9978f)],
        [new(0f, 180f, 1f)] = [new(0.2000f, 2.0923f, 0.5013f), new(-0.4915f, 1.4797f, 0.2821f), new(-0.4604f, 1.2388f, 0.5402f), new(0.8944f, 1.5521f, 0.3915f), new(0.8674f, 1.3734f, 0.7705f), new(0.8343f, 2.1334f, 0.9270f)],
        [new(0f, 186f, 1f)] = [new(0.2000f, 2.1627f, 0.3960f), new(-0.4717f, 1.5011f, 0.3298f), new(-0.4752f, 1.2469f, 0.5766f), new(0.8818f, 1.5490f, 0.3728f), new(0.8887f, 1.3669f, 0.7268f), new(0.8759f, 2.1269f, 0.8863f)],
        [new(0f, 192f, 1f)] = [new(0.2000f, 2.1986f, 0.3313f), new(-0.4680f, 1.5165f, 0.3667f), new(-0.4896f, 1.2501f, 0.5995f), new(0.8766f, 1.5455f, 0.3751f), new(0.8998f, 1.3584f, 0.7008f), new(0.8992f, 2.1184f, 0.8608f)],
        [new(0f, 198f, 1f)] = [new(0.2000f, 2.1863f, 0.3558f), new(-0.4754f, 1.5151f, 0.3662f), new(-0.4972f, 1.2516f, 0.6021f), new(0.8785f, 1.5381f, 0.3668f), new(0.9001f, 1.3550f, 0.6997f), new(0.9003f, 2.1150f, 0.8597f)],
        [new(0f, 46f, 0.25f)] = [new(0.2000f, 2.1947f, 0.3257f), new(-0.5613f, 1.5859f, 0.3618f), new(-0.6680f, 1.4436f, 0.6683f), new(0.9497f, 1.7300f, 0.3156f), new(1.0753f, 1.6256f, 0.7584f), new(0.9109f, 2.3636f, 0.9359f)],
        [new(0f, 46f, 0.5f)] = [new(0.2000f, 2.2132f, 0.2699f), new(-0.6146f, 1.6743f, 0.3318f), new(-0.7626f, 1.6828f, 0.6538f), new(0.9442f, 1.9251f, 0.2087f), new(1.1649f, 1.9640f, 0.7076f), new(0.8915f, 2.6630f, 0.9070f)],
        [new(0f, 46f, 0.75f)] = [new(0.2000f, 2.2290f, 0.2127f), new(-0.6387f, 1.7592f, 0.2742f), new(-0.7730f, 1.9155f, 0.5625f), new(0.8656f, 2.0750f, 0.0531f), new(1.1422f, 2.3006f, 0.5444f), new(0.8102f, 2.9689f, 0.7595f)],
        [new(0f, 100f, 0.5f)] = [new(0.1934f, 2.2157f, 0.2599f), new(-0.6312f, 1.7267f, 0.4104f), new(-0.8191f, 1.7447f, 0.7104f), new(0.9046f, 1.9953f, 0.2558f), new(1.1606f, 2.0659f, 0.6824f), new(0.7435f, 2.6923f, 0.8745f)],
        [new(0f, 119f, 0.1f)] = [new(0.1996f, 2.1907f, 0.3421f), new(-0.5171f, 1.5449f, 0.3775f), new(-0.5835f, 1.3288f, 0.6504f), new(0.9100f, 1.6270f, 0.3662f), new(0.9733f, 1.4728f, 0.7445f), new(0.8517f, 2.2235f, 0.9023f)],
        [new(50f, 119f, 0.4f)] = [new(0.4663f, 2.1268f, 0.1562f), new(-0.1163f, 1.7570f, 0.5093f), new(-0.0087f, 1.9227f, 0.8035f), new(1.1929f, 1.8800f, -0.3124f), new(1.5070f, 1.9743f, 0.2080f), new(1.6124f, 2.7420f, 0.2596f)],
    };

    public static TheoryData<float, float, float> Films()
    {
        var films = new TheoryData<float, float, float>();
        foreach (var film in Reference.Keys)
        {
            films.Add(film.SwingTick, film.CallTick, film.CallWeight);
        }

        return films;
    }

    [Theory]
    [MemberData(nameof(Films))]
    public void The_warden_stands_as_drawn(float swingTick, float callTick, float callWeight)
    {
        var film = new WardenFilm(swingTick, callTick, callWeight);
        var names = CryptWardenLook.Parts.Select(part => part.Name).ToList();
        var frames = Frames(film);

        for (var i = 0; i < Parts.Length; i++)
        {
            var actual = Vector3.Transform(Point, frames[names.IndexOf(Parts[i])]);
            Assert.True(Vector3.Distance(Reference[film][i], actual) < 0.0005f, $"{Parts[i]}: {actual} instead of {Reference[film][i]}.");
        }
    }

    [Fact]
    public void While_a_broken_call_gives_way_the_staff_slides_up_to_clear_the_floor_and_the_lantern_goes_with_it()
    {
        var names = CryptWardenLook.Parts.Select(part => part.Name).ToList();
        var (hand, pole, lantern) = (names.IndexOf("hand_r"), names.IndexOf("pole"), names.IndexOf("lantern"));
        var guard = Frames(new WardenFilm(0f));
        var slides = new List<float>();
        for (var tick = 0f; tick <= CryptWardenSwing.CallEndTick; tick += 4f)
        {
            for (var weight = 0.1f; weight < 0.95f; weight += 0.1f)
            {
                var frames = Frames(new WardenFilm(0f, tick, weight));
                Assert.True(Vector3.Distance(From(guard, pole, lantern), From(frames, pole, lantern)) < 0.0005f, $"The lantern comes off the staff at {tick}, {weight}.");
                var foot = Vector3.Transform(WardenRecoilPose.StaffFoot, frames[pole]).Y;
                Assert.True(foot > 0.0115f, $"The foot of the staff is {foot:0.0000} m over the floor at {tick}, {weight}.");
                slides.Add(Vector3.Distance(From(guard, hand, pole), From(frames, hand, pole)));
            }
        }

        Assert.True(slides.Max() > 0.002f, "The staff never slides - the test proves nothing.");
    }

    [Fact]
    public void Without_pivots_or_with_the_wrong_number_of_parts_there_is_no_pose()
    {
        var pivots = WardenRecoilPlay.Pivots;
        var film = new WardenFilm(0f, 60f, 1f);

        Assert.Throws<ArgumentNullException>("pivots", () => CryptWardenSwing.Pose(film, null!, new Matrix4x4[pivots.Length]));
        var few = Assert.Throws<ArgumentException>(() => CryptWardenSwing.Pose(film, [.. pivots.Skip(1)], new Matrix4x4[pivots.Length - 1]));
        Assert.Contains($"{pivots.Length} parts", few.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => CryptWardenSwing.Pose(film, pivots, new Matrix4x4[pivots.Length + 1]));
    }

    private static Matrix4x4[] Frames(WardenFilm film)
    {
        var frames = new Matrix4x4[CryptWardenLook.Parts.Count];
        CryptWardenSwing.Pose(film, WardenRecoilPlay.Pivots, frames);
        return frames;
    }

    // Where the pivot of one part lies as another one sees it.
    private static Vector3 From(Matrix4x4[] frames, int part, int other)
    {
        Assert.True(Matrix4x4.Invert(frames[part], out var back));
        return Vector3.Transform(frames[other].Translation, back);
    }
}
