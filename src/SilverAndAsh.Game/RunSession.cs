using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Course;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Game.Rendering;
using SilverAndAsh.Game.Rendering.Roar;
using static SilverAndAsh.Game.HostSupport;

namespace SilverAndAsh.Game;

/// <summary>
/// The state of the running game that the parts of <c>RunGame</c> share: the world in play, its views, the end screen,
/// the display switches of photo scenes. Here only presentation state lives - the rules stay in Core (issue #1160, step 2).
/// Window resources (shader, models, textures) are not part of it; they stay with whoever loads them.
/// </summary>
internal sealed class RunSession
{
    private readonly FileLog? _log;
    private readonly HudView? _hud;
    private readonly string _runLogPath;

    // The labels the world in hand shows - or null for a run, which has none. Which ones is decided in Core by the
    // world itself (WorldSigns.Of, issue #722), so the photos of the course show them as --course does. Built once
    // per world, not every frame.
    private GameWorld? _signedWorld;
    private IReadOnlyList<ShowroomLabel>? _signs;
    private float _hitStopStrength = 1f;

    /// <summary>
    /// The first world stands in until "Start" on the title screen begins a run; the views are made for it as the
    /// game made them before they lived here, in the same order.
    /// </summary>
    public RunSession(GameWorld firstWorld, FileLog? log, HudView? hud, string runLogPath, PieceDiscovery discovery)
    {
        Discovery = discovery;
        _log = log;
        _hud = hud;
        _runLogPath = runLogPath;
        GameWorld = firstWorld;
        Player = firstWorld.Player;

        // Which sound the events of a tick ask for (issue #267). Its random choice of variants starts from the world's seed.
        SoundCues = new SoundCues(GameWorld.Seed);

        DummyView = new PlaceholderDummyView();

        // Ghouls: the designer's model once it is loaded (after the shader), the placeholder until then - and for
        // good if the model is missing or broken. Gorm and the bats likewise.
        NewGhoulView = () => new PlaceholderGhoulView();
        GhoulView = NewGhoulView();
        NewGormView = () => new PlaceholderGormView();
        GormView = NewGormView();
        NewBatView = () => new PlaceholderBatView();
        BatView = NewBatView();
        ProjectileView = new ProjectileView();
        Skeletons = new CrossbowSkeletonEnemyViews(GameWorld.Balance, _log);
        PickupView = new PickupView();
        ImpactMarks = new ImpactMarks();
        ShardView = new ChestShardView();   // the splinters of a first find (issue #1312)
        StrikeView = new BulletStrikeView();   // the spark strike of a bullet in stone (issue #858)
        WallBreakView = new WallBreakView();
        ColumnLooks = new ColumnLooks();

        // Weapons: the designer's models once they are loaded (after the shader), boxes until then.
        NewWeaponView = () => new WeaponView(Player.Id);
        WeaponView = NewWeaponView();
        HitStop = new HitStop(Player.Id, HitStopSettings.Default) { Strength = HitStopStrength };
        HeldBlows = new HeldBlows(Player.Id);
        HeldImpacts = new HeldImpacts(HitStop);
        WardenReactions = new CryptWardenReactions();
        HealSigns = new CryptWardenHealSigns();
        DamageNumbers = new DamageNumbers();
        HitShake = new HitShake(Player.Id, GameWorld.Balance.HitShake);
        CounterZoom = new CounterZoom(Player.Id);
        Tremble = new EnemyTremble(GameWorld.Balance.Tremble);
        TeleporterOpenings = new TeleporterOpenings();
        TravelPane = new TravelPane(Player.Id);
        NewThrownKnifeView = () => new ThrownKnifeView(null);
        ThrownKnifeView = NewThrownKnifeView();
        DamageFeedback = new DamageFeedback();
        GroundQuake = new GroundQuake();
        CounterSparks = new CounterSparks();
        Roar = new RoarEffect();
        ScreenEffects = new ScreenEffects(Player.Id);
        Notices = new EventNotices(Player.Id);
        ComboCrosshair = new ComboCrosshair(Player.Id);
        EquipmentCard = new EquipmentCard();
        ShareHeldBlows();
    }

    // Gorm's bar is drawn by the HUD, which outlives the run.
    private void ShareHeldBlows()
    {
        if (_hud is not null)
        {
            _hud.HeldBlows = HeldBlows;
        }
    }

    /// <summary>The whole simulation: level, player, enemies.</summary>
    public GameWorld GameWorld { get; private set; }

    /// <summary>The player of the world in play.</summary>
    public Player Player { get; private set; }

    public SoundCues SoundCues { get; private set; }

    // Stop cues for the charge sounds of a replaced world (StartFresh), played with the next frame (issue #776).
    public IReadOnlyList<SoundCue> OldCharges { get; set; } = [];

    public IDummyView DummyView { get; private set; }

    public Func<IGhoulView> NewGhoulView { get; set; }

    public IGhoulView GhoulView { get; set; }

    public Func<IGormView> NewGormView { get; set; }

    public IGormView GormView { get; set; }

    public Func<IBatView> NewBatView { get; set; }

    public IBatView BatView { get; set; }

    public ProjectileView ProjectileView { get; private set; }

    /// <summary>The crossbow skeletons of the level with their bolts (issue #334); picture only.</summary>
    public CrossbowSkeletonEnemyViews Skeletons { get; private set; }

    public PickupView PickupView { get; private set; }

    public ImpactMarks ImpactMarks { get; private set; }

    public ChestShardView ShardView { get; private set; }

    /// <summary>
    /// Which pieces this machine has found (issue #1312). Not part of StartFresh: the list belongs to the player, not to a run, and
    /// stays through every restart. A photo scene sets its own.
    /// </summary>
    public PieceDiscovery Discovery { get; private set; }

    public BulletStrikeView StrikeView { get; private set; }

    public WallBreakView WallBreakView { get; private set; }

    public ColumnLooks ColumnLooks { get; private set; }

    public Func<IWeaponView> NewWeaponView { get; set; }

    public IWeaponView WeaponView { get; set; }

    public HitStop HitStop { get; private set; }

    /// <summary>The blows of the hunter's axe and the silver blade still on their way in the picture (issues #1541, #1583).</summary>
    public HeldBlows HeldBlows { get; private set; }

    /// <summary>The numbers and flashes of impacts that wait for the drawn figure (issue #1035).</summary>
    public HeldImpacts HeldImpacts { get; private set; }

    /// <summary>How far the mirrors of each teleporter have opened in the picture (issue #1808).</summary>
    public TeleporterOpenings TeleporterOpenings { get; private set; }

    /// <summary>The mirror pane over the picture while this player travels (issue #1808).</summary>
    public TravelPane TravelPane { get; private set; }

    /// <summary>The flash and jerk of the crypt wardens hit (issue #1398); picture only.</summary>
    public CryptWardenReactions WardenReactions { get; private set; }

    /// <summary>The healing signs over the enemies a crypt warden's ring healed (issue #1608).</summary>
    public CryptWardenHealSigns HealSigns { get; private set; }

    /// <summary>The shake of this player's camera by hits landed and taken (issue #1021); picture only.</summary>
    public HitShake HitShake { get; private set; }

    /// <summary>The zoom of this player's camera when a counter lands (issue #1087); picture only.</summary>
    public CounterZoom CounterZoom { get; private set; }

    /// <summary>The flash and the sparks where a counter lands (issue #1087).</summary>
    public CounterSparks CounterSparks { get; private set; }

    /// <summary>The shaking of the big enemies when a weapon hit lands (issue #1529); picture only.</summary>
    public EnemyTremble Tremble { get; private set; }

    /// <summary>
    /// The setting "camera shake", 0 to 1 (1 = full, 0 = the camera stands still; issues #1021, #1329): scales every shake of
    /// the camera - hits, Gorm's roar, falling stones, breaking walls - in one place (<see cref="CameraShake"/>). It outlasts a restart.
    /// </summary>
    public float CameraShakeStrength { get; set; } = 1f;

    /// <summary>The setting "hit-stop", 0 to 1 (1 = full, 0 = the picture never holds; issue #1030). It outlasts a restart.</summary>
    public float HitStopStrength
    {
        get => _hitStopStrength;
        set
        {
            _hitStopStrength = value;
            HitStop.Strength = value;
        }
    }

    /// <summary>The trembling of the ground by landing stones and breaking walls (issue #1329); picture only.</summary>
    public GroundQuake GroundQuake { get; private set; }

    /// <summary>
    /// The setting "enemy health bars" (issues #1279, #1315, #1578): True shows the bars over all enemies but the boss.
    /// It outlasts a restart. Only the picture uses it.
    /// </summary>
    public bool EnemyHealthBars { get; set; }

    /// <summary>The setting "damage numbers" (issue #343); it outlasts a restart. Only the picture uses it.</summary>
    public bool ShowDamageNumbers { get; set; }

    /// <summary>The damage numbers over the enemies hit (issue #343).</summary>
    public DamageNumbers DamageNumbers { get; private set; }

    public Func<ThrownKnifeView> NewThrownKnifeView { get; set; }

    public ThrownKnifeView ThrownKnifeView { get; set; }

    public DamageFeedback DamageFeedback { get; private set; }

    /// <summary>The roar of Gorm: rings, falling dust and the shake of the camera (issue #1240).</summary>
    public RoarEffect Roar { get; private set; }

    public ScreenEffects ScreenEffects { get; private set; }

    /// <summary>The messages over the crosshair (issues #1015, #1017).</summary>
    public EventNotices Notices { get; private set; }

    /// <summary>The arc of the combo beside the crosshair (issue #1017).</summary>
    public ComboCrosshair ComboCrosshair { get; private set; }

    public EquipmentCard EquipmentCard { get; private set; }

    /// <summary>Test display of a photo scene (issue #433): what a shot can hit, as wires over the figures.</summary>
    public bool ShotBodiesShown { get; set; }

    /// <summary>A close look of a photo scene (issue #601): no hands, no level name, no showroom labels over the world.</summary>
    public bool OnlyTheWorldShown { get; set; }

    /// <summary>A photo scene seen by somebody who looks on (issue #1581); null: the picture is what the player sees.</summary>
    public (Vector3 Eye, Vector3 At)? Onlooker { get; set; }

    /// <summary>A photo scene that shows the sleeves without the melee weapons (issue #1077); set where the weapon models are loaded.</summary>
    public Action<bool> HideMeleeWeapons { get; set; } = _ => { };

    /// <summary>The level name ("THE CATACOMBS") shows for a few seconds whenever a run starts.</summary>
    public float LevelNameSeconds { get; set; }

    /// <summary>
    /// The showroom (--showroom, issue #283) labels its pieces, the test course (--course, issue #718) has a sign at
    /// each station; L hides and shows them. The camera of the last 3D picture places them on the screen.
    /// </summary>
    public bool ShowroomLabelsShown { get; set; } = true;

    public Camera3D LastCamera { get; set; }

    /// <summary>
    /// The end of a run: its numbers while "YOU DIED" / "VICTORY" is shown (null while the run is on). When the
    /// victory screen comes (a moment after the win, so the rising grates can be seen) the world says.
    /// </summary>
    public RunSummary? EndSummary { get; set; }

    /// <summary>Time of the pictures, moving with the game speed (--speed).</summary>
    public float Seconds { get; set; }

    public IReadOnlyList<ShowroomLabel>? LabelsOf(GameWorld world)
    {
        if (!ReferenceEquals(world, _signedWorld))
        {
            _signs = WorldSigns.Of(world);
            _signedWorld = world;
        }

        return _signs;
    }

    /// <summary>Starts the roar an event of Core asks for (issue #1240); events that ask for none change nothing.</summary>
    public void StartRoar(GameEvent gameEvent)
    {
        if (RoarTriggers.ProfileFor(gameEvent) is { } profile && GameWorld.Gorm is { } gorm)
        {
            BeginRoar(profile, gorm);
        }
    }

    /// <summary>Starts the roar of phase 2 by hand for a Gorm that has only just begun to roar (photo mode, which loses the event).</summary>
    public void StartRoarFromState()
    {
        if (GameWorld.Gorm is { } gorm && RoarTriggers.JustBeganRoaring(gorm))
        {
            BeginRoar(RoarProfile.Phase2, gorm);
        }
    }

    /// <summary>Moves the roar on by one frame; the rings near Gorm end with his roar.</summary>
    public void UpdateRoar(float frameSeconds)
    {
        var gorm = GameWorld.Gorm;
        Roar.Update(frameSeconds, gorm?.Position, gorm is { IsDead: false, State: GormState.Roaring });
    }

    private void BeginRoar(RoarProfile profile, Gorm gorm)
    {
        var ceiling = GameWorld.Level.CellAt(gorm.Position).CeilingHeight;
        Roar.Start(profile.ForRoarSeconds(GameWorld.Balance.Gorm.RoarTime), new RoarSpawn(gorm.Position, gorm.Facing, Player.Position, ceiling, RoarTriggers.SeedFor(GameWorld.Ticks, gorm.Id)));
    }

    // A new world (restart or reloaded values) gets fresh views, so no flash, corpse or impact mark of the
    // old run is left over.
    public void StartFresh(GameWorld world)
    {
        GameWorld = world;
        LevelNameSeconds = GameWorld.LevelName is null ? 0f : LevelNameBanner.Seconds;
        EndSummary = null;
        LogRun(GameWorld, _log);
        Player = GameWorld.Player;

        // A charge sound of the old run must not ring on into the new one (issue #776): stopped with the next frame.
        OldCharges = [.. OldCharges, .. SoundCues.StopCharges()];
        SoundCues = new SoundCues(GameWorld.Seed);
        DummyView = new PlaceholderDummyView();
        GhoulView = NewGhoulView();
        GormView = NewGormView();
        BatView = NewBatView();
        ProjectileView = new ProjectileView();
        Skeletons = new CrossbowSkeletonEnemyViews(GameWorld.Balance, _log);
        ThrownKnifeView = NewThrownKnifeView();
        PickupView = new PickupView();
        ImpactMarks = new ImpactMarks();
        ShardView = new ChestShardView();   // the splinters of a first find (issue #1312)
        StrikeView = new BulletStrikeView();
        WallBreakView = new WallBreakView();
        ColumnLooks = new ColumnLooks();
        WeaponView = NewWeaponView();
        HitStop = new HitStop(Player.Id, HitStopSettings.Default) { Strength = HitStopStrength };
        HeldBlows = new HeldBlows(Player.Id);
        HeldImpacts = new HeldImpacts(HitStop);
        WardenReactions = new CryptWardenReactions();
        HealSigns = new CryptWardenHealSigns();
        DamageNumbers = new DamageNumbers();
        HitShake = new HitShake(Player.Id, GameWorld.Balance.HitShake);
        CounterZoom = new CounterZoom(Player.Id);
        Tremble = new EnemyTremble(GameWorld.Balance.Tremble);
        TeleporterOpenings = new TeleporterOpenings();
        TravelPane = new TravelPane(Player.Id);
        DamageFeedback = new DamageFeedback();
        GroundQuake = new GroundQuake();
        CounterSparks = new CounterSparks();
        Roar = new RoarEffect();
        ScreenEffects = new ScreenEffects(Player.Id);
        Notices = new EventNotices(Player.Id);
        ComboCrosshair = new ComboCrosshair(Player.Id);
        EquipmentCard = new EquipmentCard();
        _hud?.Reset();
        ShareHeldBlows();
    }

    // One line per run that ended or was left, in the local run log and the technical log. A test world (showroom,
    // test course, room preview) and a run with --give are no normal run: Core leaves them out of the run log.
    public void WriteRun(RunSummary run)
    {
        var line = run.ToLogLine(DateTimeOffset.Now);
        _log?.Info($"Run ended: {line}");
        if (!RunLog.AppendRun(_runLogPath, GameWorld, line))
        {
            _log?.Warning($"Could not write the run log '{_runLogPath}'.");
        }
    }

    // A run that is left (title, F5, quitting) is logged too (issue #963). Not part of StartFresh, which the photo
    // and clip scenes use as well.
    public void LeaveRun()
    {
        if (GameWorld.TakeLeaveSummary() is { } left)
        {
            WriteRun(left);
        }
    }

    // A photo or clip scene starts like a run, with what its screen shows besides the world.
    public void StartScene(PhotoSetup setup)
    {
        StartFresh(setup.World);
        Discovery = setup.FirstFind ? PieceDiscovery.InMemory() : PieceDiscovery.AllFound();
        ShotBodiesShown = setup.ShowsShotBodies;
        OnlyTheWorldShown = setup.ShowsOnlyTheWorld || setup.Onlooker is not null;
        Onlooker = setup.Onlooker;
        HideMeleeWeapons(setup.HidesMeleeWeapon);
        ShowroomLabelsShown = !OnlyTheWorldShown;
        if (OnlyTheWorldShown)
        {
            LevelNameSeconds = 0f;
        }
    }
}
