using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// One attack of Gorm as the game plays it (issue #1513): a real Gorm and one player in an open hall, ticked together;
/// after every tick the <see cref="GormAnimator"/> gives his pose, as the view draws it (the figure at the origin, facing
/// +Z). The samples start with the last walking tick before the wind-up and end with the first one after the attack.
/// </summary>
internal sealed class GormStrikeRun
{
    public static readonly Rig Rig = LoadRig();

    private readonly Level _level = Hall();
    private readonly Player _player;
    private readonly GormAnimator _animator = new();
    private Action<GormStrikeRun>? _afterAct;

    private GormStrikeRun(float distance, Balance balance)
    {
        _player = new Player(_level, new Random(0), balance: balance);
        Gorm = new Gorm(9, _player.Position + new Vector3(0f, 0f, distance), new Random(1), -Vector3.UnitZ, balance);
    }

    public Gorm Gorm { get; }

    public List<Sample> Samples { get; } = [];

    /// <summary>One tick as drawn: what Gorm did, and where every part of him is.</summary>
    public sealed record Sample(GormState State, GormMotion Motion, Matrix4x4[] Frames, Vector3? Hook)
    {
        public Vector3 At(string part, Vector3 local) => Vector3.Transform(local, Frames[GormPose.IndexOf(part)]);

        /// <summary>The grip of the chain.</summary>
        public Vector3 Fist => At(GormPose.ChainForearm, GormPose.Fist);

        /// <summary>The middle of the club's iron head.</summary>
        public Vector3 ClubHead => At(GormPose.Club, new Vector3(0.04f, -0.25f, 0.95f));

        /// <summary>The farthest any pivot, the grip or the club's head moved since <paramref name="before"/> (metres).</summary>
        public float Jump(Sample before)
        {
            var farthest = MathF.Max(Vector3.Distance(Fist, before.Fist), Vector3.Distance(ClubHead, before.ClubHead));
            for (var i = 0; i < GormPose.BodyPartCount; i++)
            {
                farthest = MathF.Max(farthest, Vector3.Distance(Frames[i].Translation, before.Frames[i].Translation));
            }

            return farthest;
        }
    }

    /// <summary>
    /// Records <paramref name="attack"/> with the player <paramref name="distance"/> metres ahead. In phase 2 he first
    /// loses half his health and roars. <paramref name="during"/> is called after every recorded tick - to break the
    /// attack off; the run ends <paramref name="after"/> ticks past the first one outside the attack.
    /// <paramref name="afterAct"/> is called in every tick between Gorm's turn and the picture's, where a world's music
    /// lets him roar.
    /// </summary>
    public static GormStrikeRun Record(
        GormAttack attack, bool phase2, float distance = 3f, Balance? balance = null, Action<GormStrikeRun>? during = null, int after = 0,
        Action<GormStrikeRun>? afterAct = null)
    {
        // Without the charge: after the roar he would run first, and the attack asked for comes from wherever that left him.
        var values = balance ?? Tough;
        var run = new GormStrikeRun(distance, values with { Gorm = values.Gorm with { ChargeRange = 0f } });
        if (phase2)
        {
            run.Gorm.TakeDamage((run.Gorm.MaxHealth / 2) + 1, new List<GameEvent>());
            run.Gorm.BeginPhase2(new List<GameEvent>());
            run.Until(() => run.Gorm.State != GormState.Roaring);
        }

        run._afterAct = afterAct;
        var last = run.Latest();
        run.Until(() =>
        {
            if (run.Gorm.Attack == attack && run.Gorm.State == GormState.WindingUp)
            {
                return true;
            }

            last = run.Latest();
            return false;
        });
        run.Samples.Add(last);
        run.Samples.Add(run.Latest());

        var outside = 0;
        for (var tick = 0; tick < 1200 && outside <= after; tick++)
        {
            run.Tick();
            run.Samples.Add(run.Latest());
            during?.Invoke(run);
            var state = run.Gorm.State;
            var inside = !run.Gorm.IsDead && run.Gorm.Attack == attack && state is not (GormState.Walking or GormState.Roaring);
            outside += inside ? 0 : 1;
        }

        return run;
    }

    /// <summary>
    /// The roar out of his walk: he walks <paramref name="ticks"/> ticks in phase 1 towards a player
    /// <paramref name="distance"/> metres ahead, then roars; <paramref name="during"/> is called after every tick of it.
    /// </summary>
    public static void RoarWhileWalking(int ticks, float distance, Balance balance, Action<GormStrikeRun> during)
    {
        var run = new GormStrikeRun(distance, balance);
        for (var tick = 0; tick < ticks; tick++)
        {
            run.Tick();
            Assert.Equal(GormState.Walking, run.Gorm.State);
        }

        run._afterAct = walking => walking.Roar();
        run.Tick();
        run._afterAct = null;
        while (run.Gorm.State == GormState.Roaring)
        {
            run.Samples.Add(run.Latest());
            during(run);
            run.Tick();
        }
    }

    /// <summary>He roars into phase 2 - nothing once he has.</summary>
    public void Roar() => Gorm.BeginPhase2(new List<GameEvent>());

    /// <summary>The frames of <paramref name="motion"/> alone, without what came before it.</summary>
    public static Matrix4x4[] FramesOf(GormMotion motion) => Frames(new GormAnimator(), motion);

    private void Until(Func<bool> reached)
    {
        for (var tick = 0; tick < 3600; tick++)
        {
            Tick();
            if (reached())
            {
                return;
            }
        }

        throw new InvalidOperationException($"Gorm never got there: {Gorm.State}, {Gorm.Attack}.");
    }

    private void Tick()
    {
        _player.Tick(PlayerInput.None);
        Gorm.Act(_level, [_player], [_player.Body], new List<GameEvent>());
        _afterAct?.Invoke(this);
        _animator.Tick(Gorm);
    }

    private Sample Latest()
    {
        var motion = _animator.Timed(GormMotion.Of(Gorm, 0f, 0f));
        motion = Gorm.IsDead ? GormAnimator.Dead(motion) : motion;
        return new Sample(Gorm.State, motion, Frames(_animator, motion), Gorm.Hook);
    }

    private static Matrix4x4[] Frames(GormAnimator animator, GormMotion motion)
    {
        var turns = new Matrix4x4[Rig.Count];
        var frames = new Matrix4x4[Rig.Count];
        var lift = animator.Turns(Rig, motion, turns);
        Rig.Pose(turns, Matrix4x4.CreateTranslation(0f, lift, 0f), frames);
        return frames;
    }

    private static Level Hall()
    {
        var rows = Enumerable.Range(0, 25).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, 3) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows));
    }

    private static Rig LoadRig()
    {
        var file = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));
        return new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
    }
}
