using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SilverAndAsh.Core;

/// <summary>
/// Options given when starting the game, e.g. <c>--level heights</c> or <c>--level generated --seed 123</c>.
/// </summary>
/// <param name="LevelName">Name of the level file in assets/levels/ without ".txt", or <see cref="GeneratedLevelName"/>.</param>
/// <param name="Seed">Seed chosen with <c>--seed</c>, or null for a new one every game.</param>
/// <param name="Give">
/// Weapons and items to start every run with, chosen with <c>--give club</c> or <c>--give leech</c> (as often as wanted,
/// see <see cref="GiveOptions"/>) - for trying them out before they can be found. The game honours it only in its debug
/// version. A weapon can carry a status effect: <c>--give rifle:stun</c> (issue #884), kept in <paramref name="GiveEffects"/>.
/// </param>
/// <param name="GiveEffects">The status effects of the weapons in <paramref name="Give"/> that were given with one, or null.</param>
/// <param name="Photo">
/// <c>--photo &lt;scene&gt;</c>: take the picture of this photo scene (or <see cref="AllPhotos"/>, or <see cref="ListPhotos"/>
/// to name them) and quit - for testers and designers (issue #224). Only in the debug version. Null: play.
/// </param>
/// <param name="PhotoFolder"><c>--out &lt;folder&gt;</c>: where the pictures go; null for the standard folder.</param>
/// <param name="Look">
/// <c>--look &lt;1-4&gt;</c>: draw the world in this picture variant (issue #234, decision record 0010 - an open question
/// to be decided with pictures). Only in the debug version. Null: the standard picture (variant 2, issue #237); 1 is the picture without grain.
/// </param>
/// <param name="Bench">
/// <c>--bench &lt;scene&gt;</c>: build this photo scene, draw it a fixed number of times without VSync and print the frame
/// times (issue #233) - to see whether a new model or texture costs frame rate. Only in the debug version. Null: play.
/// </param>
/// <param name="Clip">
/// <c>--clip &lt;scene&gt;</c>: film this motion scene into numbered pictures (or <see cref="AllPhotos"/>, or
/// <see cref="ListPhotos"/> to name them) and quit (issue #286). Only in the debug version. Null: play.
/// </param>
/// <param name="Showroom">
/// <c>--showroom</c>: walk through the showroom instead of playing - every door, chest, enemy and loot side by side
/// in every wall variant (issue #283, docs/musterraum.md). Only in the debug version.
/// </param>
/// <param name="Window">
/// <c>--window &lt;width&gt;x&lt;height&gt;</c>: open the window in this size instead of 1280 x 720 - for photos and tries
/// in other window shapes, e.g. 21:9 (issue #350). Only in the debug version. Null: the standard size.
/// </param>
/// <param name="Room">
/// <c>--room &lt;file&gt;</c> (and <c>--no-enemies</c>): walk through this one room template instead of a level (issue #528).
/// Null: play a level.
/// </param>
/// <param name="Course">
/// <c>--course</c>: walk through the test course instead of playing - one station for every open judgement of a release,
/// with the real rules (issue #718, docs/pruefstrecke.md). Only in the debug version (see <see cref="CourseOptions"/>).
/// </param>
/// <param name="Speed">
/// <c>--speed &lt;factor&gt;</c>: run the game this many times faster than real time, from <see cref="SlowestSpeed"/> to
/// <see cref="FastestSpeed"/> (issue #1032) - a try for the playtest. Only the game window changes how many ticks it runs per
/// real second (see <see cref="TickAccumulator"/>); a tick stays as long as it is. Only in the debug version. Null: normal speed.
/// </param>
/// <param name="InputScriptPath">
/// <c>--input-script &lt;file&gt;</c>: play the inputs of this script instead of the real keyboard and mouse (issue #1194, see
/// <see cref="Input.InputScript"/>) - for test drives that must not bother the person at the computer. Only in the debug version.
/// Null: the real keyboard and mouse.
/// </param>
/// <param name="Hidden">
/// <c>--hidden</c>: take the photos, film the clips, run the bench or play an input script with a window that is never
/// shown, without sound and without the player's data folder (issue #1434, see <see cref="DataFolder"/>) - for test runs on a
/// computer somebody is working at. Only with <c>--photo</c>, <c>--clip</c>, <c>--bench</c> or <c>--input-script</c> (issue
/// #1866, then with <c>--out</c> as the folder of the drive, see <see cref="HiddenDrive"/>), and only in the debug version.
/// </param>
/// <param name="ClipTimes">
/// <c>--clip-times</c>: while filming the clips also write down how long every picture took and name the longest one
/// (issue #1860, see <see cref="Diagnostics.ClipFrameTimes"/>). Only with <c>--clip</c> and <c>--hidden</c> - a window on
/// screen waits for the monitor - and only in the debug version.
/// </param>
public sealed partial record LaunchOptions(
    string LevelName, int? Seed = null, IReadOnlyList<Gameplay.Equipment>? Give = null, string? Photo = null, string? PhotoFolder = null,
    int? Look = null, string? Bench = null, string? Clip = null, bool Showroom = false, WindowSize? Window = null,
    RoomOptions? Room = null, bool Course = false,
    IReadOnlyDictionary<Gameplay.WeaponKind, Gameplay.StatusKind>? GiveEffects = null,
    float? Speed = null, string? InputScriptPath = null, bool Hidden = false, bool ClipTimes = false)
{
    /// <summary>Slowest game speed <c>--speed</c> accepts.</summary>
    public const float SlowestSpeed = 0.5f;

    /// <summary>Fastest game speed <c>--speed</c> accepts.</summary>
    public const float FastestSpeed = 2.0f;

    /// <summary>Smallest window <c>--window</c> accepts, in pixels per side.</summary>
    public const int SmallestWindowSide = 200;

    /// <summary>Largest window <c>--window</c> accepts, in pixels per side (8K).</summary>
    public const int LargestWindowSide = 7680;

    /// <summary><c>--photo compare</c> takes the comparison scenes in every picture variant, plus one 2 x 2 sheet per scene.</summary>
    public const string ComparePhotos = "compare";

    /// <summary>Number of picture variants <c>--look</c> can choose (1 is the game as it is).</summary>
    public const int LookVariantCount = 4;

    /// <summary><c>--photo all</c> takes every photo scene, one after the other.</summary>
    public const string AllPhotos = "all";

    /// <summary><c>--photo list</c> names the photo scenes instead of taking pictures.</summary>
    public const string ListPhotos = "list";

    /// <summary>Level that is played when no <c>--level</c> is given: a generated level 0.</summary>
    public const string DefaultLevelName = GeneratedLevelName;

    /// <summary>This "level name" builds a level from the room templates instead of loading a file.</summary>
    public const string GeneratedLevelName = "generated";

    /// <summary>True if the level is built by the level generator.</summary>
    public bool IsGenerated => LevelName == GeneratedLevelName;

    /// <summary>
    /// Reads the command line. Unknown options are errors - better a clear message than silently ignoring a typo.
    /// </summary>
    /// <exception cref="ArgumentException">If the command line is invalid; the message says what is wrong.</exception>
    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        (args, var room) = RoomOptions.Extract(args);
        (args, var course) = CourseOptions.Extract(args);
        var state = new ParseState { HasRoom = room is not null };

        for (var i = 0; i < args.Count; i++)
        {
            if (!OptionsByName.TryGetValue(args[i], out var option))
            {
                throw new ArgumentException($"Unknown option '{args[i]}'. Known: {KnownOptions}.");
            }

            var value = option.ArgumentCount > 0 && i + 1 < args.Count ? args[i + 1] : null;
            option.Handler!(state, value);
            i += option.ArgumentCount;
        }

        foreach (var conflict in Conflicts)
        {
            if (conflict.Applies(state))
            {
                throw new ArgumentException(conflict.Message);
            }
        }

        var options = new LaunchOptions(state.LevelName, state.Seed, state.Give, state.Photo, state.PhotoFolder, state.Look, state.Bench,
            state.Clip, state.Showroom, state.Window, room, course, state.GiveEffects.Count > 0 ? state.GiveEffects : null, state.Speed,
            state.InputScriptPath, state.Hidden, state.ClipTimes);
        RoomOptions.Check(options);
        CourseOptions.Check(options);
        return options;
    }

    /// <summary>What <see cref="Parse"/> has read so far; one per call, so nothing is shared between calls.</summary>
    private sealed class ParseState
    {
        public string LevelName { get; set; } = DefaultLevelName;

        public int? Seed { get; set; }

        public List<Gameplay.Equipment> Give { get; } = [];

        public Dictionary<Gameplay.WeaponKind, Gameplay.StatusKind> GiveEffects { get; } = [];

        public string? Photo { get; set; }

        public string? PhotoFolder { get; set; }

        public int? Look { get; set; }

        public string? Bench { get; set; }

        public string? Clip { get; set; }

        public bool Showroom { get; set; }

        public WindowSize? Window { get; set; }

        public float? Speed { get; set; }

        public string? InputScriptPath { get; set; }

        public bool Hidden { get; set; }

        public bool ClipTimes { get; set; }

        public bool LevelOrSeed { get; set; }

        public bool HasRoom { get; init; }
    }

    /// <summary>
    /// One start option: its text in the "Known:" list, how many arguments it takes and what it does. The handler gets the
    /// argument, or null if the command line ends before it, and throws the option's own error for a missing or bad one.
    /// No handler: the option is only named in the list, because it is read elsewhere (<see cref="RoomOptions"/>,
    /// <see cref="CourseOptions"/>, the smoke test) - if it still gets here, it is unknown.
    /// </summary>
    private sealed record Option(string Name, string Usage, int ArgumentCount, Action<ParseState, string?>? Handler);

    /// <summary>A combination of options that does not go together: when it applies, the message says why.</summary>
    private sealed record Conflict(Func<ParseState, bool> Applies, string Message);

    /// <summary>Every start option, in the order of the "Known:" list. New options get a row and a handler method here.</summary>
    private static readonly Option[] AllOptions =
    [
        new("--level", "--level <name>", 1, ReadLevel),
        new("--seed", "--seed <number>", 1, ReadSeed),
        new("--give", "--give <weapon or item>[:<effect>]", 1, ReadGive),
        new("--photo", "--photo <scene>", 1, ReadPhoto),
        new("--bench", "--bench <scene>", 1, ReadBench),
        new("--clip", "--clip <scene>", 1, ReadClip),
        new("--clip-times", "--clip-times", 0, ReadClipTimes),
        new("--out", "--out <folder>", 1, ReadOut),
        new("--hidden", "--hidden", 0, ReadHidden),
        new("--look", "--look <1-4>", 1, ReadLook),
        new("--showroom", "--showroom", 0, ReadShowroom),
        new("--course", "--course", 0, null),
        new("--window", "--window <width>x<height>", 1, ReadWindow),
        new("--speed", "--speed <0.5-2>", 1, ReadSpeed),
        new("--input-script", "--input-script <file>", 1, ReadInputScript),
        new("--room", "--room <file>", 1, null),
        new("--no-enemies", "--no-enemies", 0, null),
        new("--smoke", "--smoke (alone)", 0, null),
    ];

    private static readonly FrozenDictionary<string, Option> OptionsByName =
        AllOptions.Where(option => option.Handler is not null).ToFrozenDictionary(option => option.Name);

    private static readonly string KnownOptions = string.Join(", ", AllOptions.Select(option => option.Usage));

    /// <summary>The combinations that do not go together, checked in this order once every option is read.</summary>
    private static readonly Conflict[] Conflicts =
    [
        new(state => state.PhotoFolder is not null && state.Photo is null && state.Clip is null && !IsHiddenDrive(state),
            "'--out' only goes with '--photo', '--clip' or '--hidden --input-script'."),
        new(state => state.Hidden && state.Photo is null && state.Clip is null && state.Bench is null && state.InputScriptPath is null,
            "'--hidden' only goes with '--photo', '--clip', '--bench' or '--input-script'."),
        new(state => state.Hidden && state.PhotoFolder is null && (TakesPictures(state.Photo) || TakesPictures(state.Clip)),
            "'--hidden' needs '--out <folder>' - without it the pictures would go into the player's data folder."),
        new(state => IsHiddenDrive(state) && state.PhotoFolder is null,
            "'--hidden' with '--input-script' needs '--out <folder>' - the drive keeps its settings, logs and progress there."),
        new(state => state.Clip is not null && (state.Photo is not null || state.Bench is not null),
            "'--clip' cannot be combined with '--photo' or '--bench' - one after the other."),
        new(state => state.Bench is not null && state.Photo is not null,
            "'--bench' and '--photo' cannot be combined - measure and take pictures one after the other."),
        new(state => state.Showroom && (state.LevelOrSeed || state.Give.Count > 0 || state.Photo is not null || state.Bench is not null || state.Clip is not null),
            "'--showroom' has its own room and every weapon; only '--look' goes with it. Its pictures: '--photo showroom-a-corridor' and the like."),
        new(state => state.InputScriptPath is not null && (state.Photo is not null || state.Bench is not null || state.Clip is not null),
            "'--input-script' plays keys and mouse in the running game; '--photo', '--bench' and '--clip' take none."),
        new(state => state.Look is not null && state.Photo == ComparePhotos,
            $"'--photo {ComparePhotos}' takes every picture variant; leave out '--look'."),
        new(state => state.ClipTimes && !(state.Hidden && TakesPictures(state.Clip)),
            "'--clip-times' only goes with '--clip <scene>' and '--hidden' - a window on screen would wait for the monitor."),
        // With '--room' the entrance photo uses the seed; RoomOptions checks what goes with a room.
        new(state => !state.HasRoom && state.Photo != RoomOptions.EntrancePhoto && (state.LevelOrSeed || state.Give.Count > 0)
                && (state.Photo is not null || state.Clip is not null || state.Bench is not null),
            "'--photo', '--clip' and '--bench' build their own scenes; '--level', '--seed' and '--give' do nothing there - leave them out."),
    ];

    /// <summary>True for a drive with an input script in a hidden window (see <see cref="HiddenDrive"/>).</summary>
    private static bool IsHiddenDrive(ParseState state) => state.Hidden && state.InputScriptPath is not null;

    /// <summary>True if this value of <c>--photo</c> or <c>--clip</c> saves pictures: given, and not only the list.</summary>
    private static bool TakesPictures(string? scene) => scene is not (null or ListPhotos);

    private static string PhotoSceneNames() => string.Join(", ", Photos.PhotoScenes.All.Select(scene => scene.Name));

    private static string MotionSceneNames() => string.Join(", ", Photos.MotionScenes.All.Select(scene => scene.Name));

    private static void ReadLevel(ParseState state, string? name)
    {
        if (name is null)
        {
            throw new ArgumentException("'--level' needs a level name, e.g. '--level heights'.");
        }

        state.LevelName = name;
        state.LevelOrSeed = true;

        // Only simple names: no folders, no "..", so nothing outside assets/levels can be loaded.
        if (!SafeLevelName().IsMatch(name))
        {
            throw new ArgumentException($"Invalid level name '{name}'. Allowed: lowercase letters, digits and '-'.");
        }

        // Windows treats some names as devices (e.g. "con" is the console), even with ".txt" behind them.
        if (WindowsDeviceNames.Contains(name))
        {
            throw new ArgumentException($"'{name}' is a reserved name on Windows and cannot be a level.");
        }
    }

    private static void ReadSeed(ParseState state, string? text)
    {
        if (text is null)
        {
            throw new ArgumentException("'--seed' needs a number, e.g. '--seed 123'.");
        }

        if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
        {
            throw new ArgumentException($"Invalid seed '{text}'. A seed is a whole number, e.g. '--seed 123'.");
        }

        state.Seed = number;
        state.LevelOrSeed = true;
    }

    private static void ReadGive(ParseState state, string? name)
    {
        if (name is null)
        {
            throw new ArgumentException($"'--give' needs a weapon, e.g. '--give club'. Known: {GiveOptions.Known}.");
        }

        GiveOptions.Add(name, state.Give, state.GiveEffects);
    }

    private static void ReadPhoto(ParseState state, string? scene)
    {
        if (scene is null)
        {
            throw new ArgumentException(
                $"'--photo' needs a scene, '{AllPhotos}', '{ComparePhotos}' or '{ListPhotos}'. Scenes: {PhotoSceneNames()}.");
        }

        state.Photo = scene;
        if (scene is not (AllPhotos or ListPhotos or ComparePhotos or RoomOptions.EntrancePhoto) && Photos.PhotoScenes.Find(scene) is null)
        {
            throw new ArgumentException($"Unknown photo scene '{scene}'. Scenes: {PhotoSceneNames()}.");
        }
    }

    private static void ReadBench(ParseState state, string? scene)
    {
        if (scene is null || Photos.PhotoScenes.Find(scene) is null)
        {
            throw new ArgumentException($"'--bench' needs one photo scene, e.g. '--bench room-combat'. Scenes: {PhotoSceneNames()}.");
        }

        state.Bench = scene;
    }

    private static void ReadClip(ParseState state, string? scene)
    {
        if (scene is null)
        {
            throw new ArgumentException($"'--clip' needs a motion scene, '{AllPhotos}' or '{ListPhotos}'. Scenes: {MotionSceneNames()}.");
        }

        state.Clip = scene;
        if (scene is not (AllPhotos or ListPhotos) && Photos.MotionScenes.Find(scene) is null)
        {
            throw new ArgumentException($"Unknown motion scene '{scene}'. Scenes: {MotionSceneNames()}.");
        }
    }

    private static void ReadOut(ParseState state, string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("'--out' needs a folder for the pictures, e.g. '--out photos'.");
        }

        state.PhotoFolder = folder;
    }

    private static void ReadLook(ParseState state, string? text)
    {
        if (text is null
            || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var variant)
            || variant is < 1 or > LookVariantCount)
        {
            throw new ArgumentException($"'--look' needs a picture variant from 1 to {LookVariantCount}, e.g. '--look 3'.");
        }

        state.Look = variant;
    }

    private static void ReadShowroom(ParseState state, string? unused) => state.Showroom = true;

    private static void ReadHidden(ParseState state, string? unused) => state.Hidden = true;

    private static void ReadClipTimes(ParseState state, string? unused) => state.ClipTimes = true;

    private static void ReadWindow(ParseState state, string? text) => state.Window = ParseWindowSize(text);

    private static void ReadSpeed(ParseState state, string? text)
    {
        // Written as "not inside" so that NaN, which compares false with everything, is rejected too.
        if (text is null
            || !float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var factor)
            || !(factor >= SlowestSpeed && factor <= FastestSpeed))
        {
            throw new ArgumentException(
                $"'--speed' needs a factor from {SlowestSpeed.ToString(CultureInfo.InvariantCulture)} to {FastestSpeed.ToString(CultureInfo.InvariantCulture)}, e.g. '--speed 1.25'.");
        }

        state.Speed = factor;
    }

    private static void ReadInputScript(ParseState state, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("'--input-script' needs a script file, e.g. '--input-script drive.txt'.");
        }

        state.InputScriptPath = path;
    }

    private static WindowSize ParseWindowSize(string? text)
    {
        var error = new ArgumentException(
            $"'--window' needs a size like '2520x1080', each side from {SmallestWindowSide} to {LargestWindowSide} pixels.");
        var match = text is null ? null : WindowSizeText().Match(text);
        if (match is not { Success: true }
            || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            || !int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            || width is < SmallestWindowSide or > LargestWindowSide
            || height is < SmallestWindowSide or > LargestWindowSide)
        {
            throw error;
        }

        return new WindowSize(width, height);
    }

    [GeneratedRegex(@"^([0-9]{1,5})x([0-9]{1,5})\z")]
    private static partial Regex WindowSizeText();

    /// <summary>The level file for these options inside <paramref name="levelDirectory"/>.</summary>
    public string LevelPath(string levelDirectory) => Path.Combine(levelDirectory, LevelName + ".txt");

    // \z = real end of the text. ($ would also accept a line break at the end.)
    [GeneratedRegex(@"^[a-z0-9-]+\z")]
    private static partial Regex SafeLevelName();

    private static readonly HashSet<string> WindowsDeviceNames =
    [
        "con", "prn", "aux", "nul",
        "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
    ];
}

/// <summary>A window size in pixels, chosen with <c>--window</c> (issue #350).</summary>
public readonly record struct WindowSize(int Width, int Height);
