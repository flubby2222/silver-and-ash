using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Showroom;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Every motion scene in one place (issue #286). A new clip is one more entry here: a name, what it shows and how the
/// <see cref="PhotoStudio"/> builds it - the same building blocks as the photo scenes, with a fixed input for every
/// tick. See docs/foto-skript.md.
/// </summary>
public static class MotionScenes
{
    // Ticks of stillness before something happens and after it is over: the clip starts and ends at rest.
    private const int Rest = 12;

    // Ticks a clip of Gorm's death shows him alive before he is killed.
    private const int DeathAt = 0;

    // The smoke clips (issue #853): the player moves for this many ticks after the shot; a quarter turn is this many mouse pixels.
    private const int SmokeMoveTicks = 30;
    private const int WallTurnTicks = 10;      // the quarter turn to the side wall of the hall (issue #853)
    private const int WallShotTick = 140;      // the player has walked into the wall by then
    private const float QuarterTurnPixels = MathF.PI / 2f / ControlSettings.MouseSensitivity;

    /// <summary>All clips, in the order <c>--clip all</c> takes them.</summary>
    public static IReadOnlyList<MotionScene> All { get; } =
    [
        new("blade-charge", "The silver blade held until fully charged, trembling a while, let go: the full swing and back to rest.",
            studio =>
            {
                // Held from tick 12 until a third of a second past the full charge, then let go.
                var held = SimulationClock.SecondsToTicks(studio.Balance.Blade.ChargeTime) + 20;
                return new PhotoSetup(studio.Arena('D', 10))
                {
                    Ticks = Rest + held + 50,
                    Input = tick => PlayerInput.None with { Melee = tick >= Rest && tick < Rest + held },
                };
            }),
        new("blade-quick", "A quick blade swing: pressed for one tick, the swing out and back to rest.",
            studio => new PhotoSetup(studio.Arena('D', 10))
            {
                Ticks = Rest + 50,
                Input = tick => PlayerInput.None with { Melee = tick == Rest },
            }),
        new("pistol-shot", "One pistol shot: the kick, hammer and muzzle flash, and the pistol settling again.",
            studio => new PhotoSetup(studio.Arena('D', 10))
            {
                Ticks = Rest + 50,
                Input = tick => PlayerInput.None with { Shoot = tick == Rest },
            }),
        new("pistol-shot-consecrated", "One pistol shot while consecrated: the muzzle blast in its pale cold colours.",
            studio => new PhotoSetup(Consecrated(studio.Arena('D', 10)))
            {
                Ticks = Rest + 50,
                Input = tick => PlayerInput.None with { Shoot = tick == Rest },
            }),
        new("pistol-shot-walk", "A pistol shot, then thirty ticks of walking forward: the smoke stays standing where it was left.",
            studio => new PhotoSetup(studio.Arena('D', 10))
            {
                Ticks = Rest + 50,
                Input = tick => PlayerInput.None with
                {
                    Shoot = tick == Rest,
                    Move = tick > Rest && tick <= Rest + SmokeMoveTicks ? Vector2.UnitY : Vector2.Zero,
                },
            }),
        new("rifle-rest-walk", "The rifle chosen and held at rest while walking forward and turning a quarter to the right: the bob and the sway on the long weapon (issue #859).",
            studio => LongWeaponRestWalk(studio, WeaponKind.Rifle, 1)),
        new("blunderbuss-rest-walk", "The blunderbuss chosen and held at rest while walking forward and turning a quarter to the right: the bob and the sway on the long weapon (issue #859).",
            studio => LongWeaponRestWalk(studio, WeaponKind.Blunderbuss, 2)),
        new("rifle-shot", "One rifle shot: the kick of 12 ticks, the muzzle blast and smoke, and the rifle at rest again (issue #878).",
            studio => LongWeaponShot(studio, WeaponKind.Rifle, 1, false)),
        new("blunderbuss-shot", "One blunderbuss shot: the kick of 30 ticks swinging a little past rest, the muzzle blast and smoke (issue #878).",
            studio => LongWeaponShot(studio, WeaponKind.Blunderbuss, 2, false)),
        new("rifle-shot-consecrated", "One rifle shot while consecrated: the pale shimmer of the rifle and the blast in its cold colours (issue #878).",
            studio => LongWeaponShot(studio, WeaponKind.Rifle, 1, true)),
        new("blunderbuss-shot-consecrated", "One blunderbuss shot while consecrated: the pale shimmer of the blunderbuss and the blast in its cold colours (issue #878).",
            studio => LongWeaponShot(studio, WeaponKind.Blunderbuss, 2, true)),
        new("rifle-reload", "The rifle fired once and reloaded (R), from the key to the full magazine: the muzzle lowered, the chamber opened, four rounds pushed in, the chamber shut and cocked (issue #926).",
            studio => LongWeaponReloadClip(studio, WeaponKind.Rifle, 1)),
        new("blunderbuss-reload", "The blunderbuss fired once and reloaded (R): the muzzle lifted, the ramrod driven home with two pushes, the hammer cocked (issue #926).",
            studio => LongWeaponReloadClip(studio, WeaponKind.Blunderbuss, 2)),
        new("pistol-shot-turn", "A pistol shot, then a sidestep and a quarter turn to the right over thirty ticks: the smoke stays where it was left.",
            studio =>
            {
                var world = studio.Arena('D', 10);
                return new PhotoSetup(world)
                {
                    Ticks = Rest + 50,
                    Input = tick =>
                    {
                        // The view turns as in the game: once a frame, outside the tick (Player.Look).
                        if (tick > Rest && tick <= Rest + SmokeMoveTicks)
                        {
                            world.Player.Look(PlayerInput.None with { Look = new Vector2(QuarterTurnPixels / SmokeMoveTicks, 0f) });
                        }

                        return PlayerInput.None with
                        {
                            Shoot = tick == Rest,
                            Move = tick > Rest && tick <= Rest + (SmokeMoveTicks * 2 / 3) ? Vector2.UnitX : Vector2.Zero,
                        };
                    },
                };
            }),
        new("pistol-shot-wall", "The player turns to the side wall, walks into it and fires with the nose at the wall: the smoke stands in front of the wall.",
            studio =>
            {
                var world = studio.Arena('D', 10);
                return new PhotoSetup(world)
                {
                    Ticks = WallShotTick + 50,
                    Input = tick =>
                    {
                        if (tick >= 1 && tick <= WallTurnTicks)
                        {
                            world.Player.Look(PlayerInput.None with { Look = new Vector2(QuarterTurnPixels / WallTurnTicks, 0f) });
                        }

                        return PlayerInput.None with
                        {
                            Shoot = tick == WallShotTick,
                            Move = tick > WallTurnTicks && tick < WallShotTick ? Vector2.UnitY : Vector2.Zero,
                        };
                    },
                };
            }),
        new("strike-wall-close", "A shot from 0.35 m straight at the wall: the spark strike and the hole (issue #858).",
            studio => StrikeShot(studio, quarterTurns: 1f, pitch: 0f, walkFirst: true, strafe: false), FrameEvery: 1),
        new("strike-oblique", "A shot at the side wall at an angle of 45 degrees from the middle of the hall: the strike lies on the wall, not in the air (issue #858).",
            studio => StrikeShot(studio, quarterTurns: 0.5f, pitch: 0f, walkFirst: false, strafe: false), FrameEvery: 1),
        new("strike-corner", "A shot into the corner of the front wall and the side wall, 0.06 m from the corner (issue #858).",
            studio => StrikeShot(studio, quarterTurns: 0.45f, pitch: 0f, walkFirst: true, strafe: true, walkTicks: 110), FrameEvery: 1),
        new("strike-floor", "A shot down at the floor at 45 degrees (issue #858).",
            studio => StrikeShot(studio, quarterTurns: 0f, pitch: 0.5f, walkFirst: false, strafe: false), FrameEvery: 1),
        new("strike-ceiling", "A shot up at the ceiling at 45 degrees (issue #858).",
            studio => StrikeShot(studio, quarterTurns: 0f, pitch: -0.5f, walkFirst: false, strafe: false), FrameEvery: 1),
        new("pistol-reload", "The pistol reloaded (R) with one round gone, from the key to the full magazine.",
            studio =>
            {
                var reload = SimulationClock.SecondsToTicks(studio.Balance.Pistol.ReloadTime);
                return new PhotoSetup(OneRoundFired(studio.Arena('D', 10)))
                {
                    Ticks = Rest + reload + 30,
                    Input = tick => PlayerInput.None with { Reload = tick == Rest },
                };
            }),
        new("pistol-shot-in-swing", "A pistol shot while the blade swings: both hands move at once.",
            studio => new PhotoSetup(studio.Arena('D', 10))
            {
                Ticks = Rest + 50,
                Input = tick => PlayerInput.None with { Melee = tick == Rest, Shoot = tick == Rest + 4 },
            }),
        new("pistol-reload-in-swing", "The pistol reloaded (R) and the blade swung in the middle of it.",
            studio =>
            {
                var reload = SimulationClock.SecondsToTicks(studio.Balance.Pistol.ReloadTime);
                return new PhotoSetup(OneRoundFired(studio.Arena('D', 10)))
                {
                    Ticks = Rest + reload + 30,
                    Input = tick => PlayerInput.None with { Reload = tick == Rest, Melee = tick == Rest + 30 },
                };
            }),
        new("pistol-reload-cancelled", "The pistol reloaded (R), the rifle chosen (2) half way through (the reload stops), the pistol chosen again (1).",
            studio =>
            {
                var world = OneRoundFired(studio.Arena('D', 10));
                world.Player.Equip(1, WeaponKind.Rifle);
                return new PhotoSetup(world)
                {
                    Ticks = Rest + 100,
                    Input = tick => PlayerInput.None with
                    {
                        Reload = tick == Rest,
                        SelectSlot = tick == Rest + 40 ? 1 : tick == Rest + 70 ? 0 : null,
                    },
                };
            }),
        new("rifle-reload-to-pistol", "The rifle chosen (2) and fired, reloaded (R), the pistol chosen (1) half way through: the pistol must not show the reload.",
            studio =>
            {
                var world = studio.Arena('D', 10);
                world.Player.Equip(1, WeaponKind.Rifle);
                world.Tick(PlayerInput.None with { SelectSlot = 1 });
                OneRoundFired(world);
                return new PhotoSetup(world)
                {
                    Ticks = Rest + 90,
                    Input = tick => PlayerInput.None with
                    {
                        Reload = tick == Rest,
                        SelectSlot = tick == Rest + 40 ? 0 : null,
                    },
                };
            }),
        Death("gorm-death", "Gorm dies standing: he drops to his knees and falls onto his face, the club flies off to his left (issue #1530).",
            _ => true),
        Death("gorm-death-front", "The same as a player before him sees it, 6 m away: he comes down towards the player (issue #1530).",
            _ => true, fromBefore: true),
        Death("gorm-death-hammer", "Gorm dies with his hammer raised over his head: from there into the same fall without a jump (issue #1530).",
            gorm => gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.85f }),
        Slam("gorm-slam", 8, TextureVariant.A, "close"),
        Slam("gorm-slam-far", 14, TextureVariant.A, "from afar, just outside its reach"),
        Slam("gorm-slam-far-b", 14, TextureVariant.B, "from afar on floor B"),
        Slam("gorm-slam-far-c", 14, TextureVariant.C, "from afar on floor C, the cobbles (in the game never in a boss room)"),
        DoorOpening("door-normal-opening", DoorKind.Normal, "A wooden double door 6 m away, seen from the front"),
        DoorOpening("door-boss-opening", DoorKind.Boss, "The boss door 6 m away, seen from the front"),
        new("stairs-rising", "The spiral staircase rising in the boss room after Gorm's death, seen from 6 m: the whole rise until it stands and its lamp is lit (issue #300).",
            studio => new PhotoSetup(studio.AfterGorm(6f))
            {
                Ticks = SimulationClock.SecondsToTicks(studio.Balance.Gorm.StairsRiseTime) + 40,
            }),
        .. StairsScenes.Clips(),
        new("column-breaking", "The breaking column of the showroom from 6 m: it stands at Z2, breaks, falls apart in its dust and lies as Z3 (issue #601).",
            BeforeBreakingColumn, FrameEvery: 3),
        ThrowingKnivesScenes.Ricochet(),
        .. LootShimmerScenes.Clips(),
        .. CrossbowSkeletonScenes.Clips(),
        .. CryptWardenDeathScenes.Clips(),
        .. CryptWardenSummonScenes.Clips(),
        .. CryptWardenWoundScenes.Clips(),
        new("chest-reveal-common-clip", "The whole reveal of a Common piece out of an open chest 2.4 m away: the flashing models, the one strike, the piece rising (issue #1339).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Common, 0)) { Ticks = ChestReveal.TotalTicks(ItemTier.Common) + 20 }),
        new("chest-reveal-vampiric-clip", "The whole reveal of a Vampiric piece out of an open chest 2.4 m away: the flashing models, the five strikes with their rays, the piece rising (issue #1339).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Vampiric, 0)) { Ticks = ChestReveal.TotalTicks(ItemTier.Vampiric) + 20 }),
        new("chest-first-find-clip", "The whole reveal of an Epic piece found for the first time, out of an open chest 2.4 m away: the black models flash, the black piece rises with cracks, bursts into splinters and shows in its colour (issue #1312).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Epic, 0)) { FirstFind = true, Ticks = ChestReveal.TotalTicks(ItemTier.Epic) + 70 }),
        new("chest-first-find-weapon-clip", "The whole reveal of a Rare weapon (the rifle) found for the first time: the black weapon rises with cracks on its surface, its shell bursts into nine fragments that fly away and fall, and it shows in its colour (issue #1312).",
            studio => new PhotoSetup(studio.ChestRevealing(ItemTier.Rare, 0, Equipment.Of(WeaponKind.Rifle))) { FirstFind = true, Ticks = ChestReveal.TotalTicks(ItemTier.Rare) + 70 }),
        ThrowingKnivesScenes.Straight(),
        ThrowingKnivesScenes.Across(),
        ThrowingKnivesScenes.StraightNear(),
        ThrowingKnivesScenes.AcrossNear(),
        ThrowingKnivesScenes.AtRunningGhoul(),
        ThrowingKnivesScenes.Hand(),
        ThrowingKnivesScenes.EarlyReload(),
        ThrowingKnivesScenes.BrokenOffReload(),
        .. KnifeSeatScenes.Clips(),
        .. WeaponPictureScenes.Clips(),
        new("ghoul-burn-2s", "A ghoul 8 m away set alight by a Cleansing Flame, the whole fire (4 s) and three ticks after: the flames beat in their five frames, the sparks rise, and with the last tick the flames and the tint are gone (issue #889).",
            studio =>
            {
                var world = studio.Arena('G', 8);
                world.ApplyStatus(world.Ghouls[0], StatusKind.CleansingFlame, world.Player);
                return new PhotoSetup(world) { Ticks = SimulationClock.SecondsToTicks(studio.Balance.StatusEffects.CleansingFlame.Seconds) + 3 };
            }),
        new("gorm-burn-2s", "Gorm 8 m away set alight by a Cleansing Flame, the whole fire and a little after (issue #889).",
            studio =>
            {
                var world = studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight);
                world.ApplyStatus(world.Gorm!, StatusKind.CleansingFlame, world.Player);
                return new PhotoSetup(world) { Ticks = SimulationClock.SecondsToTicks(studio.Balance.StatusEffects.CleansingFlame.Seconds) + 3 };
            }),
        new("ghoul-marked-3s", "A ghoul 8 m away marked, the whole mark and three ticks after: the stripes of the ring wander round the figure, and with the last tick the ring is gone (issue #890).",
            studio =>
            {
                // A mark of 3 s, shorter than the game's: the clip only has to show the ring wander and go.
                var short3s = studio.Balance with
                {
                    StatusEffects = studio.Balance.StatusEffects with { Marked = studio.Balance.StatusEffects.Marked with { Seconds = 3f } },
                };
                var world = studio.Arena('G', 8, balance: short3s);
                world.ApplyStatus(world.Ghouls[0], StatusKind.Marked, world.Player);
                return new PhotoSetup(world) { Ticks = world.Ghouls[0].Status.Get(StatusKind.Marked)!.Value.TicksLeft + 3 };
            }),
        new("ghoul-leech-1s", "A ghoul 4 m away with a Leech on it for the whole of its time (1.5 s) and three ticks after: the beads run down the thread, the drops fall, and with the last tick the tint and the ring are gone (issue #890).",
            studio =>
            {
                var world = studio.Arena('G', 4);
                world.Ghouls[0].Status.Apply(StatusKind.Leech, PhotoScenes.LeechPhotoTicks, world.Player.Id);
                return new PhotoSetup(world) { Ticks = PhotoScenes.LeechPhotoTicks + 3 };
            }),
        BatSpitClip("bat-spit-5m", 5),
        BatSpitClip("bat-spit-8m", 8),
        .. CombatFeedbackScenes.Clips(),
        .. WeaponEffectScenes.Clips(),
        .. DamageNumberScenes.Clips(),
        .. PropScenes.Clips(),
        .. CounterScenes.Clips(),
        .. StaggerScenes.Clips(),
        .. GhoulLeapScenes.Clips(),
        EarthRoomScenes.WalkIn(),
        EarthRoomScenes.BreakAndWalkIn(),
        .. GhoulCrowdScenes.Clips(),
        .. CandleScenes.Clips(),
        .. TeleporterScenes.Clips(),
        .. HallPropScenes.Clips(),
        .. WellScenes.Clips(),
    ];

    /// <summary>The clip called <paramref name="name"/>, or null.</summary>
    public static MotionScene? Find(string name) => All.FirstOrDefault(scene => scene.Name == name);

    // Gorm's hammer blow and its shock wave (issue #299) in a hall as high as his boss room: Gorm left to fight until
    // he has nearly wound up a hammer blow, then the player put `metres` away from him (behind him if the hall has room
    // there, otherwise in front), looking at him. The clip shows the blow and the wave running out over the floor.
    // The warning before a bat spits and the shot (issue #1482), one picture per tick. The bat is held where it
    // appeared, so its figure can be compared from tick to tick; the clip begins Rest ticks before the warning.
    private static MotionScene BatSpitClip(string name, int metres) =>
        new(name, $"A bat {metres} m away wraps itself in its wings before it spits, rips them open with the shot and beats on; the bolt flies at the player (issue #1482).",
            studio =>
            {
                // A hall is cut in whole cells: the player then steps to the asked distance.
                var world = studio.Arena('B', metres + (metres % (int)Level.CellSize));
                var bat = world.Bats[0];
                var place = bat.Position;
                var back = world.Player.Position - place with { Y = world.Player.Position.Y };
                world.Player.PlaceAt((place with { Y = world.Player.Position.Y }) + (Vector3.Normalize(back) * metres));
                PhotoStudio.Face(world.Player, place + new Vector3(0f, BodySizes.Bat.Height / 2f, 0f));
                var warning = SimulationClock.SecondsToTicks(studio.Balance.Bat.SpitWindUpTime);
                var quiet = SimulationClock.SecondsToTicks(studio.Balance.Bat.SpitInterval) - warning - Rest;
                for (var tick = 0; tick < quiet; tick++)
                {
                    ((IEnemy)bat).PlaceAt(place);
                    world.Tick(PlayerInput.None);
                }

                return new PhotoSetup(world)
                {
                    Ticks = Rest + warning + 40,
                    Input = _ =>
                    {
                        ((IEnemy)bat).PlaceAt(place);
                        return PlayerInput.None;
                    },
                };
            },
            FrameEvery: 1);

    // Gorm's death (issue #1530): left to fight until `when` holds, then the player put 7 m to his left side (or 6 m
    // before him) and Gorm killed in the first tick: he has no tick left to turn after the player.
    private static MotionScene Death(string name, string what, Func<Gorm, bool> when, bool fromBefore = false) =>
        new(name, what,
            studio =>
            {
                var world = studio.Arena('T', 8, RoomTemplate.RoomCeilingHeight);
                var gorm = world.Gorm!;
                for (var tick = 0; tick < 3000 && !when(gorm); tick++)
                {
                    world.Tick(PlayerInput.None);
                }

                var left = new Vector3(gorm.Facing.Z, 0f, -gorm.Facing.X);
                var middle = gorm.Position + (gorm.Facing * 1.5f);
                var place = middle + (left * 7f);
                if (world.Level.CellAt(place).IsSolid)
                {
                    place = middle - (left * 7f);
                }

                if (fromBefore)
                {
                    place = gorm.Position + (gorm.Facing * 6f);
                }

                world.Player.PlaceAt(place with { Y = 0f });
                PhotoStudio.Face(world.Player, middle + new Vector3(0f, fromBefore ? 0.5f : 1f, 0f));
                return new PhotoSetup(world)
                {
                    Ticks = DeathAt + SimulationClock.SecondsToTicks(GormCorpse.FallSeconds) + 30,
                    Input = tick =>
                    {
                        if (tick == DeathAt)
                        {
                            gorm.TakeDamage(gorm.Health, []);
                        }

                        return PlayerInput.None;
                    },
                };
            });

    private static MotionScene Slam(string name, int metres, TextureVariant floor, string what) =>
        new(name, $"Gorm's hammer blow and the shock wave over the floor, {what} ({metres} m away).",
            studio =>
            {
                var world = studio.Arena('T', metres, RoomTemplate.RoomCeilingHeight, floor);
                for (var tick = 0; tick < 3000 && !(world.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.85f }); tick++)
                {
                    world.Tick(PlayerInput.None);
                }

                var gorm = world.Gorm!;
                var behind = gorm.Position.Z - metres >= 2f;
                world.Player.PlaceAt(new Vector3(gorm.Position.X, 0f, behind ? gorm.Position.Z - metres : gorm.Position.Z + metres));
                PhotoStudio.Face(world.Player, gorm.Position + new Vector3(0f, 1.5f, 0f));
                return new PhotoSetup(world) { Ticks = 120 };
            });

    // The showroom's breaking column (issue #601) from 6 m, from inside the hall north of the line it falls along (the
    // passage in the south has a lower ceiling that would cut off its top), past the hall's middle column; in full
    // height, without hands or titles. From a few ticks before the break of its loop (ShowroomColumnCycle; a scene's
    // world starts at tick 0) until its dust has settled.
    private static PhotoSetup BeforeBreakingColumn(PhotoStudio studio)
    {
        var layout = ShowroomLayout.Build();
        var column = layout.Exhibits.Columns.First(column => column.Stage == ColumnStage.Falling);
        var target = column.Position + new Vector3(2f, 2.6f, 0f);
        var (x, z) = Level.ToGrid(column.Position.X, column.Position.Z);
        var world = layout.NewWorldAt(x, z, target, studio.Balance);
        world.Player.PlaceAt(column.Position + new Vector3(2.5f, 0f, 5.5f));
        PhotoStudio.Face(world.Player, target);
        return new PhotoSetup(world) { Ticks = ShowroomColumnCycle.StandTicks - 6 + ColumnDust.Ticks, ShowsOnlyTheWorld = true };
    }

    // The door of `kind` opened by the player (F, as in the game, before the first tick - see PhotoStudio.DoorHall):
    // its whole swing and a little rest after it.
    private static MotionScene DoorOpening(string name, DoorKind kind, string what) =>
        new(name, $"{what}, opened (F): its whole swing until it stands open.",
            studio => new PhotoSetup(studio.DoorHall(kind, open: true))
            {
                Ticks = SimulationClock.SecondsToTicks(studio.Balance.Doors.OpenTime(kind)) + 30,
            });

    // Consecrated for a minute, so the next shot is a holy one (issue #853).
    private static GameWorld Consecrated(GameWorld world)
    {
        world.Player.Consecrate(60f);
        return world;
    }

    // A long weapon chosen, ready for a moment and fired once (issue #878); consecrated for a minute if asked, so the shot is
    // a holy one and the weapon shimmers.
    private static PhotoSetup LongWeaponShot(PhotoStudio studio, WeaponKind kind, int slot, bool consecrated)
    {
        var world = studio.Arena('D', 10);
        world.Player.Equip(slot, kind);
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        if (consecrated)
        {
            Consecrated(world);
        }

        return new PhotoSetup(world)
        {
            Ticks = Rest + 60,
            Input = tick => PlayerInput.None with { Shoot = tick == Rest },
        };
    }

    // A long weapon chosen, fired once and reloaded (issue #926): the whole reload and a half second after it.
    private static PhotoSetup LongWeaponReloadClip(PhotoStudio studio, WeaponKind kind, int slot)
    {
        var world = studio.Arena('D', 10);
        world.Player.Equip(slot, kind);
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        OneRoundFired(world);
        var reload = SimulationClock.SecondsToTicks(world.Player.Ranged.Kind == WeaponKind.Rifle ? studio.Balance.Rifle.ReloadTime : studio.Balance.Blunderbuss.ReloadTime);
        return new PhotoSetup(world)
        {
            Ticks = Rest + reload + 30,
            Input = tick => PlayerInput.None with { Reload = tick == Rest },
        };
    }

    // A long weapon chosen and left at rest while the player walks forward and turns a quarter to the right over sixty ticks
    // (issue #859): the view turns as in the game, once a frame, outside the tick (Player.Look).
    private static PhotoSetup LongWeaponRestWalk(PhotoStudio studio, WeaponKind kind, int slot)
    {
        var world = studio.Arena('D', 10);
        world.Player.Equip(slot, kind);
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        const int walkTicks = 60;
        return new PhotoSetup(world)
        {
            Ticks = Rest + walkTicks + 20,
            Input = tick =>
            {
                var walking = tick > Rest && tick <= Rest + walkTicks;
                if (walking)
                {
                    world.Player.Look(PlayerInput.None with { Look = new Vector2(QuarterTurnPixels / walkTicks, 0f) });
                }

                return PlayerInput.None with { Move = walking ? Vector2.UnitY : Vector2.Zero };
            },
        };
    }

    // One shot at stone for the strike clips (issue #858): the view is turned and pitched first (fractions of a quarter turn;
    // positive pitch looks down), the player may walk to the front wall and sidestep into the corner so that the body stops
    // 0.35 m from the stone, and then fires once.
    private static PhotoSetup StrikeShot(PhotoStudio studio, float quarterTurns, float pitch, bool walkFirst, bool strafe, int walkTicks = 130)
    {
        var world = studio.Arena('D', 10);
        const int turnTicks = 10;
        var walkEnd = walkFirst ? turnTicks + walkTicks : turnTicks;
        var strafeEnd = strafe ? walkEnd + walkTicks : walkEnd;
        var shotTick = strafeEnd + 20;
        var turnFirst = quarterTurns >= 0.99f;   // straight at the side wall: turn before walking, as in the smoke clip
        return new PhotoSetup(world)
        {
            Ticks = shotTick + 50,
            Input = tick =>
            {
                // A quarter turn comes before the walk when the wall is the side wall; the corner clip walks first, then turns.
                var turnAt = turnFirst || !walkFirst ? 1 : strafeEnd + 1;
                if (tick >= turnAt && tick < turnAt + turnTicks)
                {
                    world.Player.Look(PlayerInput.None with { Look = new Vector2(QuarterTurnPixels * quarterTurns / turnTicks, QuarterTurnPixels * pitch / turnTicks) });
                }

                var walking = tick > (turnFirst ? turnTicks : 0) && tick <= walkEnd && walkFirst;
                var sidestep = strafe && tick > walkEnd && tick <= strafeEnd;
                return PlayerInput.None with
                {
                    Shoot = tick == shotTick,
                    Move = walking ? Vector2.UnitY : (sidestep ? Vector2.UnitX : Vector2.Zero),
                };
            },
        };
    }

    // One shot fired and the half second after it gone by before the clip begins: the magazine has room for a round,
    // so R reloads, and the pistol stands still again. The game never sees this shot - it happened before the scene.
    private static GameWorld OneRoundFired(GameWorld world)
    {
        world.Tick(PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 30; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        if (world.Player.Ranged.Magazine.Rounds >= world.Player.Ranged.Magazine.Size)
        {
            throw new InvalidOperationException("The pistol did not fire before the reload clip.");
        }

        return world;
    }
}
