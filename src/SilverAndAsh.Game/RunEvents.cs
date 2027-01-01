using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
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
    private readonly RunAssets assets;
    private bool worldStands;

    // The drawn doors and wall pieces of the tick being read: a blunderbuss puts all its pellets into one of them at once
    // (issues #1569, #1629).
    private readonly Dictionary<Door, DrawnSurface> drawnDoors = [];
    private readonly Dictionary<WallTile, DrawnSurface> drawnTiles = [];

    public RunEvents(RunSession session, HudView? hud, RunAssets assets)
    {
        this.session = session;
        this.hud = hud;
        this.assets = assets;
    }

    /// <summary>Which part of the run the music follows (issue #552): the level, the boss fight, the merchant.</summary>
    public RunMusic Music { get; } = new();

    // The body of a hit enemy reacts (issue #1022), turned to the player who hit it - whoever that is - and the big ones tremble
    // (issue #1529). After the event of the hit itself, which both views hear first (TargetHitBy follows it). It gets the events
    // of HeldBlows: a blow of the axe or the blade throws the body when it arrives, not in the tick of the swing.
    private void ShowRecoil(GameEvent gameEvent)
    {
        if (gameEvent is not TargetHitBy hit
            || session.GameWorld.Players.FirstOrDefault(player => player.Id == hit.PlayerId) is not { } attacker)
        {
            return;
        }

        var lead = HitRecoils.LeadSeconds(
            hit.Weapon,
            session.HeldBlows.Waits(hit),
            HitStop.SecondsToImpact(attacker.Melee, attacker.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
        var beforeWarning = session.HeldBlows.CameBeforeWarning(hit);
        session.GhoulView.OnHit(hit, attacker.Position, lead, beforeWarning);
        session.BatView.OnHit(hit, attacker.Position, lead, beforeWarning);
        session.Tremble.OnEvent(hit, lead);
        session.WardenReactions.OnHit(hit, attacker.Position, lead);
        session.Skeletons.Motions.OnHit(hit, attacker.Position, lead, beforeWarning);
    }

    // Events must be read after EVERY tick - the next tick clears them. `worldWentOn` is false for a tick the world
    // stood still in (the Esc menu): then nothing flew, and the ways of what flies stay as they are.
    public void Read(bool worldWentOn = true)
    {
        worldStands = !worldWentOn;
        Music.Read(session.GameWorld);
        var secondsToImpact = HitStop.SecondsToImpact(session.Player.Melee, session.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
        ReadHits(secondsToImpact);
        drawnDoors.Clear();
        drawnTiles.Clear();
        foreach (var gameEvent in session.GameWorld.Events)
        {
            session.Skeletons.OnEvent(gameEvent, session.ProjectileView);
            session.ThrownKnifeView.OnEvent(gameEvent);
            if (!BulletStrikes.IsSparks(gameEvent))   // sparks off a body may wait for the weapon to arrive (issue #1618): see ReadHits
            {
                MarkHit(gameEvent);
            }

            session.WallBreakView.OnEvent(gameEvent, session.GameWorld.Doors, session.Player.Position, session.GameWorld.Surfaces, session.GameWorld.Ticks);
            session.ColumnLooks.OnEvent(gameEvent, session.GameWorld.Ticks, session.GameWorld.Gorm?.Position);
            session.WeaponView.OnEvent(gameEvent);
            session.HitStop.OnEvent(gameEvent, secondsToImpact);
            session.HitShake.OnEvent(gameEvent, secondsToImpact);
            session.DamageFeedback.OnEvent(gameEvent);
            session.GroundQuake.OnEvent(gameEvent);
            session.CounterZoom.OnEvent(gameEvent);
            session.TravelPane.OnEvent(gameEvent, session.GameWorld.Ticks);
            session.CounterSparks.OnEvent(gameEvent, session.GameWorld);
            session.StartRoar(gameEvent);
            session.HealSigns.OnEvent(gameEvent);
            session.ComboCrosshair.OnEvent(gameEvent);
            session.EquipmentCard.OnEvent(gameEvent, session.Player.Id);
            hud?.OnEvent(gameEvent, session.Player.Id);
        }

        // The first find of a piece (issue #1312): its filter bursts into splinters; the sound is played by the tick loop.
        session.Discovery.Observe(session.GameWorld);
        foreach (var unlock in session.Discovery.Unlocks)
        {
            session.ShardView.Start(unlock, session.GameWorld.Ticks);
        }

        // The bats' postures (issue #1482) and Gorm's blows (issue #1513) count in ticks: after the events, which name the
        // shots; not while the world stands still.
        if (worldWentOn)
        {
            session.BatView.Tick(session.GameWorld.Bats);
            session.Skeletons.Tick(session.GameWorld);
            var gorm = session.GameWorld.Gorm;
            session.GormView.Tick(gorm, gorm is not null && session.HeldBlows.ShowsDead(gorm));

            // The healing signs of the crypt warden's ring count in ticks too (issue #1608).
            session.HealSigns.Tick(session.GameWorld);

            // The damage numbers (issue #343): what the views of the enemies see, so the axe's number waits for its edge and
            // that of an impact for the drawn figure.
            session.DamageNumbers.Tick(session.GameWorld, session.HeldImpacts.Shown, session.HeldBlows);

            // The messages over the crosshair and the arc beside it count in ticks too, and wait with the world.
            session.Notices.Tick();
            session.ComboCrosshair.Tick();

            // The lit part of the boss's bar (issue #1711): after the held blows, which say what the bar shows.
            hud?.Tick(session.GameWorld, session.Player);

            // Once per tick, like the events: the edge effects count in ticks (issue #370) and stand with the world (#1851).
            session.ScreenEffects.Tick(session.Player);
        }

        // And the ways of what flies, for the trails (issue #831): after the events, which name their corners.
        if (worldWentOn)
        {
            session.ProjectileView.Tick(session.GameWorld.Projectiles);
            session.ThrownKnifeView.Tick(session.GameWorld);
        }
    }

    // The mark of a shot in stone (issues #858, #793) and the sparks of an attack that bounced off (issue #1584): at a door
    // or a wall piece the mark goes onto what is drawn there, or there is none (issues #1569, #1629). A knife that sticks
    // goes where its mark goes (issue #1613).
    private void MarkHit(GameEvent gameEvent)
    {
        var drawn = DrawnWorld();
        var place = session.StrikeView.OnEvent(gameEvent, drawn);
        if (gameEvent is BulletImpact impact)
        {
            if (place is not null)
            {
                session.ImpactMarks.Put(impact.Weapon, place);
            }

            session.ThrownKnifeView.Put(impact, place, drawn);
        }
    }

    private DrawnWorld DrawnWorld()
    {
        var world = session.GameWorld;
        return new DrawnWorld(
            world.Doors,
            door => drawnDoors.TryGetValue(door, out var drawn) ? drawn : drawnDoors[door] = assets.DrawnOf(door, world.Surfaces),
            world.LevelAsBuilt,
            world.WallTiles,
            tile => drawnTiles.TryGetValue(tile, out var drawn) ? drawn : drawnTiles[tile] = assets.DrawnOf(tile, world.LevelAsBuilt));
    }

    // The views of the enemies see a blow of the axe or the blade when it arrives, not in the tick of the swing (issues #1541, #1583),
    // and so come the sparks where it bounces off (issue #1618) and the messages a kill brings (issue #1558). The hit of an impact
    // comes when the drawn figure is there (issue #1035).
    private void ReadHits(float secondsToImpact)
    {
        session.HeldBlows.Read(session.GameWorld, secondsToImpact);
        foreach (var enemyId in session.HeldBlows.Doomed)
        {
            session.HitStop.Stand(enemyId, secondsToImpact);
            session.BatView.Doom(enemyId);
            session.Skeletons.Motions.Doom(enemyId);
        }

        var shown = worldStands ? session.HeldBlows.Shown : session.HeldImpacts.Read(session.HeldBlows.Shown);
        foreach (var gameEvent in shown)
        {
            session.DummyView.OnEvent(gameEvent, session.Player.Position);
            session.GhoulView.OnEvent(gameEvent);
            session.WardenReactions.OnEvent(gameEvent);
            session.GormView.OnEvent(gameEvent);
            session.BatView.OnEvent(gameEvent);
            session.Skeletons.Motions.OnEvent(gameEvent);
            ShowRecoil(gameEvent);
            session.ScreenEffects.OnEvent(gameEvent);
            session.Notices.OnEvent(gameEvent);
            if (BulletStrikes.IsSparks(gameEvent))
            {
                MarkHit(gameEvent);
            }
        }
    }

    public void UpdateViews(float frameSeconds)
    {
        // In a menu the ticks to the impact stand still, so the weapon on its way and what waits for it do as well (issue #1541).
        var blowSeconds = session.HeldBlows.SecondsOnTheWay(frameSeconds, worldStands);
        session.DummyView.Update(frameSeconds);
        session.HitStop.Step(blowSeconds);
        session.HitShake.Step(blowSeconds);
        session.Tremble.Step(blowSeconds);
        session.GhoulView.Update(session.HitStop);
        session.WardenReactions.Update(session.HitStop);
        session.BatView.Update(frameSeconds);
        session.Skeletons.Motions.Update(session.HitStop, frameSeconds);
        session.ProjectileView.Update(frameSeconds);
        session.PickupView.Update(frameSeconds);
        session.ImpactMarks.Update(frameSeconds);
        session.StrikeView.Update(frameSeconds);
        session.WallBreakView.Update(frameSeconds);
        session.WeaponView.Update(blowSeconds, session.Player, session.HitStop.WeaponSeconds);
        session.DamageFeedback.Update(frameSeconds);
        session.GroundQuake.Step(frameSeconds);
        session.CounterZoom.Step(frameSeconds);
        session.CounterSparks.Step(frameSeconds);
        session.UpdateRoar(frameSeconds);
        session.EquipmentCard.Update(frameSeconds);
        hud?.Update(frameSeconds);
        session.GormView.Update(session.GameWorld.Gorm, frameSeconds);
    }
}
