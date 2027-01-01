using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// A photo scene, built and ready: the world, how many ticks run before the picture is taken and what the player
/// "presses" meanwhile. Everything goes through the normal rules - the scene only chooses where things start.
/// </summary>
/// <param name="World">The world as the scene built it, not yet ticked.</param>
public sealed record PhotoSetup(GameWorld World)
{
    /// <summary>Ticks that run before the picture (at most, see <see cref="StopWhen"/>). At least 1.</summary>
    public int Ticks { get; init; } = 1;

    /// <summary>The input for tick 0, 1, 2 ... - null: no input at all (the player stands still).</summary>
    public Func<int, PlayerInput>? Input { get; init; }

    /// <summary>Checked after every tick: once true, the picture is taken at once. Null: all <see cref="Ticks"/> run.</summary>
    public Func<GameWorld, bool>? StopWhen { get; init; }

    /// <summary>Which menu the picture shows over the scene (issue #349) - a matter of the screen, not of the world.</summary>
    public PhotoMenu Menu { get; init; }

    /// <summary>With <see cref="PhotoMenu.End"/>: the numbers the end screen shows (issue #1436).</summary>
    public RunSummary? EndSummary { get; init; }

    /// <summary>
    /// A notice after F9 the picture shows, two lines as <c>ClipSaving</c> words them, so its place over the menu can be
    /// looked at (issue #1436); null: none. A photo records nothing.
    /// </summary>
    public (string Headline, string Detail)? ClipNotice { get; init; }

    /// <summary>
    /// With <see cref="PhotoMenu.LevelUp"/>: the card of the offer the window points at (a photo has no mouse); null: none.
    /// </summary>
    public int? BoonPointed { get; init; }

    /// <summary>With <see cref="PhotoMenu.Settings"/>: the selected row; a long list turns to it (issue #1030).</summary>
    public int SettingsSelected { get; init; }

    /// <summary>With the equipment page open: the weapon place the pointer rests on, shown in the window (issue #1632); null: none.</summary>
    public InventorySpot? InventoryPointed { get; init; }

    /// <summary>With the equipment page open: the item niche the pointer rests on (issue #1632); null: none.</summary>
    public int? InventoryItemPointed { get; init; }

    /// <summary>The first row of item niches in view (issue #1632).</summary>
    public int InventoryItemRow { get; init; }

    /// <summary>With more than the items carried: their niches repeated up to this number (issue #1632).</summary>
    public int InventoryItemsShown { get; init; }

    /// <summary>
    /// True for a picture of the health bars over the enemies (issue #1578): the game draws them whatever the player's
    /// setting says - switched off, the scene would show none.
    /// </summary>
    public bool ShowsEnemyBars { get; init; }

    /// <summary>True for a picture of the damage numbers (issue #343), whatever the setting says.</summary>
    public bool ShowsDamageNumbers { get; init; }

    /// <summary>
    /// True for the model probe: the single target stands for a model a designer wants to see under game conditions.
    /// The game may draw it with another view than the placeholder.
    /// </summary>
    public bool IsModelProbe { get; init; }

    /// <summary>
    /// True for a test picture (issue #433): the game draws what a shot can hit (<see cref="ITarget.ShotBodies"/>) as
    /// wires over the figures, to see whether it fits the models.
    /// </summary>
    public bool ShowsShotBodies { get; init; }

    /// <summary>
    /// True for a close look at the world (issue #601): the game draws no hands, no level name and no showroom labels,
    /// so nothing covers what the scene shows.
    /// </summary>
    public bool ShowsOnlyTheWorld { get; init; }

    /// <summary>The corner the HUD leaves free for a camera (issue #1278); by default none.</summary>
    public FreeCorner FreeCorner { get; init; }

    /// <summary>Whether the free area is framed in the picture - a frame only a photo has (issue #1278).</summary>
    public bool MarksFreeCorner { get; init; }

    /// <summary>
    /// The place of somebody who looks on, and the point they look at (issue #1581): the game draws the scene from there, with the hunter where
    /// the player stands. Null: the picture is what the player sees.
    /// </summary>
    public (Vector3 Eye, Vector3 At)? Onlooker { get; init; }

    /// <summary>
    /// True for a picture of the sleeve without the melee weapon (issue #1077): the game draws the hands as usual but not
    /// the melee weapon's model, so what a measurement subtracts depends on no other weapon's picture.
    /// </summary>
    public bool HidesMeleeWeapon { get; init; }

    /// <summary>
    /// True for a picture of a first find (issue #1312): the game starts the scene with an empty list of discovered pieces, so a
    /// chest shows its piece black and breaks the filter into splinters. False: every piece counts as found, nothing is new.
    /// </summary>
    public bool FirstFind { get; init; }

    /// <summary>
    /// Runs the ticks of this scene on <see cref="World"/>; <paramref name="afterTick"/> is called after each one (the
    /// game reads the events there). Returns how many ticks ran.
    /// </summary>
    public int Run(Action? afterTick = null)
    {
        var ticks = Math.Max(1, Ticks);
        for (var tick = 0; tick < ticks; tick++)
        {
            World.Tick(Input?.Invoke(tick) ?? PlayerInput.None);
            afterTick?.Invoke();
            if (StopWhen?.Invoke(World) == true)
            {
                return tick + 1;
            }
        }

        return ticks;
    }

    /// <summary>
    /// Films this scene (issue #286): the same ticks as <see cref="Run"/>, but <paramref name="frame"/> is called with the
    /// number of ticks run so far before the first tick (0) and after every <paramref name="frameEvery"/>-th tick - so
    /// the pictures stand evenly apart in game time. <paramref name="afterTick"/> is called after every tick, before a
    /// picture. Returns the ticks at which pictures were taken.
    /// </summary>
    public IReadOnlyList<int> Film(int frameEvery, Action<int> frame, Action? afterTick = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frameEvery, 1);
        ArgumentNullException.ThrowIfNull(frame);
        var taken = new List<int> { 0 };
        frame(0);
        var ticks = Math.Max(1, Ticks);
        for (var tick = 0; tick < ticks; tick++)
        {
            World.Tick(Input?.Invoke(tick) ?? PlayerInput.None);
            afterTick?.Invoke();
            var done = tick + 1;
            if (done % frameEvery == 0)
            {
                frame(done);
                taken.Add(done);
            }

            if (StopWhen?.Invoke(World) == true)
            {
                break;
            }
        }

        return taken;
    }
}

/// <summary>
/// A menu a photo shows (issue #349): none, the title screen, the pause menu, the settings opened from it or the
/// question before quitting (issue #371), the destination choice of the teleporters over the game (issue #480), the level up window
/// (issue #1326) or the end screen of a run (issue #1436).
/// </summary>
public enum PhotoMenu
{
    None,
    Title,
    Pause,
    Settings,
    Quit,
    Travel,
    LevelUp,
    End,

    /// <summary>The sample page of the menu Bausteine (issue #1669): no window of the game.</summary>
    Sample,
}
