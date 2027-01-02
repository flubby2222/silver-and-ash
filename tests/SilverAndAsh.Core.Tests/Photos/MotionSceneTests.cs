using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

public class MotionSceneTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static PhotoStudio Studio() => new(Templates, Balance.Default);

    private static MotionScene Scene(string name) => MotionScenes.Find(name)!;

    public static TheoryData<string> SceneNames()
    {
        var names = new TheoryData<string>();
        foreach (var scene in MotionScenes.All)
        {
            names.Add(scene.Name);
        }

        return names;
    }

    [Theory]
    [InlineData("bat-spit-5m", 5)]
    [InlineData("bat-spit-8m", 8)]
    public void The_bat_clips_show_one_warning_from_before_it_and_its_shot(string name, int metres)
    {
        // Issue #1482: the clip shows the bat at rest, the whole warning, the shot and the way back.
        var scene = MotionScenes.All.Single(scene => scene.Name == name);
        var setup = scene.Build(Studio());
        var world = setup.World;
        var bat = world.Bats.Single();
        var away = Vector3.Distance(bat.Position with { Y = 0f }, world.Player.Position with { Y = 0f });
        var warnings = new List<int>();
        var shots = new List<int>();
        var tick = 0;

        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            tick++;
            warnings.AddRange(world.Events.OfType<BatSpitWindUp>().Select(_ => tick));
            shots.AddRange(world.Events.OfType<BatSpat>().Select(_ => tick));
        });

        Assert.Equal(1, scene.FrameEvery);
        Assert.Equal(metres, away, 0.5f);
        var warned = Assert.Single(warnings);
        var shot = Assert.Single(shots);
        Assert.InRange(warned, 6, 18);
        Assert.Equal(SimulationClock.SecondsToTicks(Balance.Default.Bat.SpitWindUpTime), shot - warned);
        Assert.True(setup.Ticks >= shot + BatCloakPose.EndTick - BatCloakPose.ShotTick, "The clip ends before the bat is back in its beat.");
        Assert.False(world.Player.IsDead);
    }

    // What one picture depends on in the Core: the tick, the events the game read since the last picture (they drive
    // swing, recoil and sounds in the views) and the state of the player, the weapons, the targets, the doors and
    // Gorm's attack with its shock wave.
    private static List<string> Filmed(MotionScene scene)
    {
        var setup = scene.Build(Studio());
        var world = setup.World;
        var events = new List<string>();
        var frames = new List<string>();
        setup.Film(
            scene.FrameEvery,
            frame: tick =>
            {
                var player = world.Player;
                var magazine = player.Ranged.Magazine;
                frames.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{tick}|{player.Position}|{player.View.Forward}|{player.MeleeCharge.IsCharging}|{player.MeleeCharge.Fraction}"
                    + $"|{player.MeleeCooldown.RemainingFraction}|{magazine.Rounds}|{magazine.ReloadProgress}"
                    + $"|{string.Join(";", world.Targets.Select(target => target.Body.Position))}"
                    + $"|{string.Join(";", world.Doors.Select(door => door.OpenFraction))}"
                    + $"|{world.Gorm?.State}|{world.Gorm?.StateProgress}|{world.Gorm?.Shockwave}"
                    + $"|{string.Join(";", events)}"));
                events.Clear();
            },
            afterTick: () => events.AddRange(world.Events.Select(e => e.ToString())));
        return frames;
    }

    // On how many pictures a knife is in the air that flies along `way`, at the least: it is in the air after every
    // tick of its flight but the last one, and every `frameEvery`-th tick is a picture. From the game's speed - a faster
    // knife is on fewer pictures, a slower one on more.
    private static int PicturesInFlight(int frameEvery, params Vector3[] way)
    {
        var ticks = (int)MathF.Ceiling(FlightTrail.LengthOf(way) / (Balance.Default.KnifeFlight.Speed * SimulationClock.SecondsPerTick));
        return (ticks - 1) / frameEvery;
    }

    [Fact]
    public void Every_clip_the_issue_asks_for_is_there()
    {
        string[] wanted = ["blade-charge", "blade-quick", "pistol-shot", "pistol-shot-consecrated", "pistol-shot-walk", "pistol-shot-turn", "pistol-shot-wall", "strike-wall-close", "strike-oblique", "strike-corner", "strike-floor", "strike-ceiling", "pistol-reload", "door-normal-opening", "door-boss-opening",
            "pistol-shot-in-swing", "pistol-reload-in-swing", "pistol-reload-cancelled", "rifle-reload-to-pistol", "rifle-rest-walk", "blunderbuss-rest-walk",
            "rifle-shot", "blunderbuss-shot", "rifle-shot-consecrated", "blunderbuss-shot-consecrated", // issue #878
            "rifle-reload", "blunderbuss-reload", // issue #926
            "gorm-death", "gorm-death-front", "gorm-death-hammer", // issue #1530
            "gorm-slam", "gorm-slam-far", "gorm-slam-far-b", "gorm-slam-far-c", "stairs-rising", "column-breaking",
            "stairs-climbed", // issue #1813
            "knives-ricochet", // issue #822
            "crossbow-skeleton-fight",
            "loot-shimmer-near", "loot-shimmer-far", "loot-shimmer-melee-turn", "loot-shimmer-pistol-crossbow-turn", "loot-shimmer-all-weapons-turn", "chest-reveal-common-clip", "chest-reveal-vampiric-clip", "chest-first-find-clip", "chest-first-find-weapon-clip",
            "knives-throw-8m", "knives-ricochet-across", "knives-throw-2m", "knives-ricochet-near", // issue #831
            "weapon-pictures-hud-turn", "weapon-pictures-inventory-turn", // issue #838
            "knives-throw-running-ghoul", // issue #842
            "knives-hand", "knives-early-reload", // issue #1459
            "knives-broken-off-reload", // issue #1751
            "knives-in-ghoul-near", "knives-in-strong-ghoul-near", "knives-in-bat-near", "knives-in-skeleton-near", "knives-in-warden-near", "knives-in-gorm-near",
            "knives-in-ghoul-view", "knives-in-bat-view", "knives-in-warden-view", // issue #1875
            "knives-in-ghoul-deadly-near", "knives-in-bat-deadly-near", "knives-in-ghoul-deadly-view", "knives-in-bat-deadly-view",
            "ghoul-burn-2s", "gorm-burn-2s", // issue #889
            "ghoul-marked-3s", "ghoul-leech-1s", // issue #890
            "bat-spit-5m", "bat-spit-8m", // issue #1482
            "crypt-warden-death", "crypt-warden-death-side", "crypt-warden-death-far", "crypt-warden-death-wall",
            "crypt-warden-death-column", "crypt-warden-death-blow", "crypt-warden-death-ring", // issue #1546
            "crypt-warden-summon", "crypt-warden-summon-stunned", "crypt-warden-summon-rising", "crypt-warden-summon-fight", // issue #1567
            "crypt-warden-wound-far", "crypt-warden-wound-near", "crypt-warden-wound-call", "crypt-warden-wound-hits", "crypt-warden-wound-front", "crypt-warden-wound-death", // issue #1802
            "counter-ghoul", "counter-strong-ghoul", "counter-warden", "counter-bat", "counter-whip-wall",
            "counter-star-far", "counter-star-far-dark",
            "counter-blade", "counter-axe", "counter-club", "counter-whip", "counter-blade-strong-ghoul", "counter-kill-axe", "counter-kill-blade", "counter-kill-whip", "counter-kill-bat",
            "counter-eyes-2m", "counter-eyes-4m", "counter-eyes-8m", "counter-eyes-strong-ghoul", "counter-eyes-warden", "counter-eyes-bat", // issue #1087
            "counter-eyes-crossbow-skeleton", "counter-whip-crossbow-skeleton", // issue #334
            "stagger-ghoul", "stagger-ghoul-stunned", "stagger-ghoul-strikes", "stagger-strong-ghoul", "stagger-ghoul-axe", "stagger-ghoul-club",
            "stagger-ghoul-whip", "stagger-bat", "stagger-warden", "stagger-crossbow-skeleton", "stun-gorm-walks", // issue #1089
            "ghoul-leap-hit", "ghoul-leap-hit-side", "ghoul-leap-sidestep", "ghoul-leap-sidestep-side", "ghoul-leap-counter", "ghoul-leap-counter-side",
            "ghoul-leap-run", "ghoul-leap-run-side", "ghoul-leap-away", "ghoul-leap-away-side", "ghoul-leap-late-stagger", "ghoul-leap-late-stagger-side",
            "ghoul-leap-stagger", "ghoul-leap-stagger-side", "ghoul-leap-wall", "ghoul-leap-wall-side", // issue #1581
            "ghouls-wait-open", "ghouls-wait-corner", // issue #1403
            "feedback-kills", // issue #1015
            "feedback-combo-bright", "feedback-combo-dark", // issue #1017
            "effect-card-marked-moves", "effect-card-flame-moves", "effect-card-chill-moves", "effect-card-stun-moves", "effect-card-leech-moves",
            "effect-inventory-moves", "effect-hud-moves", "effect-hud-2-moves", // issue #1580
            "damage-numbers-body", "damage-numbers-head", "damage-numbers-crit", "damage-numbers-blunderbuss",
            "damage-numbers-burn", "damage-numbers-gorm", // issue #343
            "candles-walk", "candles-strike", "candles-crowd-walk", // issue #1446
            "earth-room-enter", "earth-room-break", // issue #1416
            "dungeon-ball-and-chain-past", "dungeon-ball-through-and-shot", "dungeon-straw-bed-struck", // issue #1475
            "teleporter-way", "teleporter-first-find", "teleporter-travel", "teleporter-travel-mirrors", "teleporter-travel-again", // issue #1808
            "well-miss", "well-miss-third", "well-common", "well-vampiric", "well-poor-press", "well-first-find", // issue #438
            "hall-props-break", // issue #1855
            "hall-jug-blow", "hall-jug-shot", // issue #1867
        ];

        Assert.Equal(wanted.Order(), MotionScenes.All.Select(scene => scene.Name).Order());
    }

    [Fact]
    public void The_dungeon_clip_goes_through_the_ball_and_swings_and_walks_through_the_chain()
    {
        // Issue #1475: the clip shows both pieces that let a player past, and a blow at the chain that hits nothing.
        var setup = Scene("dungeon-ball-and-chain-past").Build(Studio());
        var world = setup.World;
        var chain = world.Level.Props.Single(prop => prop.Kind == PropLibrary.HangingChain);
        var ball = world.Level.Props.Single(prop => prop.Kind == PropLibrary.BallAndChain);
        var (way, blowFrom) = (new List<Vector3>(), (float?)null);

        setup.Film(2, _ => { }, afterTick: () =>
        {
            way.Add(world.Player.Position);
            if (world.Events.OfType<MeleeSwung>().Any())
            {
                blowFrom = world.Player.Position.Z - chain.Centre.Y;
            }
        });

        // Through the middle of the ball, on the floor all the way: nobody steps onto it (rule of issue #1475).
        Assert.All(way, feet => Assert.Equal(0f, feet.Y, 0.001f));
        Assert.Contains(way, feet => Vector2.Distance(new Vector2(feet.X, feet.Z), ball.Centre) < 0.05f);
        Assert.NotNull(blowFrom);
        Assert.InRange(blowFrom.Value, 0.3f, world.Balance.Blade.Range);
        Assert.True(world.Player.Position.Z < chain.Centre.Y - 1f, $"The player ends at {world.Player.Position}.");
    }

    [Fact]
    public void The_clip_of_the_straw_bed_strikes_it_three_times_and_leaves_it_whole()
    {
        // Issue #1475: every blow meets the bed, else the film would let one hear less than it promises.
        var setup = Scene("dungeon-straw-bed-struck").Build(Studio());
        var struck = new List<PropStruck>();

        setup.Film(2, _ => { }, afterTick: () => struck.AddRange(setup.World.Events.OfType<PropStruck>()));

        Assert.Equal(3, struck.Count);
        Assert.All(struck, blow => Assert.Equal(PropLibrary.StrawBed, blow.Prop.Kind));
        Assert.Equal(PropLibrary.StrawBed, setup.World.Level.Props.Single().Kind);
    }

    [Fact]
    public void The_clip_of_the_ball_walks_through_its_middle_and_ends_the_shot_at_it()
    {
        // Issue #1475: one passes the middle of the ball on the floor, turns round and hits it from the other side.
        var setup = Scene("dungeon-ball-through-and-shot").Build(Studio());
        var world = setup.World;
        var ball = world.Level.Props.Single();
        var (way, impacts, shotAt) = (new List<Vector3>(), new List<BulletImpact>(), 0L);

        setup.Film(2, _ => { }, afterTick: () =>
        {
            way.Add(world.Player.Position);
            impacts.AddRange(world.Events.OfType<BulletImpact>());
            shotAt = impacts.Count == 0 ? world.Ticks : shotAt;
        });

        Assert.All(way, feet => Assert.Equal(new Vector2(ball.Centre.X, 0f), new Vector2(feet.X, feet.Y)));
        Assert.True(way[0].Z > ball.Centre.Y + 2f && way[^1].Z < ball.Centre.Y - 2f, $"From {way[0]} to {way[^1]}.");
        var impact = Assert.Single(impacts);
        Assert.Equal(ball.Kind.Body.HalfSize.X, Vector2.Distance(new Vector2(impact.Point.X, impact.Point.Z), ball.Centre), 0.02f);
        Assert.InRange(impact.Point.Y, 0.01f, ball.Top);
        Assert.True(impact.Point.Z < ball.Centre.Y, $"The shot ends at {impact.Point}, not at the side of the player.");
        Assert.True(world.Ticks - shotAt >= SimulationClock.TicksPerSecond / 2, "The clip ends before one sees the impact.");
    }

    [Theory]
    [InlineData("rifle-rest-walk", WeaponKind.Rifle)]
    [InlineData("blunderbuss-rest-walk", WeaponKind.Blunderbuss)]
    public void The_rest_walk_clips_hold_their_weapon_and_walk_and_turn_a_quarter_to_the_right(string name, WeaponKind kind)
    {
        // Issue #859: the clip shows the weapon at rest in the hand of a player who walks and turns.
        var setup = Scene(name).Build(Studio());
        var player = setup.World.Player;
        var start = player.Position;
        var yaw = player.View.YawRadians;

        setup.Film(2, _ => { });

        Assert.Equal(kind, player.Ranged.Kind);
        Assert.True((player.Position - start).Length() > 1f, "The player walks on.");
        Assert.Equal(MathF.PI / 2f, MathF.Abs(MathF.IEEERemainder(player.View.YawRadians - yaw, 2f * MathF.PI)), 0.02f);
    }

    [Theory]
    [InlineData("rifle-shot", WeaponKind.Rifle, false)]
    [InlineData("blunderbuss-shot", WeaponKind.Blunderbuss, false)]
    [InlineData("rifle-shot-consecrated", WeaponKind.Rifle, true)]
    [InlineData("blunderbuss-shot-consecrated", WeaponKind.Blunderbuss, true)]
    public void The_shot_clips_fire_one_shot_of_their_weapon_holy_or_not(string name, WeaponKind kind, bool consecrated)
    {
        // Issue #878: the clip shows one shot of the weapon in hand; the consecrated ones fire a holy shot.
        var setup = Scene(name).Build(Studio());
        var shots = new List<ShotFired>();

        setup.Film(2, _ => { }, afterTick: () => shots.AddRange(setup.World.Events.OfType<ShotFired>()));

        Assert.Equal(kind, setup.World.Player.Ranged.Kind);
        var shot = Assert.Single(shots);
        Assert.Equal(kind, shot.Weapon);
        Assert.Equal(consecrated, shot.Consecrated);
    }

    [Fact]
    public void The_knife_of_the_ricochet_clip_glances_off_floor_and_side_wall_and_sticks_in_the_wall_ahead()
    {
        // Issue #822: the clip shows the whole rule - two ricochets, then the third stone keeps the knife - and all of
        // it near enough to be seen. Its way is built for two ricochets, so the scene sets that number itself; speed and
        // range are the game's.
        var scene = Scene("knives-ricochet");
        var setup = scene.Build(Studio());
        var world = setup.World;
        var eye = world.Player.EyePosition;
        var view = world.Player.View.Forward;
        var events = new List<GameEvent>();
        var flying = 0;

        setup.Film(scene.FrameEvery, _ => flying += world.FlyingKnives.Count, afterTick: () => events.AddRange(world.Events));

        Assert.Equal(2, world.Balance.KnifeFlight.Ricochets);
        Assert.Equal(Balance.Default.KnifeFlight with { Ricochets = 2 }, world.Balance.KnifeFlight);
        Assert.Equal(Balance.Default.ThrowingKnives, world.Balance.ThrowingKnives);
        var ricochets = events.OfType<KnifeRicocheted>().ToList();
        Assert.Equal([1, 2], ricochets.Select(ricochet => ricochet.Count).ToArray());
        Assert.Equal(Vector3.UnitY, ricochets[0].Normal);
        Assert.Equal(0f, ricochets[0].Point.Y, 3);
        Assert.Equal(0f, ricochets[1].Normal.Y);
        var stuck = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Null(stuck.TargetId);
        var inWall = Assert.Single(world.StuckKnives);
        Assert.Equal(0.9f, MathF.Abs(Vector3.Dot(inWall.Point - ricochets[1].Point, ricochets[1].Normal)), 2);
        Assert.Equal(0.9f, inWall.Point.Y, 2);
        Assert.Equal(Balance.Default.Dummy.MaxHealth, Assert.Single(world.Dummies).Health);

        // Every stone the knife meets lies before the camera and within 5 m of it.
        Assert.All(ricochets.Select(ricochet => ricochet.Point).Append(inWall.Point), point =>
        {
            Assert.InRange(Vector3.Distance(eye, point), 1f, 5f);
            Assert.True(Vector3.Dot(Vector3.Normalize(point - eye), view) > MathF.Cos(MathF.PI / 6f), $"{point} is more than 30 degrees off the view.");
        });
        var pictures = PicturesInFlight(scene.FrameEvery, eye, ricochets[0].Point, ricochets[1].Point, inWall.Point);
        Assert.True(flying >= pictures, $"The knife is in the air on only {flying} pictures, not on {pictures}.");
        Assert.Empty(world.FlyingKnives);
    }

    [Fact]
    public void The_knife_of_the_straight_clip_flies_8_m_into_the_dummy_with_the_values_of_the_game()
    {
        // Issue #831: the straight throw with its trail, as the game has it - nothing of the flight is the clip's own.
        var scene = Scene("knives-throw-8m");
        var setup = scene.Build(Studio());
        var world = setup.World;
        var eye = world.Player.EyePosition;
        var events = new List<GameEvent>();
        var flying = 0;

        setup.Film(scene.FrameEvery, _ => flying += world.FlyingKnives.Count, afterTick: () => events.AddRange(world.Events));

        Assert.Equal(Balance.Default.KnifeFlight, world.Balance.KnifeFlight);
        Assert.Equal(Balance.Default.ThrowingKnives, world.Balance.ThrowingKnives);
        Assert.Empty(events.OfType<KnifeRicocheted>());
        var stuck = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Equal(Assert.Single(world.Dummies).Id, stuck.TargetId);
        Assert.InRange(Vector3.Distance(eye, stuck.Point), 7f, 8.5f);
        var pictures = PicturesInFlight(scene.FrameEvery, eye, stuck.Point);
        Assert.True(flying >= pictures, $"The knife is in the air on only {flying} pictures, not on {pictures}.");
        Assert.Empty(world.FlyingKnives);
    }

    [Fact]
    public void The_knife_of_the_clip_across_glances_off_the_side_wall_and_crosses_the_picture_to_the_wall_ahead()
    {
        // Issue #831: the whole way with its trail, seen from the side. The way is built for one ricochet, so the scene
        // sets that number itself; speed and range are the game's.
        var scene = Scene("knives-ricochet-across");
        var setup = scene.Build(Studio());
        var world = setup.World;
        var eye = world.Player.EyePosition;
        var events = new List<GameEvent>();
        var flying = 0;

        setup.Film(scene.FrameEvery, _ => flying += world.FlyingKnives.Count, afterTick: () => events.AddRange(world.Events));
        var view = world.Player.View.Forward;

        Assert.Equal(Balance.Default.KnifeFlight with { Ricochets = 1 }, world.Balance.KnifeFlight);
        Assert.Equal(Balance.Default.ThrowingKnives, world.Balance.ThrowingKnives);
        var glanced = Assert.Single(events.OfType<KnifeRicocheted>());
        Assert.Equal(0f, glanced.Normal.Y);
        var stuck = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Null(stuck.TargetId);
        Assert.Equal(Balance.Default.Dummy.MaxHealth, Assert.Single(world.Dummies).Health);

        // The second stretch runs across the picture: several metres long and more across the view than along it.
        var across = stuck.Point - glanced.Point;
        Assert.True(across.Length() > 3f, $"The stretch after the wall is only {across.Length()} m long.");
        var along = MathF.Abs(Vector3.Dot(across, glanced.Normal));
        Assert.True(along > 2f, $"The knife comes only {along} m away from the side wall.");

        // Both stones lie before the camera, within 7 m, and not more than 45 degrees off the view.
        Assert.All((Vector3[])[glanced.Point, stuck.Point], point =>
        {
            Assert.InRange(Vector3.Distance(eye, point), 1f, 7f);
            Assert.True(Vector3.Dot(Vector3.Normalize(point - eye), view) > MathF.Cos(MathF.PI / 4f), $"{point} is more than 45 degrees off the view.");
        });
        var pictures = PicturesInFlight(scene.FrameEvery, eye, glanced.Point, stuck.Point);
        Assert.True(flying >= pictures, $"The knife is in the air on only {flying} pictures, not on {pictures}.");
        Assert.Empty(world.FlyingKnives);
    }

    [Fact]
    public void The_knife_of_the_clip_with_the_running_ghoul_sticks_in_a_ghoul_that_ran_into_it()
    {
        // Issue #842: the clip shows the case the issue is about - the target moves while the knife flies, so the knife
        // sticks sooner than in a target standing still. Nothing of the flight or of the ghoul is the clip's own.
        var scene = Scene("knives-throw-running-ghoul");
        var setup = scene.Build(Studio());
        var world = setup.World;
        var ghoul = Assert.Single(world.Targets);
        var events = new List<GameEvent>();
        var flying = 0;
        Vector3? stoodAtThrow = null;
        Vector3? stoodAtHit = null;

        setup.Film(scene.FrameEvery, _ => flying += world.FlyingKnives.Count, afterTick: () =>
        {
            events.AddRange(world.Events);
            stoodAtThrow ??= world.FlyingKnives.Count > 0 ? ghoul.Body.Position : null;
            stoodAtHit ??= world.Events.OfType<KnifeStuck>().Any() ? ghoul.Body.Position : null;
        });

        Assert.Equal(1, scene.FrameEvery);
        Assert.Equal(Balance.Default.KnifeFlight, world.Balance.KnifeFlight);
        Assert.Equal(Balance.Default.Ghoul, world.Balance.Ghoul);
        var stuck = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Equal(ghoul.Id, stuck.TargetId);
        Assert.InRange(Vector3.Distance(world.Player.EyePosition, stuck.Point), 2f, 3.5f);
        Assert.True(flying >= 3, $"The knife is in the air on only {flying} pictures.");

        // The ghoul came nearer while the knife flew: at least a quarter of a metre.
        var ran = Vector3.Distance(stoodAtThrow!.Value, stoodAtHit!.Value);
        Assert.True(ran >= 0.25f, $"The ghoul ran only {ran} m while the knife flew.");
    }

    [Fact]
    public void The_knives_of_the_near_clips_meet_dummy_and_wall_within_2_m_with_the_values_of_the_game()
    {
        // Issue #831, review of PR #835: the near throws, where a step to the side on arrival would show most.
        var straight = Scene("knives-throw-2m");
        var setup = straight.Build(Studio());
        var world = setup.World;
        var eye = world.Player.EyePosition;
        var events = new List<GameEvent>();
        var flying = 0;
        setup.Film(straight.FrameEvery, _ => flying += world.FlyingKnives.Count, afterTick: () => events.AddRange(world.Events));

        Assert.Equal(Balance.Default.KnifeFlight, world.Balance.KnifeFlight);
        Assert.Empty(events.OfType<KnifeRicocheted>());
        var inDummy = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Equal(Assert.Single(world.Dummies).Id, inDummy.TargetId);
        Assert.InRange(Vector3.Distance(eye, inDummy.Point), 1f, 2f);
        var pictures = PicturesInFlight(straight.FrameEvery, eye, inDummy.Point);
        Assert.True(pictures >= 1 && flying >= pictures, $"The knife is in the air on only {flying} pictures, not on {pictures}.");

        var near = Scene("knives-ricochet-near");
        setup = near.Build(Studio());
        world = setup.World;
        eye = world.Player.EyePosition;
        var view = world.Player.View.Forward;
        events.Clear();
        flying = 0;
        setup.Film(near.FrameEvery, _ => flying += world.FlyingKnives.Count, afterTick: () => events.AddRange(world.Events));

        Assert.Equal(Balance.Default.KnifeFlight with { Ricochets = 1 }, world.Balance.KnifeFlight);
        var glanced = Assert.Single(events.OfType<KnifeRicocheted>());
        Assert.Equal(0f, glanced.Normal.Y);
        var inWall = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Null(inWall.TargetId);
        Assert.InRange(Vector3.Distance(eye, glanced.Point), 1f, 2f);

        // The knife glances off in the middle of the picture, and the stone that keeps it is in the picture too.
        Assert.True(Vector3.Dot(Vector3.Normalize(glanced.Point - eye), view) > 0.999f);
        Assert.True(Vector3.Dot(Vector3.Normalize(inWall.Point - eye), view) > MathF.Cos(MathF.PI / 4f), $"{inWall.Point} is more than 45 degrees off the view.");
        pictures = PicturesInFlight(near.FrameEvery, eye, glanced.Point, inWall.Point);
        Assert.True(pictures >= 2 && flying >= pictures, $"The knife is in the air on only {flying} pictures, not on {pictures}.");
        Assert.Empty(world.FlyingKnives);
    }

    [Fact]
    public void Clip_names_are_unique_safe_as_folder_names_and_no_photo_scene()
    {
        var names = MotionScenes.All.Select(scene => scene.Name).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, name => Assert.Matches(new Regex(@"^[a-z0-9-]+\z"), name));
        Assert.DoesNotContain(LaunchOptions.AllPhotos, names);
        Assert.DoesNotContain(LaunchOptions.ListPhotos, names);
        Assert.All(MotionScenes.All, scene => Assert.False(string.IsNullOrWhiteSpace(scene.Description)));
        Assert.All(MotionScenes.All, scene => Assert.Null(PhotoScenes.Find(scene.Name)));
    }

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void The_same_clip_filmed_twice_gives_the_same_ticks_and_states(string name)
    {
        var first = Filmed(Scene(name));
        var second = Filmed(Scene(name));

        Assert.True(first.Count > 10, $"Only {first.Count} pictures.");
        Assert.Equal(first, second);
    }

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void A_clip_takes_a_picture_before_the_first_tick_and_then_evenly_apart(string name)
    {
        var scene = Scene(name);
        var setup = scene.Build(Studio());

        var ticks = setup.Film(scene.FrameEvery, _ => { });

        Assert.Equal(0, ticks[0]);
        Assert.All(ticks.Zip(ticks.Skip(1)), pair => Assert.Equal(scene.FrameEvery, pair.Second - pair.First));
        Assert.Equal(setup.Ticks - (setup.Ticks % scene.FrameEvery), ticks[^1]);
        Assert.False(setup.World.Player.IsDead);
    }

    // Issue #334: the film to show has to have everything in it, in this order - and the player steps out of the way.
    [Fact]
    public void The_fight_with_the_crossbow_skeleton_shows_announcement_shot_flight_hits_and_death()
    {
        var setup = Scene("crossbow-skeleton-fight").Build(Studio());
        var seen = new List<string>();

        setup.Film(2, _ => { }, () => seen.AddRange(setup.World.Events.Select(e => e.GetType().Name)));

        string[] wanted =
        [
            nameof(CrossbowSkeletonWindUp), nameof(CrossbowSkeletonShot), nameof(CrossbowSkeletonBrokeOff), nameof(CrossbowSkeletonHit), nameof(CrossbowSkeletonDied),
        ];
        Assert.Equal(wanted, seen.Where(wanted.Contains).Distinct());
        Assert.DoesNotContain(nameof(ProjectileHitPlayer), seen);
    }

    [Fact]
    public void Film_calls_the_picture_after_the_tick_and_its_reading()
    {
        var setup = new PhotoSetup(Studio().Arena('D', 10)) { Ticks = 5 };
        var log = new List<string>();

        var ticks = setup.Film(2, tick => log.Add($"frame {tick}"), () => log.Add("tick"));

        Assert.Equal([0, 2, 4], ticks);
        Assert.Equal(["frame 0", "tick", "tick", "frame 2", "tick", "tick", "frame 4", "tick"], log);
    }

    [Fact]
    public void Film_stops_where_the_scene_stops()
    {
        var run = 0;
        var setup = new PhotoSetup(Studio().Arena('D', 10)) { Ticks = 100, StopWhen = _ => ++run >= 7 };

        var ticks = setup.Film(3, _ => { });

        Assert.Equal([0, 3, 6], ticks);
        Assert.Equal(7, run);
    }

    [Fact]
    public void Film_needs_a_step_of_at_least_one_tick()
    {
        var setup = new PhotoSetup(Studio().Arena('D', 10));

        Assert.Throws<ArgumentOutOfRangeException>(() => setup.Film(0, _ => { }));
    }

    [Fact]
    public void The_charge_clip_charges_fully_swings_and_ends_at_rest()
    {
        var setup = Scene("blade-charge").Build(Studio());
        var charged = false;
        var swung = false;

        setup.Film(1, _ =>
        {
            charged |= setup.World.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f };
            swung |= setup.World.Events.OfType<MeleeSwung>().Any();
        });

        Assert.True(charged);
        Assert.True(swung);
        Assert.False(setup.World.Player.MeleeCharge.IsCharging);
        Assert.True(setup.World.Player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void The_reload_clip_starts_with_a_round_missing_and_ends_with_a_full_magazine()
    {
        var setup = Scene("pistol-reload").Build(Studio());
        var magazine = setup.World.Player.Ranged.Magazine;
        Assert.True(magazine.Rounds < magazine.Size);
        var reloading = false;

        setup.Film(1, _ => reloading |= magazine.IsReloading);

        Assert.True(reloading);
        Assert.False(magazine.IsReloading);
        Assert.Equal(magazine.Size, magazine.Rounds);
    }

    [Fact]
    public void The_shot_clip_fires_one_shot()
    {
        var setup = Scene("pistol-shot").Build(Studio());
        var magazine = setup.World.Player.Ranged.Magazine;
        var full = magazine.Rounds;

        setup.Film(1, _ => { });

        Assert.Equal(full - 1, magazine.Rounds);
    }

    [Fact]
    public void The_consecrated_shot_clip_fires_its_shot_consecrated()
    {
        var setup = Scene("pistol-shot-consecrated").Build(Studio());
        var shots = new List<ShotFired>();

        setup.Film(1, _ => { }, afterTick: () => shots.AddRange(setup.World.Events.OfType<ShotFired>()));

        Assert.True(shots.Single().Consecrated);
    }

    [Theory]
    [InlineData("door-normal-opening", DoorKind.Normal)]
    [InlineData("door-boss-opening", DoorKind.Boss)]
    public void A_door_clip_shows_the_whole_swing_from_nearly_closed_to_open(string name, DoorKind kind)
    {
        var setup = Scene(name).Build(Studio());
        var door = setup.World.Doors.Single();
        Assert.Equal(kind, door.Kind);
        var fractions = new List<float>();

        setup.Film(1, _ => fractions.Add(door.OpenFraction));

        Assert.True(fractions[0] < 0.05f, $"The door starts {fractions[0]} open.");
        Assert.Equal(1f, fractions[^1]);
        Assert.Equal(fractions.Order(), fractions);
    }

    // Issue #601: the breaking column seen from about 6 m with nothing over it - no hands, title or labels, and no
    // ceiling between the eye and its top (from the passage south of the hall its lower ceiling cut the column off).
    [Fact]
    public void The_column_clip_sees_the_whole_column_from_6_m_with_nothing_over_it()
    {
        var world = Scene("column-breaking").Build(Studio()).World;
        var column = world.Showroom!.Columns.Single(column => column.Stage == ColumnStage.Falling);
        var eye = world.Player.EyePosition;
        var top = column.Position + new Vector3(0f, RoomTemplate.RoomCeilingHeight - 0.1f, 0f);

        var distance = Vector2.Distance(new Vector2(eye.X, eye.Z), new Vector2(column.Position.X, column.Position.Z));
        Assert.InRange(distance, 5.5f, 6.5f);
        for (var step = 0; step <= 100; step++)
        {
            var point = Vector3.Lerp(eye, top, step / 100f);
            var (x, z) = Level.ToGrid(point.X, point.Z);
            Assert.True(world.Level[x, z].CeilingHeight >= point.Y, $"The ceiling of cell {x},{z} hides the column's top at {point}.");
        }
    }

    [Fact]
    public void The_staircase_clip_shows_gorm_fall_the_staircase_rise_and_a_player_climb_it()
    {
        // Issue #1813: played as in the game, nothing put in place - so the clip can miss its end.
        var setup = Scene("stairs-climbed").Build(Studio());
        var world = setup.World;
        var stairsInView = 0;

        setup.Film(2, tick =>
        {
            if (world.Stairs is { CanInteract: false } stairs)
            {
                var view = Vector2.Normalize(new Vector2(world.Player.View.Forward.X, world.Player.View.Forward.Z));
                var way = Vector2.Normalize(new Vector2(stairs.Position.X - world.Player.Position.X, stairs.Position.Z - world.Player.Position.Z));
                stairsInView += Vector2.Dot(view, way) > 0.95f ? 1 : 0;
            }
        });

        Assert.True(world.Gorm!.IsDead, "Gorm still lives.");
        Assert.True(stairsInView > 60, $"Only {stairsInView} pictures show the staircase rising.");
        Assert.True(world.IsWon, $"Nobody climbed: the player is at {world.Player.Position}, the staircase at {world.Stairs?.Position}.");
    }

    [Fact]
    public void Only_the_column_clip_hides_hands_title_and_labels()
    {
        var hiding = MotionScenes.All.Where(scene => scene.Build(Studio()).ShowsOnlyTheWorld).Select(scene => scene.Name);

        Assert.Equal(["column-breaking"], hiding);
    }
}
