using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game;

/// <summary>
/// What the views of a run take from the world (issue #1160, step 7): the events of a tick, read after every tick, and the
/// per-frame update of the views. Presentation only - the views never change the world. The game loop calls
/// <see cref="Read"/> after every tick and <see cref="UpdateViews"/> once per frame; the photo mode calls both as well.
/// </summary>
internal sealed class RunEvents
{
    private readonly RunSession session;
    private readonly HudView? hud;

    public RunEvents(RunSession session, HudView? hud)
    {
        this.session = session;
        this.hud = hud;
    }

    /// <summary>Which part of the run the music follows (issue #552): the level, the boss fight, the merchant.</summary>
    public RunMusic Music { get; } = new();

    // The body of a hit enemy reacts (issue #1022), turned to the player who hit it - whoever that is - and the big ones tremble
    // (issue #1529). After the event of the hit itself, which both views hear first (TargetHitBy follows it in the same tick).
    private void ShowRecoil(GameEvent gameEvent)
    {
        if (gameEvent is not TargetHitBy hit
            || session.GameWorld.Players.FirstOrDefault(player => player.Id == hit.PlayerId) is not { } attacker)
        {
            return;
        }

        var lead = HitStopSettings.IsMelee(hit.Weapon)
            ? HitStop.SecondsToImpact(attacker.Melee, attacker.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick)
            : 0f;
        session.GhoulView.OnHit(hit, attacker.Position, lead);
        session.BatView.OnHit(hit, attacker.Position, lead);
        session.Tremble.OnEvent(hit, lead);
    }

    // Events must be read after EVERY tick - the next tick clears them. `worldWentOn` is false for a tick the world
    // stood still in (the Esc menu): then nothing flew, and the ways of what flies stay as they are.
    public void Read(bool worldWentOn = true)
    {
        Music.Read(session.GameWorld);
        foreach (var gameEvent in session.GameWorld.Events)
        {
            session.DummyView.OnEvent(gameEvent, session.Player.Position);
            session.GhoulView.OnEvent(gameEvent);
            ShowRecoil(gameEvent);
            session.WardenReactions.OnEvent(gameEvent);
            session.GormView.OnEvent(gameEvent);
            session.BatView.OnEvent(gameEvent);
            session.ProjectileView.OnEvent(gameEvent);
            session.ThrownKnifeView.OnEvent(gameEvent);
            session.ImpactMarks.OnEvent(gameEvent);
            session.StrikeView.OnEvent(gameEvent);
            session.WallBreakView.OnEvent(gameEvent, session.GameWorld.Doors, session.Player.Position, session.GameWorld.Surfaces, session.GameWorld.Ticks);
            session.ColumnLooks.OnEvent(gameEvent, session.GameWorld.Ticks, session.GameWorld.Gorm?.Position);
            session.WeaponView.OnEvent(gameEvent);
            session.HitStop.OnEvent(gameEvent, HitStop.SecondsToImpact(session.Player.Melee, session.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
            session.HitShake.OnEvent(gameEvent, HitStop.SecondsToImpact(session.Player.Melee, session.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
            session.DamageFeedback.OnEvent(gameEvent);
            session.GroundQuake.OnEvent(gameEvent);
            session.StartRoar(gameEvent);
            session.ScreenEffects.OnEvent(gameEvent);
            session.EquipmentCard.OnEvent(gameEvent, session.Player.Id);
            hud?.OnEvent(gameEvent, session.Player.Id);
        }

        // The first find of a piece (issue #1312): its filter bursts into splinters; the sound is played by the tick loop.
        session.Discovery.Observe(session.GameWorld);
        foreach (var unlock in session.Discovery.Unlocks)
        {
            session.ShardView.Start(unlock, session.GameWorld.Ticks);
        }

        // The bats' postures count in ticks (issue #1482): after the events, which name the shots; not while the world
        // stands still.
        if (worldWentOn)
        {
            session.BatView.Tick(session.GameWorld.Bats);
        }

        // Once per tick, like the events: the edge effects count in ticks (issue #370).
        session.ScreenEffects.Tick(session.Player);

        // And the ways of what flies, for the trails (issue #831): after the events, which name their corners.
        if (worldWentOn)
        {
            session.ProjectileView.Tick(session.GameWorld.Projectiles);
            session.ThrownKnifeView.Tick(session.GameWorld);
        }
    }

    public void UpdateViews(float frameSeconds)
    {
        session.DummyView.Update(frameSeconds);
        session.HitStop.Step(frameSeconds);
        session.HitShake.Step(frameSeconds);
        session.Tremble.Step(frameSeconds);
        session.GhoulView.Update(session.HitStop);
        session.WardenReactions.Update(session.HitStop);
        session.BatView.Update(frameSeconds);
        session.ProjectileView.Update(frameSeconds);
        session.PickupView.Update(frameSeconds);
        session.ImpactMarks.Update(frameSeconds);
        session.StrikeView.Update(frameSeconds);
        session.WallBreakView.Update(frameSeconds);
        session.WeaponView.Update(frameSeconds, session.Player, session.HitStop.WeaponSeconds);
        session.DamageFeedback.Update(frameSeconds);
        session.GroundQuake.Step(frameSeconds);
        session.UpdateRoar(frameSeconds);
        session.EquipmentCard.Update(frameSeconds);
        hud?.Update(frameSeconds);
        session.GormView.Update(session.GameWorld.Gorm, frameSeconds);
    }
}
