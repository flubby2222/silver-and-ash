using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Every photo scene in one place (issue #224). A new scene is one more line in the list of its theme: a name, what it
/// shows and how the <see cref="PhotoStudio"/> builds it; a new theme is one more list in <see cref="All"/> (issue #589).
/// See docs/foto-skript.md.
/// </summary>
public static class PhotoScenes
{
    /// <summary>All scenes, in the order <c>--photo all</c> takes them.</summary>
    public static IReadOnlyList<PhotoScene> All { get; } =
    [
        .. RoomScenes(),
        .. FixtureScenes(),
        .. DoorAndWallScenes(),
        .. DoorMarkScenes.All(),
        .. GhoulScenes(),
        .. WeaponScenes(),
        .. BatScenes(),
        .. GormScenes(),
        .. GormLateFightScenes(),
        .. HudScenes(),
        .. ScreenEffectScenes(),
        .. MenuScenes(),
        .. FigureScenes(),
        .. ShowroomScenes(),
        .. WallPillarScenes(),
        .. CeilingArchScenes(),
        .. WallNicheScenes(),
        .. PortcullisScenes(),
        .. ExhibitDoorScenes(),
        .. ColumnScenes(),
        .. BreakingColumnScenes(),
        .. ShowroomStairsScenes(),
        .. ShowroomBossDoorScenes(),
        .. EquipmentScenes(),
        .. WeaponEffectScenes.All(),
        .. CourseScenes.All(),
        .. WhipScenes.All(),
        .. StakeCrossbowScenes.All(),
        .. ThrowingKnivesScenes.All(),
        .. LootShimmerScenes.All(),
        .. WeaponPictureScenes.All(),
        .. TextureScenes.All(),
        .. WeaponRestScenes.All(),
        .. CrossbowSkeletonScenes.All(),
        .. HeightScenes.All(),
        .. EarthRoomScenes.All(),
        .. RoomLightScenes.All(),
        .. WallTileScenes.All(),
        .. WallMarkScenes.All(),
        .. PropScenes.All(),
        .. CandleScenes.Photos(),
        .. HallPropScenes.All(),
    ];

    /// <summary>
    /// The scenes <c>--photo compare</c> takes in every picture variant (issue #234): corridor, combat room, a ghoul from
    /// near and far and drawing back, a bat from far, Gorm.
    /// </summary>
    public static IReadOnlyList<PhotoScene> LookComparison { get; } =
        new[] { "room-corridor", "room-combat", "ghoul-4m", "ghoul-10m", "ghoul-windup", "bat-10m", "gorm" }
            .Select(name => All.First(scene => scene.Name == name)).ToList();

    /// <summary>The scene called <paramref name="name"/>, or null.</summary>
    public static PhotoScene? Find(string name) => All.FirstOrDefault(scene => scene.Name == name);

    // An Epic chest 2.4 m away built <paramref name="tick"/> ticks into its reveal, then run for <paramref name="ticks"/> more (the
    // game looks at the burst while they run); the list of found pieces starts empty.
    private static PhotoSetup FirstFind(PhotoStudio studio, int tick, int ticks, Equipment? piece = null) =>
        new(studio.ChestRevealing(piece?.Tier ?? ItemTier.Epic, tick, piece)) { FirstFind = true, Ticks = ticks };

    // A chest at the last strike of `piece`: as many strikes as its tier has (issue #1799).
    private static GameWorld LastStrikeOf(PhotoStudio studio, Equipment piece) =>
        studio.ChestRevealing(piece.Tier, ChestReveal.StrikeTick(ChestRevealTiming.StrikeCount(piece.Tier)) + 30, piece);

    // The rooms of level 0: the start room and one room of every kind.
    private static PhotoScene[] RoomScenes() =>
    [
        new("start-room", "Level 0 as a run begins: start room, level name, standard weapons.",
            studio => new PhotoSetup(studio.StartRun())),
        new("room-combat", "A combat room from its far corner, just entered: its enemies wake up.",
            studio => new PhotoSetup(studio.InRoom(RoomKind.Combat))),
        new("room-corridor", "A corridor from one end.",
            studio => new PhotoSetup(studio.InRoom(RoomKind.Corridor))),
        new("room-treasure", "A treasure room from its far corner, its chests in view.",
            studio => new PhotoSetup(studio.InRoom(RoomKind.Treasure))),
        new("room-secret", "A secret room (behind a cracked wall) from its far corner.",
            studio => new PhotoSetup(studio.InRoom(RoomKind.Secret))),
        new("room-antechamber", "The antechamber from its entrance: the boss door to one side, the boss-gate teleporter in the far corner (issue #565).",
            studio => new PhotoSetup(studio.AtAntechamberEntrance())),
        new("room-boss", "The boss room from 12 m, Gorm waiting.",
            studio => new PhotoSetup(studio.BeforeGorm(12f))),
    ];

    // The fixtures of a level: chests, the well and the teleporters with their destination choice.
    private static PhotoScene[] FixtureScenes() =>
    [
        new("chests-4m", "Five chests side by side 4 m away, locked and unlocked by turns, one of them open.",
            studio => new PhotoSetup(studio.ChestRow())),
        new("chests-3m", "A locked chest (left) and an open one (right) 3 m away: the lock of the closed chest, hollow raw wood inside the open one (issue #1338).",
            studio => new PhotoSetup(studio.ChestPair(-1, -1, openRight: true))),
        new("chest-unlatching", "The locked chest (left) 22 ticks after F - hasp up, lock swinging - the unlocked one (right) 17 ticks after F, its lid on the way up.",
            studio => new PhotoSetup(studio.ChestPair(22, 17, openRight: false))),
        new("chest-reveal-common", "A chest 2.4 m away at the last strike of a Common piece (issue #1339): the green rays, the piece coming up out of the glowing plane.",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Common, ChestReveal.StrikeTick(1) + 30))),
        new("chest-reveal-rare", "A chest 2.4 m away at the second strike of a Rare piece: the blue rays, the piece coming up (issue #1339).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Rare, ChestReveal.StrikeTick(2) + 30))),
        new("chest-reveal-epic", "A chest 2.4 m away at the third strike of an Epic piece: the purple rays, the piece coming up (issue #1339).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Epic, ChestReveal.StrikeTick(3) + 30))),
        new("chest-reveal-legendary", "A chest 2.4 m away at the last strike of the whip (Legendary): the rays in the colour of its tier, the whip coming up (issue #1799).",
            studio => new PhotoSetup(LastStrikeOf(studio, Equipment.Of(WeaponKind.Whip)))),
        new("chest-reveal-vampiric", "A chest 2.4 m away at the fifth strike of a Vampiric piece: the red rays, ten of them, the piece coming up (issue #1339).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Vampiric, ChestReveal.StrikeTick(5) + 30))),
        new("chest-reveal-flashing", "A chest 2.4 m away early in the reveal of an Epic piece: the models of the possible pieces flash one after another above the open chest (issue #1339).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Epic, 30))),
        new("chest-first-find-flashing", "A chest 2.4 m away early in the reveal of an Epic piece found for the first time: the models that flash above the open chest are black (issue #1312).",
            studio => FirstFind(studio, 30, 1)),
        new("chest-first-find-black", "A chest 2.4 m away shortly before the burst of an Epic piece found for the first time: the piece is rising black, the cracks light up (issue #1312).",
            studio => FirstFind(studio, ChestRevealTiming.BurstTick(ItemTier.Epic) - 2, 1)),
        new("chest-first-find-splinters", "A chest 2.4 m away 35 ticks after the burst of an Epic piece found for the first time: the nine splinters of the filter in flight, the piece in its colour (issue #1312).",
            studio => FirstFind(studio, ChestRevealTiming.BurstTick(ItemTier.Epic) - 3, 38)),
        new("chest-first-find-done", "A chest 2.4 m away 67 ticks after the burst of an Epic piece found for the first time: the splinters are gone, the piece hovers ready to take (issue #1312).",
            studio => FirstFind(studio, ChestRevealTiming.BurstTick(ItemTier.Epic) - 3, 70)),
        new("chest-first-find-weapon-splinters", "A chest 2.4 m away 35 ticks after the burst of a Rare weapon (the rifle) found for the first time: the splinters of the filter in flight, the weapon in its colour (issue #1312).",
            studio => FirstFind(studio, ChestRevealTiming.BurstTick(ItemTier.Rare) - 3, 38, Equipment.Of(WeaponKind.Rifle))),
        new("chest-first-find-axe-splinters", "A chest 2.4 m away 15 ticks after the burst of an Epic weapon (the hunting axe) found for the first time: the shell is cut from its lying model (issues #1312, #999).",
            studio => FirstFind(studio, ChestRevealTiming.BurstTick(ItemTier.Epic) - 3, 18, Equipment.Of(WeaponKind.HuntersAxe))),
        new("well-ready", "Sirius' Relief 4 m away, ready: water in its basin and bowl, jets from the spouts.",
            studio => new PhotoSetup(studio.Well(spent: false))),
        new("well-spent", "Sirius' Relief 4 m away, spent: dry.",
            studio => new PhotoSetup(studio.Well(spent: true))),
        new("well-hint", "Sirius' Relief 2 m away, within reach, with silver for a throw: the hint [F] Use Sirius' Relief with its price (issues #716, #438).",
            studio => new PhotoSetup(studio.Well(spent: false, cells: 1, silver: 100))),
        new("well-poor", "Sirius' Relief 2 m away without the silver for a throw: the hint says Not enough silver (issue #438).",
            studio => new PhotoSetup(studio.Well(spent: false, cells: 1))),
        new("well-gift", "A throw that hit, played out: the piece rests at the rim of the dry well, offered with F (issue #438).",
            studio => new PhotoSetup(studio.WellGift())),
        new("well-spent-2m", "Sirius' Relief 2 m away, spent: dry (issue #1423).",
            studio => new PhotoSetup(studio.Well(spent: true, cells: 1))),
        new("well-ready-10m", "Sirius' Relief 10 m away, ready (issue #1423).",
            studio => new PhotoSetup(studio.Well(spent: false, cells: 5))),
        new("well-spent-10m", "Sirius' Relief 10 m away, spent (issue #1423).",
            studio => new PhotoSetup(studio.Well(spent: true, cells: 5))),
        new("teleporter-locked-3m", "A teleporter not found yet, 3 m away: blind silver, ash in the bowls (issues #480, #1575).",
            studio => new PhotoSetup(studio.TeleporterHall(3f, unlocked: false))),
        new("teleporter-unlocked-3m", "A found teleporter 3 m away: cold flames in the bowls, the mirrors shine (issues #480, #1575).",
            studio => new PhotoSetup(studio.TeleporterHall(3f, unlocked: true))),
        new("teleporter-locked-10m", "A teleporter not found yet, 10 m away (issue #480).",
            studio => new PhotoSetup(studio.TeleporterHall(10f, unlocked: false))),
        new("teleporter-unlocked-10m", "A found teleporter 10 m away: the flames still show through the dark (issues #480, #1575).",
            studio => new PhotoSetup(studio.TeleporterHall(10f, unlocked: true))),
        new("teleporter-in-use", "Standing on a found teleporter, looking at the tall mirror: the flames stand high, a way opens in the glass (issue #1575).",
            studio => new PhotoSetup(studio.OnTeleporter())),
        new("teleporter-hint", "On the start-hall teleporter of level 0 with every teleporter found: the hint [T] Travel (issue #480).",
            studio => new PhotoSetup(studio.AtStartTeleporter(sealBossGate: false))),
        new("menu-travel", "The destination choice on the start-hall teleporter: map, marks, Boss Gate chosen (issue #480).",
            studio => new PhotoSetup(studio.AtStartTeleporter(sealBossGate: false)) { Menu = PhotoMenu.Travel }),
        new("menu-travel-sealed", "The destination choice with the boss-gate room sealed: its mark grey, no Travel (issue #480).",
            studio => new PhotoSetup(studio.AtStartTeleporter(sealBossGate: true)) { Menu = PhotoMenu.Travel }),
        new("menu-travel-seed14", "The destination choice on the level of seed 14, where \"Midway Hall\" lay over the legend (issue #1606).",
            studio => new PhotoSetup(studio.AtStartTeleporterOfSeed(14)) { Menu = PhotoMenu.Travel }),
        new("menu-travel-seed23", "The destination choice on the level of seed 23, where one name lay over \"Boss Gate\" (issue #1606).",
            studio => new PhotoSetup(studio.AtStartTeleporterOfSeed(23)) { Menu = PhotoMenu.Travel }),
    ];

    // The player in the middle of a combat room: the first tick seals it (issue #980).
    private static GameWorld InCombatRoom(GameWorld world)
    {
        var (x, z) = PlacementMath.MiddleCell([.. world.Rooms.First(room => room.Kind == RoomKind.Combat).Cells]);
        world.Player.PlaceAt(world.Level.CellCenter(x, z));
        return world;
    }

    // Every room on the map and every teleporter found (issue #980).
    private static GameWorld TeleportersFound(GameWorld world)
    {
        foreach (var room in world.Rooms)
        {
            room.Discover();
        }

        foreach (var teleporter in world.Teleporters)
        {
            teleporter.Unlock();
        }

        return world;
    }

    // The doors in a bare hall and in the level, the cracked walls and the boss portal.
    private static PhotoScene[] DoorAndWallScenes() =>
    [
        .. DoorScenes(DoorKind.Normal, "wooden double door"),
        .. DoorScenes(DoorKind.Locked, "locked door"),
        .. DoorScenes(DoorKind.Iron, "padlockless iron door"),
        .. DoorScenes(DoorKind.Boss, "boss door"),
        .. IronDoorFromBehindScenes(),
        new("door-cracked", "A cracked wall 6 m away in a bare hall: only its fine cracks give it away (issue #245).",
            studio => new PhotoSetup(studio.DoorHall(DoorKind.Cracked))),
        .. CrackedWallScenes(),
        new("door-sideways-half", "A wooden double door in a wall running north/south, 6 m away, half open (issue #245).",
            studio => new PhotoSetup(studio.DoorHall(DoorKind.Normal, sideways: true, open: true)) { Ticks = 600, StopWhen = Swung(0.5f) }),
        new("door-level-seed1", "The first wooden door of level 0 with seed 1, from 4 to 6 m, closed (issue #245).",
            studio => new PhotoSetup(studio.BeforeDoor(1, DoorKind.Normal))),
        new("door-level-seed2-boss", "The boss door of level 0 with seed 2, from 4 to 6 m, closed (issue #245).",
            studio => new PhotoSetup(studio.BeforeDoor(2, DoorKind.Boss))),
        .. BossPortalScenes(),
        .. BelowTheArchScenes(),
        new("door-level-barred", "An open door of the first combat room of level 0 from inside, 4 to 6 m away, the room sealed and the grate down (issue #558).",
            studio => BarredDoor(studio, open: true)),
        new("door-level-barred-shut", "A closed door of the first combat room of level 0 from inside, 4 to 6 m away, the room sealed and the grate down (issue #572).",
            studio => BarredDoor(studio, open: false)),
    ];

    // A ghoul in a bare hall, near, far and drawing back.
    private static PhotoScene[] GhoulScenes() =>
    [
        new("ghoul-4m", "A ghoul 4 m away in a bare hall.",
            studio => new PhotoSetup(studio.Arena('G', 4))),
        new("ghoul-10m", "A ghoul 10 m away in a bare hall.",
            studio => new PhotoSetup(studio.Arena('G', 10))),
        new("ghoul-windup", "A ghoul drawing back for a blow, halfway through.",
            studio => new PhotoSetup(studio.Arena('G', 4))
            {
                Ticks = 600,
                StopWhen = world => world.Ghouls[0] is { State: GhoulState.WindingUp, WindUpProgress: >= 0.5f },
            }),
        new("ghoul-crawl", "A ghoul crawling at the player on hands and toes, about 6 m away, hips raised, elbows bent backward (issue #1293).",
            studio => new PhotoSetup(studio.Arena('G', 12))
            {
                Ticks = 900,
                StopWhen = world => world.Ghouls[0] is { State: GhoulState.Chasing }
                    && Vector3.Distance(world.Ghouls[0].Position, world.Players[0].Position) < 6.5f,
            }),
        new("ghoul-strong-4m", "The stronger ghoul (right) next to an ordinary one (left) 4 m away: bigger, broader shoulders, a hump with a crest of bone (issue #851).",
            studio => new PhotoSetup(studio.ArenaStrongAndOrdinaryGhoul(4))),
        new("ghoul-strong-10m", "The stronger ghoul (right) next to an ordinary one (left) 10 m away: can the two still be told apart? (issue #851)",
            studio => new PhotoSetup(studio.ArenaStrongAndOrdinaryGhoul(10))),
        new("ghouls-lifebars-4m", "Three ghouls side by side 4 m away, one of them an elite: the health bars over their heads, the elite's with a gold frame and a blue gem (issue #1315).",
            studio => new PhotoSetup(studio.ArenaTripleOneElite(4)) { ShowsEnemyBars = true }),
        new("ghouls-lifebars-10m", "The same three ghouls 10 m away: the bars narrower, the elite's gem smaller (issue #1315).",
            studio => new PhotoSetup(studio.ArenaTripleOneElite(10)) { ShowsEnemyBars = true }),
        new("ghoul-strong-windup", "The stronger ghoul drawing back for a blow, halfway through, 4 m away (issue #851).",
            studio => new PhotoSetup(studio.ArenaStrongGhoul(4))
            {
                Ticks = 600,
                StopWhen = world => world.Ghouls[0] is { State: GhoulState.WindingUp, WindUpProgress: >= 0.5f },
            }),
        new("ghoul-strong-strike", "The stronger ghoul in the tick its blow lands, 4 m away (issue #851).",
            studio => new PhotoSetup(studio.ArenaStrongGhoul(4))
            {
                Ticks = 900,
                StopWhen = world => world.Events.Any(gameEvent => gameEvent is GhoulStruck),
            }),
        new("ghoul-marked-4m", "A marked ghoul 4 m away, just marked: the ring of bone-white stripes round it, its time left above its head (issues #506, #890).",
            studio => new PhotoSetup(Marked(studio.Arena('G', 4)))),
        new("ghoul-marked-late", "A marked ghoul coming closer, 0.4 s of its mark left (issue #506).",
            studio => new PhotoSetup(Marked(studio.Arena('G', 4, balance: Harmless(studio.Balance))))
            {
                Ticks = 600,
                StopWhen = world => world.Ghouls[0].Status.Get(StatusKind.Marked) is not { TicksLeft: > 24 },
            }),
        new("ghoul-burning-4m", "A ghoul 4 m away, just set alight by a Cleansing Flame: sixteen small brass flames on its head, shoulders, arms and hands, its body tinted brass, its time left above its head (issues #507, #889).",
            studio => new PhotoSetup(Burning(studio.Arena('G', 4)))),
        new("ghoul-burning-8m", "A burning ghoul 8 m away: do the flames still tell at this distance? (issue #889)",
            studio => new PhotoSetup(Burning(studio.Arena('G', 8)))),
        new("ghoul-burning-10m", "A burning ghoul 10 m away: from here on the brass tint carries most of the fire (issue #889).",
            studio => new PhotoSetup(Burning(studio.Arena('G', 10)))),
        new("ghoul-burn-ended", "The same ghoul the tick its fire has run out: no flames and no tint left (issue #889).",
            studio => new PhotoSetup(Burning(studio.Arena('G', 10)))
            {
                Ticks = 600,
                StopWhen = world => !world.Ghouls[0].Status.Has(StatusKind.CleansingFlame),
            }),
        new("ghouls-chilled-stunned-burning-8m", "Three ghouls side by side 8 m away, the one on the right just chilled, the middle one just stunned, the one on the left just set alight: frost, sparks and flames told apart at a distance (issue #889).",
            studio => new PhotoSetup(Burning(Stunned(Chilled(studio.ArenaTriple('G', 8)), 1), 2))),
        new("ghoul-chilled-4m", "A ghoul 4 m away, just chilled by a Grave Chill: the frost - its body tinted cold, rime flecks on it, a disc of rime on the floor - and its time left above its head (issues #508, #775).",
            studio => new PhotoSetup(Chilled(studio.Arena('G', 4)))),
        new("ghoul-chilled-10m", "A chilled ghoul 10 m away: can the frost still be told at a distance? (issue #775)",
            studio => new PhotoSetup(Chilled(studio.Arena('G', 10)))),
        new("ghoul-chilled-late", "A chilled ghoul coming closer, 0.1 s of its chill left: the frost looks the same to its last tick (issue #775).",
            studio => new PhotoSetup(Chilled(studio.Arena('G', 10)))
            {
                Ticks = 600,
                StopWhen = world => world.Ghouls[0].Status.Get(StatusKind.GraveChill) is not { TicksLeft: > 6 },
            }),
        new("ghoul-chilled-windup", "A ghoul rearing up for a blow, halfway through, just chilled: the rime flecks stay on its raised torso and head, none beside it (issue #785).",
            studio => new PhotoSetup(studio.Arena('G', 4))
            {
                Ticks = 600,
                // The chill goes on the moment of ghoul-windup, as a weapon would put it on; the picture is taken at once.
                StopWhen = world => world.Ghouls[0] is { State: GhoulState.WindingUp, WindUpProgress: >= 0.5f } && Chilled(world) is not null,
            }),
        new("ghoul-chilled-step", "A chilled ghoul 4 m away on the edge of a step of 0.25 m, its middle out over the lower floor: the disc of rime lies on both floors, cut at the edge - it neither floats nor sinks in (issue #785).",
            studio => new PhotoSetup(Chilled(studio.ArenaAtStep('G', 4, 0.25f)))),
        new("ghoul-chill-ended", "The same ghoul the tick its chill has run out: no frost left (issue #775).",
            studio => new PhotoSetup(Chilled(studio.Arena('G', 10)))
            {
                Ticks = 600,
                StopWhen = world => !world.Ghouls[0].Status.Has(StatusKind.GraveChill),
            }),
        new("ghoul-stunned-4m", "A ghoul 4 m away, just stunned: three silver-grey sparks circling above its head, its time left above them (issues #509, #778).",
            studio => new PhotoSetup(Stunned(studio.Arena('G', 4), 0))),
        new("ghoul-stunned-10m", "A stunned ghoul 10 m away: can the sparks still be told at a distance? (issue #778)",
            studio => new PhotoSetup(Stunned(studio.Arena('G', 10), 0))),
        new("ghouls-chilled-stunned", "Two ghouls side by side 6 m away, one just chilled (4.0s), the other just stunned (1.5s): can the two effects be told apart? (issue #509)",
            studio => new PhotoSetup(Stunned(Chilled(studio.ArenaPair('G', 6)), 1))),
        new("ghouls-chilled-stunned-4m", "Two ghouls side by side 4 m away, the left one just stunned, the right one just chilled: sparks above the head next to frost on the body (issue #778).",
            studio => new PhotoSetup(Stunned(Chilled(studio.ArenaPair('G', 4)), 1))),
        new("ghouls-chilled-stunned-10m", "The same two ghouls 10 m away: frost and sparks still told apart by shape? (issue #778)",
            studio => new PhotoSetup(Stunned(Chilled(studio.ArenaPair('G', 10)), 1))),
        new("ghouls-burning-stunned-4m", "Two ghouls side by side 4 m away, the left one just stunned, the right one just set alight: the sparks next to the burning shimmer (issue #778).",
            studio => new PhotoSetup(Stunned(Burning(studio.ArenaPair('G', 4)), 1))),
        new("ghouls-marked-stunned-4m", "Two ghouls side by side 4 m away, the left one just stunned, the right one just marked: the sparks next to the ring of the mark (issues #778, #890).",
            studio => new PhotoSetup(Stunned(Marked(studio.ArenaPair('G', 4)), 1))),
        new("ghoul-chilled-and-stunned-4m", "A ghoul 4 m away, chilled and stunned at once: frost on the body and sparks above the head, both timers (issue #778).",
            studio => new PhotoSetup(Stunned(Chilled(studio.Arena('G', 4)), 0))),
        new("ghouls-chilled-burning", "Two ghouls side by side 6 m away, one just chilled, the other just set alight: frost next to the burning shimmer (issue #775).",
            studio => new PhotoSetup(Burning(Chilled(studio.ArenaPair('G', 6)), 1))),
        new("ghouls-chilled-marked", "Two ghouls side by side 6 m away, one just chilled, the other just marked: frost next to the ring of the mark (issues #775, #890).",
            studio => new PhotoSetup(Marked(Chilled(studio.ArenaPair('G', 6)), 1))),
        new("ghoul-marked-8m", "A marked ghoul 8 m away: the ring of bone-white stripes with its dark contour (issue #890).",
            studio => new PhotoSetup(Marked(studio.Arena('G', 8)))),
        new("ghoul-leech-4m", "A ghoul 4 m away with a Leech on it: a violet tint, a dotted ring, streaks down the body, a broken thread with beads and drops (issue #890).",
            studio => new PhotoSetup(Leeched(studio.Arena('G', 4)))),
        new("ghoul-leech-8m", "A ghoul with a Leech 8 m away (issue #890).",
            studio => new PhotoSetup(Leeched(studio.Arena('G', 8)))),
        new("ghoul-mark-ended", "The same marked ghoul the tick its mark has run out: no ring left (issue #890).",
            studio => new PhotoSetup(Marked(studio.Arena('G', 8, balance: Harmless(studio.Balance))))
            {
                Ticks = 900,
                StopWhen = world => !world.Ghouls[0].Status.Has(StatusKind.Marked),
            }),
        new("bat-marked-4m", "A marked bat 4 m away in the air: the ring round the wings and body (issue #890).",
            studio => new PhotoSetup(MarkedOf(studio.Arena('B', 4), world => world.Bats[0]))),
        new("bat-leech-4m", "A bat with a Leech on it 4 m away (issue #890).",
            studio => new PhotoSetup(LeechedOf(studio.Arena('B', 4), world => world.Bats[0]))),
        new("gorm-marked", "A marked Gorm 8 m away in a hall as high as his boss room: the ring round the whole figure (issue #890).",
            studio => new PhotoSetup(MarkedOf(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight), world => world.Gorm!))),
        new("gorm-leech", "Gorm with a Leech on him 8 m away in a hall as high as his boss room (issue #890).",
            studio => new PhotoSetup(LeechedOf(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight), world => world.Gorm!))),
        new("ghouls-five-effects-8m", "Five ghouls side by side 8 m away, from the player's right to left: chilled, stunned, set alight, marked, with a Leech - frost, sparks, flames, ring and violet told apart at a distance, and no red among them (issue #890).",
            studio => new PhotoSetup(Leeched(Marked(Burning(Stunned(Chilled(studio.ArenaFive('G', 8)), 1), 2), 3), 4))),
        new("ghouls-five-effects-4m", "The same five ghouls 4 m away (issue #890).",
            studio => new PhotoSetup(Leeched(Marked(Burning(Stunned(Chilled(studio.ArenaFive('G', 4)), 1), 2), 3), 4))),
    ];

    // Ghoul number index of the world with a Leech on it (issue #890). The world refuses a Leech on an enemy - it heals the
    // shooter - so the picture puts it on by hand, for as long as the clip of it runs.
    private static GameWorld Leeched(GameWorld world, int index = 0) => LeechedOf(world, w => w.Ghouls[index]);

    // The enemy `pick` finds in the world, with a Leech on it (issue #890).
    private static GameWorld LeechedOf(GameWorld world, Func<GameWorld, IEnemy> pick)
    {
        pick(world).Status.Apply(StatusKind.Leech, LeechPhotoTicks, world.Player.Id);
        return world;
    }

    // The enemy `pick` finds in the world, marked by a player (issue #890).
    private static GameWorld MarkedOf(GameWorld world, Func<GameWorld, IEnemy> pick)
    {
        world.ApplyStatus(pick(world), StatusKind.Marked, world.Player);
        return world;
    }

    // For scenes that wait for a long effect to run out: ghouls that do no harm, so the player still stands at the end.
    private static Balance Harmless(Balance balance) => balance with { Ghoul = balance.Ghoul with { AttackDamage = 0 } };

    /// <summary>How long the pictures keep a Leech on an enemy: 1.5 s, one round and a half of the loop of its beads and drops (issue #890).</summary>
    public const int LeechPhotoTicks = 90;

    // Ghoul number index of the world stunned by a player, as a weapon would (issue #509).
    private static GameWorld Stunned(GameWorld world, int index)
    {
        world.ApplyStatus(world.Ghouls[index], StatusKind.Stun, world.Player);
        return world;
    }

    // Ghoul number index (the first unless said otherwise) of the world marked by a player, as a skill would (issue #506).
    private static GameWorld Marked(GameWorld world, int index = 0)
    {
        world.ApplyStatus(world.Ghouls[index], StatusKind.Marked, world.Player);
        return world;
    }

    // Ghoul number index (the first unless said otherwise) of the world set alight by a player's Cleansing Flame, as a
    // weapon would (issue #507).
    private static GameWorld Burning(GameWorld world, int index = 0)
    {
        world.ApplyStatus(world.Ghouls[index], StatusKind.CleansingFlame, world.Player);
        return world;
    }

    // The first bat of the world set alight by a player's Cleansing Flame (issue #889).
    private static GameWorld BurningBat(GameWorld world)
    {
        world.ApplyStatus(world.Bats[0], StatusKind.CleansingFlame, world.Player);
        return world;
    }

    // Gorm set alight by a player's Cleansing Flame (issue #889).
    private static GameWorld BurningGorm(GameWorld world)
    {
        world.ApplyStatus(world.Gorm ?? throw new InvalidOperationException("The world has no Gorm."), StatusKind.CleansingFlame, world.Player);
        return world;
    }

    // The first ghoul of the world chilled by a player's Grave Chill, as a weapon would (issue #508).
    private static GameWorld Chilled(GameWorld world)
    {
        world.ApplyStatus(world.Ghouls[0], StatusKind.GraveChill, world.Player);
        return world;
    }

    // The first bat of the world chilled by a player's Grave Chill (issue #775).
    private static GameWorld ChilledBat(GameWorld world)
    {
        world.ApplyStatus(world.Bats[0], StatusKind.GraveChill, world.Player);
        return world;
    }

    // Gorm chilled by a player's Grave Chill (issue #775).
    private static GameWorld ChilledGorm(GameWorld world)
    {
        world.ApplyStatus(world.Gorm ?? throw new InvalidOperationException("The world has no Gorm."), StatusKind.GraveChill, world.Player);
        return world;
    }

    // The first bat of the world stunned by a player, as a weapon would (issue #778).
    private static GameWorld StunnedBat(GameWorld world)
    {
        world.ApplyStatus(world.Bats[0], StatusKind.Stun, world.Player);
        return world;
    }

    // Gorm stunned by a player, as a weapon would (issue #778): he is slowed for the time of the stun (issue #1594).
    private static GameWorld StunnedGorm(GameWorld world)
    {
        world.ApplyStatus(world.Gorm ?? throw new InvalidOperationException("The world has no Gorm."), StatusKind.Stun, world.Player);
        return world;
    }

    // The weapons in hand: the pistol's shot, the blade and the club at rest, charged and swinging.
    private static PhotoScene[] WeaponScenes() =>
    [
        new("pistol-recoil", "The pistol right after a shot: kicked up, hammer down, muzzle flash (issue #249).",
            studio => new PhotoSetup(studio.Arena('G', 10))
            {
                Ticks = 2,
                Input = tick => PlayerInput.None with { Shoot = tick == 0 },
            }),
        new("pistol-recoil-consecrated", "The pistol right after a consecrated shot: the muzzle flash in its pale cold colours (issue #853).",
            studio =>
            {
                var world = studio.Arena('G', 10);
                world.Player.Consecrate(60f);
                return new PhotoSetup(world)
                {
                    Ticks = 2,
                    Input = tick => PlayerInput.None with { Shoot = tick == 0 },
                };
            }),
        new("bullet-impact-wall", "A pistol shot into the wall 3 m away, 2 ticks later: the spark of the impact still shows (issue #609).",
            studio => new PhotoSetup(TurnedToBackWall(studio.Arena('D', 2)))
            {
                Ticks = 2,
                Input = tick => PlayerInput.None with { Shoot = tick == 0 },
            }),
        new("blade-charged", "The silver blade fully charged, drawn back and trembling (issue #249).",
            studio => new PhotoSetup(studio.Arena('G', 10))
            {
                Ticks = 600,
                Input = _ => PlayerInput.None with { Melee = true },
                StopWhen = world => world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f },
            }),
        new("blade-swing-half", "A quick blade thrust two frames after it began: the hand still draws back before the blade goes forward (issues #265, #1583).",
            studio => new PhotoSetup(studio.Arena('G', 10))
            {
                // Pressed on tick 0, released on tick 1 - the thrust starts; two frames later it is still drawing back.
                Ticks = 3,
                Input = tick => PlayerInput.None with { Melee = tick == 0 },
            }),
        new("blade-swing-full", "A quick blade thrust in the frame its point arrives, the arm stretched forward (issues #265, #1583).",
            studio => new PhotoSetup(studio.Arena('G', 10))
            {
                // The thrust starts in the second tick, then the ticks until its point arrives.
                Ticks = 2 + BladeTicksToImpact(studio.Balance),
                Input = tick => PlayerInput.None with { Melee = tick == 0 },
            }),
        new("club-rest", "The club in hand at rest, held like the blade (issue #403).",
            studio => new PhotoSetup(ClubInHand(studio.Arena('G', 10)))),
        new("club-swing-half", "A quick club swing halfway out, the same movement as the blade's (issue #403).",
            studio => new PhotoSetup(ClubInHand(studio.Arena('G', 10)))
            {
                Ticks = 3,
                Input = tick => PlayerInput.None with { Melee = tick == 0 },
            }),
        new("club-charged", "The club fully wound up: the bend at the grip eases to 20 degrees, the head turns in (issue #417).",
            studio => new PhotoSetup(ClubInHand(studio.Arena('G', 10)))
            {
                Ticks = 600,
                Input = _ => PlayerInput.None with { Melee = true },
                StopWhen = world => world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f },
            }),
        new("club-swing-full", "A quick club swing at its height, where it hits: the club straight in the sleeve (issue #417).",
            studio => new PhotoSetup(ClubInHand(studio.Arena('G', 10)))
            {
                Ticks = 8,
                Input = tick => PlayerInput.None with { Melee = tick == 0 },
            }),
        new("club-charged-release", "A fully charged club swing let go, at its height: the club straight in the sleeve although the wind-up is still easing off (issue #417).",
            studio => ChargedClubSwing(studio)),
        new("showroom-club", "The club in hand before the club (Common) lying in the showroom (issue #403).",
            studio => new PhotoSetup(ClubInHand(BeforeEquipment(studio, piece => piece is WeaponPiece { Weapon: WeaponKind.Club })))),
        new("axe-rest", "The hunter's axe in hand at rest: no end of the haft below the sleeve (issue #776).",
            studio => new PhotoSetup(AxeInHand(studio.Arena('G', 10)))),
        new("axe-swing-04", "A quick axe swing at 0.4 of its way, where it hits (issue #776).",
            studio => new PhotoSetup(AxeInHand(studio.Arena('G', 10)))
            {
                // The axe swings in 0.7 of its cooldown (34 frames): 14 frames after the release it is at 0.4.
                Ticks = 15,
                Input = tick => PlayerInput.None with { Melee = tick == 0 },
            }),
        new("axe-swing-end", "A quick axe swing at its end, just before it swings back (issue #776).",
            studio => new PhotoSetup(AxeInHand(studio.Arena('G', 10)))
            {
                Ticks = 35,
                Input = tick => PlayerInput.None with { Melee = tick == 0 },
            }),
        new("axe-charged-release", "A fully charged axe swing let go, at 0.4 of its way (issue #776).",
            studio => ChargedSwing(AxeInHand(studio.Arena('G', 10)), 14)),
        new("showroom-axe", "The hunter's axe in hand before the Hunting Axe (Epic) lying in the showroom (issue #776).",
            studio => new PhotoSetup(AxeInHand(BeforeEquipment(studio, piece => piece is WeaponPiece { Weapon: WeaponKind.HuntersAxe })))),
    ];

    // A bat in a bare hall, near, far, screeching and diving.
    private static PhotoScene[] BatScenes() =>
    [
        new("bat-4m", "A bat 4 m away in a bare hall.",
            studio => new PhotoSetup(studio.Arena('B', 4))),
        new("bat-10m", "A bat 10 m away in a bare hall.",
            studio => new PhotoSetup(studio.Arena('B', 10))),
        new("bat-chilled-4m", "A bat 4 m away, just chilled by a Grave Chill: its body tinted cold, rime flecks on it, the disc of rime on the floor below it (issue #775).",
            studio => new PhotoSetup(ChilledBat(studio.Arena('B', 4)))),
        new("bat-burning-4m", "A bat 4 m away in the air, just set alight by a Cleansing Flame: brass flames along its wings and body, its body tinted brass (issue #889).",
            studio => new PhotoSetup(BurningBat(studio.Arena('B', 4)))),
        new("bat-burning-8m", "A burning bat 8 m away (issue #889).",
            studio => new PhotoSetup(BurningBat(studio.Arena('B', 8)))),
        new("bat-stunned-4m", "A bat 4 m away in the air, just stunned: three sparks circling above it, its time left above them (issue #778).",
            studio => new PhotoSetup(StunnedBat(studio.Arena('B', 4)))),
        new("bat-screech", "A bat screeching, the warning before its dive, halfway through (issue #249).",
            studio => new PhotoSetup(studio.Arena('B', 4))
            {
                Ticks = 1200,
                // No spit in the air: it would hide the bat.
                StopWhen = world => world.Bats[0] is { State: BatState.Screeching, ScreechProgress: >= 0.5f } && world.Projectiles.Count == 0,
            }),
        new("bat-dive", "A bat diving at the player, within 4 m of its feet (issue #249).",
            studio => new PhotoSetup(studio.Arena('B', 4))
            {
                Ticks = 1200,
                // Within 4 m of the player's feet: well into the dive, coming closer.
                StopWhen = world => world.Bats[0].State == BatState.Diving
                    && Vector3.Distance(world.Bats[0].Position, world.Player.Position) < 4f,
            }),
    ];

    // Gorm in his boss room, and the warnings and the swing of his attacks in a hall as high.
    private static PhotoScene[] GormScenes() =>
    [
        new("gorm", "Gorm, the Chained, 6 m away in his boss room.",
            studio => new PhotoSetup(studio.BeforeGorm(6f))),
        new("gorm-chilled", "Gorm 8 m away, just chilled by a Grave Chill: his body tinted cold, rime flecks on him, the disc of rime at his feet; in a hall as high as his boss room (issue #775).",
            studio => new PhotoSetup(ChilledGorm(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight)))),
        new("gorm-chilled-step", "Chilled Gorm 8 m away on the edge of a step of 0.25 m, his middle out over the lower floor: his disc of rime lies on both floors, cut at the edge; in a hall as high as his boss room (issue #785).",
            studio => new PhotoSetup(ChilledGorm(studio.ArenaAtStep('T', 8, 0.5f, RoomTemplate.RoomCeilingHeight)))),
        new("gorm-burning", "Gorm 8 m away, just set alight by a Cleansing Flame: brass flames on his head, shoulders, arms and legs, his body tinted brass; in a hall as high as his boss room (issue #889).",
            studio => new PhotoSetup(BurningGorm(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight)))),
        new("gorm-stunned", "Gorm 8 m away, just stunned - he walks on, slowed: three sparks circling above his head; in a hall as high as his boss room (issue #778).",
            studio => new PhotoSetup(StunnedGorm(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight)))),
        new("gorm-stunned-windup", "Gorm stunned while he whirls his chain above his head, the warning before the swing, which goes on: the sparks above his head next to the chain; in a hall as high as his boss room (issue #778).",
            studio => new PhotoSetup(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight))
            {
                Ticks = 3000,
                // At the moment of gorm-swing-windup the stun goes on, as a weapon would put it on; the picture is taken at once.
                StopWhen = world => world.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Swing, StateProgress: >= 0.82f }
                    && StunnedGorm(world).Gorm!.Status.Has(StatusKind.Stun),
            }),
        new("gorm-swing-windup", "Gorm whirling his chain above his head, the warning before the swing, the chain out to his right; in a hall as high as his boss room (issues #249, #254).",
            studio => new PhotoSetup(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight))
            {
                Ticks = 3000,
                StopWhen = world => world.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Swing, StateProgress: >= 0.82f },
            }),
        new("gorm-swing", "Gorm sweeping his chain from his left to his right, a third of the way; in a hall as high as his boss room (issues #249, #254).",
            studio => new PhotoSetup(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight))
            {
                Ticks = 3000,
                StopWhen = world => world.Gorm is { State: GormState.Swinging, StateProgress: >= 0.3f },
            }),
        new("gorm-throw-windup", "Gorm about to throw his hook, which glows red: the warning, halfway through; in a hall as high as his boss room (issues #249, #254).",
            studio => new PhotoSetup(studio.Arena('T', 10, RoomTemplate.RoomCeilingHeight))
            {
                Ticks = 3000,
                StopWhen = world => world.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Throw, StateProgress: >= 0.5f },
            }),
        new("gorm-hammer-windup", "Gorm with his club raised high, the warning before the hammer, near its top; in a hall as high as his boss room (issue #254).",
            studio => new PhotoSetup(studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight))
            {
                Ticks = 3000,
                StopWhen = world => world.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.8f },
            }),
    ];

    // Later in the fight against Gorm: his shock wave, his phase 2 and the stairs after his death.
    private static PhotoScene[] GormLateFightScenes() =>
    [
        new("gorm-shockwave", "Gorm's shock wave half way out (6 m), seen from 14 m, just outside its reach; for --bench with the wave in view (issue #299).",
            studio => MotionScenes.Find("gorm-slam-far")!.Build(studio) with
            {
                StopWhen = world => world.Gorm?.Shockwave is { Radius: >= 6f },
            }),
        new("gorm-crash-wave", "Gorm has run into a wall in his charge; the small shock wave round his feet is about half way out (issue #1253).",
            studio => GormCrashed(studio, world => world.Gorm?.CrashWave is { Radius: >= 2.5f })),
        new("gorm-crash-rebound", "Gorm thrown back from the wall after his charge, his wave already gone, seen from behind, his face to the wall (issue #1253).",
            studio => GormCrashed(studio, world => world.Gorm is { ChargeEnding: GormChargeEnding.Crashed, CrashWave: null })),
        new("gorm-phase2", "Gorm in phase 2 (half his health gone, red marks), 10 m away in his boss room, at the end of his roar (issue #249).",
            studio => new PhotoSetup(HalfHealth(studio.BeforeGorm(10f)))
            {
                Ticks = 600,
                StopWhen = world => world.Gorm is { IsInPhase2: true, State: GormState.Roaring, StateProgress: >= 0.95f },
            }),
        new("gorm-roar-deflect", "Gorm roaring into phase 2, 6 m away: a pistol shot has just bounced off him - the cold sheen on him and the sparks where it struck (issue #1584).",
            studio => new PhotoSetup(HalfHealth(studio.BeforeGorm(6f)))
            {
                Ticks = 90,
                Input = tick => PlayerInput.None with { Shoot = tick == 45 },
                StopWhen = world => world.Events.Any(gameEvent => gameEvent is AttackDeflected),
            }),
        new("gorm-roar-axe", "Gorm roaring into phase 2, the hunter's axe has just reached him and bounces off: the sparks come with its edge, not with the swing (issue #1618).",
            studio => new PhotoSetup(AxeInHand(HalfHealth(studio.BeforeGorm(3f))))
            {
                Ticks = 90,
                Input = tick => PlayerInput.None with { Melee = tick == 30 },
                StopWhen = TicksAfter<AttackDeflected>(9),
            }),
        new("gorm-stones-early", "Gorm in phase 2 has just shaken six stones loose: their landing zones on the floor, a ring each with the disc inside a third full, seen at eye height in his boss room (issue #1045).",
            studio => GormStones(studio, 0.33f)),
        new("gorm-stones-late", "The same stones shortly before they land: the discs nearly fill their rings (issue #1045).",
            studio => GormStones(studio, 0.85f)),
        new("stairs-4m", "The spiral staircase of stone, standing in the boss room after Gorm's death, seen from 4 m, its lamp lit (issue #300).",
            studio => new PhotoSetup(studio.AfterGorm(4f))
            {
                Ticks = 600,
                StopWhen = world => world.Stairs is { CanInteract: true },
            }),
        new("stairs-10m", "Like stairs-4m, from 10 m: what is left of its outline at that distance (issue #300).",
            studio => new PhotoSetup(studio.AfterGorm(10f))
            {
                Ticks = 600,
                StopWhen = world => world.Stairs is { CanInteract: true },
            }),
        .. StairsScenes.Photos(),
        .. BossLootScenes.All(),
    ];

    // The HUD: weapon places, rounds, texts, items, the boss bar, the skill point and the pickup toast.
    private static PhotoScene[] HudScenes() =>
    [
        new("hud-weapons", "The HUD with every weapon place taken: club in hand, pistol, rifle and blunderbuss.",
            studio => new PhotoSetup(AllWeapons(studio.StartRun()))),
        new("hud-axe", "Like hud-weapons, but the hunter's axe in hand: its icon, a small picture of the model (issue #776).",
            studio => new PhotoSetup(AxeInHand(AllWeapons(studio.StartRun())))),
        new("hud-rifle", "Like hud-weapons, but the rifle chosen (2): a placeholder next to the club (issue #249).",
            studio => new PhotoSetup(AllWeapons(studio.StartRun()))
            {
                Ticks = 30,
                Input = tick => PlayerInput.None with { SelectSlot = tick == 0 ? 1 : null },
            }),
        new("hud-blunderbuss", "Like hud-weapons, but the blunderbuss chosen (3): its one round large above the weapons (issue #388).",
            studio => new PhotoSetup(AllWeapons(studio.StartRun()))
            {
                Ticks = 30,
                Input = tick => PlayerInput.None with { SelectSlot = tick == 0 ? 2 : null },
            }),
        new("rifle-at-wall", "The rifle chosen (2), walked up to a wall until it stops the player: the weapon in front of the wall (issue #624).",
            studio => AtWall(studio, 1)),
        new("blunderbuss-at-wall", "The blunderbuss chosen (3), walked up to a wall until it stops the player: the weapon in front of the wall (issue #624).",
            studio => AtWall(studio, 2)),
        new("hud-melee", "Like hud-weapons, the club held charging: the large rounds number gives way (issue #388).",
            studio => new PhotoSetup(AllWeapons(studio.StartRun()))
            {
                Ticks = 20,
                Input = _ => PlayerInput.None with { Melee = true },
            }),
        new("hud-reload","The pistol fired empty in the start room: \"Reload [R]\" under the crosshair (issue #259).",
            studio => new PhotoSetup(studio.StartRun())
            {
                Ticks = 1200,
                // Pull the trigger every few ticks; stop as the last round is gone (another pull would reload).
                Input = tick => PlayerInput.None with { Shoot = tick % 4 == 0 },
                StopWhen = world => world.Player.AmmoHint == AmmoHint.Reload,
            }),
        new("hud-texts", "Every HUD text at once (issues #340, #369): \"Reload [R]\" and \"[F] Take Rifle (Rare)\" under the crosshair, the skill point at the top left and the consecrated time above the weapons.",
            studio => new PhotoSetup(AllHudTexts(studio))
            {
                Ticks = 1200,
                Input = tick => PlayerInput.None with { Shoot = tick % 4 == 0 },
                StopWhen = world => world.Player.AmmoHint == AmmoHint.Reload,
            }),
        new("hud-calm", "The HUD in a calm moment (issue #369): three items, every weapon place taken, a quarter of the life gone, silver and a key.",
            studio => new PhotoSetup(Equipped(AllWeapons(studio.StartRun())))),
        new("hud-calm-life-235", "Like hud-calm, but with the highest health at 235 (issue #972): the life bar is longer, its ticks still stand at every 25 points.",
            studio => new PhotoSetup(Equipped(AllWeapons(studio.StartRun(235))))),
        new("hud-items", "The HUD with the club in hand and the seven items drawn last (issue #381): boots, rosary, holster, parry, leech, ashen heart, red thread.",
            studio => new PhotoSetup(NewItems(AllWeapons(studio.StartRun())))),
        new("hud-boss", "The HUD in the boss fight (issue #369): Gorm's name and bar at the top, a quarter of his health gone.",
            studio => new PhotoSetup(Equipped(QuarterOfGorm(studio.BeforeGorm(10f))))
            {
                Ticks = 120,
                StopWhen = world => world.IsBossFightOn,
            }),
        new("hud-boss-life-235", "The HUD in the boss fight with the highest health at 235 (issue #973), the most a run can reach: the longest life bar next to Gorm's bar.",
            studio => new PhotoSetup(Equipped(QuarterOfGorm(studio.BeforeGorm(10f, 235))))
            {
                Ticks = 120,
                StopWhen = world => world.IsBossFightOn,
            }),
        new("hud-skillpoint", "The HUD while a boon waits (issue #369): the skill point with its key [X] at the top left.",
            studio => new PhotoSetup(LevelUp(Equipped(studio.StartRun())))),
        new("menu-levelup", "The level up window (issue #1326): the three boon cards on the left, the player's values on the right with the change the pointed card would bring.",
            studio => new PhotoSetup(LevelUp(Equipped(studio.StartRun()))) { Menu = PhotoMenu.LevelUp, BoonPointed = 1 }),
        new("menu-levelup-late", "The level up window late in a run (issue #1326): level 5 to 6 brings a skill point, boons chosen before change the values.",
            studio => new PhotoSetup(LevelUp(AtLevel(Equipped(studio.StartRun()), 5))) { Menu = PhotoMenu.LevelUp, BoonPointed = 1 }),
        new("hud-skillpoints", "The HUD with the first skill point (issue #502): the placeholder text beside the experience bar, every boon chosen.",
            studio => new PhotoSetup(FirstSkillPoint(Equipped(studio.StartRun())))),
        new("hud-pickup", "The HUD just after Hunter's Eye is taken with F (issue #369): the gold toast above the items.",
            studio => new PhotoSetup(Equipped(BeforeEquipment(studio, piece => piece is ItemPiece { Item: ItemKind.HuntersEye })))
            {
                Ticks = 45,
                Input = tick => PlayerInput.None with { Interact = tick == 0 },
            }),
    ];

    // The screen effects over the HUD (issue #370): the reload veil, a blow landing, little life, the level up.
    private static PhotoScene[] ScreenEffectScenes() =>
    [
        new("hud-reload-start", "The pistol just started reloading (R) with one round gone: the veil covers its picture (issue #370).",
            studio => ReloadingPistol(studio, 0.1f)),
        new("hud-reload-mid", "The pistol half way through its reload: the veil has shrunk to the right half of the frame (issues #370, #389).",
            studio => ReloadingPistol(studio, 0.5f)),
        new("hud-hit", "A ghoul's blow has just landed: the picture darkened for a moment, the ghoul still visible (issue #370).",
            studio => new PhotoSetup(studio.Arena('G', 4))
            {
                Ticks = 1200,
                StopWhen = TicksAfter<PlayerHit>(3),
            }),
        new("hud-lowlife", "Little life left: the dark red edge at the height of its slow pulse (issue #370).",
            studio => new PhotoSetup(LowLife(studio.Arena('G', 10)))
            {
                Ticks = SimulationClock.SecondsToTicks(ScreenEffects.LowLifePulseSeconds) / 2,
            }),
        new("hud-skillpoint-glow", "A ghoul shot dead brings a level up: the short gold shine at the edge (issue #370).",
            studio => new PhotoSetup(OneShortOfLevel(NearDeath(studio.Arena('G', 10))))
            {
                Ticks = 1200,
                Input = tick => PlayerInput.None with { Shoot = tick % 4 == 0 },
                StopWhen = TicksAfter<LevelUp>(4),
            }),
    ];

    // The pages of the menu in a run and the title, pause, settings and quit screens.
    private static PhotoScene[] MenuScenes() =>
    [
        new("inventory", "The equipment page of the menu (G) open, every weapon place taken (issues #348, #1665).",
            studio => new PhotoSetup(AllWeapons(studio.StartRun()))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("inventory-items", "The equipment page with every item carried, the Iron Flask three times and the Leech twice: one niche each with its number (issues #976, #1632).",
            studio => new PhotoSetup(ManyItems(studio.StartRun()))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("inventory-items-many", "The equipment page with fourteen item niches (kinds repeated): two rows in view and the bar (issue #1632).",
            studio => new PhotoSetup(ManyItems(studio.StartRun()))
            {
                InventoryItemsShown = 14,
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("inventory-items-scrolled", "Like inventory-items-many, turned to the end, the pointer on the last item (issue #1632).",
            studio => new PhotoSetup(ManyItems(studio.StartRun()))
            {
                InventoryItemsShown = 14,
                InventoryItemRow = 2,
                InventoryItemPointed = 13,
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("inventory-card-weapon", "The equipment page with the pointer on the rifle on key 2: it stands in the window with its values (issue #1632).",
            studio => new PhotoSetup(AllWeapons(studio.StartRun()))
            {
                InventoryPointed = new InventorySpot(InventoryPlace.Ranged, 1),
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("inventory-card-item", "The equipment page with the pointer on the second item niche: the item stands in the window (issue #1632).",
            studio => new PhotoSetup(ManyItems(studio.StartRun()))
            {
                InventoryItemPointed = 1,
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("inventory-card-whip", "The equipment page with the pointer on the whip in the melee place: its name and values in the colour of its tier (issue #1799).",
            studio => new PhotoSetup(AllWeaponsWithTheWhip(studio.StartRun()))
            {
                InventoryPointed = new InventorySpot(InventoryPlace.Melee, 0),
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
        new("map", "The map page of the menu (Tab) early in a run: values and five chosen boons on the right, the map left of them (issues #347, #348, #1261).",
            studio => new PhotoSetup(WithBoons(studio.StartRun()))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Map : null },
            }),
        new("map-skillpoint", "The map page of the menu (Tab) while a boon waits: the yellow \"[X] to level up\" clear of the menu page (issues #387, #1261).",
            studio => new PhotoSetup(LevelUp(Equipped(studio.StartRun())))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Map : null },
            }),
        new("map-doors", "The map page with the whole level discovered: wooden doors, the iron door and the locked iron door each with its own sign (issue #1488).",
            studio => new PhotoSetup(studio.MappedRun())
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Map : null },
            }),
        new("map-travel", "The map page with every teleporter found: their marks, names and the Travel button (issue #980).",
            studio => new PhotoSetup(TeleportersFound(studio.MappedRun()))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Map : null },
            }),
        new("map-travel-sealed", "The map page in a sealed combat room: the teleporters greyed, the line says why not (issue #980).",
            studio => new PhotoSetup(InCombatRoom(TeleportersFound(studio.MappedRun())))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Map : null },
            }),
        new("menu-title", "The title screen: Start, Settings, Quit (issue #349).",
            studio => new PhotoSetup(studio.StartRun()) { Menu = PhotoMenu.Title }),
        new("menu-pause", "The pause menu (Esc) over a run: Resume, Settings, Back to title, Quit (issue #349).",
            studio => new PhotoSetup(studio.StartRun()) { Menu = PhotoMenu.Pause }),
        new("menu-settings", "The settings opened from the pause menu, on their first page, Gameplay (issues #349, #1805).",
            studio => new PhotoSetup(studio.StartRun()) { Menu = PhotoMenu.Settings }),
        new("menu-settings-gif", "The settings with the notice after F9 (issue #1436).",
            studio => new PhotoSetup(studio.StartRun())
            {
                Menu = PhotoMenu.Settings,
                ClipNotice = ("GIF saved", @"%LOCALAPPDATA%\SilverAndAsh\recordings\clip-20261223-120000.gif"),
            }),
        new("menu-settings-middle", "The settings with a row below the first selected: Hit-stop (issue #1030).",
            studio => new PhotoSetup(studio.StartRun())
            {
                Menu = PhotoMenu.Settings,
                SettingsSelected = SettingsRows.All.ToList().FindIndex(row => row.Label == "Hit-stop"),
            }),
        new("menu-settings-audio", "The settings on the page Audio, its second slider selected (issue #1805).",
            studio => new PhotoSetup(studio.StartRun())
            {
                Menu = PhotoMenu.Settings,
                SettingsSelected = SettingsRows.All.ToList().FindIndex(row => row.Label == "Effects volume"),
            }),
        new("menu-settings-end", "The settings on their last page, Controls, the last setting selected (issue #1805).",
            studio => new PhotoSetup(studio.StartRun())
            {
                Menu = PhotoMenu.Settings,
                SettingsSelected = SettingsRows.All.Count - 2,
            }),
        new("menu-quit", "The question before quitting, asked from the pause menu: Cancel, Quit (issues #349, #371).",
            studio => new PhotoSetup(studio.StartRun()) { Menu = PhotoMenu.Quit }),
        new("menu-sample", "The sample page of the menu Bausteine (issue #1669): heading, list, niches scrolled by a row, the window for the chosen piece.",
            studio => new PhotoSetup(studio.StartRun()) { Menu = PhotoMenu.Sample }),
        new("menu-end", "The end screen of a lost run with every line, the fight against Gorm too (issue #1436).",
            studio => new PhotoSetup(studio.StartRun())
            {
                Menu = PhotoMenu.End,
                EndSummary = new RunSummary(
                    Seed: 1234567890, RunOutcome.Lost, Seconds: 754f, GhoulsKilled: 31, BatsKilled: 12, DamageDealt: 4210,
                    DamageTaken: 180, Level: 6, RoomsCleared: 8, ArenaRooms: 9, Silver: 240, GormSlain: false,
                    GormFightSeconds: 83f, SkeletonsKilled: 9, WardensKilled: 3),
            }),
    ];

    // The figures of the showroom close up (shot bodies, poses) and the model probe.
    private static PhotoScene[] FigureScenes() =>
    [
        new("ghoul-shotbody-front", "The showroom's ghoul from 1.8 m in front, with what a shot can hit drawn over it as wires (issue #433).",
            studio => new PhotoSetup(BesideTheGhoul(studio, ahead: 1.8f, aside: 0f)) { ShowsShotBodies = true }),
        new("ghoul-shotbody-side", "The showroom's ghoul from 1.8 m to its side, with what a shot can hit drawn over it as wires (issue #433).",
            studio => new PhotoSetup(BesideTheGhoul(studio, ahead: 0f, aside: 1.8f)) { ShowsShotBodies = true }),
        new("crossbow-skeleton-rest-4m", "The showroom's crossbow skeleton at rest, 4 m in front of it: crossbow lowered, eyes dark (issue #497).",
            studio => new PhotoSetup(BeforeCrossbowSkeleton(studio, CrossbowSkeletonStance.Rest, 4f))),
        new("crossbow-skeleton-announce-4m", "The showroom's crossbow skeleton announcing a shot, 4 m in front of it: crossbow raised, a star in each eye socket (issues #497, #1087).",
            studio => new PhotoSetup(BeforeCrossbowSkeleton(studio, CrossbowSkeletonStance.Announce, 4f))),
        new("crossbow-skeleton-announce-2m", "The showroom's crossbow skeleton announcing a shot, 2 m in front of it - the stars in its eye sockets up close (issues #497, #1087).",
            studio => new PhotoSetup(BeforeCrossbowSkeleton(studio, CrossbowSkeletonStance.Announce, 2f))),
        new("crypt-warden-rest-4m", "The showroom's crypt warden at rest, 4 m in front of it: pole propped up, eye dull (issue #530).",
            studio => new PhotoSetup(BeforeCryptWarden(studio, CryptWardenStance.Rest, 4f))),
        new("crypt-warden-announce-4m", "The showroom's crypt warden announcing its blow, 4 m in front of it: pole raised, eye red (issue #530).",
            studio => new PhotoSetup(BeforeCryptWarden(studio, CryptWardenStance.Announce, 4f))),
        new("crypt-warden-announce-2m", "The showroom's crypt warden announcing its blow, 2 m in front of it - the red eye up close (issue #530).",
            studio => new PhotoSetup(BeforeCryptWarden(studio, CryptWardenStance.Announce, 2f))),
        new("showroom-hunter", "The showroom's hunter 5.5 m in front of him with the ghoul on his left and Gorm on his right, moved next to him for the picture: size, texel size and colours side by side (issue #948).",
            studio => new PhotoSetup(BesideTheHunter(studio, 5.5f))),
        new("showroom-hunter-walk", "The showroom's hunter halfway along its walk to its right, seen from 3.5 m before its path: the coat's hem lags behind (issue #1135).",
            studio => new PhotoSetup(BeforeTheHuntersPath(studio)) { Ticks = ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks + 12 }),
        new("showroom-hunter-turn", "The showroom's hunter halfway through turning round at the end of its walk, seen from 3.5 m before its path: the coat swings out (issue #1135).",
            studio => new PhotoSetup(BeforeTheHuntersPath(studio)) { Ticks = HuntersHalfTurn(studio) }),
        new("crypt-warden-enemy-4m", "A crypt warden of the level (not the showroom's) 4 m away in a bare hall, at rest: it has just noticed nobody yet (issue #335).",
            studio => new PhotoSetup(studio.ArenaCryptWarden(4)) { Ticks = 1 }),
        new("crypt-warden-enemy-windup", "A crypt warden of the level drawing back for its wide blow, halfway through the wind-up (issue #335).",
            studio => new PhotoSetup(studio.ArenaCryptWarden(4))
            {
                Ticks = 900,
                StopWhen = world => world.CryptWardens[0] is { State: CryptWardenState.WindingUp, WindUpProgress: >= 0.5f },
            }),
        new("crypt-warden-swing-hit", "A crypt warden of the level in the tick its blow lands, 4 m away in a bare hall: the lantern swung wide, the eye gone out (issue #1331).",
            studio => new PhotoSetup(studio.ArenaCryptWarden(4))
            {
                Ticks = 900,
                StopWhen = world => world.CryptWardens[0] is { State: CryptWardenState.Recovering, RecoverProgress: 0f },
            }),
        new("crypt-warden-swing-recovery", "A crypt warden of the level in the recovery after its blow, 4 m away in a bare hall: halfway back into the guard, the lantern still out wide (issue #1331).",
            studio => new PhotoSetup(studio.ArenaCryptWarden(4))
            {
                Ticks = 900,
                StopWhen = world => world.CryptWardens[0] is { State: CryptWardenState.Recovering, RecoverProgress: >= 0.3f },
            }),
        new("crypt-warden-enemy-hit", "A crypt warden of the level just hit by a shot, 4 m away in a bare hall: it flashes and jerks back (issue #1398).",
            studio => new PhotoSetup(studio.ArenaCryptWarden(4))
            {
                Ticks = 60,
                Input = tick => PlayerInput.None with { Shoot = tick == 0 },
                StopWhen = TicksAfter<CryptWardenHit>(1),
            }),
        new("crypt-warden-enemy-hit-critical", "A crypt warden of the level 2 m away in the tick the point of a critical blade blow arrives: the critical flash in red (issues #1398, #1583).",
            CriticalWardenHit),
        new("crypt-warden-ring-release", "A crypt warden's light ring just gone out, 3.6 m away in a bare hall: the low wave of light on its way to the player (issue #1566).",
            studio => new PhotoSetup(studio.ArenaCryptWardenRing(3.6f))
            {
                Ticks = 900,
                StopWhen = world => world.CryptWardens[0].LastRelease is { Age: >= 9 },
            }),
        new("crypt-warden-ring-heal", "A crypt warden's light ring healing one wounded ghoul 4.8 m away: the crosses over it and the sparks running in (issue #1608).",
            studio => CryptWardenHeals(studio, 1)),
        new("crypt-warden-ring-heal-three", "A crypt warden's light ring healing three wounded ghouls at once: a healing sign over each (issue #1608).",
            studio => CryptWardenHeals(studio, 3)),
        new("crypt-warden-ring-heal-start", "The same ring as the wave just reaches the wounded ghoul: the body brightens, the first cross at its head (issue #1608).",
            studio => CryptWardenHeals(studio, 1, releaseAge: 19)),
        new("crypt-warden-ring-heal-warden", "A crypt warden's light ring healing a second, wounded warden behind it: the sign over its head (issue #1608).",
            studio => CryptWardenHeals(studio, 0, releaseAge: 37, secondWarden: true)),
        new("model-probe-4m", "One target on a bare floor, 4 m away - stands in for a model under game conditions.",
            studio => new PhotoSetup(studio.Arena('G', 4)) { IsModelProbe = true }),
        new("model-probe-10m", "One target on a bare floor, 10 m away - stands in for a model under game conditions.",
            studio => new PhotoSetup(studio.Arena('G', 10)) { IsModelProbe = true }),
    ];

    // The picture some ticks after the ring went out, by default when the signs over the healed are full (issue #1608).
    private static PhotoSetup CryptWardenHeals(PhotoStudio studio, int hurt, int releaseAge = 37, bool secondWarden = false) =>
        new(studio.ArenaCryptWardenRingHeal(hurt, secondWarden))
        {
            Ticks = 900,
            StopWhen = world => world.CryptWardens[0].LastRelease is { } release && release.Age >= releaseAge,
        };

    // No blow on a crypt warden is critical by itself (it has no head zone, and the combo gives none since issue #1593): a
    // rule of this scene makes the blade's so, as a boon will (issue #1551). The rules strike in the tick of the swing, the picture
    // shows the hit when the point arrives (HeldBlows, issue #1583): the scene waits for that.
    private static PhotoSetup CriticalWardenHit(PhotoStudio studio)
    {
        var world = studio.ArenaCryptWarden(2);
        world.DamageRules.Add(new ZoneBonus(Weapon.Blade, HitZone.Body, 1.5f));
        return new PhotoSetup(world)
        {
            Ticks = 120,
            Input = tick => PlayerInput.None with { Melee = tick == 0 },
            StopWhen = TicksAfter<CryptWardenHit>(BladeTicksToImpact(studio.Balance)),
        };
    }

    // The whole ticks from the start of a blade's thrust until its point arrives and the hit shows.
    private static int BladeTicksToImpact(Balance balance) =>
        HeldBlows.TicksToImpact(HitStop.SecondsToImpact(WeaponKind.SilverBlade, balance.Blade.Cooldown));

    // The equipment lying in the showroom with its "[F] Take" prompt, and just taken (issue #317).
    private static PhotoScene[] EquipmentScenes() =>
    [
        new("equipment-rifle", "The rifle (Rare) lying in the showroom, 0.8 m away: \"[F] Take Rifle (Rare)\" in bone white (issues #317, #832).",
            studio => new PhotoSetup(BeforeEquipment(studio, piece => piece is WeaponPiece { Weapon: WeaponKind.Rifle }, armed: false))),
        new("equipment-swap", "The rifle within reach with every ranged place taken: \"[F] Swap Pistol for Rifle (Rare)\" and \"[F] Swap\" on its card (issue #1576).",
            studio => new PhotoSetup(NoRoom(BeforeEquipment(studio, piece => piece is WeaponPiece { Weapon: WeaponKind.Rifle })))),
        .. EquipmentTierScenes(),
        .. EquipmentWeaponScenes(),
        new("menu-levelup-equipment", "The rifle within reach while the level up window is open (issue #1311): the window alone, no card and no stat panel of the rifle behind it.",
            studio => new PhotoSetup(LevelUp(BeforeEquipment(studio, piece => piece is WeaponPiece { Weapon: WeaponKind.Rifle })))
            {
                Menu = PhotoMenu.LevelUp,
                BoonPointed = 1,
            }),
        new("equipment-taken-epic", "Hunter's Eye (Epic) just taken with F: its card on the left, framed in purple (issues #317, #1305).",
            studio => new PhotoSetup(BeforeEquipment(studio, piece => piece is ItemPiece { Item: ItemKind.HuntersEye }))
            {
                Ticks = 45,
                Input = tick => PlayerInput.None with { Interact = tick == 0 },
            }),
        new("equipment-taken-vampiric", "The Leech (Vampiric) just taken with F: its card and the short blood-red glow from the edges (issue #317).",
            studio => new PhotoSetup(BeforeEquipment(studio, piece => piece is ItemPiece { Item: ItemKind.Leech }))
            {
                Ticks = 15,
                Input = tick => PlayerInput.None with { Interact = tick == 0 },
            }),
    ];

    // The showroom (issue #283): every part of every section from its west end, across to its north wall and pieces.
    private static IEnumerable<PhotoScene> ShowroomScenes()
    {
        foreach (var section in ShowroomLayout.Build().Sections)
        {
            foreach (var part in Enum.GetValues<ShowroomPart>())
            {
                var shown = part == ShowroomPart.Corridor
                    ? "the corridor (3.5 m) with its doors and cracked wall"
                    : "the room (6 m) with its pieces";
                yield return new(
                    $"showroom-{section.Variant.ToString().ToLowerInvariant()}-{part.ToString().ToLowerInvariant()}",
                    $"The showroom, wall variant {section.Variant}: {shown}.",
                    studio => new PhotoSetup(ShowroomLayout.Build().ViewOf(section.Index, part, studio.Balance)));
            }
        }
    }

    // The wall pillars of the showroom (issue #536): for every wall variant and part, from the south side of the part a
    // little east of its second pillar, looking at it at the height of the eye - the pillar beside the bare wall.
    private static IEnumerable<PhotoScene> WallPillarScenes()
    {
        foreach (var section in ShowroomLayout.Build().Sections)
        {
            foreach (var part in Enum.GetValues<ShowroomPart>())
            {
                var height = part == ShowroomPart.Corridor ? "3.5 m" : "6 m";
                yield return new(
                    $"wall-pillar-{section.Variant.ToString().ToLowerInvariant()}-{part.ToString().ToLowerInvariant()}",
                    $"The wall pillars of the showroom against wall variant {section.Variant} under a ceiling of {height} (issue #536).",
                    studio => new PhotoSetup(BeforeWallPillar(studio, section.Index, part)));
            }
        }
    }

    // The ceiling arches of the showroom (issue #537): for every wall variant the arch nearest the corridor's mouth from
    // 2.5 m east of it, looking up at it - arch, pillars and the wall behind; then down the arch corridor of section A from
    // its mouth, the sequence of three one behind the other.
    private static IEnumerable<PhotoScene> CeilingArchScenes()
    {
        foreach (var section in ShowroomLayout.Build().Sections)
        {
            yield return new(
                $"ceiling-arch-{section.Variant.ToString().ToLowerInvariant()}",
                $"A ceiling arch of the showroom across a corridor 2 m wide in wall variant {section.Variant}, from 2.5 m (issue #537).",
                studio => new PhotoSetup(BeforeCeilingArch(studio, section.Index)));
        }

        yield return new(
            "ceiling-arch-sequence",
            "Down the showroom's arch corridor of wall variant A from its mouth: three ceiling arches, 4 m apart (issue #537).",
            studio => new PhotoSetup(AlongCeilingArches(studio)));
    }

    private static GameWorld BeforeCeilingArch(PhotoStudio studio, int sectionIndex)
    {
        var layout = ShowroomLayout.Build();
        var arch = ArchesOf(layout, sectionIndex)[0];
        var (x, z) = Level.ToGrid(arch.Position.X, arch.Position.Z);
        var world = layout.NewWorldAt(x + 1, z, arch.Position, studio.Balance);
        world.Player.PlaceAt(arch.Position + new Vector3(2.5f, 0f, 0f));
        PhotoStudio.Face(world.Player, arch.Position + new Vector3(0f, 2.4f, 0f));
        return world;
    }

    private static GameWorld AlongCeilingArches(PhotoStudio studio)
    {
        var layout = ShowroomLayout.Build();
        var arches = ArchesOf(layout, 0);
        var (x, z) = Level.ToGrid(arches[0].Position.X, arches[0].Position.Z);
        var world = layout.NewWorldAt(x + 2, z, arches[^1].Position, studio.Balance);
        PhotoStudio.Face(world.Player, arches[^1].Position + new Vector3(0f, 1.9f, 0f));
        return world;
    }

    // The ceiling arches of a section, from the corridor's mouth (east) inward.
    private static List<ExhibitCeilingArch> ArchesOf(ShowroomLayout layout, int sectionIndex)
    {
        var variant = layout.Sections[sectionIndex].Variant;
        return [.. layout.Exhibits.CeilingArches.Where(arch => arch.Variant == variant).OrderByDescending(arch => arch.Position.X)];
    }

    // The wall niches of the showroom (issue #538): for every wall variant and part, 3 m in front of the part's second niche
    // and a little east of it, looking at it at the height of its sill and back - frame, plate and the wall around it.
    private static IEnumerable<PhotoScene> WallNicheScenes()
    {
        foreach (var section in ShowroomLayout.Build().Sections)
        {
            foreach (var part in Enum.GetValues<ShowroomPart>())
            {
                var height = part == ShowroomPart.Corridor ? "3.5 m" : "6 m";
                yield return new(
                    $"wall-niche-{section.Variant.ToString().ToLowerInvariant()}-{part.ToString().ToLowerInvariant()}",
                    $"A wall niche of the showroom in wall variant {section.Variant} under a ceiling of {height}, from 3 m (issue #538).",
                    studio => new PhotoSetup(BeforeWallNiche(studio, section.Index, part, WallNicheForm.Flat)));
            }
        }

        // The deep niches (issue #553): the same view of the part's first deep niche without and with a shelf.
        foreach (var section in ShowroomLayout.Build().Sections)
        {
            foreach (var part in Enum.GetValues<ShowroomPart>())
            {
                foreach (var (form, name, shown) in new[] { (WallNicheForm.Deep, "deep", "deep wall niche"), (WallNicheForm.DeepWithShelf, "shelf", "deep wall niche with a shelf") })
                {
                    var height = part == ShowroomPart.Corridor ? "3.5 m" : "6 m";
                    yield return new(
                        $"wall-niche-{name}-{section.Variant.ToString().ToLowerInvariant()}-{part.ToString().ToLowerInvariant()}",
                        $"A {shown} of the showroom in wall variant {section.Variant} under a ceiling of {height}, from 3 m (issue #553).",
                        studio => new PhotoSetup(BeforeWallNiche(studio, section.Index, part, form)));
                }
            }
        }

        // The fillings of the deep niches (issue #553) in wall variant A: from the front 2 m away, and askew from close by,
        // which shows how deep the pocket is and that nothing reaches out of it.
        foreach (var (name, part, form, filling) in FilledNiches())
        {
            yield return new(
                $"wall-niche-{name}",
                $"A deep wall niche of the showroom filled with {filling.ToString().ToLowerInvariant()}, from the front 2 m away (issue #553).",
                studio => new PhotoSetup(BeforeFilledNiche(studio, part, form, filling, away: 2f, aside: 0.3f)));
            yield return new(
                $"wall-niche-{name}-askew",
                $"A deep wall niche of the showroom filled with {filling.ToString().ToLowerInvariant()}, askew from 1.4 m to the side (issue #553).",
                studio => new PhotoSetup(BeforeFilledNiche(studio, part, form, filling, away: 0.9f, aside: 1.4f)));
        }

        // The same from the front with the model free (issue #554): no weapon and no showroom label in the way.
        foreach (var (name, part, form, filling) in FilledNiches())
        {
            yield return new(
                $"wall-niche-{name}-bare",
                $"A deep wall niche of the showroom filled with {filling.ToString().ToLowerInvariant()}, from the front 2 m away, without hands and labels (issue #554).",
                studio => new PhotoSetup(BeforeFilledNiche(studio, part, form, filling, away: 2f, aside: 0.3f)) { ShowsOnlyTheWorld = true });
        }

        yield return new(
            "wall-niche-shelf-empty",
            "An empty deep wall niche with a shelf of the showroom, from the front 2 m away, without hands and labels (issue #554).",
            studio => new PhotoSetup(BeforeFilledNiche(
                studio, ShowroomPart.Room, WallNicheForm.DeepWithShelf, WallNicheFilling.None, away: 2f, aside: 0.3f,
                lookHeight: WallNicheFillingLook.ShelfTop + 0.15f))
            { ShowsOnlyTheWorld = true });
    }

    private static (string Name, ShowroomPart Part, WallNicheForm Form, WallNicheFilling Filling)[] FilledNiches() =>
    [
        ("bottles", ShowroomPart.Corridor, WallNicheForm.Deep, WallNicheFilling.Bottles),
        ("bottles-shelf", ShowroomPart.Room, WallNicheForm.DeepWithShelf, WallNicheFilling.Bottles),
        ("candles", ShowroomPart.Corridor, WallNicheForm.DeepWithShelf, WallNicheFilling.Candles),
        ("skulls", ShowroomPart.Corridor, WallNicheForm.DeepWithShelf, WallNicheFilling.Skulls),
    ];

    // The first niche of section A's part with that form and filling, from away metres in front and aside metres east of
    // it, looking at the middle of its pocket at the height of what it holds - or lookHeight metres above its floor.
    private static GameWorld BeforeFilledNiche(
        PhotoStudio studio, ShowroomPart part, WallNicheForm form, WallNicheFilling filling, float away, float aside,
        float? lookHeight = null)
    {
        var layout = ShowroomLayout.Build();
        var section = layout.Sections[0];
        var niche = layout.Exhibits.WallNiches
            .Where(niche => niche.Variant == section.Variant && niche.Form == form && niche.Filling == filling
                && niche.Size == (part == ShowroomPart.Corridor ? WallNicheSize.Corridor : WallNicheSize.Room))
            .OrderBy(niche => niche.Position.X)
            .First();
        var (x, _) = Level.ToGrid(niche.Position.X, niche.Position.Z);
        var world = layout.NewWorldAt(x, section.NorthRow, niche.Position, studio.Balance);
        world.Player.PlaceAt(niche.Position + (niche.Facing * away) + new Vector3(aside, 0f, 0f));
        var (inside, _) = WallNicheFillingLook.Place(form, filling, niche.Position, niche.Facing);
        var height = lookHeight is { } above ? niche.Position.Y + above : inside.Y + 0.15f;
        PhotoStudio.Face(world.Player, (inside with { Y = height }) + (niche.Facing * (WallNicheLook.PocketDepth / 2f)));
        return world;
    }

    // The second flat niche of the part, or the first deep one of its form.
    private static GameWorld BeforeWallNiche(PhotoStudio studio, int sectionIndex, ShowroomPart part, WallNicheForm form)
    {
        var layout = ShowroomLayout.Build();
        var section = layout.Sections[sectionIndex];
        var size = part == ShowroomPart.Corridor ? WallNicheSize.Corridor : WallNicheSize.Room;
        var niches = layout.Exhibits.WallNiches
            .Where(niche => niche.Variant == section.Variant && niche.Size == size && niche.Form == form)
            .OrderBy(niche => niche.Position.X)
            .ToList();
        var niche = niches[form == WallNicheForm.Flat ? Math.Min(1, niches.Count - 1) : 0];
        var (x, _) = Level.ToGrid(niche.Position.X, niche.Position.Z);
        var world = layout.NewWorldAt(x, section.NorthRow, niche.Position, studio.Balance);
        world.Player.PlaceAt(niche.Position + (niche.Facing * 3f) + new Vector3(0.8f, 0f, 0f));
        PhotoStudio.Face(world.Player, niche.Position + new Vector3(0f, 1.3f, 0f));
        return world;
    }

    // The portcullis of section A (issue #540): shut, half lifted and open, from the room 3 m in front of it, from its
    // closet behind it and from 6 m back in the room. The world's ticks pick the point of the showroom's loop
    // (ShowroomGrateCycle); a scene's world starts at tick 0.
    private static IEnumerable<PhotoScene> PortcullisScenes()
    {
        foreach (var (state, ticks) in PortcullisStates())
        {
            foreach (var (where, back) in new[] { ("room", 3f), ("closet", -3f), ("far", 6f) })
            {
                yield return new(
                    $"portcullis-{state}-{where}",
                    $"The portcullis of the showroom {state}, seen from {where} (issue #540).",
                    studio => new PhotoSetup(BeforePortcullis(studio, back)) { Ticks = ticks(studio.Balance.Grates) });
            }
        }
    }

    // The doors only the showroom shows (issue #1574), section A: shut, halfway through the swing and open, from the room
    // 4 m in front of them; the barred door open from its closet, too - there its frame has the straight niche.
    private static IEnumerable<PhotoScene> ExhibitDoorScenes()
    {
        // In the second round of the cycle: during the first one the title of the level hangs in front of the door.
        const int start = ShowroomDoorCycle.Length;
        const int swing = start + ShowroomDoorCycle.HoldTicks + ShowroomDoorCycle.BoltTicks;
        (string State, int Ticks)[] states = [("closed", start + 30), ("half", swing + (ShowroomDoorCycle.SwingTicks / 2)), ("open", swing + ShowroomDoorCycle.SwingTicks + 30)];
        foreach (var kind in Enum.GetValues<ExhibitDoorKind>())
        {
            var file = $"exhibit-door-{kind.ToString().ToLowerInvariant()}";
            var name = ShowroomLayout.ExhibitDoorLabel(kind).ToLowerInvariant();
            foreach (var (state, ticks) in states)
            {
                yield return new($"{file}-{state}", $"The {name} of the showroom {state}, seen from the room (issue #1574).",
                    studio => new PhotoSetup(BeforeExhibitDoor(studio, kind, 4f)) { Ticks = ticks });
            }
        }

        yield return new("exhibit-door-gate-open-closet", "The barred door of the showroom open, seen from its closet: the straight niche its leaf swings into (issue #1574).",
            studio => new PhotoSetup(BeforeExhibitDoor(studio, ExhibitDoorKind.Gate, -4f)) { Ticks = states[^1].Ticks });
    }

    // back: metres into the room (negative: into the closet), looking at the middle of the doorway.
    private static GameWorld BeforeExhibitDoor(PhotoStudio studio, ExhibitDoorKind kind, float back)
    {
        var layout = ShowroomLayout.Build();
        var door = layout.Exhibits.Doors.First(door => door.Kind == kind);
        var world = layout.NewWorldAt(door.X, door.Z, door.Position, studio.Balance);
        world.Player.PlaceAt(door.Position + new Vector3(0f, 0f, back));
        PhotoStudio.Face(world.Player, door.Position + new Vector3(0f, 1.6f, 0f));
        return world;
    }

    // Shut: 30 ticks into the shut hold. Half: 55 % into the lift, the grate about 1.7 m up (the lift stretches with
    // its length, so the share holds for any LiftTicks). Open: in the open hold.
    private static IEnumerable<(string State, Func<GratesBalance, int> Ticks)> PortcullisStates()
    {
        const int hold = ShowroomGrateCycle.HoldTicks;
        yield return ("closed", timing => hold + timing.FallTicks + 30);
        yield return ("half", timing => (2 * hold) + timing.FallTicks + (int)MathF.Round(timing.LiftTicks * PortcullisHalfLiftShare));
        yield return ("open", _ => 10);
    }

    // The free-standing columns of the showroom's hall (issue #539), still drawn as a stand-in: the one under the corridor
    // ceiling and the one under the room's, each from 4 m in front and a little to the side, looking at its upper half
    // where it meets the ceiling.
    private static IEnumerable<PhotoScene> ColumnScenes()
    {
        foreach (var (part, index) in new[] { (ShowroomPart.Corridor, 0), (ShowroomPart.Room, 1) })
        {
            var height = ShowroomSection.CeilingOf(part).ToString(System.Globalization.CultureInfo.InvariantCulture);
            yield return new(
                $"column-{part.ToString().ToLowerInvariant()}",
                $"The free-standing column of the showroom under the {height} m ceiling, from 4 m in front (issue #539).",
                studio => new PhotoSetup(BeforeColumn(studio, index)));
        }
    }

    // The stages of the breaking column (issue #601) in the showroom's hall, each from 6 m and from 10 m in front of the
    // side of the blows, a little to the side, looking at the height of the break (at the stump for the broken one).
    private static IEnumerable<PhotoScene> BreakingColumnScenes()
    {
        foreach (var stage in new[] { ColumnStage.Intact, ColumnStage.Hit1, ColumnStage.Hit2, ColumnStage.Broken })
        {
            foreach (var metres in new[] { 6, 10 })
            {
                yield return new(
                    $"column-{stage.ToString().ToLowerInvariant()}-{metres}m",
                    $"The breaking column of the showroom: {ShowroomLayout.BreakingColumnLabel(stage)}, from {metres} m (issue #601).",
                    studio => new PhotoSetup(BeforeBreakingColumn(studio, stage, metres)));
            }
        }
    }

    // The staircase of the showroom with its label, from the floor of its hall (issue #727): the label under the 6 m ceiling, the top of the staircase above it.
    private static PhotoScene[] ShowroomStairsScenes() =>
    [
        new("showroom-stairs",
            "The spiral staircase in the showroom's hall from 5 m, looking up: its label under the 6 m ceiling (issue #727), its upper 2 m with the lamp hidden above it (issue #1813).",
            studio => new PhotoSetup(BeforeShowroomStairs(studio, 5f))),
    ];

    // The boss door of the showroom (issue #599): the first one, from in front of the middle of its cells.
    private static PhotoScene[] ShowroomBossDoorScenes() =>
    [
        new("showroom-boss-door",
            "The boss door of the showroom's section A from 4.5 m in front of its middle, looking at it 2.5 m up: the portal over two cells with its label (issue #599).",
            studio => new PhotoSetup(BeforeShowroomBossDoor(studio, 4.5f))),
    ];

    // A player `metres` m south of the door plane of the showroom's first boss door, in front of the middle of its cells.
    private static GameWorld BeforeShowroomBossDoor(PhotoStudio studio, float metres)
    {
        var layout = ShowroomLayout.Build();
        var door = layout.Doors.First(door => door.Kind == DoorKind.Boss);
        var middle = new Vector3(((float)door.Cells.Average(cell => cell.X) + 0.5f) * Level.CellSize, 0f, (door.Z + 0.5f) * Level.CellSize);
        var target = middle + new Vector3(0f, 2.5f, 0f);
        var world = layout.NewWorldAt(door.X, door.Z + 1, target, studio.Balance);
        world.Player.PlaceAt(middle + new Vector3(0f, 0f, metres));
        PhotoStudio.Face(world.Player, target);
        return world;
    }

    // A player `metres` m from the showroom's staircase, on the first side (south, north, east, west) with open floor
    // under the same ceiling all the way, looking at it two thirds up.
    private static GameWorld BeforeShowroomStairs(PhotoStudio studio, float metres)
    {
        var layout = ShowroomLayout.Build();
        var placed = layout.Placed.First(place => place.Piece is StairsPiece);
        var spot = layout.Level.CellCenter(placed.X, placed.Z);
        var ceiling = layout.Level[placed.X, placed.Z].CeilingHeight;
        var target = spot + new Vector3(0f, Stairs.Height * 2f / 3f, 0f);
        var side = new[] { Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX }.First(way =>
            Enumerable.Range(1, (int)metres + 1).All(step =>
                layout.Level.CellAt(spot + (way * step)) is { IsSolid: false } cell && cell.CeilingHeight == ceiling));
        var world = layout.NewWorldAt(placed.X, placed.Z, target, studio.Balance);
        world.Player.PlaceAt(spot + (side * metres));
        PhotoStudio.Face(world.Player, target);
        return world;
    }

    private static GameWorld BeforeBreakingColumn(PhotoStudio studio, ColumnStage stage, float metres)
    {
        var layout = ShowroomLayout.Build();
        var column = layout.Exhibits.Columns.First(column => column.Stage == stage);
        var target = column.Position + new Vector3(0f, stage == ColumnStage.Broken ? 0.6f : 2.2f, 0f);
        var (x, z) = Level.ToGrid(column.Position.X, column.Position.Z);
        var world = layout.NewWorldAt(x, z, target, studio.Balance);
        // Half a metre aside, towards the middle of the row: the outer ones stand next to the hall's wall.
        var middle = layout.Exhibits.Columns.Where(other => other.Stage != ColumnStage.Falling).Average(other => other.Position.X);
        world.Player.PlaceAt(column.Position + new Vector3(0.5f * MathF.Sign(middle - column.Position.X), 0f, -metres));
        PhotoStudio.Face(world.Player, target);
        return world;
    }

    private static GameWorld BeforeColumn(PhotoStudio studio, int index)
    {
        var layout = ShowroomLayout.Build();
        var column = layout.Level.Columns.OrderBy(column => column.X).ElementAt(index);
        var (x, z) = Level.ToGrid(column.X, column.Z);
        var ceiling = layout.Level[x, z].CeilingHeight;
        var world = layout.NewWorldAt(x, z, new Vector3(column.X, ceiling * 0.6f, column.Z), studio.Balance);
        world.Player.PlaceAt(new Vector3(column.X + 1f, 0f, column.Z - 4f));
        PhotoStudio.Face(world.Player, new Vector3(column.X, ceiling * 0.6f, column.Z));
        return world;
    }

    // The share of the lift at which the half-lifted portcullis scenes are taken (issue #540).
    private const float PortcullisHalfLiftShare = 0.55f;

    // back: metres south of the door plane (into the room); negative: north, into the closet. A little to the side, so
    // the depth of the frame shows, looking at the middle of the doorway.
    private static GameWorld BeforePortcullis(PhotoStudio studio, float back)
    {
        var layout = ShowroomLayout.Build();
        var portcullis = layout.Exhibits.Portcullises[0];
        var world = layout.NewWorldAt(portcullis.X, portcullis.Z, portcullis.Position, studio.Balance);
        world.Player.PlaceAt(portcullis.Position + new Vector3(0.6f, 0f, back));
        PhotoStudio.Face(world.Player, portcullis.Position + new Vector3(0f, 1.6f, 0f));
        return world;
    }

    private static GameWorld BeforeWallPillar(PhotoStudio studio, int sectionIndex, ShowroomPart part)
    {
        var layout = ShowroomLayout.Build();
        var section = layout.Sections[sectionIndex];
        var ceiling = ShowroomSection.CeilingOf(part);
        var pillar = layout.Exhibits.WallPillars
            .Where(pillar => pillar.Variant == section.Variant && pillar.CeilingHeight == ceiling)
            .OrderBy(pillar => pillar.Position.X)
            .Skip(1)
            .First();
        var (x, z) = Level.ToGrid(pillar.Position.X, pillar.Position.Z + 0.01f);
        var world = layout.NewWorldAt(x, section.SouthRowOf(part), pillar.Position, studio.Balance);
        var south = ((section.SouthRowOf(part) + 1) * Level.CellSize) - 0.5f;
        world.Player.PlaceAt(new Vector3(pillar.Position.X + 1.5f, layout.Level.CellCenter(x, z).Y, south));
        PhotoStudio.Face(world.Player, pillar.Position + new Vector3(0f, Math.Min(ceiling * 0.45f, 2f), 0f));
        return world;
    }

    // Weapons whose card picture is photographed (issue #1345): scene name and weapon; the rifle has its own scene above.
    private static (string Name, WeaponKind Weapon)[] CardPictureWeapons() =>
    [
        ("equipment-axe", WeaponKind.HuntersAxe),
        ("equipment-blade", WeaponKind.SilverBlade),
        ("equipment-crossbow", WeaponKind.StakeCrossbow),
    ];

    private static IEnumerable<PhotoScene> EquipmentWeaponScenes() =>
        CardPictureWeapons().Select(entry => new PhotoScene(
            entry.Name,
            $"{entry.Weapon} lying in the showroom, 0.8 m away: its card on the left with the card picture of the weapon in the window (issue #1345).",
            studio => new PhotoSetup(BeforeEquipment(studio, piece => piece is WeaponPiece shown && shown.Weapon == entry.Weapon))));

    // One piece of each tier lying in the showroom, 0.8 m away: its glow and "[F] Take ..." in its colour (issue #317).
    // An item of the tier; a tier without one - or one ShownByItsWeapon - shows its weapon. Only tiers that hold
    // equipment - an empty one has nothing to show.
    private static IEnumerable<PhotoScene> EquipmentTierScenes()
    {
        foreach (var tier in ItemTiers.Filled)
        {
            var shown = ShowroomPieces.All.Where(piece => TierOf(piece) == tier)
                .OrderBy(piece => piece is ItemPiece == ShownByItsWeapon(tier) ? 1 : 0).First();
            var name = shown is ItemPiece item ? Items.Info(item.Item).Name : Weapons.Info(((WeaponPiece)shown).Weapon).Name;
            yield return new(
                $"equipment-{tier.ToString().ToLowerInvariant()}",
                $"{name} ({tier}) lying in the showroom, 0.8 m away: its glow in the colour of its tier and \"[F] Take ...\" in bone white (issues #317, #832).",
                studio => new PhotoSetup(BeforeEquipment(studio, piece => piece == shown)));
        }
    }

    // Legendary stays the floor photo of the whip (issue #1799); the Red Thread (issue #1830) has loot-prompt-legendary.
    // A method and not a field: a static field down here would still be empty when the list of scenes is built.
    private static bool ShownByItsWeapon(ItemTier tier) => tier is ItemTier.Legendary;

    // The tier of a piece of equipment in the showroom; null for every other exhibit.
    private static ItemTier? TierOf(ShowroomPiece piece) => piece switch
    {
        ItemPiece item => Items.Info(item.Item).Tier,
        WeaponPiece weapon => Weapons.Info(weapon.Weapon).Tier,
        _ => null,
    };

    // The showroom with a player 0.8 m south of the first piece that is `isPiece`, looking at it - close enough for F
    // (issue #317).
    internal static GameWorld BeforeEquipment(PhotoStudio studio, Func<ShowroomPiece, bool> isPiece, bool armed = true)
    {
        var layout = ShowroomLayout.Build();
        var placed = layout.Placed.First(place => isPiece(place.Piece));
        var spot = layout.Level.CellCenter(placed.X, placed.Z);
        var world = layout.NewWorldAt(placed.X, placed.Z + 1, spot, studio.Balance, armed);
        world.Player.PlaceAt(spot + new Vector3(0f, 0f, 0.8f));
        PhotoStudio.Face(world.Player, spot + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        return world;
    }

    // The showroom with a player `ahead` m in front of its ghoul and `aside` m to its side (by the way it looks - it
    // never moves there), looking at the middle of its shot body (issue #433).
    private static GameWorld BesideTheGhoul(PhotoStudio studio, float ahead, float aside)
    {
        var world = BeforeEquipment(studio, piece => piece is EnemyPiece { Enemy: ShowroomEnemy.Ghoul });
        var ghoul = world.Ghouls.First(ghoul => Vector3.Distance(ghoul.Position, world.Player.Position) < 1f);
        var side = new Vector3(ghoul.Facing.Z, 0f, -ghoul.Facing.X);
        world.Player.PlaceAt(ghoul.Position + (ghoul.Facing * ahead) + (side * aside));
        PhotoStudio.Face(world.Player, ghoul.Position + (ghoul.Facing * BodySizes.Ghoul.HeadForward / 2f) + new Vector3(0f, BodySizes.Ghoul.TorsoHeight / 2f, 0f));
        return world;
    }

    // The showroom with a player `distance` m in front of its crossbow skeleton in `stance` (it looks south, along +Z),
    // looking at its chest (issue #497).
    private static GameWorld BeforeCrossbowSkeleton(PhotoStudio studio, CrossbowSkeletonStance stance, float distance)
    {
        var world = BeforeEquipment(studio, piece => piece is CrossbowSkeletonPiece shown && shown.Stance == stance);
        var skeleton = world.Showroom!.CrossbowSkeletons.First(exhibit => exhibit.Stance == stance);
        world.Player.PlaceAt(skeleton.Position + (skeleton.Facing * distance));
        PhotoStudio.Face(world.Player, skeleton.Position + new Vector3(0f, CrossbowSkeletonLook.Height * 0.6f, 0f));
        return world;
    }

    // The showroom with a player `distance` m in front of its crypt warden in `stance` (it looks south, along +Z),
    // looking at its chest (issue #530).
    private static GameWorld BeforeCryptWarden(PhotoStudio studio, CryptWardenStance stance, float distance)
    {
        var world = BeforeEquipment(studio, piece => piece is CryptWardenPiece shown && shown.Stance == stance);
        var warden = world.Showroom!.CryptWardens.First(exhibit => exhibit.Stance == stance);
        world.Player.PlaceAt(warden.Position + (warden.Facing * distance));
        PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, CryptWardenLook.Height * 0.6f, 0f));
        return world;
    }

    // The showroom with a player `distance` m in front of its hunter (he looks south, along +Z), looking at his chest. The
    // showroom's ghoul and Gorm stand in other places, so for the picture they are set on his two sides (the world is the
    // photo's own copy; nothing of the layout changes) - the hunter next to a small and a large enemy (issue #948).
    private static GameWorld BesideTheHunter(PhotoStudio studio, float distance)
    {
        var world = BeforeEquipment(studio, piece => piece is HunterPiece);
        var hunter = world.Showroom!.Hunters[0];
        var side = new Vector3(hunter.Facing.Z, 0f, -hunter.Facing.X);
        var ghoul = world.Ghouls[0];
        ((IEnemy)ghoul).PlaceAt(hunter.Position + (side * 1.6f));
        ((IEnemy)world.Gorm!).PlaceAt(hunter.Position - (side * 3.0f));
        world.Player.PlaceAt(hunter.Position + (hunter.Facing * distance));
        PhotoStudio.Face(world.Player, hunter.Position + new Vector3(0f, HunterLook.Height * 0.55f, 0f));
        return world;
    }

    // The showroom with a player 3.5 m before the middle of the hunter's walk, looking at it at hip height (issue #1135).
    private static GameWorld BeforeTheHuntersPath(PhotoStudio studio)
    {
        var world = BeforeEquipment(studio, piece => piece is HunterPiece);
        var hunter = world.Showroom!.Hunters[0];
        var right = new Vector3(hunter.Facing.Z, 0f, -hunter.Facing.X);
        var middle = hunter.Position + (right * (ShowroomHunterCycle.WalkMetres / 2f));
        world.Player.PlaceAt(middle + (hunter.Facing * 3.5f));
        PhotoStudio.Face(world.Player, middle + new Vector3(0f, HunterLook.Height * 0.45f, 0f));
        return world;
    }

    // Ticks until the hunter is halfway through turning round: stand, quarter turn, walk, pause, half the half turn.
    private static int HuntersHalfTurn(PhotoStudio studio)
    {
        var walk = (ShowroomHunterCycle.Length(studio.Balance.Player) - ShowroomHunterCycle.StandTicks - (3 * ShowroomHunterCycle.TurnTicks) - (2 * ShowroomHunterCycle.PauseTicks)) / 2;
        return ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks + walk + ShowroomHunterCycle.PauseTicks + (ShowroomHunterCycle.TurnTicks / 2);
    }

    // Closed, half open and fully open, 6 m away in a bare hall (issue #245).
    private static PhotoScene[] DoorScenes(DoorKind kind, string name)
    {
        var file = $"door-{kind.ToString().ToLowerInvariant()}";
        return
        [
            new(file, $"A {name} 6 m away in a bare hall, closed (issue #245).",
                studio => new PhotoSetup(studio.DoorHall(kind))),
            new($"{file}-half", $"A {name} 6 m away, opened by the player, halfway through its swing (issue #245).",
                studio => new PhotoSetup(studio.DoorHall(kind, open: true)) { Ticks = 600, StopWhen = Swung(0.5f) }),
            new($"{file}-open", $"A {name} 6 m away, opened by the player and fully swung open (issue #245).",
                studio => new PhotoSetup(studio.DoorHall(kind, open: true)) { Ticks = 600, StopWhen = Swung(1f) }),
            new($"{file}-10m", $"A {name} 10 m away in a bare hall, closed: can its kind still be told apart (issue #245)?",
                studio => new PhotoSetup(studio.DoorHall(kind, cells: 5))),
        ];
    }

    // The iron door from the room behind it (issue #1574), 4 m away: only there its frame has the straight niche, and only
    // there its leaf swings - towards the camera here.
    private static PhotoScene[] IronDoorFromBehindScenes() =>
    [
        new("door-iron-behind", "A padlockless iron door from the treasure room's side, 4 m away, closed (issue #1574).",
            studio => new PhotoSetup(studio.DoorHall(DoorKind.Iron, fromBehind: true))),
        new("door-iron-behind-open", "A padlockless iron door from the treasure room's side, 4 m away, fully swung open into the straight niche (issue #1574).",
            studio => new PhotoSetup(studio.DoorHall(DoorKind.Iron, open: true, fromBehind: true)) { Ticks = 600, StopWhen = Swung(1f) }),
        new("door-iron-grate-behind", "A shut padlockless iron door from the treasure room's side, 4 m away, its grate all the way down: does it show beside the head of the leaf (issue #1574)?",
            studio => IronDoorBarred(studio)),
        new("door-level-iron", "An iron door as the generator placed it, from the corridor, closed (issue #1574).",
            studio => new PhotoSetup(studio.BeforeIronDoor(fromTreasureRoom: false, open: false))),
        new("door-level-iron-open", "The same iron door from the corridor, open into the treasure room (issue #1574).",
            studio => IronDoorOpen(studio, fromTreasureRoom: false)),
        new("door-level-iron-treasure", "The same iron door from the treasure room, closed: the straight niche (issue #1574).",
            studio => new PhotoSetup(studio.BeforeIronDoor(fromTreasureRoom: true, open: false))),
        new("door-level-iron-treasure-open", "The same iron door from the treasure room, open (issue #1574).",
            studio => IronDoorOpen(studio, fromTreasureRoom: true)),
    ];

    // The grate of the shut door falls on the first tick, as when a combat room behind it seals.
    private static PhotoSetup IronDoorBarred(PhotoStudio studio)
    {
        var world = studio.DoorHall(DoorKind.Iron, grate: true, fromBehind: true);
        var door = world.Doors[0];
        door.Bar();
        return new PhotoSetup(world) { Ticks = 600, StopWhen = _ => door.GrateHeight <= 0f };
    }

    private static PhotoSetup IronDoorOpen(PhotoStudio studio, bool fromTreasureRoom)
    {
        var world = studio.BeforeIronDoor(fromTreasureRoom, open: true);
        var door = world.Doors.Single(door => door.IsOpen);
        return new PhotoSetup(world) { Ticks = 600, StopWhen = _ => door.OpenFraction >= 1f };
    }

    // The boss portal in the level (issue #568): from 6 m on both sides, closed and open, slammed shut from inside the boss
    // room, and beside Gorm for its size. The antechamber from its entrance is room-antechamber.
    private static PhotoScene[] BossPortalScenes() =>
    [
        new("boss-portal-front-6m", "The boss portal from the antechamber, 6 m away, closed (issue #568).",
            studio => new PhotoSetup(studio.BeforeBossPortal(6f))),
        new("boss-portal-front-6m-open", "The boss portal from the antechamber, 6 m away, opened with F and swung all the way into the boss room (issue #568).",
            studio => new PhotoSetup(studio.BeforeBossPortal(6f, open: true))),
        new("boss-portal-back-6m", "The boss portal from inside the boss room, 6 m away, closed - barred at once as the room seals (issue #568).",
            studio => new PhotoSetup(studio.BeforeBossPortal(6f, fromBossRoom: true))),
        new("boss-portal-back-6m-open", "The boss portal from inside the boss room, 6 m away, open, in the tick the room seals and the slam begins (issue #568).",
            studio => new PhotoSetup(studio.BeforeBossPortal(6f, fromBossRoom: true, open: true))),
        new("boss-portal-barred", "The boss portal from inside the boss room, 6 m away, slammed shut and barred: no placeholder bars (issue #568).",
            studio => SlammedPortal(studio)),
        new("boss-portal-gorm", "The open boss portal from the antechamber, 8 m away, Gorm asleep 2 m behind it: the size (issue #568).",
            studio => new PhotoSetup(studio.BeforeBossPortal(8f, open: true, gormInDoorway: true))),
    ];

    // The arch of a door seen from below, the leaves half swung open (issues #730, #722): the arch springer, the stone
    // ledge where the arch begins, shows only from there - fully open leaves hide it, and at eye level there is no gap
    // in the underside (issue #714). The second scene is the same door with a portcullis hanging up: the grate itself is
    // not drawn then, but its guide ring is (PortcullisView draws it for every door with HasGrate), and it shows at the
    // springer - the two pictures differ there and only there.
    private static PhotoScene[] BelowTheArchScenes() =>
    [
        new("door-normal-open-below", "The arch of a wooden double door, leaves half open, seen from 1.5 m before its plane, looking up at the arch springer (issues #730, #722).",
            studio => BelowTheArch(studio, grate: false)),
        new("door-barred-open-below", "The arch of a wooden double door with a portcullis hanging up, leaves half open, seen from 1.5 m before its plane, looking up at the arch springer: the guide ring shows there (issues #730, #722).",
            studio => BelowTheArch(studio, grate: true)),
    ];

    /// <summary>How far before the door plane the player stands, in metres.</summary>
    public const float BelowTheArchDistance = 1.5f;

    /// <summary>How far the leaves have swung open when the picture is taken (1 = all the way).</summary>
    public const float BelowTheArchSwing = 0.5f;

    /// <summary>Where the camera looks, relative to the door's middle: at the arch springer, 0.9 m aside and 2 m up, in the plane.</summary>
    public static readonly Vector3 BelowTheArchTarget = new(0.9f, 2f, 0f);

    // The door hall with the door open (with a grate hanging up if `grate`), the player 1.5 m before its plane and looking at the arch springer.
    private static PhotoSetup BelowTheArch(PhotoStudio studio, bool grate)
    {
        var world = studio.DoorHall(DoorKind.Normal, open: true, grate: grate);
        var door = world.Doors.Single();
        var middle = (door.BoxMin + door.BoxMax) / 2f;
        world.Player.PlaceAt(new Vector3(middle.X, door.BoxMin.Y, middle.Z - BelowTheArchDistance));
        PhotoStudio.Face(world.Player, new Vector3(middle.X, door.BoxMin.Y, middle.Z) + BelowTheArchTarget);
        return new PhotoSetup(world) { Ticks = 600, StopWhen = Swung(BelowTheArchSwing) };
    }

    // The open portal from inside the boss room: the room seals on the first tick, the leaves slam shut; the picture is
    // taken in the tick they hit the stop and the door is barred - before Gorm's hook can pull the player away. Barred
    // means shut: the slam bars the door only at the hard stop (DoorSlam.IsShut), where the leaves stand closed.
    private static PhotoSetup SlammedPortal(PhotoStudio studio)
    {
        var world = studio.BeforeBossPortal(6f, fromBossRoom: true, open: true);
        var door = world.Doors.Single(door => door.Kind == DoorKind.Boss);
        return new PhotoSetup(world)
        {
            Ticks = world.Balance.Doors.BossCloseTicks,
            StopWhen = _ => door.IsBarred,
        };
    }

    // The cracked wall in the level, its plates in the stone of the walls around (issue #246): does it sit in the wall
    // without a seam, from near and far, at a flat angle, in every variant, turned, from inside - and how it breaks.
    private static PhotoScene[] CrackedWallScenes() =>
    [
        new("cracked-wall-2m", "The first cracked wall of level 0 from 2 m, outside the secret room (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(1))),
        new("cracked-wall-4m", "The first cracked wall of level 0 from 4 m (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(2))),
        new("cracked-wall-10m", "A cracked wall of level 0 from 10 m: does it still sit in the wall (issue #246)?",
            studio => new PhotoSetup(studio.BeforeCrackedWall(5))),
        new("cracked-wall-flat", "A cracked wall from 2 m out and 6 m along: its plate at a flat angle (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(1, along: 3))),
        new("cracked-wall-a-4m", "A cracked wall in wall variant A from 4 m (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(2, variant: TextureVariant.A))),
        new("cracked-wall-b-4m", "A cracked wall in wall variant B from 4 m (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(2, variant: TextureVariant.B))),
        new("cracked-wall-c-4m", "A cracked wall in wall variant C from 4 m (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(2, variant: TextureVariant.C))),
        new("cracked-wall-sideways-4m", "A cracked wall of an East/West door from 4 m: the plates turned a quarter (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(2, sideways: true))),
        new("cracked-wall-secret-4m", "A cracked wall from inside its secret room, 4 m away (issue #246).",
            studio => new PhotoSetup(studio.BeforeCrackedWall(2, fromSecretRoom: true))),
        new("cracked-wall-break", "A cracked wall 2 m away, broken from inside its secret room: the stone chunks in flight, 8 ticks after the blow (issue #246).",
            studio => Broken(studio, 8)),
        new("cracked-wall-break-dust", "The same wall 24 ticks after the blow: the cloud of dust at its densest, the stone chunks still in flight (issue #614).",
            studio => Broken(studio, 24)),
        new("cracked-wall-break-after", "The same wall 100 ticks after the blow: the dust gone, the stone chunks on the floor (issue #246).",
            studio => Broken(studio, 100)),
    ];

    // An arena with the player turned round to the wall behind them (3 m away, the figure out of sight), looking a little
    // down and to the side at it, so the bullet ends in the wall in the middle of the picture.
    private static GameWorld TurnedToBackWall(GameWorld world)
    {
        var eye = world.Player.EyePosition;
        PhotoStudio.Face(world.Player, new Vector3(eye.X + 0.5f, eye.Y - 0.4f, Level.CellSize));
        return world;
    }

    // A crate weapon chosen (slot), then straight on into the back wall until the player stands at it - its radius away.
    private static PhotoSetup AtWall(PhotoStudio studio, int slot) =>
        new(AllWeapons(TurnedToBackWall(studio.Arena('D', 2))))
        {
            Ticks = 120,
            Input = tick => PlayerInput.None with { Move = new Vector2(0f, 1f), SelectSlot = tick == 0 ? slot : null },
        };

    // The cracked wall 2 m before the player inside its secret room (no enemy gets in there to disturb the picture),
    // struck with a fully charged blade - held until charged, then let go - and `ticks` more ticks after it broke (the
    // room beyond it is cleared, see below).
    private static PhotoSetup Broken(PhotoStudio studio, int ticks)
    {
        var world = studio.BeforeCrackedWall(1, fromSecretRoom: true);

        // Issue #985: a wall of a room that still fights only crumbles. This picture is of one that falls at once, so the
        // room beyond it has no one left alive.
        foreach (var target in world.Targets.ToList())
        {
            target.TakeDamage(1_000_000, []);
        }

        var released = false;
        var afterBreak = 0;
        return new PhotoSetup(world)
        {
            Ticks = 600,
            Input = _ =>
            {
                released |= world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f };
                return PlayerInput.None with { Melee = !released };
            },
            StopWhen = run => run.Doors.Any(door => door.Kind == DoorKind.Cracked && door.IsOpen) && ++afterBreak >= ticks,
        };
    }

    // The combat room of room-combat, the player inside it 4 to 6 m before one of its doors with a grate (along its
    // passage, seeing it), looking at it: the room seals on the first tick as in the game, and the picture is taken once
    // that grate is all the way down (issue #558). `open`: the door open as the one the player came by, or closed (#572).
    private static PhotoSetup BarredDoor(PhotoStudio studio, bool open)
    {
        var world = studio.InRoom(RoomKind.Combat);
        var level = world.Level;
        var room = world.Rooms.Single(room => room.Cells.Contains(Level.ToGrid(world.Player.Position.X, world.Player.Position.Z)));
        var eye = new Vector3(0f, BodySizes.Player.EyeHeight, 0f);
        var (door, place) = room.DoorIds
            .Select(id => world.Doors[id])
            .Where(door => door.HasGrate)
            .SelectMany(door => new[] { 2, 3, -2, -3 }.Select(step => (door, cell: door.Side is RoomSide.East or RoomSide.West
                ? (X: door.X + step, Z: door.Z)
                : (X: door.X, Z: door.Z + step))))
            .First(pair => room.Cells.Contains(pair.cell) && !level[pair.cell.X, pair.cell.Z].IsSolid
                && LineOfSight.IsClear(level, level.CellCenter(pair.cell.X, pair.cell.Z) + eye, FaceOf(pair.door, level.CellCenter(pair.cell.X, pair.cell.Z))));
        world.Player.PlaceAt(level.CellCenter(place.X, place.Z));
        PhotoStudio.Face(world.Player, (door.BoxMin + door.BoxMax) / 2f);

        // As the door the player came in by: open, its leaves swung away - so the grate is seen, not the closed leaves.
        if (open)
        {
            door.Open(world.Player.Position);
        }

        return new PhotoSetup(world)
        {
            Ticks = 600,
            StopWhen = _ => door.IsBarred && door.GrateHeight <= 0f && (!open || door.OpenFraction >= 1f),
        };
    }

    // The middle of the door's face towards `from`, just outside its cell - a closed door's cell counts as wall.
    private static Vector3 FaceOf(Door door, Vector3 from)
    {
        var middle = (door.BoxMin + door.BoxMax) / 2f;
        return middle + (Vector3.Normalize((from - middle) with { Y = 0f }) * ((Level.CellSize / 2f) + 0.05f));
    }

    private static Func<GameWorld, bool> Swung(float fraction) => world => world.Doors[0].OpenFraction >= fraction;

    // The start room, one pistol round fired, then R: the picture is taken when the reload has come <paramref name="share"/>
    // of the way (issue #370).
    private static PhotoSetup ReloadingPistol(PhotoStudio studio, float share)
    {
        const int ReloadAt = 10;
        var world = studio.StartRun();
        var reload = SimulationClock.SecondsToTicks(world.Balance.Pistol.ReloadTime);
        return new PhotoSetup(world)
        {
            Ticks = ReloadAt + 1 + (int)MathF.Round(reload * share),
            Input = tick => PlayerInput.None with { Shoot = tick == 0, Reload = tick == ReloadAt },
        };
    }

    // The club held until fully charged, then let go; stops at the height of the swing, as many ticks after it
    // started as the quick swing in club-swing-full.
    private static PhotoSetup ChargedClubSwing(PhotoStudio studio) => ChargedSwing(ClubInHand(studio.Arena('G', 10)), 7);

    // Charges fully, lets go and stops `framesAfter` ticks after the swing.
    internal static PhotoSetup ChargedSwing(GameWorld world, int framesAfter)
    {
        var released = false;
        return new PhotoSetup(world)
        {
            Ticks = 600,
            Input = _ =>
            {
                released |= world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f };
                return PlayerInput.None with { Melee = !released };
            },
            StopWhen = TicksAfter<MeleeSwung>(framesAfter),
        };
    }

    // Stops <paramref name="ticks"/> ticks after the first event of type T (issue #370: the edge effects need the
    // event during the ticks, not before). One counter per built scene.
    internal static Func<GameWorld, bool> TicksAfter<T>(int ticks)
        where T : GameEvent
    {
        int? seen = null;
        return world =>
        {
            if (seen is null && world.Events.OfType<T>().Any())
            {
                seen = 0;
            }
            else if (seen is not null)
            {
                seen++;
            }

            return seen >= ticks;
        };
    }

    // Just under the share of the life at which the dark red edge shows (issue #370).
    private static GameWorld LowLife(GameWorld world)
    {
        var player = world.Player;
        var left = Math.Max(1, (int)(player.MaxHealth * ScreenEffects.LowLifeShare) - 1);
        player.TakeDamage(player.MaxHealth - left, new List<GameEvent>());
        return world;
    }

    // Every ghoul down to its last health point, so the first shot that hits kills (issue #1551: a single head shot no
    // longer kills a fresh ghoul).
    private static GameWorld NearDeath(GameWorld world)
    {
        foreach (var ghoul in world.Ghouls)
        {
            ghoul.TakeDamage(ghoul.Health - 1, new List<GameEvent>());
        }

        return world;
    }

    // One experience point short of the next level: the next ghoul shot dead brings the level up (issue #370).
    private static GameWorld OneShortOfLevel(GameWorld world)
    {
        world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience - 1, new List<GameEvent>());
        return world;
    }

    // In front of the rifle in the showroom (the "[F] Take" prompt), consecrated for a minute, one level up whose boon
    // waits: with the pistol fired empty, every HUD text shows at the same time (issue #340).
    private static GameWorld AllHudTexts(PhotoStudio studio)
    {
        var world = BeforeEquipment(studio, piece => piece is WeaponPiece { Weapon: WeaponKind.Rifle }, armed: false);
        world.Player.Consecrate(60f);
        world.Player.AddExperience(world.Player.ExperienceToNextLevel, new List<GameEvent>());
        return world;
    }

    // Five level ups, each time the offered boon chosen least so far (the same seed, the same boons), then a few hits taken - so
    // the map page shows changed values and several boons (issue #347).
    private static GameWorld WithBoons(GameWorld world)
    {
        var player = world.Player;
        for (var i = 0; i < 5; i++)
        {
            player.AddExperience(player.ExperienceToNextLevel - player.Experience, new List<GameEvent>());
            player.Choose(player.CurrentOffer.MinBy(player.BoonCount), new List<GameEvent>());
        }

        player.TakeDamage(player.MaxHealth / 3, new List<GameEvent>());
        return world;
    }

    // A run some rooms in (issue #369): three items, silver and a key, a quarter of the life gone.
    private static GameWorld Equipped(GameWorld world)
    {
        var player = world.Player;
        player.Take(ItemKind.IronFlask);
        player.Take(ItemKind.HuntersEye);
        player.Take(ItemKind.Leech);
        player.AddSilver(85);
        player.AddKeys(1);
        player.TakeDamage(player.MaxHealth / 4, new List<GameEvent>());
        return world;
    }

    // The six items whose pictures came last (issue #381) and the Red Thread (issue #1830); more than fit show as "+N".
    private static GameWorld NewItems(GameWorld world)
    {
        ItemKind[] items = [ItemKind.HuntersBoots, ItemKind.SilverRosary, ItemKind.QuickdrawHolster, ItemKind.BladeParry, ItemKind.Leech, ItemKind.AshenHeart, ItemKind.RedThread];
        foreach (var item in items)
        {
            world.Player.Take(item);
        }

        return world;
    }

    // Every item, some of them more than once (issue #976) - a run finds each only once, --give can give more.
    private static GameWorld ManyItems(GameWorld world)
    {
        ItemKind[] again = [ItemKind.IronFlask, ItemKind.Leech, ItemKind.IronFlask];
        foreach (var item in Enum.GetValues<ItemKind>().Concat(again))
        {
            world.Player.Take(item);
        }

        return world;
    }

    // One level up whose boon waits (issue #369).
    private static GameWorld LevelUp(GameWorld world)
    {
        world.Player.AddExperience(world.Player.ExperienceToNextLevel, new List<GameEvent>());
        return world;
    }

    // Level ups up to the first skill point (issue #502), each time the first boon on offer chosen - nothing waits.
    private static GameWorld FirstSkillPoint(GameWorld world)
    {
        var player = world.Player;
        while (player.SkillPoints == 0 && player.ExperienceToNextLevel > 0 && player.Level < 100)
        {
            player.AddExperience(player.ExperienceToNextLevel - player.Experience, new List<GameEvent>());
            while (player.CurrentOffer.Count > 0)
            {
                player.Choose(player.CurrentOffer[0], new List<GameEvent>());
            }
        }

        return world;
    }

    // Level ups up to the given level, each time the first boon on offer chosen - nothing waits (issue #1326).
    private static GameWorld AtLevel(GameWorld world, int level)
    {
        var player = world.Player;
        while (player.Level < level)
        {
            player.AddExperience(player.ExperienceToNextLevel - player.Experience, new List<GameEvent>());
            while (player.CurrentOffer.Count > 0)
            {
                player.Choose(player.CurrentOffer[0], new List<GameEvent>());
            }
        }

        return world;
    }

    // A quarter of his health gone, still in phase 1.
    private static GameWorld QuarterOfGorm(GameWorld world)
    {
        var gorm = world.Gorm!;
        gorm.TakeDamage(gorm.MaxHealth / 4, new List<GameEvent>());
        return world;
    }

    private static GameWorld ClubInHand(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.Club);
        return world;
    }

    private static GameWorld AxeInHand(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.HuntersAxe);
        return world;
    }

    internal static GameWorld AllWeapons(GameWorld world)
    {
        world.Player.EquipMelee(WeaponKind.Club);
        world.Player.Equip(1, WeaponKind.Rifle);
        world.Player.Equip(2, WeaponKind.Blunderbuss);
        return world;
    }

    private static GameWorld AllWeaponsWithTheWhip(GameWorld world)
    {
        AllWeapons(world).Player.EquipMelee(WeaponKind.Whip);
        return world;
    }

    // Issue #1253: phase 2, the first charge, the player running across so that he runs past into the wall; the world is
    // ticked until `crashed` holds, then the player stands 7 m from him on the open side, looking at him.
    private static PhotoSetup GormCrashed(PhotoStudio studio, Func<GameWorld, bool> crashed)
    {
        var world = HalfHealth(studio.Arena('T', 14, RoomTemplate.RoomCeilingHeight));
        var across = PlayerInput.None with { Move = new Vector2(1f, 0f) };
        for (var tick = 0; tick < 3000 && !crashed(world); tick++)
        {
            world.Tick(world.Gorm!.State == GormState.Charging ? across : PlayerInput.None);
        }

        if (!crashed(world))
        {
            throw new InvalidOperationException("Gorm's charge never ended on the wall - the crash photo would show something else.");
        }

        var gorm = world.Gorm!;
        world.Player.PlaceAt(gorm.Position - (gorm.Facing * 7f));
        PhotoStudio.Face(world.Player, gorm.Position + new Vector3(0f, 1.5f, 0f));
        return new PhotoSetup(world) { Ticks = 1 };
    }

    // Phase 2 in his boss room until a hammer blow has shaken the stones loose and the first has come this far (issue #1045); the
    // player then turns to the way that shows most of the zones (a hammer blow brings them down all round him).
    private static PhotoSetup GormStones(PhotoStudio studio, float progress)
    {
        var world = HalfHealth(studio.BeforeGorm(7f));
        var gorm = world.Gorm!;
        for (var tick = 0; tick < 3000 && !gorm.Stones.Any(stone => stone.Progress >= progress); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var stones = gorm.Stones.ToList();
        if (stones.Count == 0 || stones.Max(stone => stone.Progress) < progress)
        {
            throw new InvalidOperationException("Gorm never shook stones loose - the stone photo would show something else.");
        }

        var player = world.Player.Position;
        var best = Enumerable.Range(0, 36)
            .Select(step => new Vector3(MathF.Cos(step * MathF.PI / 18f), 0f, MathF.Sin(step * MathF.PI / 18f)))
            .MaxBy(direction => stones.Count(stone => IsInView(player, direction, stone.At)));
        PhotoStudio.Face(world.Player, player + (best * 6f) + new Vector3(0f, 0.4f, 0f));
        return new PhotoSetup(world) { Ticks = 1 };
    }

    // Within 30 degrees of the way the player looks and at least 2.5 m away, so the zone lies on the floor in front of him.
    private static bool IsInView(Vector3 player, Vector3 direction, Vector3 stone)
    {
        var to = new Vector3(stone.X - player.X, 0f, stone.Z - player.Z);
        var distance = to.Length();
        return distance >= 2.5f && Vector3.Dot(to / distance, direction) >= MathF.Cos(MathF.PI / 6f);
    }

    // Half his health gone (as by the player's hits) and Gorm roars into phase 2 - as on the drop of the boss music
    // (issue #1226), without waiting the 16 s of its riser.
    private static GameWorld HalfHealth(GameWorld world)
    {
        var gorm = world.Gorm!;
        var events = new List<GameEvent>();
        gorm.TakeDamage(gorm.MaxHealth / 2, events);
        gorm.BeginPhase2(events);
        return world;
    }

    // Every ranged place taken, so a ranged weapon from the floor can only swap (issue #1576).
    private static GameWorld NoRoom(GameWorld world)
    {
        world.Player.Equip(1, WeaponKind.Blunderbuss);
        world.Player.Equip(2, WeaponKind.StakeCrossbow);
        return world;
    }
}
