using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Every enemy of a real world - and the dummies - with its parts where the views of the game draw them, one picture per
/// tick (issue #1875): gaits, blows, hit reactions and trembling, fed by the events as <c>RunEvents</c> feeds the views.
/// Alive only. The measuring tool <c>tools/SilverAndAsh.KnifeSeat</c> uses it too, so it takes nothing but what Core shows to everyone.
/// </summary>
internal sealed class EnemiesAsDrawn
{
    private const float Frame = SimulationClock.SecondsPerTick;

    private readonly GameWorld _world;
    private readonly EnemyTremble _tremble;
    private readonly Dictionary<int, HitReaction> _jerks = [];

    private readonly GhoulStrikes _strikes = new();
    private readonly HitRecoils _ghoulRecoils = new(HitRecoilProfile.Ghoul);
    private readonly GhoulStaggers _staggers = new();
    private readonly GhoulLeapSteps _leapSteps = new();
    private readonly Dictionary<int, (float Phase, float Crawl)> _gaits = [];
    private readonly Model _ghoul;
    private readonly Model _strongGhoul;

    private readonly BatMotion _bats = new();
    private readonly HitRecoils _batRecoils = new(HitRecoilProfile.Bat);
    private readonly Model _bat;
    private float _time;

    private readonly CrossbowSkeletonMotions _skeletons;
    private readonly Model _skeleton;

    private readonly CryptWardenReactions _wardens = new();
    private readonly Model _warden;

    private readonly GormAnimator _gorm = new();
    private readonly Model _gormModel;
    private float _stride;

    private readonly HitStop _hold;
    private readonly FigureSkin _dummy = FigureSkin.OfBoxes(DummyBoxes);

    /// <param name="world">The world whose enemies are drawn.</param>
    /// <param name="modelFile">Where the file of a model is ("ghoul.glb").</param>
    public EnemiesAsDrawn(GameWorld world, Func<string, string> modelFile)
    {
        _world = world;
        _tremble = new EnemyTremble(world.Balance.Tremble);
        _skeletons = new CrossbowSkeletonMotions(world.Balance.CrossbowSkeleton, null);
        _hold = new HitStop(world.Player.Id, HitStopSettings.Default);
        _ghoul = Model.Of(modelFile("ghoul.glb"), GhoulPose.Parts);
        _strongGhoul = Model.Of(modelFile("ghoul_strong.glb"), GhoulPose.Parts);
        _bat = Model.Of(modelFile("bat.glb"), BatPose.Parts);
        _skeleton = Model.Of(modelFile(CrossbowSkeletonLook.FileName), CrossbowSkeletonLook.Parts, part => !CrossbowBolts.Parts.Contains(part));
        _warden = Model.Of(modelFile(CryptWardenLook.FileName), CryptWardenLook.Parts);
        _gormModel = Model.Of(modelFile("gorm.glb"), GormPose.Parts, part => part < GormPose.BodyPartCount);
    }

    /// <summary>The boxes of the game's dummy (size, centre above its feet).</summary>
    public static (Vector3 Size, Vector3 Centre)[] DummyBoxes { get; } =
    [
        (new(0.5f, 0.08f, 0.5f), new(0f, 0.04f, 0f)), (new(0.12f, 1.1f, 0.12f), new(0f, 0.6f, 0f)),
        (new(0.5f, 0.65f, 0.3f), new(0f, 1.1f, 0f)), (new(1.0f, 0.1f, 0.1f), new(0f, 1.3f, 0f)), (new(0.3f, 0.3f, 0.3f), new(0f, 1.6f, 0f)),
    ];

    /// <summary>Where they are drawn.</summary>
    public DrawnFigures Figures { get; } = new();

    /// <summary>How far the enemy <paramref name="id"/> trembles (<see cref="EnemyTremble.OffsetOf"/>).</summary>
    public Vector3 OffsetOf(int id) => _tremble.OffsetOf(id);

    /// <summary>The triangles of the figure <paramref name="id"/> where it was last drawn - straight from its model, not out of the <see cref="FigureSkin"/>.</summary>
    public IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> TrianglesOf(int id)
    {
        var frames = Figures.Of(id).Frames.ToArray();
        var model = _world.Ghouls.FirstOrDefault(ghoul => ghoul.Id == id) is { } ghoul ? ghoul.IsVariant ? _strongGhoul : _ghoul
            : _world.Bats.Any(bat => bat.Id == id) ? _bat
            : _world.CrossbowSkeletons.Any(skeleton => skeleton.Id == id) ? _skeleton
            : _world.CryptWardens.Any(warden => warden.Id == id) ? _warden
            : _world.Gorm?.Id == id ? _gormModel : null;
        var parts = model?.Parts ?? [BoxesAsParts()];
        for (var part = 0; part < parts.Count; part++)
        {
            var (corners, triangles) = parts[part];
            for (var i = 0; i < triangles.Count; i += 3)
            {
                yield return (Vector3.Transform(corners[triangles[i]], frames[part]), Vector3.Transform(corners[triangles[i + 1]], frames[part]), Vector3.Transform(corners[triangles[i + 2]], frames[part]));
            }
        }

        static (IReadOnlyList<Vector3>, IReadOnlyList<ushort>) BoxesAsParts()
        {
            var (corners, triangles) = (new List<Vector3>(), new List<ushort>());
            foreach (var (size, centre) in DummyBoxes)
            {
                foreach (var outward in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ })
                {
                    var (right, up) = (new Vector3(outward.Y, outward.Z, outward.X), new Vector3(outward.Z, outward.X, outward.Y));
                    var first = (ushort)corners.Count;
                    corners.AddRange(new[] { -right - up, right - up, right + up, up - right }.Select(side => centre + ((outward + side) * size / 2f)));
                    triangles.AddRange([first, (ushort)(first + 1), (ushort)(first + 2), first, (ushort)(first + 2), (ushort)(first + 3)]);
                }
            }

            return (corners, triangles);
        }
    }

    /// <summary>After a tick of the world: its events, before anything is drawn.</summary>
    public void Tick()
    {
        foreach (var gameEvent in _world.Events)
        {
            Tell(gameEvent);
        }

        _hold.Step(Frame);
        _time += Frame;
        _bats.Tick(_world.Bats, _time);
        _skeletons.Tick(_world.CrossbowSkeletons);
        _skeletons.Update(_hold, Frame);
        _wardens.Update(_hold);
        _tremble.Step(Frame);
        foreach (var id in _jerks.Keys.ToList())
        {
            _jerks[id] = _jerks[id].After(_hold.SecondsFor(id), _hold.FlashSecondsFor(id));
        }

        if (_world.Gorm is { } gorm)
        {
            _gorm.Tick(gorm);
        }
    }

    /// <summary>One picture: every living figure says where it is.</summary>
    public void Draw()
    {
        foreach (var dummy in _world.Dummies.Where(dummy => dummy.IsHittable))
        {
            Figures.Of(dummy.Id).Show(_dummy, [Matrix4x4.CreateTranslation(dummy.Position)]);
        }

        foreach (var ghoul in _world.Ghouls.Where(ghoul => !ghoul.IsDead))
        {
            Draw(ghoul);
        }

        foreach (var bat in _world.Bats.Where(bat => !bat.IsDead))
        {
            Draw(bat);
        }

        foreach (var skeleton in _world.CrossbowSkeletons.Where(skeleton => !skeleton.IsDead))
        {
            var shake = Matrix4x4.CreateTranslation(_tremble.Show(skeleton));
            Figures.Of(skeleton.Id).Show(_skeleton.Skin, [.. _skeletons.BonesOf(skeleton).Select(bone => bone.Frame * shake)]);
        }

        foreach (var warden in _world.CryptWardens.Where(warden => !warden.IsDead))
        {
            Draw(warden);
        }

        if (_world.Gorm is { IsDead: false } gorm)
        {
            Draw(gorm);
        }
    }

    private void Tell(GameEvent gameEvent)
    {
        _hold.OnEvent(gameEvent, 0f);
        _bats.OnEvent(gameEvent);
        _skeletons.OnEvent(gameEvent);
        _wardens.OnEvent(gameEvent);
        if (gameEvent is GhoulHit { Kind: DamageKind.Strike } struck)
        {
            _jerks[struck.GhoulId] = HitReaction.Struck(struck.Critical);
        }

        if (gameEvent is not TargetHitBy hit)
        {
            return;
        }

        var attacker = _world.Player.Position;
        if (_world.Ghouls.Any(ghoul => ghoul.Id == hit.TargetId))
        {
            _ghoulRecoils.Hit(hit.TargetId, hit.Weapon, attacker, 0f);
            _staggers.Hit(hit.TargetId, hit.Weapon);
        }

        if (_world.Bats.Any(bat => bat.Id == hit.TargetId))
        {
            _batRecoils.Hit(hit.TargetId, hit.Weapon, attacker, 0f);
        }

        _tremble.OnEvent(hit);
        _wardens.OnHit(hit, attacker, 0f);
        _skeletons.OnHit(hit, attacker, 0f);
    }

    // As ModelGhoulView.
    private void Draw(Ghoul ghoul)
    {
        var model = ghoul.IsVariant ? _strongGhoul : _ghoul;
        var seconds = _hold.SecondsFor(ghoul.Id);
        var gait = _gaits.GetValueOrDefault(ghoul.Id);
        gait = GhoulGait.Advance(gait.Phase, gait.Crawl, GhoulGait.SpeedOf(ghoul.Velocity), GhoulGait.SecondsOf(ghoul, seconds));
        gait.Phase = GhoulGait.InStep(gait.Phase, ghoul.Leap, seconds);
        _gaits[ghoul.Id] = gait;
        var turns = new Matrix4x4[GhoulPose.Parts.Count];
        var posture = _strikes.Show(ghoul, new GhoulMotion(ghoul.WindUpProgress, 0f, gait.Phase, gait.Crawl), seconds);
        posture.Turns(turns);
        var yaw = YawOf(ghoul.Facing);
        var stagger = _staggers.Show(ghoul, yaw, seconds, Frame);
        if (stagger.Took)
        {
            _ghoulRecoils.Dismiss(ghoul.Id);
        }

        var recoil = _ghoulRecoils.Show(
            ghoul.Id, ghoul.Position, yaw, seconds, GhoulRecoilPose.Reacts(ghoul), GhoulRecoilPose.MayTurn(ghoul), ghoul.IsDead, GhoulRecoilPose.WarningOf(ghoul));
        var took = recoil.Took || stagger.Took;
        var jerk = _jerks.GetValueOrDefault(ghoul.Id);
        jerk = took ? jerk with { Flinch = 0f } : jerk;
        var shake = _tremble.Show(ghoul, recoil.Yaw, took);
        _jerks[ghoul.Id] = jerk = _tremble.Still(ghoul, jerk);
        var place = Matrix4x4.CreateScale(ghoul.SizeScale) * Matrix4x4.CreateRotationY(recoil.Yaw) * Matrix4x4.CreateTranslation(_hold.Shown(ghoul.Id, ghoul.ShownPosition));
        Matrix4x4 figure;
        if (recoil.Active || stagger.Active)
        {
            figure = GhoulRecoilPose.Pose(posture, recoil, model.Rig.Pivots, turns, stagger) * place;
            _leapSteps.Forget(ghoul.Id);
        }
        else
        {
            _leapSteps.Hold(ghoul, posture, place, model.Rig.Pivots, turns, seconds);
            figure = posture.Figure(jerk.EasedFlinch, 0f) * place;
        }

        Show(ghoul.Id, model, turns, figure * Matrix4x4.CreateTranslation(shake));
    }

    // As ModelBatView.
    private void Draw(Bat bat)
    {
        var look = _bats.Look(bat, _time);
        var toViewer = _world.Player.EyePosition - look.Place;
        var recoil = BatRecoilPose.Show(_batRecoils, bat, look, MathF.Atan2(toViewer.X, toViewer.Z), Frame, deathTold: false);
        var (posture, angles) = (look.Posture, look.Posture.Angles);
        var screeches = look.Stance == BatStance.Screeching;
        if (screeches)
        {
            var wings = MathF.Sin(look.Seconds * 70f) * 6f;
            angles = angles with { InnerUp = angles.InnerUp + wings, OuterUp = angles.OuterUp + wings };
        }

        var turns = new Matrix4x4[BatPose.Parts.Count];
        var thrown = recoil.Active ? BatRecoilPose.Pose(angles, recoil, turns) : default;
        if (!recoil.Active)
        {
            BatPose.Turns(angles, turns);
        }

        var shiver = screeches ? MathF.Sin(look.Seconds * 90f) * 0.025f : 0f;
        Show(
            bat.Id, _bat, turns,
            Matrix4x4.CreateRotationZ(thrown.RollDegrees * MathF.PI / 180f) *
            Matrix4x4.CreateTranslation(new Vector3(shiver + posture.Side, (BodySizes.Bat.Height / 2f) + posture.Rise, posture.Forward) + thrown.Move) *
            Matrix4x4.CreateRotationY(recoil.Yaw) *
            Matrix4x4.CreateTranslation(look.Place));
    }

    // As ModelCryptWardenView.
    private void Draw(CryptWarden warden)
    {
        var posed = new Matrix4x4[CryptWardenLook.Parts.Count];
        var recoil = _wardens.RecoilOf(warden);
        CryptWardenSwing.Pose(_wardens.FilmOf(warden), _warden.Pivots, posed);
        WardenRecoilPose.Apply(recoil, _warden.Pivots, posed);
        var place = recoil.Under(_wardens.Of(warden.Id)).Jerk * Placed(warden.ShownPosition, warden.Facing);
        Figures.Of(warden.Id).Show(_warden.Skin, [.. posed.Select(part => part * place)]);
    }

    // As ModelGormView.
    private void Draw(Gorm gorm)
    {
        var speed = new Vector2(gorm.Velocity.X, gorm.Velocity.Z).Length();
        _stride += (gorm.State == GormState.Charging ? 0f : speed) * Frame * 1.6f * MathF.PI;
        var turns = new Matrix4x4[GormPose.Parts.Count];
        var lift = _gorm.Turns(_gormModel.Rig, _gorm.Timed(GormMotion.Of(gorm, _stride, MathF.Min(1f, speed))), turns);
        Show(
            gorm.Id, _gormModel, turns,
            Matrix4x4.CreateTranslation(0f, lift, 0f) * Placed(gorm.Position, gorm.Facing) * Matrix4x4.CreateTranslation(_tremble.Show(gorm)));
    }

    private void Show(int id, Model model, Matrix4x4[] turns, Matrix4x4 figure)
    {
        var frames = new Matrix4x4[turns.Length];
        model.Rig.Pose(turns, figure, frames);
        Figures.Of(id).Show(model.Skin, frames);
    }

    private static float YawOf(Vector3 facing) => MathF.Atan2(facing.X, facing.Z);

    private static Matrix4x4 Placed(Vector3 position, Vector3 facing) => Matrix4x4.CreateRotationY(YawOf(facing)) * Matrix4x4.CreateTranslation(position);

    private sealed record Model(Rig Rig, Vector3[] Pivots, FigureSkin Skin, IReadOnlyList<(IReadOnlyList<Vector3> Corners, IReadOnlyList<ushort> Triangles)> Parts)
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Model> Read = new();

        public static Model Of(string path, IReadOnlyList<RigPart> parts, Func<int, bool>? solid = null) => Read.GetOrAdd(path, _ =>
        {
            var file = File.ReadAllBytes(path);
            var meshes = GlbMeshes.Read(file);
            var nodes = GlbScene.Read(file);
            Vector3[] pivots = [.. parts.Select(part => nodes.First(node => node.Name == part.Name).Pivot)];
            var surfaces = parts.Select((part, index) => (
                (IReadOnlyList<Vector3>)[.. meshes[part.Name].Corners.Select(corner => corner - pivots[index])],
                (IReadOnlyList<ushort>)(solid?.Invoke(index) ?? true ? [.. meshes[part.Name].Triangles.Select(corner => (ushort)corner)] : []))).ToList();
            return new Model(new Rig(parts, pivots), pivots, new FigureSkin(surfaces), surfaces);
        });
    }
}

/// <summary>The throwing knives of a real world as the game's view draws them (<c>ThrownKnifeView</c>, issue #1875), without the run out of the hand.</summary>
/// <param name="figures">Where the enemies are drawn.</param>
/// <param name="bends">False: in flight the knives stay on their line to the end, as if the figures were not known.</param>
internal sealed class KnivesAsDrawn(DrawnFigures figures, bool bends = true)
{
    private readonly FlightTrails _trails = new(FlightTrail.Knife, FlightTrail.OfKnife);
    private readonly StuckKnifeSeats _seats = new(figures);
    private readonly KnifeArrivals _arrivals = new();

    public FlightTrails Trails => _trails;

    public void Tick(GameWorld world)
    {
        foreach (var gameEvent in world.Events)
        {
            _trails.OnEvent(gameEvent);
        }

        _trails.Step(world.FlyingKnives, world.Level, world.Targets, bends ? figures : null);
        _seats.Keep(world.StuckKnives);
        _arrivals.Tick(world.FlyingKnives, world.StuckKnives);
    }

    /// <summary>The knife <paramref name="thrown"/> in flight, from its file into the world.</summary>
    public Matrix4x4 Flying(ThrownKnife thrown, float alpha = 1f)
    {
        var head = _trails.Head(thrown.Id, alpha) ?? new TrailHead(thrown.Position, thrown.Direction, 0f, 1f);
        var pose = ThrowingKnivesPose.Flying(head.Point, head.Direction, thrown.RangeLeft + head.StillToFly);
        _arrivals.Flying(thrown.Id, pose, alpha);
        return pose;
    }

    /// <summary>The knife <paramref name="held"/> in a figure, where it is drawn <paramref name="alpha"/> of the way to the next tick; null without a seat.</summary>
    public Matrix4x4? Stuck(StuckKnife held, float alpha = 1f)
    {
        if (Seat(held) is not { } seated)
        {
            return null;
        }

        _trails.EndAt(held.Id, seated.Point);
        return _arrivals.Stuck(held.Id, seated.Pose, alpha);
    }

    /// <summary>At the end of a picture.</summary>
    public void Shown() => _trails.Shown();

    public SeatedKnife? Seat(StuckKnife held) => _seats.Of(held, _trails.HitOf(held.Id, held.Direction));
}
