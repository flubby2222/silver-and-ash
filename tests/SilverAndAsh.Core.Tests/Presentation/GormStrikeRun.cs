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

    private readonly Level _level;
    private readonly Player _player;
    private readonly GormAnimator _animator = new();
    private Action<GormStrikeRun>? _afterAct;
    private Func<GormStrikeRun, PlayerInput>? _input;

    private GormStrikeRun(float distance, Balance balance, Level? level = null)
    {
        _level = level ?? Hall();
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
    /// lets him roar. The player stands still, or does <paramref name="input"/> in every tick from the wind-up on.
    /// </summary>
    public static GormStrikeRun Record(
        GormAttack attack, bool phase2, float distance = 3f, Balance? balance = null, Action<GormStrikeRun>? during = null, int after = 0,
        Action<GormStrikeRun>? afterAct = null, Func<GormStrikeRun, PlayerInput>? input = null)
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
        run._input = input;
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

    /// <summary>
    /// His walk as the view draws it (issue #1683): a player stands <paramref name="distance"/> metres ahead, he comes
    /// towards them - or stands, once he is close enough - for <paramref name="ticks"/> ticks, in phase 2 after his roar;
    /// every sample with the stride the view counts from his speed. <paramref name="stagger"/> staggers him for that long
    /// (seconds) before the first of these ticks. <paramref name="during"/> is called after every tick.
    /// </summary>
    public static void Walk(bool phase2, int ticks, float distance, Balance balance, Action<GormStrikeRun> during, float stagger = 0f)
    {
        var run = new GormStrikeRun(distance, balance);
        if (phase2)
        {
            run.Gorm.TakeDamage((run.Gorm.MaxHealth / 2) + 1, new List<GameEvent>());
            run.Gorm.BeginPhase2(new List<GameEvent>());
            run.Until(() => run.Gorm.State != GormState.Roaring);
        }

        if (stagger > 0f)
        {
            Assert.True(run.Gorm.Stagger.TryStart(new StaggerStep { Seconds = stagger }, 0));
        }

        var stride = 0f;
        for (var tick = 0; tick < ticks; tick++)
        {
            run.Tick();
            Assert.Equal(GormState.Walking, run.Gorm.State);
            var speed = new Vector2(run.Gorm.Velocity.X, run.Gorm.Velocity.Z).Length();
            stride += speed * SimulationClock.SecondsPerTick * 1.6f * MathF.PI;
            var motion = run._animator.Timed(GormMotion.Of(run.Gorm, stride, MathF.Min(1f, speed)));
            run.Samples.Add(new Sample(run.Gorm.State, motion, Frames(run._animator, motion), run.Gorm.Hook));
            during(run);
        }
    }

    /// <summary>How far the player is from him over the ground, in metres.</summary>
    public float Distance => ((_player.Position - Gorm.Position) with { Y = 0f }).Length();

    /// <summary>
    /// The roar out of his walk and <paramref name="charges"/> whole charges after it, until he has walked for a few ticks
    /// again. The player starts <paramref name="distance"/> metres ahead of him in row <paramref name="row"/> of a long,
    /// wide hall (the wall at their back is <paramref name="row"/> cells away) and does <paramref name="input"/> in every tick;
    /// <paramref name="during"/> is called after every tick, the roar's too.
    /// </summary>
    public static void Charge(
        int row, float distance, Balance balance, int charges, Func<GormStrikeRun, PlayerInput> input, Action<GormStrikeRun> during)
    {
        const int WalkTicks = 5;
        var run = new GormStrikeRun(distance, balance, Hall(70, row, 31)) { _input = input };
        run.Gorm.TakeDamage((run.Gorm.MaxHealth / 2) + 1, new List<GameEvent>());
        run.Tick();
        run.Roar();
        var ended = 0;
        var walked = 0;
        for (var tick = 0; tick < 3600 && walked < WalkTicks; tick++)
        {
            var charging = run.Gorm.State == GormState.Charging;
            run.Tick();
            run.Samples.Add(run.Latest());
            during(run);
            ended += charging && run.Gorm.State != GormState.Charging ? 1 : 0;
            walked = ended == charges && run.Gorm.State == GormState.Walking ? walked + 1 : 0;
        }

        Assert.True(walked == WalkTicks, $"After {ended} charges: {run.Gorm.State}, {run.Gorm.Attack}.");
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
        _player.Tick(_input?.Invoke(this) ?? PlayerInput.None);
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

    private static Level Hall(int depth = 25, int row = 3, int width = 15)
    {
        var rows = Enumerable.Range(0, depth)
            .Select(z => new string(Enumerable.Range(0, width).Select(x => (x, z) == (width / 2, row) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows));
    }

    private static Rig LoadRig()
    {
        var file = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));
        return new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
    }
}
