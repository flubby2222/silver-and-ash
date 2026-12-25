// Probe for issue #1591: the game's music chain (GameLoop.UpdateSound + SoundPlayer.Update + MusicStream) without a
// sound device, frame by frame, with a model of the two-halves audio buffer. Notes what is HEARD (file bar) next to
// Gorm's state at that moment. Nothing is played, no window.
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Audio.Mixer;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var mode = args.Length > 0 ? args[0] : "straight";
var outDir = args.Length > 1 ? args[1] : ".";
Directory.CreateDirectory(outDir);
var summary = new StringBuilder();
var bad = 0;
var total = 0;
var rebases = 0;
var jumps = 0;
var starts = 0;
var drops = 0;
var fights = 0;

void Report(string name, Sim sim, bool writeLog)
{
    total++;
    var text = sim.Log.ToString();
    int Count(string what) => text.Split(what).Length - 1;
    rebases += Count("(Rebase)");
    jumps += Count("-- Sprung");
    starts += Count("startet neu");
    drops += Count(" DROP |");
    fights += System.Text.RegularExpressions.Regex.Matches(text, @"BossFight  1 phase1").Count;
    if (sim.Hits.Count > 0)
    {
        bad++;
        if (bad <= 40)
        {
            summary.AppendLine($"HIT {name}: {string.Join(" | ", sim.Hits.Take(4))}");
            File.WriteAllText(Path.Combine(outDir, $"hit-{name}.txt"), sim.Log.ToString());
        }
    }

    if (writeLog)
    {
        File.WriteAllText(Path.Combine(outDir, $"{name}.txt"), sim.Log.ToString());
    }
}

if (mode == "straight")
{
    var s = new Sim(1);
    s.ToBossRoom();
    s.Fight(thresholdAfter: 24, dieAfter: 62);
    s.Seconds(12);
    Report("kampf", s, true);
    foreach (var thr in new[] { 1.0, 5, 10, 17, 20, 24, 33, 40, 47, 55, 70 })
    {
        foreach (var after in new[] { 1.0, 9, 17, 30 })
        {
            var x = new Sim((int)(thr * 100 + after));
            x.ToBossRoom();
            x.Fight(thr, thr + after);
            x.Seconds(8);
            Report($"straight-{thr}-{after}", x, false);
        }
    }
}
else if (mode == "rebase")
{
    // Leave a run outside the fight and start the next one before the title music takes over (the Rebase path).
    var n = 0;
    foreach (var before in new[] { 0.5, 3.0, 20, 63, 66, 200, 700, 1900 })
    {
        foreach (var onTitle in new[] { 0.02, 0.1, 0.3, 0.6, 0.9, 1.4 })
        {
            foreach (var antechamber in new[] { false, true })
            {
                var x = new Sim(++n);
                x.Abort(before, onTitle, antechamber);
                x.ToBossRoom();
                x.Fight(40, 78);
                x.Seconds(10);
                Report($"rebase-{before}-{onTitle}-{(antechamber ? "vor" : "kat")}", x, n == 9);
            }
        }
    }
}
else if (mode == "fuzz")
{
    var from = int.Parse(args[2]);
    var count = int.Parse(args[3]);
    var kinds = args[4];
    for (var seed = from; seed < from + count; seed++)
    {
        var s = new Sim(seed);
        try
        {
            s.Fuzz(kinds);
        }
        catch (Exception e)
        {
            summary.AppendLine($"ERR seed {seed}: {e.Message}");
        }

        Report($"{kinds}-{seed}", s, false);
    }
}

else if (mode == "burst")
{
    // Uneven damage: long pauses after the threshold, one big blow, the threshold right on a section boundary.
    var lead = Balance.Default.Music.LeadTicks;
    var cases = new List<(string Name, bool Before, (long Tick, double Health)[] Blows, double Seconds)>();
    for (var t = 2; t <= 44; t += 3)
    {
        cases.Add(($"halten-{t}", false, [(0, 0.70), (t * 60, 0.66)], t + 45));
    }

    foreach (var t in new[] { 12, 18, 25, 30, 38 })
    {
        cases.Add(($"knapp-dann-gross-{t}", false, [(600, 0.675), (t * 60, 0.05)], t + 40));
    }

    foreach (var t in new[] { 3, 10, 17, 24, 31 })
    {
        cases.Add(($"ein-schlag-auf-5-{t}", false, [(t * 60, 0.05)], t + 40));
    }

    foreach (var t in new[] { 3, 17, 31 })
    {
        cases.Add(($"ein-schlag-tot-{t}", false, [(t * 60, 0.0)], t + 20));
    }

    foreach (var k in new[] { 4, 12, 16, 17, 20 })
    {
        cases.Add(($"tot-{k}s-nach-schwelle", false, [(1200, 0.66), (1200 + (k * 60), 0.0)], 20 + k + 20));
    }

    cases.Add(("vor-dem-versiegeln-verletzt", true, [(0, 0.50)], 60));
    foreach (var boundary in new long[] { 960, 1920, 2640, 3600 })
    {
        foreach (var off in new long[] { -lead - 2, -lead - 1, -lead, -lead + 1, -lead + 2, -1, 0, 1 })
        {
            cases.Add(($"grenze-{boundary}{off:+0;-0;+0}", false, [(boundary + off, 0.66)], (boundary / 60) + 45));
        }
    }

    var rows = new StringBuilder("Fall | Riser gehoert s nach Schwelle | Drop gehoert minus Bruellen sichtbar ms | Riser vor Bruellen s | Treffer\n");
    var n = 0;
    foreach (var (name, before, blows, seconds) in cases)
    {
        var x = new Sim(++n);
        x.Burst(before, blows, seconds);
        Report($"burst-{name}", x, name is "halten-20" or "knapp-dann-gross-25" or "grenze-1920-14" or "vor-dem-versiegeln-verletzt");
        string S(double v) => double.IsNaN(v) ? "-" : v.ToString("0.00");
        rows.AppendLine($"{name} | {S(x.RiserHeard - x.BelowAt)} | {S((x.DropHeard - x.RoarAt) * 1000)} | {S(x.RoarAt - x.RiserHeard)} | {x.Hits.Count}{(x.RoarAt >= 0 && double.IsNaN(x.DropHeard) ? " (kein Drop gehoert)" : "")}");
    }

    File.WriteAllText(Path.Combine(outDir, "burst.txt"), rows.ToString());
}

else if (mode == "esc")
{
    // The Esc menu opened a few ticks before a planned change and closed again: is the change still played?
    var rows = new StringBuilder("Wechsel | Esc so viele Ticks davor | Bossstueck gehoert | Riser | Drop | Treffer\n");
    var n = 0;
    foreach (var change in new[] { "boss", BossSections.Riser, BossSections.Drop })
    {
        foreach (var before in new[] { 1, 2, 3, 6 })
        {
            var x = new Sim(++n);
            x.EscBefore(change, before);
            Report($"esc-{change}-{before}", x, before == 1);
            var heard = x.Log.ToString().Contains("| BossFight ");
            string Y(bool v) => v ? "ja" : "NEIN";
            rows.AppendLine($"{change} | {before} | {Y(heard)} | {Y(!double.IsNaN(x.RiserHeard))} | {Y(!double.IsNaN(x.DropHeard))} | {x.Hits.Count}");
        }
    }

    File.WriteAllText(Path.Combine(outDir, "esc.txt"), rows.ToString());
}

summary.AppendLine($"{mode}: {total} sessions, {bad} with hits; {fights} boss piece starts, {rebases} rebases, {jumps} jumps, {starts} stream starts.");
Console.Write(summary.ToString());

internal sealed record Mark(int Offset, string Track, int Bar, long Content, bool Fading);

internal sealed class Block
{
    public required List<Mark> Marks;
    public int Played;
    public int Next;
}

internal sealed class Sim
{
    private const string Map = "##.P.##\n###.###\n#.....#\n#.....#\n###.###\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#..T..#\n#.....#";
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private const int BlockFrames = 4096;

    private readonly Random _random;
    private readonly Balance _balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };
    private readonly Dictionary<MusicTrack, MusicSource> _music = [];
    private readonly TickAccumulator _accumulator = new();
    private readonly MusicMixer _mixer = new();
    private readonly MusicDirector _director = new();
    private readonly MusicPlanAdapter _adapter;
    private readonly MusicEngine _engine = new(Rate);
    private readonly QueueModel _queue = new(Rate);
    private readonly RunMusic _runMusic = new();
    private readonly float[] _block = new float[BlockFrames * 2];
    private readonly Queue<Block> _device = new();
    private bool _playing;
    private bool _devicePaused;
    private float _volume;
    private double _now;
    private double _carry;
    private GameWorld _world;
    private int _worldNo;
    private bool _below;
    private bool _menuOpen;
    private bool _onTitle;
    private bool _runOver;
    private long _bossStart = -1;

    // When the threshold was reached, the roar of phase 2 was first on screen, the riser and the drop first heard.
    public double BelowAt { get; private set; } = double.NaN;

    public double RoarAt { get; private set; } = double.NaN;

    public double RiserHeard { get; private set; } = double.NaN;

    public double DropHeard { get; private set; } = double.NaN;

    public StringBuilder Log { get; } = new();

    public List<string> Hits { get; } = [];

    public double Stall { get; set; }

    public double StallChance { get; set; }

    public double PauseChance { get; set; }

    public double FrameSeconds { get; set; } = 1.0 / 60;

    public Sim(int seed)
    {
        _random = new Random(seed);
        _adapter = new MusicPlanAdapter(Rate, t => _music.GetValueOrDefault(t), MusicPieces.InRun);
        foreach (var (track, seconds) in new[] { (MusicTrack.Title, 72.0), (MusicTrack.Catacombs, 64.0), (MusicTrack.BossFight, 68.0), (MusicTrack.Antechamber, 40.0), (MusicTrack.Merchant, 40.0) })
        {
            _music[track] = new MusicSource(new PcmClip(new short[(int)(seconds * Rate) * 2]), null);
        }

        _world = NewWorld();
        Log.AppendLine("# Zeit s | Welt | gehört: Stück Takt (Abschnitt) | Gorm % Phase | geplant laut Core | Sprünge | Lautstärke");
    }

    private GameWorld NewWorld()
    {
        _worldNo++;
        _below = false;
        LevelDoor[] doors = [new(3, 1, 0, 1, RoomSide.South), new(3, 4, 1, 2, RoomSide.South, DoorKind.Boss)];
        var antechamber = Enumerable.Range(2, 2).SelectMany(z => Enumerable.Range(1, 5).Select(x => (x, z))).ToList();
        var hall = Enumerable.Range(5, 10).SelectMany(z => Enumerable.Range(1, 5).Select(x => (x, z))).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 7, 1, 0, [(2, 0), (3, 0), (4, 0)], [], []),
            new(1, RoomKind.Antechamber, "antechamber", 0, 2, 7, 2, 1, antechamber, [], []),
            new(2, RoomKind.Boss, "hall", 0, 5, 7, 10, 2, hall, [], []),
        ];
        return new GameWorld(LevelParser.Parse(Map), 1, _balance, doors, rooms);
    }

    // ---- one drawn frame, in the order of GameLoop.Frame ---------------------------------------------------------

    private void Frame(PlayerInput input, Action? menu = null)
    {
        var dt = FrameSeconds * (0.97 + (_random.NextDouble() * 0.06));
        if (Stall > 0)
        {
            dt = Stall;
            Stall = 0;
        }
        else if (StallChance > 0 && _random.NextDouble() < StallChance)
        {
            dt = 0.09 + (_random.NextDouble() * _random.NextDouble() * 3);
        }

        _now += dt;
        Hear(dt);
        UpdateSound((float)dt);
        menu?.Invoke();
        if (_onTitle)
        {
            return;
        }

        var ticks = _accumulator.Advance((float)dt);
        for (var i = 0; i < ticks; i++)
        {
            _world.Tick(input with { Paused = _menuOpen || _runOver });
            _runMusic.Read(_world);
        }

        if (!_runOver && (_world.ShouldRestart || _world.ShouldShowVictory) && _world.TakeEndSummary() is not null)
        {
            _runOver = true;
        }

        if (_world.Gorm is { } gorm && gorm.Health <= gorm.MaxHealth * _balance.Music.TensionHealth)
        {
            _below = true;
            if (double.IsNaN(BelowAt))
            {
                BelowAt = _now;
            }
        }

        // What the player sees of phase 2: the roar (the health bar has no mark for it).
        if (_world.Gorm is { IsInPhase2: true } seen && double.IsNaN(RoarAt))
        {
            RoarAt = _now;
            Log.AppendLine($"{_now,8:0.00} | == sichtbar: Gorm bruellt (Zustand {seen.State})");
        }

        foreach (var entry in _world.Music.Score.Plan)
        {
            if (_bossStart < 0 && entry.Kind == MusicChangeKind.Track && entry.Track == MusicTrack.BossFight)
            {
                _bossStart = entry.Tick;
            }
        }
    }

    private void UpdateSound(float seconds)
    {
        var wish = SoundBoard.MusicFor(new MusicSituation(_onTitle, _menuOpen, RunOver: _runOver, Part: _runMusic.PartIn(_world)));
        CoreReading? clock = _onTitle || _runOver ? null : new CoreReading(_world.Ticks, _accumulator.Alpha, _world);
        Update(wish, seconds, clock, _world.Music);
    }

    // SoundPlayer.Update, line for line.
    private void Update(MusicWish wish, float frameSeconds, CoreReading? clock, WorldMusic world)
    {
        var plan = MusicDirector.Plans(wish, clock is not null);
        var mix = _mixer.Step(_director.Wished(wish, plan), frameSeconds);
        var score = plan ? world.Score : null;
        var direction = _director.Step(mix, score, clock, () => _adapter.TrackAt(_engine.ContentTick), _music.ContainsKey);
        if (direction.Start)
        {
            StartMusic(direction.Track, direction.Planned ? score : null, clock);
        }

        if (direction.Silent)
        {
            return;
        }

        if (direction.Pause is { } hold)
        {
            Pause(hold);
        }

        if (direction.Rebase)
        {
#if OLDAPI
            _engine.Rebase(start => _adapter.Begin(score ?? MusicPlanAdapter.Idle(_director.Playing, start), start), clock!.Value, _adapter.StartTick, _queue.Queued(_now));
#else
            _engine.Rebase(start => _adapter.Begin(score ?? MusicPlanAdapter.Idle(_director.Playing, start), start, score is not null), clock!.Value, _adapter.StartTick, _queue.Queued(_now));
#endif
            Log.AppendLine($"{_now,8:0.00} | -- Uhr neu aufgesetzt (Rebase), Stück {_director.Playing}");
        }

        var following = direction.Follow ? clock : null;
        _engine.Follow(following);
        var at = following?.Tick ?? _engine.ContentTick;
        if (!_director.Paused && _adapter.Step(at, (direction.Follow && _director.Planned ? score : null) ?? MusicPlanAdapter.Idle(_director.Playing, _adapter.StartTick)) is { } changed)
        {
            _engine.Plan(changed);
        }

        _volume = mix.Volume;
        Pump();
    }

    private void StartMusic(MusicTrack track, MusicScore? score, CoreReading? clock)
    {
        _playing = false;
        _device.Clear();
        if (!_music.ContainsKey(track))
        {
            return;
        }

#if OLDAPI
        var begin = _adapter.Begin(score ?? MusicPlanAdapter.Idle(track, clock?.Tick ?? 0), clock?.Tick ?? 0);
#else
        var begin = _adapter.Begin(score ?? MusicPlanAdapter.Idle(track, clock?.Tick ?? 0), clock?.Tick ?? 0, score is not null);
#endif
        _engine.Begin(begin, clock);
        _volume = 0;
        _queue.Start(_now);
        _playing = true;
        _devicePaused = false;
        Log.AppendLine($"{_now,8:0.00} | -- Musik startet neu: {track}");
        Pump();
    }

    private void Pause(bool paused)
    {
        if (!_playing || paused == _devicePaused)
        {
            return;
        }

        if (paused)
        {
            _queue.Pause(_now);
        }
        else
        {
            _queue.Resume(_now);
        }

        _devicePaused = paused;
    }

    private void Pump()
    {
        if (!_playing || _devicePaused)
        {
            return;
        }

        while (_device.Count < 2)
        {
            var queued = _queue.Queued(_now);
            var start = _engine.ContentFrame;
            var jumps = _engine.Jumps;
            _engine.Fill(_block, BlockFrames, queued);
            var at = _engine.Jumps > jumps ? (int)(_engine.LastJumpFrame - start) : BlockFrames;
            var after = _engine.ContentFrame - BlockFrames;
            if (_engine.Jumps > jumps)
            {
                Log.AppendLine($"{_now,8:0.00} | -- Sprung um {(after - start) / (double)Rate:+0.000;-0.000} s");
            }

            var marks = new List<Mark>();
            for (var k = 0; k < BlockFrames; k += Fpt)
            {
                marks.Add(MarkAt(k, k < at ? start + k : after + k));
            }

            _device.Enqueue(new Block { Marks = marks });
            _queue.Wrote(BlockFrames);
        }
    }

    // The same arithmetic as MixRenderer.AddVoice: which file frame of which piece sounds at this content frame.
    private Mark MarkAt(int offset, long content)
    {
        var plan = _engine.CurrentPlan;
        if (plan.Segments.Count == 0)
        {
            return new Mark(offset, "-", 0, content, false);
        }

        var index = MixRenderer.SegmentAt(plan, Fpt, content);
        var segment = plan.Segments[index];
        var into = content - (segment.StartTick * Fpt);
        var fading = index > 0 && segment.CrossFadeTicks > 0 && into < (long)segment.CrossFadeTicks * Fpt;
        if (into < 0 || (!segment.Loops && into >= segment.Frames))
        {
            return new Mark(offset, "-", 0, content, fading);
        }

        var position = segment.FirstFrame + (into % segment.Frames);
        var track = _music.First(pair => ReferenceEquals(pair.Value.Base, segment.Base)).Key;
        var piece = MusicPieces.InRun[track];
        var bar = piece.TicksPerBar > 0 ? (int)(position / (piece.TicksPerBar * Fpt)) + 1 : 1;
        return new Mark(offset, track.ToString(), bar, content, fading);
    }

    // ---- what comes out of the loudspeaker during this frame ------------------------------------------------------

    private void Hear(double seconds)
    {
        if (!_playing || _devicePaused)
        {
            return;
        }

        var frames = (seconds * Rate) + _carry;
        var whole = (int)frames;
        _carry = frames - whole;
        while (whole > 0 && _device.Count > 0)
        {
            var block = _device.Peek();
            var take = Math.Min(whole, BlockFrames - block.Played);
            while (block.Next < block.Marks.Count && block.Marks[block.Next].Offset < block.Played + take)
            {
                Heard(block.Marks[block.Next++]);
            }

            block.Played += take;
            whole -= take;
            if (block.Played >= BlockFrames)
            {
                _device.Dequeue();
            }
        }
    }

    private string _lastLine = "";
    private readonly Dictionary<string, double> _bad = [];
    private long _percussionFrom;
    private int _percussionWorld;

    private static string SectionOf(string track, int bar) => track != "BossFight" ? "" : bar switch
    {
        <= 2 => "phase1",
        <= 8 => "phase1/loop",
        <= 16 => "RISER",
        <= 24 => "DROP",
        <= 32 => "percussion/phase2",
        _ => "outro",
    };

    private void Heard(Mark mark)
    {
        var gorm = _world.Gorm;
        var hp = gorm is null ? 0 : 100f * gorm.Health / gorm.MaxHealth;
        var phase2 = gorm?.IsInPhase2 == true;
        var planned = _world.Music.Score.Track == MusicTrack.BossFight ? _world.Music.Score.Section : _world.Music.Score.Track.ToString();
        var audible = _volume > 0.05f;
        if (audible && mark.Track == "BossFight" && mark.Bar is >= 9 and <= 16 && double.IsNaN(RiserHeard))
        {
            RiserHeard = _now;
        }

        if (audible && mark.Track == "BossFight" && mark.Bar is >= 17 and <= 24 && double.IsNaN(DropHeard))
        {
            DropHeard = _now;
        }

        var key = $"{_worldNo}|{mark.Track} {mark.Bar}|{(phase2 ? 2 : 1)}|{planned}";
        if (key != _lastLine && audible)
        {
            _lastLine = key;
            var flags = (_onTitle ? " TITEL" : "") + (_runOver ? " ENDBILD" : "") + (mark.Fading ? " Blende" : "");
            Log.AppendLine($"{_now,8:0.00} | W{_worldNo} | {mark.Track} {mark.Bar,2} {SectionOf(mark.Track, mark.Bar)} | Balken {hp,3:0}% Spiel P{(phase2 ? 2 : 1)} sieht P{(double.IsNaN(RoarAt) ? 1 : 2)} | {planned} | J{_engine.Jumps} | {_volume:0.00}{flags}");
        }

        var Step = Math.Min(Fpt, BlockFrames - mark.Offset) / (double)Rate;
        var boss = audible && mark.Track == "BossFight";
        var percussion = boss && !phase2 && mark.Bar is >= 25 and <= 32 && !_runOver && !_onTitle && planned == BossSections.Percussion;
        if (!percussion || _percussionWorld != _worldNo)
        {
            _percussionFrom = _world.Ticks;
            _percussionWorld = _worldNo;
        }
        Rule("Riser/Drop ohne Schwelle", boss && !_below && !phase2 && mark.Bar is >= 9 and <= 24);
        Rule("Drop in Phase 1", boss && !phase2 && hp > 0 && mark.Bar is >= 17 and <= 24);
        Rule("Percussion ausserhalb ihres Abschnitts", boss && !phase2 && mark.Bar is >= 25 and <= 32 && !mark.Fading && planned != BossSections.Percussion && !_runOver && !_onTitle);
        if (percussion && _world.Ticks - _percussionFrom > 1100)
        {
            Hit("Percussion laenger als 18 s Spielzeit am Stueck in Phase 1");
            _percussionFrom = _world.Ticks;
        }

        void Rule(string name, bool broken)
        {
            var sum = broken ? _bad.GetValueOrDefault(name) + Step : 0;
            _bad[name] = sum;
            // Outside a fight of the current world only what outlasts a fade-out counts.
            var inFight = _world.Music.Score.Track == MusicTrack.BossFight && !_runOver && !_onTitle;
            var limit = inFight ? 0.6 : 4.0;
            if (broken && sum >= limit && sum < limit + Step)
            {
                Hit(name + $" (Takt {mark.Bar}, Welt {_worldNo}, {hp:0}%, geplant {planned}{(_runOver ? ", Endbild" : "")}{(_onTitle ? ", Titel" : "")})");
            }
        }
    }

    private void Hit(string what)
    {
        Hits.Add($"{_now:0.00}s {what}");
        Log.AppendLine($"{_now,8:0.00} | ##### TREFFER: {what}");
    }

    // ---- what the player does -------------------------------------------------------------------------------------

    public void Seconds(double seconds, PlayerInput? input = null)
    {
        var until = _now + seconds;
        while (_now < until)
        {
            Frame(input ?? PlayerInput.None);
        }
    }

    private void Run(PlayerInput input, Func<bool> done, string what)
    {
        for (var i = 0; i < 60 * 600 && !done(); i++)
        {
            Frame(input);
        }

        if (!done())
        {
            throw new InvalidOperationException($"{what} (tick {_world.Ticks}, at {_world.Players[0].Position})");
        }
    }

    private void Walk(Vector2 move, Func<bool> done) => Run(PlayerInput.None with { Move = move }, done, "walk");

    private void Press()
    {
        var ticks = _world.Ticks;
        Run(PlayerInput.None with { Interact = true }, () => _world.Ticks > ticks, "press");
    }

    public void ToBossRoom()
    {
        Seconds(1 + (_random.NextDouble() * 6));
        Press();
        Walk(new Vector2(0f, 1f), () => _world.Players[0].Position.Z >= 6f);
        Seconds(1 + (_random.NextDouble() * 6));
        Walk(new Vector2(0f, 1f), () => _world.Players[0].Position.Z >= 7f);
        Press();
        Walk(new Vector2(0f, 1f), () => _world.Rooms[2].IsSealed);
    }

    // Gorm's health runs down evenly: the threshold after thresholdAfter seconds of the fight, his death after dieAfter.
    public void Fight(double thresholdAfter, double dieAfter, Action<double>? during = null)
    {
        var gorm = _world.Gorm!;
        var world = _world;
        var begin = _world.Ticks;
        var threshold = (int)(gorm.MaxHealth * _balance.Music.TensionHealth);
        while (ReferenceEquals(world, _world) && !gorm.IsDead && !_world.Player.IsDead)
        {
            var t = (_world.Ticks - begin) / 60.0;
            var wanted = t < thresholdAfter
                ? gorm.MaxHealth - ((gorm.MaxHealth - threshold - 1) * t / thresholdAfter)
                : threshold - (threshold * (t - thresholdAfter) / Math.Max(0.1, dieAfter - thresholdAfter));
            var damage = gorm.Health - Math.Max(0, (int)wanted);
            if (damage > 0)
            {
                gorm.TakeDamage(Math.Min(damage, gorm.Health), []);
            }

            Frame(PlayerInput.None);
            during?.Invoke(t);
        }
    }

    // Gorm's health is set to each value at its tick, counted from the start of the boss piece; no blows in between.
    public void Burst(bool hurtBeforeSealing, (long Tick, double Health)[] blows, double seconds)
    {
        void Set(double health)
        {
            var gorm = _world.Gorm!;
            var damage = gorm.Health - (int)(gorm.MaxHealth * health);
            if (damage > 0 && !gorm.IsDead)
            {
                gorm.TakeDamage(Math.Min(damage, gorm.Health), []);
            }
        }

        var next = 0;
        if (hurtBeforeSealing)
        {
            Seconds(0.5);
            Set(blows[next++].Health);
        }

        ToBossRoom();
        if (_bossStart < 0)
        {
            _bossStart = _world.Ticks; // the piece was never planned (hurt before sealing)
        }

        var end = _bossStart + (long)(seconds * 60);
        while (_world.Ticks < end)
        {
            while (next < blows.Length && _world.Ticks >= _bossStart + blows[next].Tick)
            {
                Set(blows[next++].Health);
            }

            Frame(PlayerInput.None);
        }
    }

    public void EscBefore(string change, int ticksBefore)
    {
        ToBossRoom();
        var gorm = _world.Gorm!;
        var done = false;
        var end = _bossStart + (60 * 60);
        while (_world.Ticks < end)
        {
            if (_world.Ticks >= _bossStart + 600 && gorm.Health > gorm.MaxHealth * 0.66f)
            {
                gorm.TakeDamage(gorm.Health - (int)(gorm.MaxHealth * 0.66f), []);
            }

            long target = change == "boss" ? _bossStart : -1;
            foreach (var entry in _world.Music.Score.Plan)
            {
                if (entry.Kind == MusicChangeKind.Section && entry.Section == change)
                {
                    target = entry.Tick;
                }
            }

            if (!done && target >= 0 && _world.Ticks >= target - ticksBefore)
            {
                done = true;
                Log.AppendLine($"{_now,8:0.00} | == Esc bei Tick {_world.Ticks}, Wechsel {change} bei {target}");
                Frame(PlayerInput.None, () => _menuOpen = true);
                Seconds(1);
                Frame(PlayerInput.None, () => _menuOpen = false);
            }

            Frame(PlayerInput.None);
        }
    }

    private void Esc(double seconds)
    {
        if (_runOver || _onTitle)
        {
            return;
        }

        Frame(PlayerInput.None, () => _menuOpen = true);
        Seconds(seconds);
        Frame(PlayerInput.None, () => _menuOpen = false);
    }

    private void Die() =>
        typeof(Player).GetMethod("TakeDamage", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(_world.Player, [2_000_000, new List<GameEvent>()]);

    private void NewRun() => Frame(PlayerInput.None, () =>
    {
        _world = NewWorld();
        _runOver = false;
        _onTitle = false;
    });

    private void TitleAndStart(double onTitle)
    {
        Frame(PlayerInput.None, () => _menuOpen = true);
        Seconds(0.3 + _random.NextDouble());
        Frame(PlayerInput.None, () =>
        {
            _onTitle = true;
            _menuOpen = false;
        });
        Seconds(onTitle);
        NewRun();
    }

    private double Pick(params double[] values) => values[_random.Next(values.Length)];

    public void Abort(double before, double onTitle, bool antechamber)
    {
        Seconds(before);
        if (antechamber)
        {
            Press();
            Walk(new Vector2(0f, 1f), () => _world.Players[0].Position.Z >= 6f);
            Seconds(5);
        }

        TitleAndStart(onTitle);
    }

    // kinds: letters - e(sc pauses), s(talls), l(ag: slow frames), d(eath and retry), v(ictory and new run), t(itle)
    public void Fuzz(string kinds)
    {
        var fights = 2 + _random.Next(3);
        for (var f = 0; f < fights; f++)
        {
            StallChance = kinds.Contains('s') ? Pick(0, 0.001, 0.005, 0.02) : 0;
            FrameSeconds = kinds.Contains('l') ? Pick(1.0 / 60, 1.0 / 144, 1.0 / 30, 0.085, 0.1, 0.2) : 1.0 / 60;
            ToBossRoom();
            var thr = 1 + (_random.NextDouble() * 50);
            var die = thr + 1 + (_random.NextDouble() * 40);
            var deathAt = kinds.Contains('d') && _random.NextDouble() < 0.7 ? _random.NextDouble() * (die + 5) : double.MaxValue;
            var leaveAt = kinds.Contains('t') && _random.NextDouble() < 0.4 ? _random.NextDouble() * die : double.MaxValue;
            var escRate = kinds.Contains('e') ? Pick(0, 0.001, 0.004) : 0;
            var world = _world;
            Fight(thr, die, t =>
            {
                if (escRate > 0 && _random.NextDouble() < escRate)
                {
                    Esc(_random.NextDouble() * _random.NextDouble() * 20);
                }

                if (t >= deathAt && ReferenceEquals(world, _world))
                {
                    deathAt = double.MaxValue;
                    Die();
                }

                if (t >= leaveAt && ReferenceEquals(world, _world))
                {
                    leaveAt = double.MaxValue;
                    TitleAndStart(Pick(0.02, 0.1, 0.4, 0.8, 1.5, 5));
                }
            });

            if (!ReferenceEquals(world, _world))
            {
                continue; // left through the title
            }

            if (_world.Player.IsDead)
            {
                Run(PlayerInput.None, () => _runOver, "end screen");
                Seconds(Pick(0.02, 0.1, 0.3, 0.6, 0.9, 1.2, 2, 6));
                NewRun();
            }
            else if (kinds.Contains('v') && _random.NextDouble() < 0.8)
            {
                Seconds(Pick(0.5, 3, 8, 12));
                Die();
                Run(PlayerInput.None, () => _runOver, "victory screen");
                Seconds(Pick(0.02, 0.1, 0.3, 0.6, 0.9, 1.2, 2, 6));
                NewRun();
            }
            else
            {
                Seconds(Pick(1, 5, 20));
                TitleAndStart(Pick(0.02, 0.4, 1.5, 5));
            }
        }

        // One more straight fight after all that: the state the disturbances left behind must not leak into it.
        StallChance = 0;
        FrameSeconds = 1.0 / 60;
        ToBossRoom();
        Fight(20, 45);
        Seconds(8);
    }
}
