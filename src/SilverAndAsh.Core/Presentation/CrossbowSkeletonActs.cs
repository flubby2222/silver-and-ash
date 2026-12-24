using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The choreography of the crossbow skeleton (issue #334) as accepted in issue #1538 (design/proben/animation/
/// skelett-bewegungen-1538, backing away in version B): for every movement the posture at a tick of its film. All times are
/// ticks of the film (60 a second); <c>from</c> is the posture it had before, so nothing jumps when a movement begins.
/// </summary>
internal static class CrossbowSkeletonActs
{
    /// <summary>The film of spanning and aiming takes this long; the shot follows at its end.</summary>
    public const float AnnounceTicks = 60f;

    /// <summary>The film of the shot and the settling takes this long.</summary>
    public const float ShotTicks = 50f;

    /// <summary>When the left foot steps into the stirrup, the string locks, the left hand holds a bolt, the bolt lies on the crossbow, the feet go to the aiming stance.</summary>
    public const float StirrupAt = 3f, LockedAt = 31f, BoltInHandAt = 41f, BoltInsertedAt = 46f, BoltLiesAt = 50f, StanceAt = 45f;

    /// <summary>From here on it stands still and aims.</summary>
    public const float AimsAt = 52f;

    /// <summary>At rest: the crossbow before the chest.</summary>
    public static readonly SkeletonPosture Ready = new()
    {
        Stock = CrossbowSkeletonBones.Butt,
        StockWithChest = 1f,
        LeftHand = new Vector3(0.091f, 1.292f, 0.142f),
        LeftElbow = CrossbowSkeletonBones.LeftElbow,
        RightElbow = CrossbowSkeletonBones.RightElbow,
    };

    // Taking aim, as the accepted pose of the model: the cheek at the stock.
    private static readonly SkeletonPosture Aiming = Ready with
    {
        Hip = new(0f, -0.03f, 0f), HipTurn = new(2f, -2f, 0f), ChestTurn = new(5f, 12f, 0f), HeadTurn = new(12f, -10f, -9f), Jaw = 4f,
        Stock = new(0.11f, 1.585f, 0.045f), StockTurn = new(1.1f, -2.9f, 0f), StockWithChest = 0f, SlipRight = new(0f, 0f, -0.02f),
        LeftElbow = new(1f, -0.9f, 0.05f), RightElbow = new(-0.8f, -0.8f, 0f),
    };

    // Spanning: the crossbow stands on its nose, the left foot in the stirrup, the bones folded over it.
    private static readonly SkeletonPosture Spanning = Ready with
    {
        Hip = new(0f, -0.41f, -0.13f), HipTurn = new(16f, 0f, 0f), ChestTurn = new(46f, 0f, 0f), HeadTurn = new(-50f, 0f, 0f),
        Stock = new(0f, 0.838f, 0.335f), StockTurn = new(-80f, 0f, 0f), StockWithChest = 0f,
        LeftElbow = new(1f, 0.1f, -0.2f), RightElbow = new(-1f, 0.1f, -0.2f),
    };

    // Running away: bent low, the crossbow torn across the belly, the skull turned back.
    private static readonly SkeletonPosture Fleeing = Ready with
    {
        Hip = new(0f, -0.19f, 0.03f), HipTurn = new(17f, 0f, 0f), ChestTurn = new(27f, 0f, 0f), HeadTurn = new(-30f, 0f, 0f), Jaw = 9f,
        Stock = StockFor(new(-0.14f, 1.19f, 0.23f), new(-28f, -64f, 16f)), StockTurn = new(-28f, -64f, 16f),
        LeftElbow = new(1f, -0.6f, -0.5f), RightElbow = new(-1f, -0.6f, -0.2f),
    };

    // Cowering: the crossbow upright before the face like a bar.
    private static readonly SkeletonPosture Cowering = Ready with
    {
        Hip = new(0f, -0.42f, -0.06f), HipTurn = new(8f, 8f, 0f), ChestTurn = new(24f, 6f, 0f), HeadTurn = new(2f, -4f, 10f), Jaw = 8f,
        Stock = new(0.30f, 0.92f, 0.53f), StockTurn = new(42f, -90f, 80f), StockWithChest = 0f, SlipRight = new(0f, 0f, -0.03f),
        LeftElbow = new(0.8f, -1f, 0f), RightElbow = new(-0.8f, -1f, 0f),
    };

    private static readonly SkeletonPosture Grip = AtString(Spanning + new SkeletonPosture { Hip = new(0f, -0.03f, 0f), ChestTurn = new(5f, 0f, 0f) }, 0f);

    // The pull lifts the whole body: one sees it work, not only the string move.
    private static readonly SkeletonPosture Pulling = AtString(
        Spanning + new SkeletonPosture
        {
            Hip = new(0.02f, 0.06f, -0.02f), HipTurn = new(-2f, 0f, -3f), ChestTurn = new(-9f, -8f, 6f), HeadTurn = new(8f, 0f, -10f), Jaw = 12f,
            Stock = new(0f, 0.035f, -0.015f),
        }, 0.38f);

    private static readonly SkeletonPosture Locked = AtString(
        Spanning + new SkeletonPosture
        {
            Hip = new(0f, 0.06f, -0.02f), HipTurn = new(-3f, 0f, 0f), ChestTurn = new(-9f, 3f, 0f), HeadTurn = new(10f, 0f, 4f), Jaw = 2f,
            Stock = new(0f, 0.085f, -0.035f),
        }, 1f);

    // The left hand takes a bolt out of the quiver, the right one holds the crossbow.
    private static readonly SkeletonPosture AtQuiver =
        (Locked + new SkeletonPosture { Hip = new(0f, 0.02f, 0f), ChestTurn = new(-10f, 14f, 0f), HeadTurn = new(6f, 0f, 0f) }) with
        {
            SlipLeft = Vector3.Zero, SlipRight = Vector3.Zero, LeftFree = 1f, LeftHand = new(0.19f, 1.53f, -0.1f), LeftHandTurn = new(-105f, 0f, 25f),
            LeftElbow = new(1f, -0.5f, 0f), Stock = new(-0.02f, 0.92f, 0.27f), StockTurn = new(-58f, -5f, 0f),
        };

    private static readonly SkeletonPosture Reaching = SkeletonPosture.Mix(Locked, AtQuiver, 0.55f) with
    {
        LeftFree = 1f, LeftHand = new(0.46f, 1.24f, 0.10f), LeftHandTurn = new(-60f, 0f, 15f), LeftElbow = new(0.4f, -1f, -0.3f), SlipLeft = Vector3.Zero,
    };

    private static readonly SkeletonPosture Inserting = (AtQuiver + new SkeletonPosture { ChestTurn = new(4f, -16f, 0f) }) with
    {
        LeftHand = new(0.07f, 1.06f, 0.34f), LeftHandTurn = new(35f, -30f, 0f), LeftElbow = new(0.4f, -1.1f, -0.2f),
        Stock = new(0f, 1.02f, 0.20f), StockTurn = new(-32f, -4f, 0f),
    };

    private static readonly SkeletonPosture Raising = (Aiming + new SkeletonPosture
    {
        Hip = new(0f, 0.04f, -0.02f), ChestTurn = new(-6f, -4f, 0f), StockTurn = new(7f, 0f, 0f), Stock = new(0f, 0.04f, -0.015f),
    }) with
    { LeftElbow = new(0.8f, -1.1f, 0.1f) };

    private static readonly SkeletonPosture Kick = Aiming + new SkeletonPosture
    {
        Hip = new(0f, -0.01f, -0.07f), HipTurn = new(-5f, 0f, 0f), ChestTurn = new(-13f, -9f, 0f), HeadTurn = new(-17f, 0f, 10f), Jaw = 15f,
        StockTurn = new(17f, 5f, -9f), Stock = new(0.04f, 0.045f, -0.035f), SlipRight = new(0f, -0.02f, -0.06f),
    };

    private static readonly SkeletonPosture Sinking = (Aiming + new SkeletonPosture
    {
        Hip = new(0f, -0.07f, -0.05f), HipTurn = new(0f, -3f, 0f), ChestTurn = new(-3f, -3f, 0f), HeadTurn = new(3f, 0f, -5f),
        StockTurn = new(8f, 1f, -3f), Stock = new(0.045f, 0f, -0.015f),
    }) with
    { Jaw = 2f };

    private static readonly SkeletonPosture Lowering = Aiming + new SkeletonPosture
    {
        Hip = new(0f, -0.02f, -0.01f), StockTurn = new(-4f, 0f, 0f), Stock = new(0.02f, -0.02f, 0f),
    };

    /// <summary>Standing: no breathing - the weight shifts, the crossbow sags and is gripped again. <paramref name="strength"/> 0 to 1.</summary>
    public static SkeletonPosture Stand(float t, float strength)
    {
        var sway = MathF.Sin(2f * MathF.PI * t / 180f) * strength;
        var late = MathF.Sin(2f * MathF.PI * (t - 14f) / 180f) * strength;
        var sag = Smooth(((t % 180f) - 30f) / 90f) * (1f - Over(((t % 180f) - 128f) / 9f, 2.5f)) * strength;
        return Ready + new SkeletonPosture
        {
            Hip = new(0.03f * sway, -0.012f * MathF.Abs(sway), 0f), HipTurn = new(0f, 0f, -2f * sway), ChestTurn = new(3f * sag, 2.5f * late, 3f * late),
            StockTurn = new(-9f * sag, 3f * late, 0f), Stock = new(0.012f * late, -0.035f * sag, 0f),
        };
    }

    // Tick of the 180-tick round, where the skull then looks (round, sideways).
    private static readonly (float At, float Round, float Tilt)[] Glances =
        [(0f, 0f, 0f), (28f, 34f, -7f), (84f, 34f, -7f), (104f, -30f, 10f), (138f, -30f, 10f), (156f, 0f, 0f)];

    /// <summary>What the skull does while it knows of nobody: it jerks to the side, holds, tilts, jerks back.</summary>
    public static SkeletonPosture Glance(float t)
    {
        t %= 180f;
        var now = Array.FindLastIndex(Glances, glance => glance.At <= t);
        var before = Glances[Math.Max(0, now - 1)];
        var (at, round, tilt) = Glances[now];
        var share = Over((t - at) / 6f, 3f);
        var clack = at > 0f ? 9f * MathF.Max(0f, 1f - (MathF.Abs(t - at - 7f) / 3f)) : 0f;
        return new SkeletonPosture { HeadTurn = new(0f, before.Round + ((round - before.Round) * share), before.Tilt + ((tilt - before.Tilt) * share)), Jaw = clack };
    }

    /// <summary>Walking; <paramref name="phase"/> 0 to 1 is one step of each foot (the left one first), <paramref name="pace"/> 0 to 1 how fast.</summary>
    public static SkeletonPosture Walk(float phase, float pace)
    {
        var (sin, cos) = MathF.SinCos(2f * MathF.PI * phase);
        return Ready + Scaled(pace, new SkeletonPosture
        {
            Hip = new(0.028f * sin, -0.085f + (0.028f * MathF.Abs(MathF.Sin((2f * MathF.PI * phase) + 0.4f))), 0.02f),
            HipTurn = new(4f, 8f * cos, 3f * sin), ChestTurn = new(5f, -13f * cos, -3f * sin),
            StockTurn = new(-6f + (4f * MathF.Cos(4f * MathF.PI * phase)), 3f * sin, 0f),
            Stock = new(0f, 0.02f * MathF.Cos((4f * MathF.PI * phase) + 1f), 0f),
        });
    }

    /// <summary>Spanning and taking aim at tick <paramref name="t"/> (0 to <see cref="AnnounceTicks"/>).</summary>
    public static SkeletonPosture Announce(float t, SkeletonPosture from)
    {
        var up = from + new SkeletonPosture
        {
            Hip = new(0f, 0.015f, -0.02f), ChestTurn = new(-9f, 0f, 0f), HeadTurn = new(-8f, 0f, 0f), Stock = new(0f, 0.09f, -0.02f), StockTurn = new(22f, 0f, 0f), Jaw = 8f,
        };
        var pose = Along(t,
        [
            (0f, from, Even), (5f, up, Smooth), (13f, AtString(Spanning, 0f, 0.75f), In), (17f, Grip, Out), (25f, Pulling, Smooth), (LockedAt, Locked, In),
            (36f, Reaching, Smooth), (BoltInHandAt, AtQuiver, Smooth), (BoltInsertedAt, Inserting, Smooth), (55f, Raising, Smooth), (58f, Aiming, Smooth),
        ]);
        if (t is > 5f and < 13f)
        {
            // The crossbow falls close past the body.
            pose += new SkeletonPosture { Stock = new(0f, 0f, -0.09f * MathF.Sin(MathF.PI * (t - 5f) / 8f)) };
        }

        if (t is >= 17f and <= LockedAt)
        {
            // The string gives way slowly and locks.
            var draw = Between(t, [(17f, 0f), (25f, 0.38f), (28f, 0.55f), (LockedAt, 1f)]);
            var tremble = t < 29f ? MathF.Sin(t * 2.6f) * 0.5f : 0f;
            pose = AtString(pose, draw) + new SkeletonPosture { ChestTurn = new(1.4f * tremble, 0f, tremble), HeadTurn = new(0f, 0f, 2.5f * tremble) };
        }
        else if (t > LockedAt)
        {
            pose = pose with { Draw = 1f };
        }

        var strike = Between(t, [(10f, 0f), (12f, 1f), (13f, 0.7f), (16f, 0f)]);
        var snap = Between(t, [(29f, 0f), (31f, 1f), (32f, 0.7f), (35f, 0f)]);
        pose += new SkeletonPosture { Hip = new(0f, -0.035f * strike, 0f), ChestTurn = new(-4f * snap, 0f, 0f), Jaw = (12f * strike) + (10f * snap) };
        if (t >= AimsAt)
        {
            // Aiming: still, only a fine tremble, and the jaw opens slowly.
            var tremble = MathF.Sin(t * 2.9f) * Smooth((t - AimsAt) / 5f);
            pose += new SkeletonPosture
            {
                Jaw = 13f * Smooth((t - AimsAt + 1f) / 8f), ChestTurn = new(0.25f * tremble, 0f, 0f),
                StockTurn = new(0.35f * tremble, 0.25f * MathF.Sin(t * 1.7f) * Smooth((t - AimsAt) / 5f), 0f),
            };
        }

        return pose;
    }

    /// <summary>How far the left hand has carried the bolt from the quiver to the crossbow at tick <paramref name="t"/> of spanning, 0 to 1.</summary>
    public static float BoltCarried(float t) => Smooth((t - BoltInHandAt) / (BoltLiesAt - BoltInHandAt));

    /// <summary>The recoil and the settling at tick <paramref name="t"/> (0 to <see cref="ShotTicks"/>) after the shot.</summary>
    public static SkeletonPosture Shot(float t, SkeletonPosture from)
    {
        var pose = Along(t, [(0f, from, Even), (3f, Kick, Out), (10f, Sinking, Smooth), (19f, Lowering, Smooth), (27f, Lowering, Even), (48f, Ready, Smooth)]);
        return pose with { Draw = Humming(t, 3.5f, 1.9f, 0.45f, 16f), Jaw = pose.Jaw + (8f * MathF.Max(0f, 1f - (MathF.Abs(t - 9f) / 2f))) };
    }

    /// <summary>It gives the shot up at tick <paramref name="t"/>: the string snaps empty, the bones wince.</summary>
    public static SkeletonPosture BreakOff(float t, SkeletonPosture from)
    {
        var wince = (from + new SkeletonPosture
        {
            Hip = new(0f, 0.02f, -0.04f), ChestTurn = new(-20f, -16f, 7f), HeadTurn = new(-12f, 0f, 12f), StockTurn = new(18f, -30f, 34f),
            Stock = new(-0.16f, -0.03f, -0.04f), Jaw = 24f,
        }) with
        {
            SlipLeft = Vector3.Zero, SlipRight = new(0f, -0.02f, -0.12f),

            // A left hand that was at the quiver is thrown out to the side.
            LeftHand = new(0.45f, 0.95f, 0.2f), LeftElbow = Vector3.Lerp(from.LeftElbow, new(0.4f, 0.1f, -1f), from.LeftFree),
        };

        // Out of the deep crouch of spanning it starts up: turning round with the knees folded would throw them about.
        wince = wince with { Hip = wince.Hip with { Y = MathF.Max(wince.Hip.Y, -0.22f) } };
        return Along(t, [(0f, from, Even), (7f, wince, Slowing)]) with { Draw = Humming(t, 2.5f, 2.2f, 1f, 16f) * from.Draw };
    }

    /// <summary>Running away since <paramref name="t"/> ticks; <paramref name="phase"/> and <paramref name="pace"/> as in <see cref="Walk"/>.</summary>
    public static SkeletonPosture Flee(float t, float phase, float pace, SkeletonPosture from)
    {
        var (sin, cos) = MathF.SinCos(2f * MathF.PI * phase);
        var twice = 4f * MathF.PI * phase;
        return Along(t, [(0f, from, Even), (11f, Fleeing, Smooth)]) + Scaled(pace, new SkeletonPosture
        {
            Hip = new(0.02f * sin, (0.05f * MathF.Abs(MathF.Sin((2f * MathF.PI * phase) + 0.5f))) - 0.03f, 0f), HipTurn = new(0f, 9f * cos, 4f * sin),
            ChestTurn = new(3f * MathF.Cos(twice), -13f * cos, -4f * sin), StockTurn = new(6f * MathF.Cos(twice + 1f), 7f * cos, 0f), HeadTurn = new(0f, 0f, 7f * sin),
        });
    }

    /// <summary>With its back to the wall since <paramref name="t"/> ticks: it cowers and its teeth chatter.</summary>
    public static SkeletonPosture Cower(float t, SkeletonPosture from)
    {
        var tremble = Smooth((t - 12f) / 6f);
        var shake = MathF.Sin(t * 2.4f) * tremble;
        return Along(t, [(0f, from, Even), (16f, Cowering, Smooth)]) + new SkeletonPosture
        {
            Jaw = 8f * MathF.Abs(MathF.Sin(t * 1.9f)) * tremble, Hip = new(0.004f * shake, 0f, 0f), ChestTurn = new(0f, 0f, 0.7f * shake), StockTurn = new(0.8f * shake, 0f, 0f),
        };
    }

    /// <summary>Collecting itself: the crossbow comes back before the chest within <paramref name="length"/> ticks.</summary>
    public static SkeletonPosture Regroup(float t, float length, SkeletonPosture from) => Along(t, [(0f, from, Even), (length - 1f, Ready, Smooth)]);

    /// <summary>How long a hit is to be seen in the posture, in ticks.</summary>
    public const float HitTicks = 24f;

    /// <summary>
    /// What a hit <paramref name="t"/> ticks ago adds to any posture: the chest is thrown back, the skull follows two
    /// ticks later, the jaw clacks. <paramref name="side"/> (-1 or 1) is where it is thrown, <paramref name="strength"/> how
    /// hard (1: an ordinary hit). Half as strong again as in the accepted film, where it was hardly to be seen.
    /// </summary>
    public static SkeletonPosture Hit(float t, float side, float strength)
    {
        var chest = Push(t, 4f, 16f) * strength;
        var skull = Push(t - 2f, 5f, 16f) * strength;
        var arms = Push(t - 1f, 5f, 17f) * strength;
        var jaw = ((20f * Push(t - 2f, 2f, 5f)) + (9f * Push(t - 11f, 2f, 4f))) * strength;
        return new SkeletonPosture
        {
            Hip = new(-0.04f * side * chest, -0.05f * chest, -0.075f * chest), HipTurn = new(-6f * chest, 11f * side * chest, 0f),
            ChestTurn = new(-23f * chest, 21f * side * chest, -8f * side * chest), HeadTurn = new(-38f * skull, 22f * side * skull, 26f * side * skull), Jaw = jaw,
            StockTurn = new(-16f * arms, 9f * side * arms, -16f * side * arms), Stock = new(0f, -0.04f * arms, -0.05f * arms),
            LeftHand = new(-0.04f * side * chest, -0.05f * chest, -0.2f * chest),     // a hand that is not at the crossbow goes along with the chest
        };
    }

    /// <summary>
    /// The skull looks at something <paramref name="round"/> degrees round from where the figure looks: round, bend and tilt
    /// then count in the figure's space, not against the chest - else it would stare at the ceiling over its bent back.
    /// </summary>
    public static SkeletonPosture Look(SkeletonPosture pose, float round, float share)
    {
        if (share <= 0f)
        {
            return pose;
        }

        var chest = CrossbowSkeletonBones.Turned(pose.HipTurn) * CrossbowSkeletonBones.Turned(pose.ChestTurn);
        var goal = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Rad(round + pose.HeadTurn.Y))
            * CrossbowSkeletonBones.Turned(new Vector3(pose.HipTurn.X + pose.ChestTurn.X + pose.HeadTurn.X, 0f, pose.HeadTurn.Z));
        var turn = Quaternion.Slerp(CrossbowSkeletonBones.Turned(pose.HeadTurn), Quaternion.Conjugate(chest) * goal, share);
        return pose with { HeadTurn = AnglesOf(turn) };
    }

    // Both hands at the string, which is drawn so far.
    private static SkeletonPosture AtString(SkeletonPosture pose, float draw, float share = 1f)
    {
        var z = 0.52f - (CrossbowSkeletonBones.StringWay * draw);
        return pose with
        {
            // Goals of the wrists in the crossbow's own space, less where they hold it at rest.
            SlipLeft = (new Vector3(0.115f, -0.065f, z - 0.075f) - new Vector3(0.036f, -0.108f, 0.112f)) * share,
            SlipRight = (new Vector3(-0.160f, -0.075f, z - 0.065f) - new Vector3(-0.066f, -0.095f, 0.422f)) * share,
            Draw = draw,
        };
    }

    // The butt of the crossbow so that the wrist of the right hand is at `hand`.
    private static Vector3 StockFor(Vector3 hand, Vector3 turn) =>
        hand - Vector3.Transform(new Vector3(-0.066f, -0.095f, 0.422f), CrossbowSkeletonBones.Turned(turn with { X = -turn.X }));

    private static SkeletonPosture Along(float t, ReadOnlySpan<(float At, SkeletonPosture Pose, Func<float, float> Course)> keys)
    {
        for (var i = 1; i < keys.Length; i++)
        {
            if (t < keys[i].At)
            {
                var share = MathF.Max(0f, (t - keys[i - 1].At) / (keys[i].At - keys[i - 1].At));
                return SkeletonPosture.Mix(keys[i - 1].Pose, keys[i].Pose, keys[i].Course(share));
            }
        }

        return keys[^1].Pose;
    }

    private static float Between(float t, ReadOnlySpan<(float At, float Value)> points)
    {
        for (var i = 1; i < points.Length; i++)
        {
            if (t < points[i].At)
            {
                var share = Math.Clamp((t - points[i - 1].At) / (points[i].At - points[i - 1].At), 0f, 1f);
                return points[i - 1].Value + ((points[i].Value - points[i - 1].Value) * share);
            }
        }

        return points[^1].Value;
    }

    // The string after it snapped: it swings and comes to rest.
    private static float Humming(float t, float fades, float quick, float strength, float ends) =>
        t <= 0f ? 1f : t >= ends ? 0f : MathF.Exp(-t / fades) * MathF.Cos(t * quick) * strength;

    private static SkeletonPosture Scaled(float share, SkeletonPosture change) => SkeletonPosture.Mix(default, change, share);

    // There quickly, back with a swing beyond.
    private static float Push(float t, float up, float down) => t < 0f ? 0f : t < up ? Slowing(t / up) : 1f - Over((t - up) / down, 2.2f);

    private static Vector3 AnglesOf(Quaternion turn)
    {
        // Columns of the turn: where X, Y and Z go. Round (Y), bend (X), tilt (Z), as Quaternion.CreateFromYawPitchRoll takes them.
        var x = Vector3.Transform(Vector3.UnitX, turn);
        var y = Vector3.Transform(Vector3.UnitY, turn);
        var z = Vector3.Transform(Vector3.UnitZ, turn);
        var bend = MathF.Asin(Math.Clamp(-z.Y, -1f, 1f));
        return new Vector3(bend, MathF.Atan2(z.X, z.Z), MathF.Atan2(x.Y, y.Y)) * 180f / MathF.PI;
    }

    private static float Even(float share) => Math.Clamp(share, 0f, 1f);

    public static float Smooth(float share)
    {
        share = Math.Clamp(share, 0f, 1f);
        return share * share * (3f - (2f * share));
    }

    private static float In(float share)
    {
        share = Math.Clamp(share, 0f, 1f);
        return share * share * share;
    }

    private static float Out(float share)
    {
        share = 1f - Math.Clamp(share, 0f, 1f);
        return 1f - (share * share * share);
    }

    // As Out, but not quite as sudden.
    private static float Slowing(float share)
    {
        share = 1f - Math.Clamp(share, 0f, 1f);
        return 1f - (share * share);
    }

    // Slowing down with a swing beyond the goal.
    private static float Over(float share, float beyond)
    {
        share = Math.Clamp(share, 0f, 1f) - 1f;
        return 1f + (share * share * (((beyond + 1f) * share) + beyond));
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
