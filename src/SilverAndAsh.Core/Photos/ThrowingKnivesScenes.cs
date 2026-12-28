using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The throwing knives (issues #821, #1459): the hand with three, two, one and no knife, the throw, a knife in flight,
/// a knife in a dummy and in Gorm and knives in the stone from 3 m, the reload and the HUD. A knife is thrown on tick 0;
/// the next ones follow as soon as the weapon lets them (<see cref="ThrowEvery"/>). The pictures "at rest" wait until the
/// throw's movement is over (<see cref="KnifeHandMotion.WaitTicks"/>).
/// </summary>
internal static class ThrowingKnivesScenes
{
    private const int DummyMetres = 8;

    // The hall's wall behind the player is this far from them (the player's cell is the third of the hall).
    private const float WallMetres = 3f;

    // Ticks after the last throw at which a picture "at rest" is taken: the wait of the game's balance and a few more.
    private const int Settled = (int)KnifeHandMotion.WaitTicks + 10;

    public static PhotoScene[] All() =>
    [
        new("knives-rest-3", "The throwing knives in hand, all three: one held by its blade between thumb and forefinger, two between the other fingers (issue #1459).",
            studio => new PhotoSetup(KnivesInHand(studio.Arena('D', DummyMetres)))),
        new("knives-rest-2", "The throwing knives after the first throw, at rest: the next knife is held, one stands between the other fingers (issue #1459).",
            studio => Thrown(KnivesInHand(studio.Arena('D', DummyMetres)), 1, Settled)),
        new("knives-rest-1", "The throwing knives after the second throw, at rest: the last knife is held, the other fingers are empty (issue #1459).",
            studio => Thrown(KnivesInHand(studio.Arena('D', DummyMetres)), 2, Settled)),
        new("knives-rest-0", "The throwing knives after the third throw: nothing left, the hand open and lower (issue #1459).",
            studio => Thrown(KnivesInHand(studio.Arena('D', DummyMetres)), ThrowingKnivesPose.Count, Settled)),
        new("knives-throw", "The throwing knives six ticks into a throw: the hand turned forward out of the wrist, the thrown knife already out of it (issue #1459).",
            studio => Thrown(KnivesInHand(studio.Arena('D', DummyMetres)), 1, 6)),
        new("knives-flight", "A thrown knife in flight, the tick after it left the hand, tumbling towards a dummy 8 m away (issue #821).",
            studio => Thrown(KnivesInHand(studio.Arena('D', DummyMetres)), 1, 1)),
        new("knives-dummy-3m", "A throwing knife in a dummy, seen from 3 m, the handle towards the thrower; a second one would fell the dummy (issue #821).",
            studio => Thrown(Before(studio, 'D'), 1, Settled)),
        new("knives-gorm-3m", "A throwing knife in Gorm 3 m away, a few ticks after it hit: the knife goes with the body. A ghoul falls to one knife and takes it with it (issue #821).",
            studio => Thrown(Before(studio, 'T', RoomTemplate.RoomCeilingHeight), 1, 10)),
        new("knives-stone-3m", "Three throwing knives in the wall, seen from 3 m: the hand empty, the handles hang a little (issue #821). For this picture they do not glance off first (issue #822).",
            studio => Thrown(BeforeWall(studio), ThrowingKnivesPose.Count, Settled)),
        new("knives-stone-8m", "Three throwing knives in the wall, seen from 8 m: still to be found at that distance (issue #831). As in knives-stone-3m they do not glance off first.",
            studio => Thrown(BeforeWall(studio, FarWallMetres), ThrowingKnivesPose.Count, Settled)),
        new("knives-reload-down", "The throwing knives in the reload, a fifth of the way: the empty hand is down out of the picture (issue #1459).",
            studio => Reloading(studio, 0.2f)),
        new("knives-reload-up", "The throwing knives in the reload, four fifths of the way: the hand is back with three knives (issue #1459).",
            studio => Reloading(studio, 0.8f)),
        new("hud-knives", "Like hud-weapons, but the throwing knives in hand: their icon, a small picture of the knife (issue #821).",
            studio => new PhotoSetup(KnivesInHand(PhotoScenes.AllWeapons(studio.StartRun())))),
    ];

    // The wall of knives-stone-8m is this far from the player.
    private const float FarWallMetres = 8f;

    // Ticks of stillness before the throw of the clip, and after its knife has stuck.
    private const int Rest = 12;
    private const int Afterwards = 40;

    // Where the knife of the clip ends: in the wall, so far from the side wall and so high above the floor.
    private const float StuckFromSideWall = 0.9f;
    private const float StuckHeight = 0.9f;

    // The way of the clip is built for this many ricochets: floor, side wall, and the wall ahead keeps the knife.
    private const int ClipRicochets = 2;

    /// <summary>
    /// The clip of a knife that glances off twice (issue #822): the player stands in a corner of the hall, 3 m from
    /// either wall, and throws at the floor before it. The knife glances off the floor and off the side wall, and the
    /// wall ahead - the third stone - keeps it. All of it happens within 4 m, in view. The throw aims at the picture the
    /// place in the wall has behind the side wall and under the floor. A picture after every tick: the knife flies half
    /// a metre in one. Speed and range are the game's; the number of ricochets is the clip's own
    /// (<see cref="ClipRicochets"/>), like the none of <see cref="BeforeWall"/>, so the way stays in the picture when
    /// the balancing changes the game's number.
    /// </summary>
    public static MotionScene Ricochet() =>
        new("knives-ricochet", "A throwing knife thrown at the floor in a corner of the hall glances off the floor and off the side wall and sticks in the wall 3 m ahead (issue #822).",
            studio =>
            {
                var twice = studio.Balance with { KnifeFlight = studio.Balance.KnifeFlight with { Ricochets = ClipRicochets } };
                var world = KnivesInHand(studio.Arena('D', DummyMetres, balance: twice));
                var player = world.Player;
                var ahead = Vector3.Normalize(player.Position - world.Targets.Single().Body.Position) with { Y = 0f };
                var aside = new Vector3(-ahead.Z, 0f, ahead.X);

                // Into the corner: as far from the side wall as the wall behind the start is away.
                var toSideWall = Raycast.AgainstLevel(world.Level, player.EyePosition, aside, world.Level.Width * Level.CellSize)!.Value.Distance;
                player.PlaceAt(player.Position + (aside * (toSideWall - WallMetres)));

                var eye = player.EyePosition;
                var picture = eye + (ahead * WallMetres) + (aside * (WallMetres + StuckFromSideWall));
                picture.Y = -StuckHeight;
                PhotoStudio.Face(player, picture);
                var flight = (int)MathF.Ceiling(Vector3.Distance(eye, picture) / (world.Balance.KnifeFlight.Speed * SimulationClock.SecondsPerTick));
                return new PhotoSetup(world)
                {
                    Ticks = Rest + flight + Afterwards,
                    Input = tick => PlayerInput.None with { Shoot = tick == Rest },
                };
            },
            FrameEvery: 1);

    /// <summary>
    /// The clip of a straight throw (issue #831): a knife thrown at a dummy 8 m away, with everything the game has - the
    /// knife comes out of the hand, its trail behind it, and sticks in the dummy.
    /// </summary>
    public static MotionScene Straight() =>
        new("knives-throw-8m", "A throwing knife thrown straight at a dummy 8 m away: out of the hand, its pale trail behind it, until it sticks (issue #831).",
            studio => StraightAt(studio, DummyMetres));

    // The dummy of the near throw stands this far away.
    private const int NearDummyMetres = 2;

    /// <summary>
    /// The clip of a near throw (issue #831): the same throw at a dummy 2 m away, a picture after every tick. The
    /// knife is in the air for a few ticks only - and must arrive in the dummy without a step to the side.
    /// </summary>
    public static MotionScene StraightNear() =>
        new("knives-throw-2m", "A throwing knife thrown straight at a dummy 2 m away: out of the hand and into the dummy within a few ticks, without a step to the side (issue #831).",
            studio => StraightAt(studio, NearDummyMetres),
            FrameEvery: 1);

    // The clip of the hand: ticks of its throws, of R, of the throw broken off by the pistol, of the way back to the knives.
    private static readonly int[] HandThrows = [40, 110, 180, 400];
    private const int HandReload = 250;
    private const int HandToPistol = 408;
    private const int HandToKnives = 450;
    private const int HandEnd = 560;

    /// <summary>
    /// The clip of the hand (issue #1459): rest, three throws, the empty hand, the reload, a throw broken off by drawing the
    /// pistol, and the knives drawn again while they are not ready yet.
    /// </summary>
    public static MotionScene Hand() =>
        new("knives-hand", "The hand with the throwing knives: rest, three throws until it is empty, the reload, then a throw broken off by drawing the pistol and the knives drawn again (issue #1459).",
            studio =>
            {
                var world = KnivesInHand(studio.Arena('D', DummyMetres));
                world.Player.Equip(1, WeaponKind.Pistol);
                return new PhotoSetup(world)
                {
                    Ticks = HandEnd,
                    Input = tick => PlayerInput.None with
                    {
                        Shoot = HandThrows.Contains(tick),
                        Reload = tick == HandReload,
                        SelectSlot = tick == HandToPistol ? 1 : tick == HandToKnives ? 0 : null,
                    },
                };
            });

    // The clip of the early reload: R in the worst tick - the hand on its way down for the next knife - and right after the throw.
    private static readonly int[] EarlyThrows = [40, 230];
    private static readonly int[] EarlyReloads = [60, 236];
    private const int EarlyEnd = 390;

    /// <summary>The clip of a reload pressed right after a throw (issue #1459): the new knives come only when the hand is out of sight.</summary>
    public static MotionScene EarlyReload() =>
        new("knives-early-reload", "The hand with the throwing knives: a throw and R a third of a second later, then a throw and R at once: no knife appears in the picture (issue #1459).",
            studio => new PhotoSetup(KnivesInHand(studio.Arena('D', DummyMetres)))
            {
                Ticks = EarlyEnd,
                Input = tick => PlayerInput.None with { Shoot = EarlyThrows.Contains(tick), Reload = EarlyReloads.Contains(tick) },
            });

    // The clip of the reloads broken off: the throws, then R and the dodge after it, by turns to the left and to the right.
    private static readonly int[] BrokenOffThrows = [30, 100];
    private static readonly int[] BrokenOffReloads = [190, 330, 480, 523];
    private static readonly int[] BrokenOffDodges = [230, 400, 520];
    private const int BrokenOffEnd = 660;

    /// <summary>
    /// The clip of a reload broken off by a dodge (issue #1751): 40 ticks after R, 70 ticks after R, and 40 ticks after R with R
    /// again 3 ticks later. The hand goes below the picture with the new knives and comes up with the ones that are left.
    /// </summary>
    public static MotionScene BrokenOffReload() =>
        new("knives-broken-off-reload", "The hand with one throwing knife left: a reload broken off by a dodge after 40 ticks, one after 70 ticks, and one after 40 ticks with R again 3 ticks later: no knife vanishes in the picture (issue #1751).",
            studio => new PhotoSetup(KnivesInHand(studio.Arena('D', DummyMetres)))
            {
                Ticks = BrokenOffEnd,
                Input = tick => PlayerInput.None with
                {
                    Shoot = BrokenOffThrows.Contains(tick),
                    Reload = BrokenOffReloads.Contains(tick),
                    Dash = BrokenOffDodges.Contains(tick),
                    Move = BrokenOffDodges.Contains(tick) ? new Vector2(tick == BrokenOffDodges[1] ? 1f : -1f, 0f) : Vector2.Zero,
                },
            });

    private static PhotoSetup StraightAt(PhotoStudio studio, int metres)
    {
        var world = KnivesInHand(studio.Arena('D', metres));
        var flight = (int)MathF.Ceiling(metres / (world.Balance.KnifeFlight.Speed * SimulationClock.SecondsPerTick));
        return new PhotoSetup(world)
        {
            Ticks = Rest + flight + Afterwards,
            Input = tick => PlayerInput.None with { Shoot = tick == Rest },
        };
    }

    // The ghoul of the clip with a moving target starts this far away and is thrown at when it has come this near.
    private const int GhoulMetres = 10;
    private const float ThrowAtGhoulMetres = 3.5f;

    /// <summary>
    /// The clip of a throw at a moving target (issue #842): a ghoul runs at the player, who keeps it in view and throws
    /// when it is 3.5 m away. The ghoul runs into the knife, so the knife sticks sooner than it would in a ghoul standing
    /// still - and must arrive in it without a swing to the side in its last tick. A picture after every tick.
    /// </summary>
    public static MotionScene AtRunningGhoul() =>
        new("knives-throw-running-ghoul", "A throwing knife thrown at a ghoul that runs at the player, 3.5 m away: the ghoul runs into the knife, which arrives without a swing to the side (issue #842).",
            studio =>
            {
                var world = KnivesInHand(studio.Arena('G', GhoulMetres));
                var ghoul = world.Targets.Single();
                var approach = SimulationClock.SecondsToTicks((GhoulMetres - ThrowAtGhoulMetres) / world.Balance.Ghoul.Speed);
                var thrown = false;
                return new PhotoSetup(world)
                {
                    Ticks = approach + Rest + Afterwards,
                    Input = _ =>
                    {
                        if (thrown)
                        {
                            return PlayerInput.None;
                        }

                        // The player follows the ghoul with the view until the knife is out of the hand.
                        var body = ghoul.Body;
                        PhotoStudio.Face(world.Player, body.Position + new Vector3(0f, body.Height * 0.6f, 0f));
                        thrown = Vector3.Distance(world.Player.Position, body.Position) <= ThrowAtGhoulMetres;
                        return PlayerInput.None with { Shoot = thrown };
                    },
                };
            },
            FrameEvery: 1);

    // The clip "across": the side wall is this far to the left of the player, the wall ahead this far before them, and
    // the knife ends in it this far to the right of the player and this far below their eyes.
    private const float AcrossSideWall = 2f;
    private const float AcrossWallAhead = 5.5f;
    private const float AcrossStuckRight = 0.5f;

    // The near ricochet: the same throw with both walls much nearer - the knife meets the side wall after just under 2 m,
    // and the wall ahead is still near enough to the middle of the picture to be seen.
    private const float NearSideWall = 1f;
    private const float NearWallAhead = 4f;
    private const float AcrossStuckBelowEyes = 0.5f;

    // The way of that clip is built for one ricochet: the side wall, and the wall ahead keeps the knife.
    private const int AcrossRicochets = 1;

    /// <summary>
    /// The clip of a knife whose whole way crosses the picture (issue #831): the player stands 2 m beside the side wall
    /// and 5.5 m before the wall ahead and throws at the side wall, about 40 degrees to the left. The knife glances off
    /// it in the middle of the picture, flies across to the right and sticks in the wall ahead - knife and trail are
    /// seen from the side, the trail bends at the wall. The view does not move. Speed and range are the game's; the
    /// number of ricochets is the clip's own (<see cref="AcrossRicochets"/>), as in <see cref="Ricochet"/>.
    /// </summary>
    public static MotionScene Across() =>
        new("knives-ricochet-across", "A throwing knife thrown at the side wall 2 m to the left glances off in the middle of the picture, flies across it to the right and sticks in the wall ahead: the whole way with its trail, seen from the side (issue #831).",
            studio => OffTheSideWall(studio, AcrossSideWall, AcrossWallAhead));

    /// <summary>
    /// The clip of a near ricochet (issue #831): the throw of <see cref="Across"/> with the side wall 1 m beside the
    /// player and the wall ahead 4 m before them, a picture after every tick. The knife meets the side wall after
    /// just under 2 m, in the middle of the picture - and must be drawn into that point without a step to the side.
    /// </summary>
    public static MotionScene AcrossNear() =>
        new("knives-ricochet-near", "A throwing knife thrown at the side wall 1 m to the left glances off just under 2 m away, in the middle of the picture, and sticks in the wall ahead: into the wall and out of it without a step to the side (issue #831).",
            studio => OffTheSideWall(studio, NearSideWall, NearWallAhead),
            FrameEvery: 1);

    // The player `sideWall` metres beside the side wall to their left and `wallAhead` metres before the wall ahead,
    // throwing at the side wall so that the knife glances off it and ends in the wall ahead.
    private static PhotoSetup OffTheSideWall(PhotoStudio studio, float sideWall, float wallAhead)
    {
        var once = studio.Balance with { KnifeFlight = studio.Balance.KnifeFlight with { Ricochets = AcrossRicochets } };
        var world = KnivesInHand(studio.Arena('D', DummyMetres, balance: once));
        var player = world.Player;
        var ahead = Vector3.Normalize(player.Position - world.Targets.Single().Body.Position) with { Y = 0f };
        var left = new Vector3(ahead.Z, 0f, -ahead.X);

        var toSideWall = Raycast.AgainstLevel(world.Level, player.EyePosition, left, world.Level.Width * Level.CellSize)!.Value.Distance;
        player.PlaceAt(player.Position + (left * (toSideWall - sideWall)) - (ahead * (wallAhead - WallMetres)));

        // The throw aims at the picture the place in the wall ahead has behind the side wall.
        var eye = player.EyePosition;
        var picture = eye + (ahead * wallAhead) + (left * ((2f * sideWall) + AcrossStuckRight)) - new Vector3(0f, AcrossStuckBelowEyes, 0f);
        PhotoStudio.Face(player, picture);
        var flight = (int)MathF.Ceiling(Vector3.Distance(eye, picture) / (world.Balance.KnifeFlight.Speed * SimulationClock.SecondsPerTick));
        return new PhotoSetup(world)
        {
            Ticks = Rest + flight + Afterwards,
            Input = tick => PlayerInput.None with { Shoot = tick == Rest },
        };
    }

    // Ticks from one throw to the next: the weapon's cooldown and two ticks of room.
    private static int ThrowEvery(GameWorld world) => SimulationClock.SecondsToTicks(world.Balance.ThrowingKnives.Cooldown) + 2;

    // `throws` knives thrown one after the other, the view a little further to the right before each new one; the
    // picture is taken `after` ticks after the last one was pressed.
    private static PhotoSetup Thrown(GameWorld world, int throws, int after)
    {
        var every = ThrowEvery(world);
        var last = (throws - 1) * every;
        return new PhotoSetup(world)
        {
            Ticks = last + after + 1,
            Input = tick =>
            {
                // The view turns as in the game: once a frame, outside the tick (Player.Look).
                if (tick > 0 && tick <= last && tick % every == every / 2)
                {
                    world.Player.Look(PlayerInput.None with { Look = Aside });
                }

                return PlayerInput.None with { Shoot = tick <= last && tick % every == 0 };
            },
        };
    }

    // The mouse movement between two throws: about 3 degrees to the right, so the knives do not stick in one point.
    private static readonly Vector2 Aside = new(0.05f / ControlSettings.MouseSensitivity, 0f);

    // All three thrown, then R: the picture is taken when the reload has come `share` of the way.
    private static PhotoSetup Reloading(PhotoStudio studio, float share)
    {
        var world = KnivesInHand(studio.Arena('D', DummyMetres));
        var every = ThrowEvery(world);
        var reloadAt = ((ThrowingKnivesPose.Count - 1) * every) + Settled;
        var reload = SimulationClock.SecondsToTicks(world.Balance.ThrowingKnives.ReloadTime);
        return new PhotoSetup(world)
        {
            Ticks = reloadAt + 1 + (int)MathF.Round(reload * share),
            Input = tick => PlayerInput.None with { Shoot = tick < reloadAt && tick % every == 0, Reload = tick == reloadAt },
        };
    }

    // The bare hall with `figure` 3 m in front of the player: it stands 4 m away, the player steps 1 m towards it.
    private static GameWorld Before(PhotoStudio studio, char figure, float ceiling = Cell.DefaultCeilingHeight)
    {
        var world = KnivesInHand(studio.Arena(figure, 4, ceiling));
        var target = world.Targets.Single();
        var player = world.Player;
        var towards = Vector3.Normalize(target.Body.Position - player.Position) with { Y = 0f };
        player.PlaceAt(player.Position + (towards * (4f - WallMetres)));
        PhotoStudio.Face(player, target.Body.Position + new Vector3(0f, target.Body.Height * 0.6f, 0f));
        return world;
    }

    // The bare hall, the player turned round to the wall behind them - 3 m away, or stepped back from it until it is
    // `metres` away -, looking at it a little below eye height.
    // The knives of this world stick in the first stone: with the game's ricochets (issue #822) none would end in the
    // wall the picture is taken of.
    private static GameWorld BeforeWall(PhotoStudio studio, float metres = WallMetres)
    {
        var firstStoneKeeps = studio.Balance with { KnifeFlight = studio.Balance.KnifeFlight with { Ricochets = 0 } };
        var world = KnivesInHand(studio.Arena('D', DummyMetres, balance: firstStoneKeeps));
        var player = world.Player;
        var away = Vector3.Normalize(player.Position - world.Targets.Single().Body.Position) with { Y = 0f };
        player.PlaceAt(player.Position - (away * (metres - WallMetres)));
        PhotoStudio.Face(player, player.Position + (away * metres) + new Vector3(-0.1f, 1.35f, 0f));
        return world;
    }

    private static GameWorld KnivesInHand(GameWorld world)
    {
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        return world;
    }
}
