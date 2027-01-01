using System.Globalization;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Input;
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
    // The pieces of the files in assets/audio - the same table the world plans with (MusicPieces.InRun, issue #1226): the
    // sections of the boss piece are jump marks in musik-boss-r43.ogg.
    private readonly MusicPlanAdapter _adapter;

    // What happens to the music stream, frame by frame (no Raylib, tested): this class only does it.
    private readonly MusicDirector _director = new();
    private bool _deviceOpen;
    private readonly FileLog? _log;

    // The sounds held while the world stands still (Hold); which ones, Core decides.
    private readonly HeldSounds _held = new();

    // The sounds that fade out before they stop (issue #1559); how, Core decides.
    private readonly SoundFades _fades = new();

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

    // Muted with the key, and whether the window is in front; in the background everything is silent (issue #1807).
    private bool _mutedByKey;
    private bool _windowFocused = true;

    private SoundPlayer(
        bool deviceOpen, Dictionary<string, Sound> sounds, Dictionary<MusicTrack, MusicSource> music, MusicStream? musicStream,
        FileLog? log)
    {
        _deviceOpen = deviceOpen;
        _sounds = sounds;
        _music = music;
        _musicStream = musicStream;
        _adapter = new MusicPlanAdapter(MusicStream.SampleRate, track => _music.GetValueOrDefault(track), MusicPieces.InRun);
        _log = log;
    }

    /// <summary>
    /// True while nothing is to be heard: a player has muted the game with the key, or the window is in the background
    /// (issue #1807). The key's mute stays when the window comes back.
    /// </summary>
    public bool IsMuted => FocusPause.Silent(_mutedByKey, _windowFocused);

    /// <summary>
    /// A player that is never heard and opens no sound device - for a hidden drive (issue #1866). The game plays its
    /// sounds as always; they go nowhere, as on a machine without a sound device.
    /// </summary>
    public static SoundPlayer Silent(FileLog? log)
    {
        log?.Info("No sound device is opened.");
        return new SoundPlayer(false, [], [], null, log);
    }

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
        // No volume here: what the player hears follows from the settings, which VolumeLog writes (issue #1560).
        log?.Info("Sound device opened.");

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
            foreach (var name in SoundBoard.GameFiles)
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

            log?.Info($"Sounds loaded ({sounds.Count} of {SoundBoard.GameFiles.Length}): {string.Join(", ", sounds.Keys.Order(StringComparer.Ordinal))}.");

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
    /// stops its file (issue #776), or only its <see cref="SoundCue.Voice"/>; with <see cref="SoundCue.FadeSeconds"/> it
    /// fades out first (<see cref="Fade"/>).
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
            if (!_sounds.TryGetValue(cue.File, out var sound))
            {
                continue;
            }

            if (cue.Stop)
            {
                Stop(cue);
                continue;
            }

            var voice = cue.Voice == SoundCue.AnyVoice ? NextVoice(cue.File, SoundVoices.Of(cue.Kind)) : cue.Voice;
            _fades.Forget(cue.File, voice);
            sound = VoiceOf(cue.File, sound, voice);
            Raylib.SetSoundVolume(sound, cue.Volume * _effects);
            Raylib.SetSoundPan(sound, cue.Pan);
            Raylib.PlaySound(sound);
        }
    }

    // Stop on a paused sound does nothing (raylib, checked with Raylib-cs): a held sound is first taken out of its pause -
    // and, stopped as a whole, out of the held ones, so the end of the stillness does not resume it.
    private void Stop(SoundCue cue)
    {
        var whole = cue.Voice == SoundCue.AnyVoice;
        var wasHeld = whole ? _held.Stop(cue.File) : _held.Held.Contains(cue.File);
        foreach (var (sound, voice) in Voices(cue.File).Select((sound, voice) => (sound, voice)))
        {
            if (!whole && voice != cue.Voice)
            {
                continue;
            }

            if (wasHeld)
            {
                Raylib.ResumeSound(sound);
            }

            // A held sound is silent: it stops as it is, a fade would let it be heard once more.
            if (cue.FadeSeconds > 0f && !wasHeld && Raylib.IsSoundPlaying(sound))
            {
                _fades.Start(cue.File, voice, cue.Volume * _effects, cue.FadeSeconds);
            }
            else
            {
                _fades.Forget(cue.File, voice);
                Raylib.StopSound(sound);
            }
        }
    }

    /// <summary>Once per drawn frame: takes the fading sounds (issue #1559) a step further.</summary>
    public void Fade(float frameSeconds)
    {
        foreach (var step in _fades.Step(frameSeconds))
        {
            var sound = Voices(step.File).ElementAt(step.Voice);
            if (step.Done)
            {
                Raylib.ResumeSound(sound);   // a fade the menu has held meanwhile ends all the same
                Raylib.StopSound(sound);
            }
            else
            {
                Raylib.SetSoundVolume(sound, step.Volume);
            }
        }
    }

    /// <summary>
    /// Once per drawn frame: while <paramref name="held"/> (the world stands still - menu, lost focus, end screen), the
    /// sounds of <paramref name="files"/> that play are held where they are, and go on from there when the world does
    /// (issue #776: a charge sound whose thump must fall on the full charge; issue #1851: every sound of the world in the
    /// pause menu). A file that stopped meanwhile stays silent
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

    /// <summary>The run is left from the pause menu (issue #1851): the held sounds end unheard instead of going on.</summary>
    public void DropHeld()
    {
        foreach (var file in _held.Drop())
        {
            var voice = 0;
            foreach (var sound in Voices(file))
            {
                _fades.Forget(file, voice++);
                Raylib.ResumeSound(sound);   // a stop does not reach a paused sound
                Raylib.StopSound(sound);
            }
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
    private int NextVoice(string file, int voices)
    {
        if (voices <= 1)
        {
            return 0;
        }

        var voice = SoundVoices.Next(_lastVoice.GetValueOrDefault(file, -1), voices);
        _lastVoice[file] = voice;
        return voice;
    }

    // Voice `voice` of `file`: the loaded sound itself (0) or an alias of it, made when first needed.
    private Sound VoiceOf(string file, Sound sound, int voice)
    {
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

    /// <summary>Takes the music values of the balancing (the volume of the boss music, issue #1229); from the next frame on.</summary>
    public void UseBalance(MusicBalance music)
    {
        _mixer.Music = music;
        _adapter.Music = music;
        if (_musicStream is not null)
        {
            _musicStream.Engine.Muffle.Music = music;
        }
    }

    /// <summary>
    /// Quietens and dulls the music - and nothing else - or lets it come back (issue #1269, see
    /// <see cref="MusicMuffle"/>). Call before <see cref="Update"/>, so a piece starting in that frame begins that way.
    /// </summary>
    public void MuffleMusic(bool muffled)
    {
        if (_musicStream is not null)
        {
            _musicStream.Engine.Muffle.Wanted = muffled;
        }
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
        var plan = MusicDirector.Plans(wish, clock is not null && world is not null);
        var mix = _mixer.Step(_director.Wished(wish, plan), frameSeconds);
        if (_musicStream is null)
        {
            return;
        }

        var score = plan ? world!.Score : null;
        var direction = _director.Step(mix, score, clock, () => _adapter.TrackAt(_musicStream.Engine.ContentTick), _music.ContainsKey);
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
            _musicStream.Pause(hold);
            _log?.Info(hold ? $"Music held: {_director.Playing}." : $"Music goes on: {_director.Playing}.");
        }

        if (direction.Rebase)
        {
            _musicStream.Rebase(_adapter, score, _director.Playing, clock!.Value);
        }

        var following = direction.Follow ? clock : null;
        _musicStream.Engine.Follow(following);
        var at = following?.Tick ?? _musicStream.Engine.ContentTick;
        if (!_director.Paused && _adapter.Step(at, (direction.Follow && _director.Planned ? score : null) ?? MusicPlanAdapter.Idle(_director.Playing, _adapter.StartTick)) is { } changed)
        {
            _musicStream.Engine.Plan(changed);
        }

        _musicStream.SetVolume(mix.Volume * _ambience);
        _musicStream.Pump();
    }

    /// <summary>A piece begins (or a world's music takes the stream over): the stream starts from its first frame.</summary>
    private void StartMusic(MusicTrack track, MusicScore? score, CoreReading? clock)
    {
        _musicStream!.Stop();
        if (!_music.ContainsKey(track))
        {
            return;
        }

        var begin = _adapter.Begin(score ?? MusicPlanAdapter.Idle(track, clock?.Tick ?? 0), clock?.Tick ?? 0, score is not null);
        _musicStream.Start(begin, clock);
        _log?.Info($"Music started: {track} '{SoundBoard.MusicFile(track)}'.");
    }

    /// <summary>N: everything silent, or back to the master volume.</summary>
    public void ToggleMute()
    {
        _mutedByKey = !_mutedByKey;
        ApplyMaster();
        _log?.Info(_mutedByKey ? "Sound muted (N)." : "Sound on again (N).");
    }

    /// <summary>
    /// Once per frame: whether the window is in front (issue #1807). In the background everything is silent; back in front
    /// the volume of the settings counts again (a muted game stays muted).
    /// </summary>
    public void SetWindowFocus(bool focused)
    {
        if (focused == _windowFocused)
        {
            return;
        }

        _windowFocused = focused;
        ApplyMaster();
        _log?.Info(!focused ? "Sound silent: the window is in the background."
            : _mutedByKey ? "The window is in front again; the sound stays muted (N)."
            : "Sound back: the window is in front.");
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
