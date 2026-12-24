using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Game.Audio;

namespace SilverAndAsh.Game;

/// <summary>
/// The simulation part of one frame of the game loop (issue #1160, step 7): as many fixed ticks as fit into the real time of
/// the last frame, the events and sounds after each tick, and the end screen once a run is over. The rules stay in Core;
/// this only feeds the ticks and passes on what they report.
/// </summary>
internal sealed class RunTicks
{
    private readonly RunSession session;
    private readonly FrameInput frame;
    private readonly MenuController menus;
    private readonly RunEvents events;
    private readonly TickAccumulator accumulator;
    private readonly SoundPlayer sounds;
    private readonly SoundPackSwitch soundPacks;

    public RunTicks(
        RunSession session, FrameInput frame, MenuController menus, RunEvents events, TickAccumulator accumulator,
        SoundPlayer sounds, SoundPackSwitch soundPacks)
    {
        this.session = session;
        this.frame = frame;
        this.menus = menus;
        this.events = events;
        this.accumulator = accumulator;
        this.sounds = sounds;
        this.soundPacks = soundPacks;
    }

    // The accepted sound of a first find (issue #1312), once per new piece, not from an event: the list is the player's, not the world's.
    private void PlayUnlock()
    {
        for (var count = 0; count < session.Discovery.Unlocks.Count; count++)
        {
            sounds.Play(session.SoundCues.For(SoundKind.PieceUnlocked, soundPacks.Current));
        }
    }

    /// <summary>Runs the ticks of this frame and opens the end screen if the run is over.</summary>
    public void Step()
    {
        // 2. Simulation: as many fixed ticks as fit into the real time of the last frame.
        //    A chosen bonus is kept until a tick has taken it - not every frame has a tick.
        var ticks = accumulator.Advance(Raylib.GetFrameTime());
        sounds.Play(session.OldCharges);
        session.OldCharges = [];
        for (var i = 0; i < ticks; i++)
        {
            var ticksBefore = session.GameWorld.Ticks;
            session.GameWorld.Tick(frame.TickInput());
            events.Read(worldWentOn: session.GameWorld.Ticks != ticksBefore);
            // Heard by this player (issue #491): from the side it comes from, quieter with distance; far-off wing
            // beats stay silent (issue #297). On the world's clock: a paused tick moves no sound plan (issue #776).
            sounds.Play(session.SoundCues.For(session.GameWorld, session.HeldBlows, soundPacks.Current, SoundListener.Of(session.Player)));
            PlayUnlock();
        }

        // While the world stands still, a charge sound stands still with it, so its thump still falls on the full
        // charge (issue #776).
        sounds.Hold(session.SoundCues.PlayingChargeFiles, frame.Frozen);

        // Dead long enough, or won a moment ago: the end screen with the numbers of the run, which also go into the
        // logs. The world hands its summary out only once, so going back to the title (which clears the end screen)
        // never logs the same run again.
        if (session.EndSummary is null && (session.GameWorld.ShouldRestart || session.GameWorld.ShouldShowVictory)
            && session.GameWorld.TakeEndSummary() is { } finished)
        {
            session.EndSummary = finished;
            session.WriteRun(finished);
            menus.EndMenu.Open();
        }
    }
}
