// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/ThrowingKnivesPoseTests.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

/// <para>
/// Four tests still check the fan of cut-off knives in the sleeve that the hand replaced; the game does not draw it any more.
/// They have no counterpart and wait for the decision in issue #1459: The_knife_in_the_hand_is_cut_off_and_the_whole_one_has_its_grip,
/// The_sleeve_has_a_lid_at_its_hold_point, Behind_the_lid_the_cut_stumps_stand_in_each_other_as_the_art_bible_counts_them,
/// A_fan_one_degree_narrower_than_the_reload_closes_it_lets_the_grips_cut_each_other_in_front_of_the_lid.
/// </para>

    private static readonly Vector3[][] HandKnife = Mesh(ThrowingKnivesPose.HandFile, ThrowingKnivesPose.Knife);

    private static readonly Vector3[][] Cuff = Mesh(ThrowingKnivesPose.SleeveFile, WeaponPose.Cuff);

    // The cuff's lid: the triangles that face along the sleeve and lie in the plane of the hold point (the file's
    // origin). Only through these a knife may go - that is where the grips end out of sight.
    private static readonly Vector3[][] Lid = [.. Cuff.Where(IsLid)];

    [Fact]
    public void The_knife_in_the_hand_is_cut_off_and_the_whole_one_has_its_grip()
    {
        static float Back(Vector3[][] mesh) => mesh.SelectMany(triangle => triangle).Min(corner => corner.Z);

        Assert.True(Back(WholeKnife) < Back(HandKnife) - 0.05f, $"whole {Back(WholeKnife)}, hand {Back(HandKnife)}");
        Assert.True(HandKnife.Length < WholeKnife.Length);
    }

    [Fact]
    public void The_sleeve_has_a_lid_at_its_hold_point()
    {
        Assert.NotEmpty(Lid);
        Assert.True(Lid.Length < Cuff.Length / 2, $"{Lid.Length} of {Cuff.Length} triangles count as lid");
    }

    [Fact]
    public void Behind_the_lid_the_cut_stumps_stand_in_each_other_as_the_art_bible_counts_them()
    {
        // Rule 30 names 108 pairs of triangles at the written file, all behind the lid. The count proves that the check
        // looks at the knives where they really stand - and that the pose is the accepted s12.
        var pairs = new[] { (0, 1), (1, 2), (0, 2) }
            .Select(pair => KnifeAgainstKnife(pair.Item1, pair.Item2, ThrowingKnivesPose.FanRestDegrees, FullSize))
            .ToList();

        Assert.Equal(0, pairs.Sum(pair => pair.InFront));
        Assert.Equal(108, pairs.Sum(pair => pair.Behind));
    }

    [Fact]
    public void A_fan_one_degree_narrower_than_the_reload_closes_it_lets_the_grips_cut_each_other_in_front_of_the_lid()
    {
        // Why the reload closes the fan to 16 and not to the 15 degrees of the motion probe: at 15 the grips of the
        // middle and the left knife touch each other just in front of the lid (rule 30 counts that).
        var (inFront, _) = KnifeAgainstKnife(1, 2, ThrowingKnivesPose.FanClosedDegrees - 1f, FullSize);

        Assert.True(inFront > 0, "One degree narrower the grips should cut each other in front of the lid.");
    }

    // The pose of the accepted probe (issue #204): the knives at their full size. Rule 30 counts its pairs of triangles.
    private const float FullSize = 1f;

    private static readonly Dictionary<(int, int, float, float), (int InFront, int Behind)> KnifePairs = [];

    // Pairs of triangles of two knives in the hand that cut each other: in front of the lid and wholly behind it.
    private static (int InFront, int Behind) KnifeAgainstKnife(int index, int other, float fan, float scale)
    {
        lock (KnifePairs)
        {
            if (KnifePairs.TryGetValue((index, other, fan, scale), out var known))
            {
                return known;
            }

            var first = Placed(HandKnife, ThrowingKnivesPose.InSleeve(index, fan, scale));
            var second = Placed(HandKnife, ThrowingKnivesPose.InSleeve(other, fan, scale));
            var (inFront, behind) = (0, 0);
            foreach (var a in first)
            {
                foreach (var b in second)
                {
                    var cuts = CutPoints(a, b).Concat(CutPoints(b, a)).ToList();
                    if (cuts.Count == 0)
                    {
                        continue;
                    }

                    if (cuts.Any(point => !BehindLid(point)))
                    {
                        inFront++;
                    }
                    else
                    {
                        behind++;
                    }
                }
            }

            return KnifePairs[(index, other, fan, scale)] = (inFront, behind);
        }
    }

    private static bool IsLid(Vector3[] triangle)
    {
        var normal = Vector3.Normalize(Vector3.Cross(triangle[1] - triangle[0], triangle[2] - triangle[0]));
        return MathF.Abs(normal.Z) > 0.9f && triangle.All(corner => MathF.Abs(corner.Z) < 0.01f);
    }

    // The lid is a shallow cone, so "behind it" is not a plane: a point of the sleeve's file space lies behind the lid
    // if the way forward along the sleeve (+z) goes through it.
    private static bool BehindLid(Vector3 point) =>
        Lid.Any(triangle => ClubBendTests.Hit(point, Vector3.UnitZ, triangle) is > 1e-4f);

    // Where the edges of the one triangle go through the other.
    private static IEnumerable<Vector3> CutPoints(Vector3[] edges, Vector3[] triangle)
    {
        for (var i = 0; i < 3; i++)
        {
            var from = edges[i];
            var along = edges[(i + 1) % 3] - from;
            if (ClubBendTests.Hit(from, along, triangle) is { } t and > 1e-4f and < 1f - 1e-4f)
            {
                yield return from + (along * t);
            }
        }
    }
