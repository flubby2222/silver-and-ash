namespace SilverAndAsh.Core;

/// <summary>
/// The player's own settings (not balancing, not part of the world): mouse sensitivity, three volumes and full screen
/// or window (issue #349). Changed in the settings menu and kept in a small local file (see <see cref="SettingsFile"/>) -
/// no save game, just settings. Only the game window uses them; the simulation never reads them - what changes the game
/// (<see cref="FastWalkOutOfCombat"/>) goes into the tick as input.
/// </summary>
public sealed record GameSettings
{
    /// <summary>Lowest mouse sensitivity (a fifth of the standard).</summary>
    public const float MinMouseSensitivity = 0.2f;

    /// <summary>Highest mouse sensitivity (three times the standard).</summary>
    public const float MaxMouseSensitivity = 3f;

    /// <summary>How much one click on "-" or "+" changes the sensitivity.</summary>
    public const float MouseSensitivityStep = 0.1f;

    /// <summary>How much one click on "-" or "+" changes a volume (10 %). Volumes run from 0 (silent) to 1 (full).</summary>
    public const float VolumeStep = 0.1f;

    /// <summary>Smallest height in pixels of the recorded pictures (issue #1038).</summary>
    public const int MinClipHeight = 180;

    /// <summary>Largest height in pixels of the recorded pictures: the height of the game's own picture.</summary>
    public const int MaxClipHeight = 480;

    /// <summary>Fewest recorded pictures per second.</summary>
    public const int MinClipFramesPerSecond = 5;

    /// <summary>Most recorded pictures per second.</summary>
    public const int MaxClipFramesPerSecond = 30;

    public static GameSettings Default { get; } = new();

    /// <summary>
    /// Factor on <see cref="ControlSettings.MouseSensitivity"/>: 1 = standard, 2 = the view turns twice as far per
    /// pixel of mouse movement.
    /// </summary>
    public float MouseSensitivity { get; init; } = 1f;

    /// <summary>Volume of everything, 0 to 1 - on top of the effects and the ambience.</summary>
    public float MasterVolume { get; init; } = 1f;

    /// <summary>Volume of the short sounds (blows, shots, steps, enemies, menu click), 0 to 1.</summary>
    public float EffectsVolume { get; init; } = 1f;

    /// <summary>Volume of the ambience - the title theme and the catacomb music -, 0 to 1.</summary>
    public float AmbienceVolume { get; init; } = 1f;

    /// <summary>
    /// How strongly the camera shakes (hits, Gorm's roar), 0 to 1: 1 = full, 0 = the camera stands still (issue #1021).
    /// Only the picture uses it.
    /// </summary>
    public float CameraShake { get; init; } = 1f;

    /// <summary>
    /// How long the picture holds on a melee hit (issue #1030), 0 to 1: 1 = full, 0 = no hit-stop. Only the picture uses it
    /// (<see cref="Presentation.HitStop"/>); an old file without the entry means full.
    /// </summary>
    public float HitStop { get; init; } = 1f;

    /// <summary>
    /// True: the health bars show over the heads of all enemies - ordinary, elite and elite plus (issues #1279, #1315,
    /// #1578). The boss never has one there (his frame stands in the HUD and stays either way). Only the picture uses it.
    /// On as delivered (issue #1805); an old file without the entry means on, a saved value is kept.
    /// </summary>
    public bool EnemyHealthBars { get; init; } = true;

    /// <summary>
    /// True: a number for the damage jumps up over every enemy that is hit (issue #343). On as delivered (issue #1805);
    /// an old file without the entry means on, a saved value is kept. Only the picture uses it.
    /// </summary>
    public bool DamageNumbers { get; init; } = true;

    /// <summary>
    /// True: the minimap stands at the bottom left of the HUD (issue #1805); false leaves that corner free. On as
    /// delivered; an old file without the entry means on. Only the picture uses it.
    /// </summary>
    public bool Minimap { get; init; } = true;

    /// <summary>
    /// True: the minimap turns with the player, the view direction up (issue #1463); false: north stays up as on the big
    /// map. On as delivered; an old file without the entry means on. Only the picture uses it, and only while
    /// <see cref="Minimap"/> is on.
    /// </summary>
    public bool RotatingMinimap { get; init; } = true;

    /// <summary>
    /// True: the player walks faster while no enemy is around (issues #978, #1579), by the factor of the balance. Off as
    /// delivered. It reaches the world only as <see cref="Input.PlayerInput.PlainPace"/> of each tick (<see cref="Applied"/>).
    /// </summary>
    public bool FastWalkOutOfCombat { get; init; }

    /// <summary>The input of one tick with this player's choices that change the game written into it (issue #1579).</summary>
    public Input.PlayerInput Applied(Input.PlayerInput input) => input with { PlainPace = !FastWalkOutOfCombat };

    /// <summary>
    /// True: the game keeps the last five seconds of play as small pictures, and F9 hands them over (issue #1038). An old
    /// file without the entry means on.
    /// </summary>
    public bool RecordClips { get; init; } = true;

    /// <summary>
    /// True: the recording leaves out the HUD, the windows and the messages (issue #1040); the screen keeps showing them.
    /// Only counts while <see cref="RecordClips"/> is on. An old file without the entry means off.
    /// </summary>
    public bool ClipWithoutHud { get; init; }

    /// <summary>What the two entries above make of the recorder: the value of its row in the settings.</summary>
    public ClipRecorderChoice ClipChoice =>
        !RecordClips ? ClipRecorderChoice.Off : ClipWithoutHud ? ClipRecorderChoice.NoHud : ClipRecorderChoice.On;

    /// <summary>Height in pixels of the recorded pictures; the width follows the window's shape. Only in the settings file.</summary>
    public int ClipHeight { get; init; } = 360;

    /// <summary>Recorded pictures per second. Only in the settings file.</summary>
    public int ClipFramesPerSecond { get; init; } = 15;

    /// <summary>True: borderless full screen in the desktop's resolution; false: a window.</summary>
    public bool FullScreen { get; init; }

    /// <summary>The settings with the sensitivity changed by <paramref name="steps"/> steps (+ faster, - slower), within the range.</summary>
    public GameSettings ChangedSensitivity(int steps) =>
        (this with { MouseSensitivity = MouseSensitivity + steps * MouseSensitivityStep }).InRange();

    /// <summary>The settings with the master volume changed by <paramref name="steps"/> steps of 10 %, within 0 to 1.</summary>
    public GameSettings ChangedMasterVolume(int steps) =>
        (this with { MasterVolume = MasterVolume + steps * VolumeStep }).InRange();

    /// <summary>The settings with the effects volume changed by <paramref name="steps"/> steps of 10 %, within 0 to 1.</summary>
    public GameSettings ChangedEffectsVolume(int steps) =>
        (this with { EffectsVolume = EffectsVolume + steps * VolumeStep }).InRange();

    /// <summary>The settings with the ambience volume changed by <paramref name="steps"/> steps of 10 %, within 0 to 1.</summary>
    public GameSettings ChangedAmbienceVolume(int steps) =>
        (this with { AmbienceVolume = AmbienceVolume + steps * VolumeStep }).InRange();

    /// <summary>The settings with the camera shake changed by <paramref name="steps"/> steps of 10 %, within 0 to 1.</summary>
    public GameSettings ChangedCameraShake(int steps) =>
        (this with { CameraShake = CameraShake + steps * VolumeStep }).InRange();

    /// <summary>The settings with the hit-stop changed by <paramref name="steps"/> steps of 10 %, within 0 to 1.</summary>
    public GameSettings ChangedHitStop(int steps) =>
        (this with { HitStop = HitStop + steps * VolumeStep }).InRange();

    /// <summary>
    /// The settings with the clip recorder one value further: Off, On, No HUD and round again. A negative
    /// <paramref name="step"/> goes the other way; 0 (Enter or a click) goes forward.
    /// </summary>
    public GameSettings ChangedClipRecorder(int step)
    {
        var next = (ClipRecorderChoice)(((int)ClipChoice + (step < 0 ? 2 : 1)) % 3);
        return this with { RecordClips = next != ClipRecorderChoice.Off, ClipWithoutHud = next == ClipRecorderChoice.NoHud };
    }

    /// <summary>
    /// These settings with every value brought into its allowed range. Rounded to two decimals, so 1.0 + 0.1 + 0.1
    /// shows as 1.20 and not as 1.2000001.
    /// </summary>
    internal GameSettings InRange() => this with
    {
        MouseSensitivity = Clamped(MouseSensitivity, MinMouseSensitivity, MaxMouseSensitivity),
        MasterVolume = Clamped(MasterVolume, 0f, 1f),
        EffectsVolume = Clamped(EffectsVolume, 0f, 1f),
        AmbienceVolume = Clamped(AmbienceVolume, 0f, 1f),
        CameraShake = Clamped(CameraShake, 0f, 1f),
        HitStop = Clamped(HitStop, 0f, 1f),
        ClipHeight = Math.Clamp(ClipHeight, MinClipHeight, MaxClipHeight),
        ClipFramesPerSecond = Math.Clamp(ClipFramesPerSecond, MinClipFramesPerSecond, MaxClipFramesPerSecond),
    };

    private static float Clamped(float value, float min, float max) =>
        Math.Clamp(MathF.Round(value * 100f) / 100f, min, max);
}

/// <summary>The three values of the clip recorder's row in the settings (issue #1040), in the order Right steps through.</summary>
public enum ClipRecorderChoice
{
    /// <summary>Nothing is recorded.</summary>
    Off,

    /// <summary>Recorded as the screen shows it.</summary>
    On,

    /// <summary>Recorded without the HUD, the windows and the messages.</summary>
    NoHud,
}
