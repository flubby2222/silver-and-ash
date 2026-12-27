using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The weapons and sleeves of the first-person view posed as the game draws them (WeaponView in Game: the same calls of
/// Core, in the same order), from the checked-in models, in camera space (x right, y up, z forward, the eyes at the origin).
/// It measures how far the farthest drawn point lies from the eyes (issue #881): the weapon by every corner of its drawn
/// parts, whether in the picture or not (the stricter rule of the long weapons, issue #859); the sleeve only as far as it is
/// drawn in the picture - beyond the near plane and within the picture's edges -, since it runs out of the picture on purpose
/// (the rule of <see cref="WeaponPoseTests.AssertWithinReach"/>). The whip's lash while it strikes is drawn in the world's
/// depth and is not measured (issue #786).
/// </summary>
internal sealed class DrawnHands
{
    private readonly Dictionary<string, Model> _models = [];
    private readonly Matrix4x4[] _whipFrames = new Matrix4x4[WhipPose.Parts.Count];

    // The models of the last Melee in a fist, still posed as drawn; their corners are only worked out when a test asks.
    private Model? _fist;
    private Model? _held;

    /// <summary>The sleeve of the last <see cref="Ranged"/> or <see cref="Melee"/> as drawn (issue #1661: the norm of the arms).</summary>
    public DrawnArm Arm { get; private set; } = new(Vector3.UnitZ, Vector3.UnitY, [], []);

    /// <summary>The triangles of the fist of the last <see cref="Melee"/>, three corners each (empty for the blade, whose file has its hand).</summary>
    public IReadOnlyList<Vector3> Fist => _fist?.Placed(0) ?? [];

    /// <summary>The triangles of the weapon in that fist, part by part; of the whip every part (<see cref="WhipParts"/>).</summary>
    public IReadOnlyList<Vector3[]> Held => _held is { } held ? [.. Enumerable.Range(0, held.Rig.Count).Select(held.Placed)] : [];

    /// <summary>The farthest points of one picture, in metres from the eyes.</summary>
    public readonly record struct Reach(float Weapon, float Sleeve)
    {
        /// <summary>The farther of the two.</summary>
        public float Farthest => MathF.Max(Weapon, Sleeve);
    }

    /// <summary>The ranged weapon in the right hand and its sleeve, as WeaponView.DrawPistol draws them.</summary>
    public Reach Ranged(HandsMotion hands)
    {
        var models = HandsMotion.ModelMotion(hands.Soft);
        var kick = hands.Kick;
        var magazine = hands.Magazine;
        var progress = hands.ReloadProgress;
        var weight = hands.ReloadWeight;
        var sleeve = Load(hands.Ranged == WeaponKind.Pistol ? "pistol_hand.glb" : WeaponPose.OldHandFile, WeaponPose.HandParts);
        switch (hands.Ranged)
        {
            case WeaponKind.StakeCrossbow:
            {
                var grip = StakeCrossbowPose.Pose(kick, progress, weight) * models;
                var reloading = magazine.IsReloading;
                var model = Load(StakeCrossbowPose.ShowsLoaded(magazine.Rounds, reloading, progress) ? StakeCrossbowPose.LoadedFile : StakeCrossbowPose.RelaxedFile, StakeCrossbowPose.Parts);
                StakeCrossbowPose.Turns(progress, weight, model.Turns);
                model.Rig.Pose(model.Turns, grip, model.Frames);
                var weapon = MathF.Max(model.Corners(0), model.Corners(StakeCrossbowPose.CrankIndex));
                if (StakeCrossbowPose.ShowsStake(magazine.Rounds, reloading, progress))
                {
                    weapon = MathF.Max(weapon, model.Corners(StakeCrossbowPose.StakeIndex));
                }

                return new(weapon, Sleeve(sleeve, grip, StakeCrossbowPose.Forearm(kick, progress, weight, sleeve.Rig.Pivots[1])));
            }

            case WeaponKind.ThrowingKnives:
            {
                // The hand has its own sleeve and counts as part of the weapon, like the fist of the melee weapons.
                var hand = Load(KnifeHandPose.HandFile, KnifeHandPose.Parts);
                var knife = Load(ThrowingKnivesPose.KnifeFile, ThrowingKnivesPose.Parts);
                var picture = hands.Knives(hand.Rig);
                var (from, share, _) = picture.Grip;
                Array.Fill(hand.Frames, picture.Hand * models);
                var weapon = MathF.Max(
                    hand.Corners(KnifeHandPose.PalmIndex),
                    hand.Blended(KnifeHandPose.GripIndex + from, KnifeHandPose.GripIndex + from + 1, share));
                for (var index = 0; index < ThrowingKnivesPose.Count; index++)
                {
                    if (picture.Stock.Shows(index))
                    {
                        weapon = MathF.Max(weapon, knife.OnePart(picture.Knife(index) * models));
                    }
                }

                return new(weapon, Sleeve(hand, KnifeHandPose.CuffIndex, picture.Cuff * models, KnifeHandPose.ForearmIndex, picture.Forearm * models));
            }

            case var kind when LongWeaponPose.Hold(kind) is { } hold:
            {
                var longKick = hands.LongKick;
                var model = Load(hold.File, LongWeaponPose.Parts);
                var reload = ShotGapMotion.OnTop(LongWeaponReload.At(kind, progress, weight), kind, hands.WaitProgress, 1f - weight);
                LongWeaponPose.Turns(reload, model.Turns);
                model.Rig.Pose(model.Turns, LongWeaponPose.Weapon(kind, longKick, reload) * models, model.Frames);
                var weapon = MathF.Max(model.Corners(0), model.Corners(1));
                return new(weapon, Sleeve(sleeve, LongWeaponPose.Hand(kind, longKick, reload) * models, LongWeaponPose.Forearm(kind, sleeve.Rig.Pivots[1], longKick, reload)));
            }

            case WeaponKind.Pistol:
            {
                var inHand = ShotGapMotion.PistolInHand(kick, progress, weight, hands.WaitProgress, sleeve.Rig.Pivots[1]);
                var grip = inHand.Pose * models;
                var pistol = Load("pistol.glb", WeaponPose.PistolParts);
                pistol.Turns[2] = Rig.Lift(inHand.CockDegrees);
                pistol.Rig.Pose(pistol.Turns, grip, pistol.Frames);

                // Stock, barrel, hammer and fittings; the model has no flash part (issue #1358).
                var weapon = 0f;
                for (var part = 0; part < 4; part++)
                {
                    weapon = MathF.Max(weapon, pistol.Corners(part));
                }

                return new(weapon, Sleeve(sleeve, grip, inHand.Forearm));
            }

            default:
                throw new ArgumentException($"{hands.Ranged} has no model in the hand.", nameof(hands));
        }
    }

    /// <summary>The melee weapon in the left hand and its sleeve, as WeaponView.DrawBlade and DrawWhip draw them.</summary>
    public Reach Melee(HandsMotion hands)
    {
        var soft = hands.Soft;
        var models = HandsMotion.ModelMotion(soft);
        var files = WeaponPose.MeleeModel(hands.Melee) ?? throw new ArgumentException($"{hands.Melee} has no model.", nameof(hands));
        if (files.FistTurnDegrees is not null)
        {
            return InFist(hands, files, models);
        }

        // Every other melee weapon thrusts, that is the blade; its sleeve has a pose of its own (issue #1661).
        var weapon = Load(files.Weapon, files.Parts).OnePart(BladeThrust.Placed(hands.Thrust, models));
        return new(weapon, Sleeve(Load(files.Hand, WeaponPose.HandParts), BladeThrust.Placed(hands.ThrustSleeve, models), Matrix4x4.Identity));
    }

    // A weapon in the closed fist, as WeaponView.DrawInFist draws it; the fist counts as part of the weapon.
    private Reach InFist(HandsMotion hands, MeleeModelFiles files, Matrix4x4 models)
    {
        var sleeve = Load(files.Hand, WeaponPose.HandParts);
        var arm = hands.Fist(sleeve.Rig.Pivots[1]);
        var unit = arm.Unit * models;
        var held = Load(files.Weapon, files.Parts);
        var weapon = files.StrikeWeapon is null ? held.OnePart(FistGrip.WeaponInFist(files) * unit) : Whip(hands, out held);
        _held = held;
        _fist = Load(FistGrip.HandFile, FistGrip.FistParts);
        weapon = MathF.Max(weapon, _fist.OnePart(FistGrip.FistInSleeve * unit));
        return new(weapon, Sleeve(sleeve, arm.Sleeve * models, arm.Forearm));
    }

    // The whip as WeaponView.DrawWhip draws it; a lash thrown into the world is not measured (issue #786).
    private float Whip(HandsMotion hands, out Model whip)
    {
        var picture = PoseWhip(hands, out whip);
        return Enumerable.Range(0, picture.InWorld ? 1 : whip.Rig.Count).Max(whip.Corners);
    }

    /// <summary>The whip as drawn, every part of it with its corners in camera space, three per triangle.</summary>
    public (WhipPicture Picture, IReadOnlyList<Vector3[]> Parts) WhipParts(HandsMotion hands)
    {
        var picture = PoseWhip(hands, out var whip);
        return (picture, [.. Enumerable.Range(0, whip.Rig.Count).Select(whip.Placed)]);
    }

    private WhipPicture PoseWhip(HandsMotion hands, out Model whip)
    {
        var files = WeaponPose.MeleeModel(WeaponKind.Whip)!;
        var rest = Load(files.Weapon, files.Parts);
        var strike = Load(files.StrikeWeapon!, files.Parts);
        var picture = hands.Whip(rest.Rig, strike.Rig, _whipFrames);
        whip = picture.Strike ? strike : rest;
        _whipFrames.CopyTo(whip.Frames, 0);
        return picture;
    }

    /// <summary>The sleeve of a melee weapon set rigidly on <paramref name="grip"/>, as <see cref="Melee"/> would draw it there.</summary>
    public DrawnArm MeleeArmOn(WeaponKind kind, Matrix4x4 grip)
    {
        Sleeve(Load(WeaponPose.MeleeModel(kind)!.Hand, WeaponPose.HandParts), grip, Matrix4x4.Identity);
        return Arm;
    }

    // A sleeve on the grip: the cuff rigidly, the forearm turned around its pivot towards the shoulder.
    private float Sleeve(Model sleeve, Matrix4x4 grip, Matrix4x4 forearmTurn)
    {
        sleeve.Turns[0] = Matrix4x4.Identity;
        sleeve.Turns[1] = forearmTurn;
        sleeve.Rig.Pose(sleeve.Turns, grip, sleeve.Frames);
        return Sleeve(sleeve, 0, sleeve.Frames[0], 1, sleeve.Frames[1]);
    }

    // A sleeve whose two parts have their frames.
    private float Sleeve(Model sleeve, int cuff, Matrix4x4 cuffFrame, int forearm, Matrix4x4 forearmFrame)
    {
        (sleeve.Frames[cuff], sleeve.Frames[forearm]) = (cuffFrame, forearmFrame);
        Arm = new(
            Vector3.Normalize(Vector3.TransformNormal(-sleeve.FarEnd(forearm), forearmFrame)),
            Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitX, forearmFrame)),
            sleeve.Placed(cuff),
            sleeve.Placed(forearm));
        return MathF.Max(sleeve.Drawn(cuff), sleeve.Drawn(forearm));
    }

    private Model Load(string file, IReadOnlyList<RigPart> parts)
    {
        if (!_models.TryGetValue(file, out var model))
        {
            model = new Model(file, parts);
            _models[file] = model;
        }

        return model;
    }

    // One model file with the parts of its rig, in the order of the rig: the corners of each part relative to its pivot
    // (each corner once, for both rules) and its triangles as indices into them (for the picture rule).
    private sealed class Model
    {
        private readonly Vector3[][] _corners;
        private readonly Vector3[][] _inFile;
        private readonly int[][] _triangles;
        private readonly Vector3[][] _placed;

        public Model(string file, IReadOnlyList<RigPart> parts)
        {
            var read = WeaponPoseTests.Triangles(file).ToDictionary(part => part.Name);
            var pivots = new Vector3[parts.Count];
            _corners = new Vector3[parts.Count][];
            _inFile = new Vector3[parts.Count][];
            _triangles = new int[parts.Count][];
            _placed = new Vector3[parts.Count][];
            for (var i = 0; i < parts.Count; i++)
            {
                var (_, pivot, corners, triangles) = read[parts[i].Name];
                pivots[i] = pivot;
                _inFile[i] = corners;
                _corners[i] = [.. corners.Distinct()];
                var at = _corners[i].Select((corner, index) => (corner, index)).ToDictionary(pair => pair.corner, pair => pair.index);
                _triangles[i] = [.. triangles.Select(index => at[corners[index]])];
                _placed[i] = new Vector3[_corners[i].Length];
            }

            Rig = new Rig(parts, pivots);
            Turns = [.. Enumerable.Repeat(Matrix4x4.Identity, parts.Count)];
            Frames = new Matrix4x4[parts.Count];
        }

        public Rig Rig { get; }

        // The turns the next pose uses (identity unless set) and the frames it gave.
        public Matrix4x4[] Turns { get; }

        public Matrix4x4[] Frames { get; }

        // The one part of a one-part model on the grip, measured by its corners.
        public float OnePart(Matrix4x4 grip)
        {
            Rig.Pose(Turns, grip, Frames);
            return Corners(0);
        }

        // The farthest corner of a posed part.
        public float Corners(int part)
        {
            var frame = Frames[part];
            var farthest = 0f;
            foreach (var corner in _corners[part])
            {
                farthest = MathF.Max(farthest, Vector3.Transform(corner, frame).LengthSquared());
            }

            return MathF.Sqrt(farthest);
        }

        // The farthest corner of a part drawn between two postures with the same corners in the same order, in the frame of the first.
        public float Blended(int one, int other, float share) =>
            _inFile[one].Zip(_inFile[other], (a, b) => Vector3.Transform(Vector3.Lerp(a, b, share), Frames[one]).Length()).Max();

        // The farthest point of a posed part as far as it is drawn in the picture: each triangle clipped by the near plane
        // and the picture's edges (widened by WeaponPoseTests.EdgeMargin), as in WeaponPoseTests.AssertWithinReach.
        public float Drawn(int part)
        {
            var frame = Frames[part];
            var triangles = _triangles[part];
            var placed = _placed[part];
            for (var i = 0; i < placed.Length; i++)
            {
                placed[i] = Vector3.Transform(_corners[part][i], frame);
            }

            var farthest = 0f;
            for (var first = 0; first < triangles.Length; first += 3)
            {
                var (a, b, c) = (placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]);
                var corner = MathF.Max(a.LengthSquared(), MathF.Max(b.LengthSquared(), c.LengthSquared()));
                if (InPicture(a) && InPicture(b) && InPicture(c))
                {
                    farthest = MathF.Max(farthest, corner);
                    continue;
                }

                // Clipping only cuts off: no point of what is left lies farther than the farthest corner. A triangle whose
                // corners all stay clearly (beyond any rounding) below the farthest found cannot change the result.
                if (corner < farthest * 0.999f)
                {
                    continue;
                }

                Vector3[] drawn = [a, b, c];
                drawn = WeaponPoseTests.Clip(drawn, point => point.Z - WeaponPose.NearPlane);
                drawn = WeaponPoseTests.Clip(drawn, point => (point.Z * WeaponPoseTests.HalfHeight) + WeaponPoseTests.EdgeMargin - point.Y);
                drawn = WeaponPoseTests.Clip(drawn, point => (point.Z * WeaponPoseTests.HalfHeight) + WeaponPoseTests.EdgeMargin + point.Y);
                drawn = WeaponPoseTests.Clip(drawn, point => (point.Z * WeaponPoseTests.HalfWidth) + WeaponPoseTests.EdgeMargin - point.X);
                drawn = WeaponPoseTests.Clip(drawn, point => (point.Z * WeaponPoseTests.HalfWidth) + WeaponPoseTests.EdgeMargin + point.X);

                foreach (var point in drawn)
                {
                    farthest = MathF.Max(farthest, point.LengthSquared());
                }
            }

            return MathF.Sqrt(farthest);
        }

        // The middle of the end of a part that is farthest from its pivot (relative to it).
        public Vector3 FarEnd(int part)
        {
            var farthest = _corners[part].Max(corner => corner.Length());
            var end = _corners[part].Where(corner => corner.Length() > farthest * 0.85f).ToList();
            return end.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / end.Count;
        }

        // The triangles of a posed part in camera space, three corners each.
        public Vector3[] Placed(int part) => [.. _triangles[part].Select(index => Vector3.Transform(_corners[part][index], Frames[part]))];

        private static bool InPicture(Vector3 point) =>
            point.Z >= WeaponPose.NearPlane
            && MathF.Abs(point.Y) <= (point.Z * WeaponPoseTests.HalfHeight) + WeaponPoseTests.EdgeMargin
            && MathF.Abs(point.X) <= (point.Z * WeaponPoseTests.HalfWidth) + WeaponPoseTests.EdgeMargin;
    }
}
