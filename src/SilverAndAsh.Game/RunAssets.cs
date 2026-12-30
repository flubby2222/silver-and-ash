using System.Diagnostics.CodeAnalysis;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game;

/// <summary>
/// The models, textures and views the game loads from <c>assets/</c> once the window and the shader exist (issue #1160,
/// step 5): the designers' models of the enemies, doors, chests and weapons, the stones of the level, the weapon pictures
/// of the HUD. Missing or broken files cost a warning in the log and leave the placeholder - the game goes on. Loading also
/// hands the models to the <see cref="RunSession"/> (the factories of its views) and to the HUD. Presentation only; whoever
/// loaded owns the window resources and closes them: <see cref="Dispose"/> in the reverse order of loading.
/// </summary>
internal sealed class RunAssets : IDisposable
{
    private readonly List<IDisposable> owned = [];

    /// <summary>
    /// Loads everything in the order the game always did and installs the models in <paramref name="session"/> and
    /// <paramref name="hud"/>. If one load throws, what is loaded so far is closed again.
    /// </summary>
    public RunAssets(RunSession session, HudView? hud, LevelShader levelShader, FileLog? log)
    {
        try
        {
            // The turning pictures of the weapons in the HUD and the inventory (issue #838); without them the flat signs.
            var weaponPictures = Own(WeaponPictureView.Load(
                Path.Combine(AppContext.BaseDirectory, "assets", "models"), Path.Combine(AppContext.BaseDirectory, "assets", "shaders"), levelShader, log));
            if (hud is not null)
            {
                hud.WeaponPictures = weaponPictures;
            }

            // The models of the designers (assets/models/, docs/modelle.md). Missing or broken: a warning in the log and
            // the placeholder - the game goes on.
            var ghoulModel = Own(TexturedModel.TryLoad(
                Path.Combine(AppContext.BaseDirectory, "assets", "models", "ghoul.glb"), GhoulPose.Parts, log));
            // The stronger ghoul (issue #851); if its file is missing or broken, it is shown with the ordinary model, bigger.
            var strongGhoulModel = Own(TexturedModel.TryLoad(
                Path.Combine(AppContext.BaseDirectory, "assets", "models", "ghoul_strong.glb"), GhoulPose.Parts, log));
            if (ghoulModel is not null)
            {
                // The three deaths of the ghouls (issue #1480); without their table they roll onto their side as before.
                var ghoulDeaths = GhoulDeathTable.TryLoad(
                    Path.Combine(AppContext.BaseDirectory, "assets", "models", GhoulDeathTable.FileName), log);
                session.NewGhoulView = () => new ModelGhoulView(
                    ghoulModel, levelShader, strongGhoulModel, new GhoulDeaths(ghoulDeaths, session.GameWorld.Seed));
                session.GhoulView = session.NewGhoulView();
            }

            var batModel = Own(TexturedModel.TryLoad(
                Path.Combine(AppContext.BaseDirectory, "assets", "models", "bat.glb"), BatPose.Parts, log));
            if (batModel is not null)
            {
                session.NewBatView = () => new ModelBatView(batModel, levelShader);
                session.BatView = session.NewBatView();
            }

            var gormModel = Own(TexturedModel.TryLoad(
                Path.Combine(AppContext.BaseDirectory, "assets", "models", "gorm.glb"), GormPose.Parts, log,
                [ModelGormView.Phase2Texture]));
            if (gormModel is not null)
            {
                session.NewGormView = () => new ModelGormView(gormModel, levelShader);
                session.GormView = session.NewGormView();
            }

            // The shock wave of Gorm's hammer as breaking stone (issue #299); without its model the plain ring.
            Shockwave = Own(ShockwaveView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // One door model per kind (issue #245); a kind without one keeps the placeholder boxes.
            Doors = Own(DoorView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // One chest model per tier (issue #249); a tier without one keeps the placeholder boxes.
            Chests = Own(ChestView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The spiral staircase of every wall variant (issue #300); without one the placeholder boxes.
            Stairs = Own(StairsView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // Sirius' Relief, ready or spent (issue #438); without its model a stone placeholder.
            Well = Own(WellOfSiriusView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The teleporters, dormant, active or in use (issues #480, #1575); without their models placeholder boxes.
            Teleporters = Own(TeleporterView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));
            TravelPane = Own(TravelPaneView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "shaders"), log));

            // The crossbow skeleton (issues #497, #334): the showroom's figures and the enemies of the level; without its models placeholder boxes.
            CrossbowSkeleton = Own(CrossbowSkeletonViews.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log, levelShader));

            // The crypt warden (issues #530, #335): the showroom's figures and the enemies of the level.
            CryptWarden = Own(CryptWardenViews.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log, levelShader));

            // The hunter as a whole figure (issue #948) - for now only the showroom's exhibit; without its model boxes.
            Hunter = Own(HunterViews.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The wall pillars (issue #536) - for now only in the showroom; without their models the walls stay bare.
            WallPillars = Own(WallPillarView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The ceiling arches (issue #537) - for now only in the showroom; without their models the corridor stays bare.
            CeilingArches = Own(CeilingArchView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The wall niches (issue #538) - for now only in the showroom; without their models the walls stay bare.
            WallNiches = Own(WallNicheView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The wall pieces with real depth (issue #1543); without their models the walls stay plain.
            WallTiles = Own(WallTileView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The models and flames of the rooms with fixed fittings (issue #1585): Gorm's hall. Each one is read when a level needs it.
            RoomFittings = Own(new RoomFittingsView(Path.Combine(AppContext.BaseDirectory, "assets", "models"), levelShader.Shader, log));

            // The portcullises (issues #540, #558): in the doors of the arenas, and in the showroom falling and lifting in a loop.
            Portcullises = Own(PortcullisView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The doors only the showroom shows (issue #1574); without its model a doorway stays bare.
            ExhibitDoors = Own(ExhibitDoorView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The free-standing columns and their stages of breaking (issue #601); a stage without its model keeps the stand-in.
            Columns = Own(ColumnView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // The props of the rooms, whole and broken (issue #1443); without a model a plain box.
            Props = Own(PropView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // Pistol and silver blade with their hands (issue #249); a weapon without its two files keeps the boxes.
            var weaponModels = Own(WeaponModels.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));
            Loot = Own(LootModels.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));

            // Blood vial, cartridges, key and silver as models (issue #1323); a piece without its file keeps its boxes.
            Pickups = Own(PickupModels.Load(Path.Combine(AppContext.BaseDirectory, "assets", "models"), log));
            session.NewWeaponView = () => new WeaponView(session.Player.Id, weaponModels, levelShader);
            session.WeaponView = session.NewWeaponView();
            session.HideMeleeWeapons = weaponModels.HideMeleeWeapons;
            session.NewThrownKnifeView = () => new ThrownKnifeView(weaponModels.Knife);
            session.ThrownKnifeView = session.NewThrownKnifeView();

            // The level geometry is built here and sent to the graphics card - again only when a run brings a new layout.
            // The stones of walls, floors and ceilings (assets/textures/, issue #233). Only level 0, the catacombs, exists yet.
            // Missing or broken: a warning in the log and plain surfaces as before. Each room shows its own variant of the
            // three (issue #244); a missing variant falls back to the first.
            Textures = Own(LevelTextures.Load(
                Path.Combine(AppContext.BaseDirectory, "assets", "textures"), LevelTextureSet.For(LevelLayer.Catacombs), log));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The stones of walls, floors and ceilings.</summary>
    public LevelTextures Textures { get; }

    /// <summary>What the picture shows of <paramref name="door"/> now: model, frame and portcullis (issue #1569).</summary>
    public DrawnSurface DrawnOf(Door door, SurfaceVariants surfaces)
    {
        var drawn = new DrawnSurface();
        Doors.AddDrawn(door, surfaces, Textures, drawn);
        Portcullises.AddDrawn(door, surfaces, Textures, drawn);
        return drawn;
    }

    /// <summary>What the picture shows of the wall piece <paramref name="tile"/> of <paramref name="level"/> (issue #1629).</summary>
    public DrawnSurface DrawnOf(WallTile tile, Level level)
    {
        var drawn = new DrawnSurface();
        WallTiles.AddDrawn(tile, level, drawn);
        return drawn;
    }

    public DoorView Doors { get; }

    public PortcullisView Portcullises { get; }

    public ExhibitDoorView ExhibitDoors { get; }

    public ChestView Chests { get; }

    public StairsView Stairs { get; }

    public WellOfSiriusView Well { get; }

    public TeleporterView Teleporters { get; }

    /// <summary>The mirror pane of a travel (issue #1808); null without its shader.</summary>
    public TravelPaneView? TravelPane { get; }

    public ICrossbowSkeletonView CrossbowSkeleton { get; }

    public ICryptWardenView CryptWarden { get; }

    public IHunterView Hunter { get; }

    public WallPillarView WallPillars { get; }

    public CeilingArchView CeilingArches { get; }

    public WallNicheView WallNiches { get; }

    public WallTileView WallTiles { get; }

    public RoomFittingsView RoomFittings { get; }

    public ColumnView Columns { get; }

    public PropView Props { get; }

    public ShockwaveView Shockwave { get; }

    public LootModels Loot { get; }

    public PickupModels Pickups { get; }

    /// <summary>Closes everything in the reverse order of loading, as the <c>using</c> declarations did before.</summary>
    public void Dispose()
    {
        for (var i = owned.Count - 1; i >= 0; i--)
        {
            owned[i].Dispose();
        }

        owned.Clear();
    }

    // Remembers what was loaded, so Dispose closes it; a model that did not load (null) is nothing to close.
    [return: NotNullIfNotNull(nameof(item))]
    private T? Own<T>(T? item)
        where T : class, IDisposable
    {
        if (item is not null)
        {
            owned.Add(item);
        }

        return item;
    }
}
