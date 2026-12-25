// Issue #1591: one whole Gorm fight as a clip scene of the v0.14.0 game. The hook adds the scene, lets Gorm's health
// run down on a schedule, and renders the music with the game's own planner and mixer classes, tick for tick.
using System.Globalization;
using System.Reflection;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Game.Audio.Mixer;

internal class StartupHook
{
    public static void Initialize() => Kampf.Add();
}

internal static class Kampf
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const int Fpt = 735;

    public static void Add()
    {
        var wrapper = MotionScenes.All;
        var clips = wrapper as List<MotionScene> ?? (List<MotionScene>)wrapper.GetType().GetFields(Hidden)
            .Single(f => typeof(IList<MotionScene>).IsAssignableFrom(f.FieldType)).GetValue(wrapper)!;
        clips.Add(new MotionScene("hf-kampf", "Gorm, whole fight, with the music", Fight, 4));
    }

    private static unsafe MusicSource Load(MusicTrack track)
    {
        var path = Path.Combine(Environment.GetEnvironmentVariable("KAMPF_AUDIO")!, SoundBoard.MusicFile(track)!);
        var wave = Raylib.LoadWave(path);
        Raylib.WaveFormat(ref wave, 44100, 32, 2);
        var floats = Raylib.LoadWaveSamples(wave);
        var shorts = new short[(int)wave.FrameCount * 2];
        for (var i = 0; i < shorts.Length; i++)
        {
            shorts[i] = (short)Math.Round(Math.Clamp(floats[i], -1f, 1f) * short.MaxValue);
        }

        Raylib.UnloadWaveSamples(floats);
        Raylib.UnloadWave(wave);
        return new MusicSource(new PcmClip(shorts), null);
    }

    private static PhotoSetup Fight(PhotoStudio studio)
    {
        var ticks = int.TryParse(Environment.GetEnvironmentVariable("KAMPF_TICKS"), out var wantedTicks) ? wantedTicks : 88 * 60;
        const int thresholdAt = 40 * 60, deathAt = 78 * 60;
        var world = studio.BeforeGorm(8f, 1_000_000);
        var cues = new SoundCues(1);
        var sources = new[] { MusicTrack.Catacombs, MusicTrack.BossFight, MusicTrack.Antechamber }.ToDictionary(t => t, Load);
        var adapter = new MusicPlanAdapter(44100, t => sources.GetValueOrDefault(t), MusicPieces.InRun);
        var engine = new MusicEngine(44100);
        var mixer = new MusicMixer();
        var run = new RunMusic();
        var block = new float[Fpt * 2];
        var wav = new BinaryWriter(File.Create(Environment.GetEnvironmentVariable("KAMPF_RAW")!));
        var tick = 0;
        var begun = false;
        

        void Music()
        {
            var score = world.Music.Score;
            // As SoundPlayer does it: the plan and the engine count in the world's ticks, and the engine follows them.
            // The studio's world does not start at tick 0; a stream counted from 0 never reaches the boss piece.
            var clock = new CoreReading(world.Ticks, 0f, world);
            if (!begun)
            {
                Console.WriteLine(string.Create(Inv, $"MUS-START world tick {world.Ticks}"));
                adapter.Music = world.Balance.Music;
                engine.Begin(adapter.Begin(score, world.Ticks, true), clock);
                begun = true;
            }
            else
            {
                engine.Follow(clock);
                if (adapter.Step(world.Ticks, score) is { } changed)
                {
                    engine.Plan(changed);
                    Console.WriteLine($"PLAN at tick {world.Ticks}: " + string.Join(", ",
                        score.Plan.Select(e => $"{e.Tick} {e.Kind} {e.Track} {e.Section}")));
                }
            }

            var volume = mixer.Step(new MusicWish(MusicTrack.Catacombs, false), 1f / 60).Volume;
            var content = engine.ContentFrame;
            engine.Fill(block, Fpt, 0);
            foreach (var sample in block)
            {
                wav.Write(Math.Clamp(sample * volume, -1f, 1f));
            }

            var piece = "-";
            var bar = 0;
            var plan = engine.CurrentPlan;
            if (plan.Segments.Count > 0)
            {
                var segment = plan.Segments[MixRenderer.SegmentAt(plan, Fpt, content)];
                var into = content - (segment.StartTick * Fpt);
                if (into >= 0 && (segment.Loops || into < segment.Frames))
                {
                    var position = segment.FirstFrame + (into % segment.Frames);
                    var track = sources.First(p => ReferenceEquals(p.Value.Base, segment.Base)).Key;
                    piece = track.ToString();
                    bar = (int)(position / (MusicPieces.InRun[track].TicksPerBar * (long)Fpt)) + 1;
                }
            }

            var gorm = world.Gorm;
            var hp = gorm is null ? 0 : 100.0 * gorm.Health / gorm.MaxHealth;
            var planned = score.Track == MusicTrack.BossFight ? score.Section : score.Track.ToString();
            Console.WriteLine(string.Create(Inv,
                $"MUS {tick} {hp:0} {(gorm?.IsInPhase2 == true ? 2 : 1)} {planned ?? "-"} {piece} {bar} {volume:0.000}"));
        }

        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = t =>
            {
                tick = t;
                if (world.Gorm is not { } gorm)
                {
                    return PlayerInput.None;
                }

                if (!gorm.IsDead)
                {
                    var tension = world.Balance.Music.TensionHealth;
                    var threshold = (int)(gorm.MaxHealth * tension);
                    var wanted = t < thresholdAt
                        ? gorm.MaxHealth - ((gorm.MaxHealth - threshold - 1) * t / thresholdAt)
                        : threshold - (threshold * (t - thresholdAt) / (deathAt - thresholdAt));
                    var damage = gorm.Health - Math.Max(0, wanted);
                    if (damage > 0)
                    {
                        gorm.TakeDamage(Math.Min(damage, gorm.Health), new List<GameEvent>());
                    }

                    PhotoStudio.Face(world.Player, gorm.Position + new System.Numerics.Vector3(0f, 1.6f, 0f));
                }

                return PlayerInput.None;
            },
            StopWhen = w =>
            {
                run.Read(w);
                Music();
                foreach (var cue in cues.For(w, SoundPack.Default, SoundListener.Of(w.Player)))
                {
                    Console.WriteLine(string.Create(Inv, $"CUE {tick} {cue.Kind} {cue.File} {cue.Volume:0.0000} {cue.Pan:0.0000} {(cue.Stop ? 1 : 0)}"));
                }

                wav.Flush();
                return false;
            },
        };
    }
}
