using System.Globalization;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Game.Audio;

/// <summary>
/// Plays the sounds of assets/audio/ with raylib (issue #267): the short sounds that <see cref="SoundCues"/> picks from
/// the events of Core, and the music as looping streams (issue #271): which piece and how loud comes from
/// <see cref="MusicMixer"/> in Core, this class only plays it. No game rules in here.
/// <para>
/// Never fails: without a sound device the game runs silent, and a file that is missing, does not match the checksum
/// list or cannot be loaded costs a warning in the log - that one sound stays silent, everything else plays.
/// </para>
/// </summary>
internal sealed class SoundPlayer : IDisposable
{
    private readonly Dictionary<string, Sound> _sounds;
    private readonly Dictionary<MusicTrack, MusicSource> _music;
    private readonly MusicMixer _mixer = new();
    private readonly MusicStream? _musicStream;
    // The pieces of the files in assets/audio: the boss file has no sections yet (musik-boss-r43.ogg, issue #1207, is not cut),
    // so the world's section changes of the boss fight are not played. With the file, this becomes MusicPieces.InRun.
    private readonly MusicPlanAdapter _adapter;

    // The run (the world) whose clock the music follows; null: the piece runs free (title screen, --speed, a new world).
    private object? _followRun;
    private bool _planned;
    private bool _deviceOpen;
    private readonly FileLog? _log;

    // The track that is playing (started, not stopped) and whether it is held.
    private MusicTrack _playing = MusicTrack.None;
    private bool _paused;

    // The sounds held while the world stands still (Hold); which ones, Core decides.
    private readonly HeldSounds _held = new();

    // The further voices of the files that have several (issue #831; how many, Core decides: SoundVoices): aliases of
    // the loaded sound - the same samples, each with its own place in them, volume and side -, made when first needed.
    // With each file the voice (0 is the loaded sound itself) its last sound played on.
    private readonly Dictionary<string, List<Sound>> _aliases = [];
    private readonly Dictionary<string, int> _lastVoice = [];

    // The loops of things in the world (issue #815: the well's water), by file; which play, how loud and from where,
    // Core decides (SoundLoops, LoopFader). Streams like the music, so they loop without a gap.
    private readonly Dictionary<string, Music> _loops = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loopsRunning = new(StringComparer.Ordinal);
    private readonly LoopFader _loopFader = new();

    // The player's volumes from the settings (issue #349), each 0 to 1.
    private float _master = 1f;
    private float _effects = 1f;
    private float _ambience = 1f;

    private SoundPlayer(
        bool deviceOpen, Dictionary<string, Sound> sounds, Dictionary<MusicTrack, MusicSource> music, MusicStream? musicStream,
        FileLog? log)
    {
        _deviceOpen = deviceOpen;
        _sounds = sounds;
        _music = music;
        _musicStream = musicStream;
        _adapter = new MusicPlanAdapter(MusicStream.SampleRate, track => _music.GetValueOrDefault(track), MusicPieces.Table);
        _log = log;
    }

    /// <summary>True while N has muted the game.</summary>
    public bool IsMuted { get; private set; }

    /// <summary>
    /// Opens the sound device and loads the short sounds and the music from <paramref name="directory"/> (not the old
    /// ambience, which the catacomb music replaces).
    /// Call after the window is open.
    /// </summary>
    public static SoundPlayer Open(string directory, FileLog? log)
    {
        Raylib.InitAudioDevice();
        if (!Raylib.IsAudioDeviceReady())
        {
            log?.Warning("No sound device could be opened - the game runs silent.");
            return new SoundPlayer(false, [], [], null, log);
        }

        Raylib.SetMasterVolume(SoundBoard.MasterVolume);
        log?.Info(string.Create(CultureInfo.InvariantCulture, $"Sound device opened, master volume {SoundBoard.MasterVolume:0.00}."));

        ModelChecksums? list = null;
        try
        {
            list = ModelChecksums.Parse(File.ReadAllText(Path.Combine(directory, SoundBoard.ChecksumFileName)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log?.Warning($"Sounds in '{directory}': the checksum list could not be read ({exception.Message}) - the game runs silent.");
        }

        var sounds = new Dictionary<string, Sound>(StringComparer.Ordinal);
        var music = new Dictionary<MusicTrack, MusicSource>();
        if (list is not null)
        {
            foreach (var name in SoundBoard.SoundFiles)
            {
                if (Checked(directory, name, list, log) is { } path)
                {
                    var sound = Raylib.LoadSound(path);
                    if (Raylib.IsSoundValid(sound))
                    {
                        sounds[name] = sound;
                    }
                    else
                    {
                        log?.Warning($"Sound '{name}' could not be loaded - it stays silent.");
                    }
                }
            }

            log?.Info($"Sounds loaded ({sounds.Count} of {SoundBoard.SoundFiles.Length}): {string.Join(", ", sounds.Keys.Order(StringComparer.Ordinal))}.");

            foreach (var track in SoundBoard.MusicTracks)
            {
                var name = SoundBoard.MusicFile(track)!;
                if (Checked(directory, name, list, log) is { } path)
                {
                    var clip = MusicDecoder.Load(path);
                    if (clip is not null)
                    {
                        music[track] = new MusicSource(clip, null);
                        log?.Info(string.Create(
                            CultureInfo.InvariantCulture,
                            $"Music loaded: {track} '{name}', {(double)clip.Frames / MusicStream.SampleRate:0.0} s, volume {SoundBoard.MusicVolume(track):0.00}."));
                    }
                    else
                    {
                        log?.Warning($"Music '{name}' could not be loaded - {track} stays silent.");
                    }
                }
            }
        }

        var player = new SoundPlayer(true, sounds, music, music.Count > 0 ? MusicStream.Open() : null, log);
        if (list is not null)
        {
            player.LoadLoops(directory, list);
        }

        return player;
    }

    private void LoadLoops(string directory, ModelChecksums list)
    {
        foreach (var name in SoundLoops.Files)
        {
            if (Checked(directory, name, list, _log) is { } path)
            {
                var stream = Raylib.LoadMusicStream(path);
                if (Raylib.IsMusicValid(stream))
                {
                    stream.Looping = true;
                    Raylib.SetMusicVolume(stream, 0f);
                    _loops[name] = stream;
                    _log?.Info(string.Create(
                        CultureInfo.InvariantCulture, $"Loop loaded: '{name}', {Raylib.GetMusicTimeLength(stream):0.0} s."));
                }
                else
                {
                    _log?.Warning($"Loop '{name}' could not be loaded - it stays silent.");
                }
            }
        }
    }

    /// <summary>
    /// Once per drawn frame: plays the loops of things in the world (issue #815) as <paramref name="wishes"/> say
    /// (<see cref="SoundLoops.For"/>, or <see cref="SoundLoops.Silent"/> without a world), each at its volume and to its
    /// side, faded by <see cref="LoopFader"/>. A silent loop is paused where it is; while <paramref name="held"/> (the
    /// world stands still - menu, lost focus) every loop is, and goes on from there afterwards. The pan runs from -1 to 1
    /// as for the short sounds (<see cref="Play"/>).
    /// </summary>
    public void Loops(IReadOnlyList<LoopCue> wishes, bool held, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        foreach (var cue in _loopFader.Step(wishes, frameSeconds, held))
        {
            if (!_loops.TryGetValue(cue.File, out var stream))
            {
                continue;
            }

            var audible = cue.Volume > 0f && !held;
            if (audible != _loopsRunning.Contains(cue.File))
            {
                if (audible)
                {
                    // Play starts a stream that never ran and takes a paused one out of its pause where it stood.
                    Raylib.PlayMusicStream(stream);
                    _loopsRunning.Add(cue.File);
                }
                else
                {
                    Raylib.PauseMusicStream(stream);
                    _loopsRunning.Remove(cue.File);
                }
            }

            if (audible)
            {
                Raylib.SetMusicVolume(stream, cue.Volume * _effects);
                Raylib.SetMusicPan(stream, cue.Pan);
                Raylib.UpdateMusicStream(stream);
            }
        }
    }

    /// <summary>
    /// Plays <paramref name="cues"/> (the sounds of one tick), each at its volume and to its side (issue #491). raylib's
    /// pan runs from -1 (only the left speaker) to 1 (only the right), like <see cref="SoundCue.Pan"/> - measured with
    /// raylib 6 under Raylib-cs 8.1.0. A cue whose file is not loaded is left out; a cue with <see cref="SoundCue.Stop"/>
    /// stops its file (issue #776).
    /// <para>
    /// One sound per file: a sound that starts again while it still plays begins anew at the new place - unless its
    /// kind has several voices (<see cref="SoundVoices"/>, issue #831): then it takes the next voice and the ones
    /// before it ring out. A source that moves while its sound plays is heard where it was when the sound began.
    /// </para>
    /// </summary>
    public void Play(IEnumerable<SoundCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        foreach (var cue in cues)
        {
            if (_sounds.TryGetValue(cue.File, out var sound) && cue.Stop)
            {
                // Stop on a paused sound does nothing (raylib, checked with Raylib-cs): a held sound is first taken out
                // of its pause - and out of the held ones, so the end of the stillness does not resume it.
                var wasHeld = _held.Stop(cue.File);
                foreach (var voice in Voices(cue.File))
                {
                    if (wasHeld)
                    {
                        Raylib.ResumeSound(voice);
                    }

                    Raylib.StopSound(voice);
                }
            }
            else if (_sounds.TryGetValue(cue.File, out sound))
            {
                sound = NextVoice(cue.File, sound, SoundVoices.Of(cue.Kind));
                Raylib.SetSoundVolume(sound, cue.Volume * _effects);
                Raylib.SetSoundPan(sound, cue.Pan);
                Raylib.PlaySound(sound);
            }
        }
    }

    /// <summary>
    /// Once per drawn frame: while <paramref name="held"/> (the world stands still - menu, lost focus), the sounds of
    /// <paramref name="files"/> that play are held where they are, and go on from there when the world does (issue #776:
    /// a charge sound whose thump must fall on the full charge). A file that stopped meanwhile stays silent
    /// (<see cref="HeldSounds"/>). Stop on a paused sound does not work in raylib: <see cref="Play"/> resumes a held
    /// sound before it stops it.
    /// </summary>
    public void Hold(IReadOnlyList<string> files, bool held)
    {
        ArgumentNullException.ThrowIfNull(files);
        var playing = files.Where(file => Voices(file).Any(voice => Raylib.IsSoundPlaying(voice)));
        var step = _held.Frame(playing, held);
        foreach (var voice in step.Pause.SelectMany(Voices))
        {
            Raylib.PauseSound(voice);
        }

        foreach (var voice in step.Resume.SelectMany(Voices))
        {
            Raylib.ResumeSound(voice);
        }
    }

    // Every voice of `file`: the loaded sound and its aliases. None if the file is not loaded.
    private IEnumerable<Sound> Voices(string file)
    {
        if (!_sounds.TryGetValue(file, out var sound))
        {
            return [];
        }

        return _aliases.TryGetValue(file, out var aliases) ? aliases.Prepend(sound) : [sound];
    }

    // The voice the next sound of `file` plays on, of `voices` in all: the next in turn (SoundVoices.Next).
    private Sound NextVoice(string file, Sound sound, int voices)
    {
        if (voices <= 1)
        {
            return sound;
        }

        var voice = SoundVoices.Next(_lastVoice.GetValueOrDefault(file, -1), voices);
        _lastVoice[file] = voice;
        if (voice == 0)
        {
            return sound;
        }

        if (!_aliases.TryGetValue(file, out var aliases))
        {
            aliases = [];
            _aliases[file] = aliases;
        }

        while (aliases.Count < voice)
        {
            aliases.Add(Raylib.LoadSoundAlias(sound));
        }

        return aliases[voice - 1];
    }

    /// <summary>
    /// Once per drawn frame: lets <see cref="MusicMixer"/> step the fades towards <paramref name="wish"/> (from
    /// <see cref="SoundBoard.MusicFor"/>) and plays what it says on the one music stream (issue #1205). The mixer follows
    /// Core's clock <paramref name="clock"/> while there is one (null: the piece runs free). With a clock and the
    /// <paramref name="world"/>'s music, the pieces and their sections come from Core's plan (<c>GameWorld.Music</c>) and
    /// change on the stream without stopping it: the mixer cross-fades where the plan says; the wish then only says
    /// whether a run is heard (and held, and how loud).
    /// </summary>
    public void Update(MusicWish wish, float frameSeconds, CoreReading? clock = null, WorldMusic? world = null)
    {
        var plan = clock is not null && world is not null && wish.Track is MusicTrack.Catacombs or MusicTrack.BossFight or MusicTrack.Merchant;
        var mix = _mixer.Step(plan ? wish with { Track = MusicTrack.Catacombs } : wish, frameSeconds);
        if (_musicStream is null)
        {
            return;
        }

        var score = plan ? world!.Score : null;
        if (mix.Start || (mix.Track != _playing && !plan) || (plan != _planned && mix.Track != MusicTrack.None))
        {
            StartMusic(mix.Track, score, clock);
        }

        if (!_music.ContainsKey(_playing))
        {
            return;
        }

        if (mix.Paused != _paused)
        {
            _musicStream.Pause(mix.Paused);
            _paused = mix.Paused;
            _log?.Info(_paused ? $"Music held: {_playing}." : $"Music goes on: {_playing}.");
        }

        if (clock is { } fresh && _followRun is not null && !ReferenceEquals(fresh.Run, _followRun))
        {
            Rebase(score, fresh);
        }

        var following = clock is { } now && _followRun is not null && ReferenceEquals(now.Run, _followRun) ? clock : null;
        _musicStream.Engine.Follow(following);
        var at = following?.Tick ?? _musicStream.Engine.ContentTick;
        if (!_paused && _adapter.Step(at, score ?? MusicPlanAdapter.Idle(_playing, _adapter.StartTick)) is { } changed)
        {
            _musicStream.Engine.Plan(changed);
        }

        _musicStream.SetVolume(mix.Volume * _ambience);
        _musicStream.Pump();
    }

    /// <summary>A track begins (or a world's music takes the stream over from the free one): the stream starts from its first frame.</summary>
    private void StartMusic(MusicTrack track, MusicScore? score, CoreReading? clock)
    {
        _musicStream!.Stop();
        _planned = score is not null;
        _playing = score?.Track ?? track;
        _paused = false;
        if (!_music.ContainsKey(_playing))
        {
            return;
        }

        _followRun = clock?.Run;
        var begin = _adapter.Begin(score ?? MusicPlanAdapter.Idle(_playing, clock?.Tick ?? 0), clock?.Tick ?? 0);
        _musicStream.Start(begin, clock);
        _log?.Info($"Music started: {_playing} '{SoundBoard.MusicFile(_playing)}'.");
    }

    /// <summary>The player died and the level began again: a new world, so Core's ticks start from 0; the piece goes on.</summary>
    private void Rebase(MusicScore? score, CoreReading fresh)
    {
        _followRun = fresh.Run;
        var playing = _adapter.TrackAt(_musicStream!.Engine.ContentTick);
        if (score is not null && score.Track != playing)
        {
            // The old world was in another part (the boss fight) than the new one: that is a change of piece with no plan.
            StartMusic(score.Track, score, fresh);
            return;
        }

        _musicStream.Rebase(start => _adapter.Begin(score ?? MusicPlanAdapter.Idle(_playing, start), start), fresh, _adapter.StartTick);
    }

    /// <summary>N: everything silent, or back to the master volume.</summary>
    public void ToggleMute()
    {
        IsMuted = !IsMuted;
        ApplyMaster();
        _log?.Info(IsMuted ? "Sound muted (N)." : "Sound on again (N).");
    }

    /// <summary>
    /// Takes the player's volumes (issue #349): the master volume at once, effects with the next sound, the ambience
    /// with the next frame of music.
    /// </summary>
    public void SetVolumes(float master, float effects, float ambience)
    {
        _master = master;
        _effects = effects;
        _ambience = ambience;
        ApplyMaster();
    }

    private void ApplyMaster()
    {
        if (_deviceOpen)
        {
            Raylib.SetMasterVolume(IsMuted ? 0f : SoundBoard.MasterVolume * _master);
        }
    }

    public void Dispose()
    {
        if (!_deviceOpen)
        {
            return;
        }

        // The aliases first: they play the samples of the sounds they were made of.
        foreach (var alias in _aliases.Values.SelectMany(aliases => aliases))
        {
            Raylib.UnloadSoundAlias(alias);
        }

        _aliases.Clear();
        foreach (var sound in _sounds.Values)
        {
            Raylib.UnloadSound(sound);
        }

        _sounds.Clear();
        _musicStream?.Dispose();
        _music.Clear();
        foreach (var stream in _loops.Values)
        {
            Raylib.StopMusicStream(stream);
            Raylib.UnloadMusicStream(stream);
        }

        _loops.Clear();
        _loopsRunning.Clear();

        Raylib.CloseAudioDevice();
        _deviceOpen = false;
    }

    /// <summary>The full path of <paramref name="name"/>, or null (with a warning) if it is missing or does not match the list.</summary>
    private static string? Checked(string directory, string name, ModelChecksums list, FileLog? log)
    {
        var path = Path.Combine(directory, name);
        var problem = list.Check(path);
        if (problem is null)
        {
            return path;
        }

        log?.Warning($"Sound '{name}' is not played: {problem}.");
        return null;
    }
}
