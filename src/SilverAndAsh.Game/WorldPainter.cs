using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Rendering;
using SilverAndAsh.Game.Rendering.Roar;
using SilverAndAsh.Game.Rendering.StoneZone;

namespace SilverAndAsh.Game;

/// <summary>
/// Draws the 3D world of the run into the small low-resolution picture (issue #1160, step 3). It holds the window resources
/// it needs - shader, textures, the views of the models - but loads none and disposes only the level renderer it builds;
/// whoever loaded the rest closes it. Presentation only, no game rules.
/// </summary>
internal sealed class WorldPainter : IDisposable
{
    private readonly RunSession session;
    private readonly LowResolutionTarget picture;
    private readonly LevelShader levelShader;
    private readonly ScreenEffectsView screenEffectsView;
    private readonly LevelTextures levelTextures;
    private readonly DoorView doorView;
    private readonly PortcullisView portcullisView;
    private readonly ExhibitDoorView exhibitDoorView;
    private readonly ChestView chestView;
    private readonly StairsView stairsView;
    private readonly WellOfSiriusView wellView;
    private readonly TeleporterView teleporterView;
    private readonly TravelPaneView? travelPaneView;
    private readonly ICrossbowSkeletonView crossbowSkeletonView;
    private readonly ICryptWardenView cryptWardenView;
    private readonly IHunterView hunterView;
    private readonly WallPillarView wallPillarView;
    private readonly CeilingArchView ceilingArchView;
    private readonly WallNicheView wallNicheView;
    private readonly WallTileView wallTileView;
    private readonly RoomFittingsView roomFittingsView;
    private readonly ColumnView columnView;
    private readonly PropView propView;
    private readonly ShockwaveView shockwaveView;
    private readonly LootModels lootModels;
    private readonly PickupModels pickupModels;
    private readonly LevelRenderer levelRenderer;
    private Level renderedLevel;
    private DrawnLevel drawnLevel;
    private PlacedFittings? renderedFittings;

    public WorldPainter(
        RunSession session,
        LowResolutionTarget picture,
        LevelShader levelShader,
        ScreenEffectsView screenEffectsView,
        RunAssets assets)
    {
        this.session = session;
        this.picture = picture;
        this.levelShader = levelShader;
        this.screenEffectsView = screenEffectsView;
        this.levelTextures = assets.Textures;
        this.doorView = assets.Doors;
        this.portcullisView = assets.Portcullises;
        this.exhibitDoorView = assets.ExhibitDoors;
        this.chestView = assets.Chests;
        this.stairsView = assets.Stairs;
        this.wellView = assets.Well;
        this.teleporterView = assets.Teleporters;
        this.travelPaneView = assets.TravelPane;
        this.crossbowSkeletonView = assets.CrossbowSkeleton;
        this.cryptWardenView = assets.CryptWarden;
        this.hunterView = assets.Hunter;
        this.wallPillarView = assets.WallPillars;
        this.ceilingArchView = assets.CeilingArches;
        this.wallNicheView = assets.WallNiches;
        this.wallTileView = assets.WallTiles;
        this.roomFittingsView = assets.RoomFittings;
        this.columnView = assets.Columns;
        this.propView = assets.Props;
        this.shockwaveView = assets.Shockwave;
        this.lootModels = assets.Loot;
        this.pickupModels = assets.Pickups;
        renderedLevel = session.GameWorld.LevelAsBuilt;
        drawnLevel = LevelToDraw();
        levelRenderer = new LevelRenderer(drawnLevel.Level, drawnLevel.Surfaces, levelShader.Shader, levelTextures);
        RebuildFittings();
    }

    public void Dispose() => levelRenderer.Dispose();

    // A deep wall niche without its model leaves no hole in the wall face (issue #553).
    private DrawnLevel LevelToDraw() => new(
        wallTileView.AsDrawn(
            wallNicheView.AsDrawn(session.GameWorld.LevelAsBuilt, WallNiches, levelTextures),
            session.GameWorld.WallTiles),
        session.GameWorld.Surfaces);

    // Every change gives a new level, but new meshes are only made for one that looks different (issue #1730): not when a
    // prop breaks, falls or lands, in the middle of a fight.
    private void FollowLevel()
    {
        if (ReferenceEquals(renderedLevel, session.GameWorld.LevelAsBuilt) && ReferenceEquals(drawnLevel.Surfaces, session.GameWorld.Surfaces))
        {
            return;
        }

        var next = LevelToDraw();
        if (!drawnLevel.LooksLike(next))
        {
            levelRenderer.Rebuild(next.Level, next.Surfaces);
        }

        renderedLevel = session.GameWorld.LevelAsBuilt;
        drawnLevel = next;
    }

    // The niches of the showroom, or those a room of the level brings along (issue #1585).
    private IReadOnlyList<ExhibitWallNiche> WallNiches => session.GameWorld.Showroom?.WallNiches ?? session.GameWorld.Fittings.Niches;

    // Apart from the level: that one is new whenever a wall, a column or a prop breaks, and the fittings stay. Their niches
    // and pillars are drawn with them, those of the showroom by their own views.
    private void RebuildFittings()
    {
        if (!ReferenceEquals(renderedFittings, session.GameWorld.Fittings))
        {
            renderedFittings = session.GameWorld.Fittings;
            roomFittingsView.Rebuild(
                renderedFittings,
                model => MasonryLook.FileOf(model, session.GameWorld.Surfaces, wall => levelTextures.Resolve(SurfaceKind.Wall, wall)),
                [.. wallPillarView.Pieces(renderedFittings.Pillars, levelTextures), .. wallNicheView.Pieces(renderedFittings.Niches, levelTextures)]);
        }
    }

    // The figures of the showroom, or in a scene somebody looks on at (issue #1581) the player.
    private IReadOnlyList<ExhibitHunter> Hunters => session.Onlooker is null
        ? session.GameWorld.Showroom?.Hunters ?? []
        : [new ExhibitHunter(session.Player.Position, session.Player.View.FlatForward)];

    // In the showroom it goes round in a loop; in the place of the player it stands where they stand.
    private long HunterTicks => session.Onlooker is null ? session.GameWorld.Ticks : 0;

    // 3a. The 3D world goes into the small low-resolution picture, blended between the last two ticks by alpha.
    public void Draw(float alpha, float frameSeconds, LookVariant look)
    {
        var eye = session.Player.InterpolatedEyePosition(alpha);

        // Looking direction, tilted down a little right after landing (the "nod").
        var forward = session.Player.View.ForwardTiltedDown(session.Player.InterpolatedViewTilt(alpha));

        // Every shake of the camera - a hit (issue #1021), Gorm's roar (#1240), a stone that lands, a wall that breaks - comes
        // at full strength and is scaled by the setting in this one call (issue #1329): a turn of the picture only, never of the aim.
        var shake = CameraShake.Offset(session.CameraShakeStrength, session.HitShake.Offset(1f), session.Roar.Shake(), session.GroundQuake.Offset());
        forward += session.Player.View.FlatRight * shake.X + Vector3.UnitY * shake.Y;
        if (session.Onlooker is { } onlooker)
        {
            (eye, forward) = (onlooker.Eye, Vector3.Normalize(onlooker.At - onlooker.Eye));
        }

        var camera = new Camera3D
        {
            Position = eye,
            Target = eye + forward,
            Up = Vector3.UnitY,
            FovY = CameraShake.Zoom(session.CameraShakeStrength, LookSettings.FieldOfViewDegrees, session.CounterZoom.Magnification),
            Projection = CameraProjection.Perspective,
        };
        session.LastCamera = camera;

        levelShader.SetCameraPosition(eye);
        levelShader.SetClock(session.GameWorld.Ticks);

        // The light of a shot lights the world before it is drawn (issue #853).
        var (muzzleAt, muzzleStrength) = session.WeaponView.MuzzleLight(eye, forward);
        levelShader.SetMuzzleLight(muzzleAt, muzzleStrength);

        // And the light of a bullet's strike in stone (issue #858).
        var (strikeAt, strikeStrength) = session.StrikeView.Light();
        levelShader.SetStrikeLight(strikeAt, strikeStrength);

        // The fixed lights of the level (issue #1409). The level as everybody sees it: a closed door stops their light.
        levelShader.SetRoomLights(propView.LitLevel(session.GameWorld), session.GameWorld.Ticks);

        // The moss, earth, soot and water on its stone (issue #1545). The level as built: a door that opens moves no moss.
        levelShader.SetSurfaceLayers(session.GameWorld.LevelAsBuilt);

        // The picture follows the window: 480 lines, as wide as the window's shape (issue #350).
        picture.FitToWindow(look.RenderHeight);
        picture.BeginDrawing();
        Raylib.ClearBackground(look.BackgroundColor);
        Raylib.BeginMode3D(camera);
        FollowLevel();
        RebuildFittings();
        var viewCone = new ViewCone(eye, forward, camera.FovY, (float)picture.Width / picture.Height);
        var figures = session.ThrownKnifeView.Figures;   // the enemies note where they are drawn, for the knives in them (issue #1875)
        levelRenderer.Draw();
        roomFittingsView.DrawStone(viewCone);
        roomFittingsView.DrawProps(viewCone);
        levelShader.BeginFigures();
        roomFittingsView.DrawFlames(viewCone, session.GameWorld.Ticks);
        doorView.Draw(session.GameWorld.Doors, session.Seconds, viewCone, session.GameWorld.Surfaces, levelTextures, portcullisView.HasGrate);
        portcullisView.Draw(session.GameWorld.Doors, viewCone, session.GameWorld.Surfaces, levelTextures);
        chestView.Draw(session.GameWorld.Chests, session.Seconds);
        stairsView.Draw(session.GameWorld.Stairs, session.Seconds, viewCone, session.GameWorld.Surfaces, levelTextures);
        wellView.Draw(session.GameWorld.Well, session.Seconds, alpha, viewCone, levelShader);
        teleporterView.Draw(session.GameWorld, session.TeleporterOpenings, viewCone, levelShader, eye);
        crossbowSkeletonView.Draw(session.GameWorld.Showroom?.CrossbowSkeletons ?? [], viewCone);
        session.Skeletons.Draw(crossbowSkeletonView, session.GameWorld, session.HealSigns, session.Tremble, viewCone, alpha, figures);
        cryptWardenView.Draw(session.GameWorld.Showroom?.CryptWardens ?? [], viewCone);
        cryptWardenView.DrawEnemies(session.GameWorld.CryptWardens, session.WardenReactions, session.HealSigns, viewCone, figures);
        cryptWardenView.DrawDead(session.GameWorld.CryptWardens, session.WardenReactions, session.GameWorld.Level, viewCone);
        CryptWardenRingMarker.Draw(session.GameWorld.CryptWardens, session.WardenReactions);
        CryptWardenSummonMarker.Draw(session.GameWorld.CryptWardens, session.WardenReactions, session.GameWorld.Ghouls);
        CryptWardenRingWaveView.Draw(levelShader, session.GameWorld.CryptWardens);
        CryptWardenHealSignView.Draw(levelShader, session.HealSigns, forward);
        hunterView.Draw(Hunters, viewCone, HunterTicks, session.GameWorld.Balance);
        wallPillarView.Draw(session.GameWorld.Showroom?.WallPillars ?? [], viewCone, levelTextures);
        ceilingArchView.Draw(session.GameWorld.Showroom?.CeilingArches ?? [], viewCone, levelTextures);
        wallNicheView.Draw(session.GameWorld.Showroom?.WallNiches ?? [], viewCone, levelTextures);
        wallTileView.Draw(viewCone, session.GameWorld.Surfaces, levelTextures);
        portcullisView.Draw(
            session.GameWorld.Showroom?.Portcullises ?? [], ShowroomGrateCycle.Height(session.GameWorld.Ticks, session.GameWorld.Balance.Grates),
            viewCone, session.GameWorld.Surfaces, levelTextures, doorView);
        exhibitDoorView.Draw(
            session.GameWorld.Showroom?.Doors ?? [], ShowroomDoorCycle.At(session.GameWorld.Ticks),
            viewCone, session.GameWorld.Surfaces, levelTextures, doorView);
        columnView.Draw(session.GameWorld.LevelAsBuilt, session.ColumnLooks, session.GameWorld.Showroom?.Columns ?? [], session.GameWorld.Ticks, viewCone);
        propView.Draw(session.GameWorld, viewCone, levelShader, eye);
        foreach (var dummy in session.GameWorld.Dummies)
        {
            session.DummyView.Draw(dummy, figures.Of(dummy.Id));
        }

        // Enemies of a combat room wait hidden in the floor or the ceiling until it seals (issue #424).
        foreach (var ghoul in session.GameWorld.Ghouls.Where(ghoul => !ghoul.Emergence.IsHidden))
        {
            session.GhoulView.Draw(
                ghoul, session.HitStop.Shown(ghoul.Id, ghoul.ShownPosition), session.GameWorld.Level, session.HealSigns.FlashOf(ghoul.Id), session.Tremble,
                figures.Of(ghoul.Id));
        }

        if (session.GameWorld.Gorm is { } gorm)
        {
            session.GormView.Draw(gorm, frameSeconds, session.Tremble, figures.Of(gorm.Id));
            session.GormView.DrawEffects(gorm);
            shockwaveView.Draw(gorm);
            if (!gorm.IsDead)
            {
                StoneZonePass.Draw(gorm, levelShader);
            }
        }

        foreach (var bat in session.GameWorld.Bats.Where(bat => !bat.Emergence.IsHidden))
        {
            session.BatView.Draw(bat, eye, session.HealSigns.FlashOf(bat.Id), figures.Of(bat.Id));
        }

        // The status effects on the enemies (issue #506): the shimmer here, the timers over the picture below.
        // What sits on a trembling enemy trembles with it (issue #1529).
        var statuses = TrembleOverlays.Shift(EnemyStatusReadout.Of(session.GameWorld, session.GhoulView.GaitOf, session.Skeletons.Motions.BonesOf), session.Tremble.OffsetOf);
        StatusView.DrawShimmer(statuses, session.GameWorld.Ticks, eye, levelShader);

        session.ProjectileView.Draw(session.GameWorld.Projectiles, alpha);
        session.ThrownKnifeView.Draw(session.GameWorld.FlyingKnives, session.GameWorld.StuckKnives, alpha, session.Tremble.OffsetOf,
            thrower => session.WeaponView.KnifeInHand(thrower, camera.Position, camera.Target - camera.Position), camera.Position);
        // What a kill by the axe or the blade drops is seen when the blow arrives (issue #1558).
        var equipment = session.HeldBlows.InPicture(session.GameWorld.EquipmentDrops);
        session.PickupView.Draw(session.HeldBlows.InPicture(session.GameWorld.Pickups), alpha, levelShader, pickupModels, session.WardenReactions);
        session.PickupView.DrawLoot(session.HeldBlows.InPicture(session.GameWorld.Loot), alpha, levelShader, pickupModels, session.WardenReactions);
        session.PickupView.DrawEquipment(WellOfSiriusView.WithoutGift(equipment, session.GameWorld.Well, lootModels), alpha, session.GameWorld.Level, session.GameWorld.Ticks, levelShader, lootModels);
        ChestRevealView.Draw(session.PickupView, equipment, session.GameWorld.Chests, alpha, session.GameWorld.Ticks * (double)SimulationClock.SecondsPerTick, levelShader, lootModels, session.Discovery, session.ShardView);
        wellView.DrawPiece(session.GameWorld, session.PickupView, session.Discovery, session.ShardView, levelShader, lootModels,
            alpha, (session.GameWorld.Ticks + alpha) * (double)SimulationClock.SecondsPerTick);
        session.ShardView.Draw(session.GameWorld.Ticks, alpha, levelShader, lootModels);

        session.ImpactMarks.Draw();
        session.WallBreakView.Draw(doorView, levelShader, session.GameWorld.Ticks);
        columnView.DrawDust(levelShader);
        RoarPass.Draw(session.Roar, levelShader, eye);
        session.ProjectileView.DrawTrails(levelShader, alpha);
        FlightTrailView.Draw(levelShader, session.Skeletons.Bolts.Trails, alpha);
        session.ThrownKnifeView.DrawTrails(levelShader, alpha);

        // The smoke of shots stands in the world where it was left (issue #853), tested against the walls' depth, so it is
        // drawn before the weapons, whose pass has a depth of its own. The strikes come first: their holes write depth, the
        // smoke does not, so smoke standing in front of a hole covers it.
        session.StrikeView.Draw(levelShader, camera.Position, camera.Target - camera.Position);
        CounterSparksView.Draw(session.CounterSparks, levelShader, camera.Position, camera.Target - camera.Position);
        session.WeaponView.DrawSmoke(levelShader, camera.Position, camera.Target - camera.Position);

        // Over the whole world, under the hands: the mirror pane of a travel (issue #1808).
        var travelling = DrawTravelPane(camera);

        // Last: the weapons in the hands, in front of everything else - not in the test display, where they would
        // hide the figure (issue #433).
        if (!session.ShotBodiesShown && !session.OnlyTheWorldShown)
        {
            session.WeaponView.Draw(camera.Position, camera.Target - camera.Position);
        }

        levelShader.EndFigures();
        levelShader.SetMuzzleLight(Vector3.Zero, 0f);
        levelShader.SetStrikeLight(Vector3.Zero, 0f);
        levelShader.ClearRoomLights();
        levelShader.ClearSurfaceLayers();
        if (session.ShotBodiesShown)
        {
            ShotBodyView.Draw(session.GameWorld.Targets);
        }

        Raylib.EndMode3D();

        // Not while the pane passes: the enemies of the destination are not to be seen yet, or only in part.
        if (!travelling)
        {
            DrawOverHeads(camera, statuses);
        }

        // The edge effects in the small picture, so they get its big pixels (issue #370); not over the end screen.
        if (session.EndSummary is null)
        {
            screenEffectsView.Draw(session.ScreenEffects, picture.Width, picture.Height);
        }

        picture.EndDrawing();
    }

    // As long as a travel is possible, keeps the picture one starts from, and draws the pane of a travel (TravelPaneView).
    // True while the pane passes. Between BeginFigures and EndFigures, which it leaves and takes up again for the 2D pane.
    private bool DrawTravelPane(Camera3D camera)
    {
        if (travelPaneView is null || !session.GameWorld.Teleporters.Any(teleporter => teleporter.IsUnlocked))
        {
            return false;
        }

        // Under the pane as well: a second travel leaves from the place reached by the first.
        travelPaneView.Keep(picture, session.TravelPane.Start);
        if (session.TravelPane.AgeAt(session.GameWorld.Ticks) is not { } age)
        {
            return false;
        }

        levelShader.EndFigures();
        Raylib.EndMode3D();
        var drawn = travelPaneView.Draw(age, picture);
        Raylib.BeginMode3D(camera);
        levelShader.BeginFigures();
        return drawn;
    }

    // What stands over the heads of the enemies, over the finished 3D picture.
    private void DrawOverHeads(Camera3D camera, IReadOnlyList<EnemyStatusReadout> statuses)
    {
        // The health bars over the enemies' heads (issues #1279, #1315), the timers above them.
        var lifeBars = TrembleOverlays.Shift(
            EnemyLifeBarLayout.Of(
                session.GameWorld, camera.Position, Vector3.Normalize(camera.Target - camera.Position), session.EnemyHealthBars,
                statuses.ToDictionary(readout => readout.EnemyId, readout => readout.TimerLift), session.HeldBlows.StandOf),
            session.Tremble.OffsetOf);
        EnemyLifeBarView.Draw(session.HeldBlows.Bars(lifeBars), camera, picture.Width, picture.Height);
        StatusView.DrawTimers(
            statuses, session.GameWorld.Level, camera, picture.Width, picture.Height,
            lifeBars.ToDictionary(bar => bar.EnemyId, bar => bar.TimerLiftPx));

        // The damage numbers (issue #343), over bars and timers.
        if (session.ShowDamageNumbers)
        {
            DamageNumberView.Draw(
                session.DamageNumbers,
                session.DamageNumbers.Visible(session.GameWorld, camera.Position, Vector3.Normalize(camera.Target - camera.Position)), camera, picture.Width, picture.Height,
                session.EnemyHealthBars);
        }
    }
}
