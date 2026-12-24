using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The clips of what a fight tells without a sound (issues #1015 to #1017): the messages over the crosshair for two,
/// three and five enemies killed with one attack - the last with a level up at the same time - and the combo of both
/// hands five times in a row. The ghouls hold still and do not strike, so the picture shows the feedback alone.
/// </summary>
internal static class CombatFeedbackScenes
{
    /// <summary>The ticks at which the three swings of <c>feedback-kills</c> are pressed.</summary>
    public static readonly int[] KillSwings = [12, 100, 190];

    /// <summary>The ticks at which the five pairs of hits of <c>feedback-combo</c> start.</summary>
    public static readonly int[] ComboPairs = [12, 96, 180, 264, 348];

    /// <summary>The ticks between the two hits of a pair.</summary>
    public const int ComboSecondHit = 36;

    // A quarter turn to the right takes this many ticks, starting this many ticks after a swing.
    private const int TurnTicks = 20;
    private const int TurnAfterSwing = 48;

    // Aimed low on the ghoul, so that no shot is a head shot: only the combos are critical.
    private const float AimShare = 0.25f;

    // Metres to the crypt warden that watches the kills, alive: in front of the first group, beyond the swing.
    private const float WardenDistance = 5f;

    // Metres from the player to the ghouls of the kills and to the one of the combo.
    private const float KillDistance = 2.2f;
    private const float ComboDistance = 1.8f;

    private const float QuarterTurnPixels = MathF.PI / 2f / ControlSettings.MouseSensitivity;

    // The hall: 9 by 9 cells, the player in its middle looking along +Z.
    private static readonly string[] Hall =
    [
        "#########",
        "#.......#",
        "#.......#",
        "#.......#",
        "#...P...#",
        "#.......#",
        "#.......#",
        "#.......#",
        "#########",
    ];

    /// <summary>The two clips and the segments of the probe of the combo sign.</summary>
    public static MotionScene[] Clips() =>
    [
        new("feedback-kills", "Two, three and five ghouls killed with one swing each, turning right in between: the message over the crosshair, the last with a level up at the same time (issues #1015, #1017).", Kills),
        new("feedback-combo", "The combo of both hands five times in a row, blade then pistol and pistol then blade: the combo sign while the ghoul is ready, the flash on the hit (issue #1016).", Combo),
        .. SignProbe(),
        .. CrosshairProbe(),
    ];

    /// <summary>The ticks of the swings and of the shots of the films of the marks beside the crosshair.</summary>
    public static readonly (int[] Swings, int[] Shots) MarkHits = ([12, 132, 184], [48, 96]);

    // Films of the marks beside the crosshair (issue #1017), one version per run (ComboCrosshairView): blade then pistol,
    // pistol then blade, and a last hit whose chance runs out.
    private static MotionScene[] CrosshairProbe() =>
    [
        new("combo-mark-ghoul", "Marks beside the crosshair: a ghoul, blade then pistol, pistol then blade, then a chance that runs out.",
            studio => Marked(Lone(studio, ComboDistance, studio.Balance))),
        new("combo-mark-strong", "Marks beside the crosshair: a stronger ghoul with its gem, the same hits.",
            studio => Marked(Lone(studio, ComboDistance, studio.WithStrongGhouls()))),
        new("combo-mark-gorm", "Marks beside the crosshair: Gorm, the same hits.", MarkedGorm),
        new("combo-mark-hints", "Marks beside the crosshair with the reload hint under it: a pistol with one round.", MarkedWithHint),
    ];

    private static PhotoSetup Marked(GameWorld world) =>
        Strikes(world, MarkHits.Swings[^1] + 120, MarkHits.Swings, MarkHits.Shots);

    // Gorm stands still and never attacks, close enough for the blade.
    private static PhotoSetup MarkedGorm(PhotoStudio studio)
    {
        var passive = studio.Balance with
        {
            Gorm = studio.Balance.Gorm with { Speed = 0, NearRange = 0.1f, FarRange = 0.2f, ChaseThrowTime = 0 },
        };
        var world = studio.BeforeGorm(5f, passive);
        var player = world.Player;
        var away = world.Gorm!.Body.Position - player.Position;
        Place(world.Gorm, player, MathF.Atan2(away.X, away.Z), 2.6f);
        var body = world.Gorm.Body;
        PhotoStudio.Face(player, body.Position + new Vector3(0f, body.Height * 0.4f, 0f));
        return Marked(world);
    }

    private static PhotoSetup MarkedWithHint(PhotoStudio studio)
    {
        var balance = studio.Balance with { Pistol = studio.Balance.Pistol with { MagazineSize = 1 } };
        return Strikes(Lone(studio, ComboDistance, balance), 200, [50, 90], [12]);
    }

    // Film segments of the rejected combo sign (issue #1016). The sign is no longer drawn; the scenes go together with
    // the tests that name them.
    private static MotionScene[] SignProbe() =>
    [
        new("combo-sign-3m", "Probe of the combo sign: a ghoul 3 m away, shot once.", studio => ShotOnce(studio, 3f)),
        new("combo-sign-6m", "Probe of the combo sign: a ghoul 6 m away, shot once.", studio => ShotOnce(studio, 6f)),
        new("combo-sign-9m", "Probe of the combo sign: a ghoul 9 m away, shot once.", studio => ShotOnce(studio, 9f)),
        new("combo-sign-strong", "Probe of the combo sign: a stronger ghoul with its gem, blade then pistol, then pistol.",
            studio => Strikes(Lone(studio, ComboDistance, studio.WithStrongGhouls()), 130, swing: 10, shots: [55, 82])),
        new("combo-sign-status", "Probe of the combo sign: a ghoul under Grave Chill, blade then pistol.", Chilled),
        new("combo-sign-gorm", "Probe of the combo sign: Gorm 6 m away, shot twice.", ShotGorm),
        new("combo-sign-off", "Probe of the combo sign with the health bars switched off: blade then pistol, then pistol.",
            studio => Strikes(Lone(studio, ComboDistance, studio.Balance), 120, swing: 10, shots: [55, 82]) with { HidesEnemyBars = true }),
    ];

    private static PhotoSetup ShotOnce(PhotoStudio studio, float metres) =>
        Strikes(Lone(studio, metres, studio.Balance), 84, swing: null, shots: [12]);

    private static PhotoSetup Chilled(PhotoStudio studio)
    {
        var world = Lone(studio, ComboDistance, studio.Balance);
        world.ApplyStatus(world.Ghouls[0], StatusKind.GraveChill, world.Player);
        return Strikes(world, 96, swing: 10, shots: [65]);
    }

    private static PhotoSetup ShotGorm(PhotoStudio studio)
    {
        var world = studio.BeforeGorm(6f);
        return new PhotoSetup(world)
        {
            Ticks = 180,
            Input = tick =>
            {
                var gorm = world.Gorm!.Body;
                PhotoStudio.Face(world.Player, gorm.Position + new Vector3(0f, gorm.Height / 2f, 0f));
                return PlayerInput.None with { Shoot = tick is 30 or 120 };
            },
        };
    }

    private static PhotoSetup Strikes(GameWorld world, int ticks, int[] swings, int[] shots) => new(world)
    {
        Ticks = ticks,
        Input = tick => PlayerInput.None with { Melee = swings.Contains(tick), Shoot = shots.Contains(tick) },
    };

    // The player stands, swings at tick `swing` (not at all for null) and shoots at the ticks `shots`.
    private static PhotoSetup Strikes(GameWorld world, int ticks, int? swing, int[] shots) => new(world)
    {
        Ticks = ticks,
        Input = tick => PlayerInput.None with { Melee = tick == swing, Shoot = shots.Contains(tick) },
    };

    // One ghoul that stands still `metres` straight ahead, the player aiming low on it.
    private static GameWorld Lone(PhotoStudio studio, float metres, Balance balance)
    {
        var world = studio.Arena('G', 10, balance: Still(balance, 300));
        var ghoul = world.Ghouls.Single();
        Place(ghoul, world.Player, world.Player.View.YawRadians, metres);
        PhotoStudio.Face(world.Player, ghoul.Body.Position + new Vector3(0f, ghoul.Body.Height * AimShare, 0f));
        return world;
    }

    // The enemies of the clips stand still and do not strike.
    private static Balance Still(Balance balance, int ghoulHealth) => balance with
    {
        Ghoul = balance.Ghoul with { MaxHealth = ghoulHealth, Speed = 0, AttackReach = 0.1f, HitReach = 0.1f, KnockbackFactor = 0 },
        CryptWarden = balance.CryptWarden with { Speed = 0, AttackReach = 0.1f, HitReach = 0.1f },
    };

    private static PhotoSetup Kills(PhotoStudio studio)
    {
        // A wide, long swing, so that one reaches five side by side; one point of health each.
        var balance = studio.Balance with
        {
            Blade = studio.Balance.Blade with { Angle = 88, Range = 3.5f },
        };

        // Yaw of each group from the first look, the turns go to the right (negative).
        var world = GhoulsAround(balance, 1,
        [
            (0f, [-20f, 20f]),
            (-90f, [-25f, 0f, 25f]),
            (-180f, [-36f, -18f, 0f, 18f, 36f]),
        ], KillDistance, WardenDistance);
        return new PhotoSetup(world)
        {
            Ticks = KillSwings[^1] + 120,
            Input = tick =>
            {
                if (Turning(tick))
                {
                    world.Player.Look(PlayerInput.None with { Look = new Vector2(QuarterTurnPixels / TurnTicks, 0f) });
                }

                return PlayerInput.None with { Melee = KillSwings.Contains(tick) };
            },
        };
    }

    private static bool Turning(int tick) =>
        KillSwings.Take(KillSwings.Length - 1).Any(swing => tick >= swing + TurnAfterSwing && tick < swing + TurnAfterSwing + TurnTicks);

    private static PhotoSetup Combo(PhotoStudio studio)
    {
        var world = GhoulsAround(studio.Balance, 2000, [(0f, [0f])], ComboDistance);
        var ghoul = world.Enemies.Single().Body;
        PhotoStudio.Face(world.Player, ghoul.Position + new Vector3(0f, ghoul.Height * AimShare, 0f));
        return new PhotoSetup(world)
        {
            Ticks = ComboPairs[^1] + ComboSecondHit + 60,
            Input = tick => PlayerInput.None with { Melee = SwingsAt(tick), Shoot = ShootsAt(tick) },
        };
    }

    // Every other pair starts with the other hand, so the combo goes both ways.
    private static bool SwingsAt(int tick) =>
        Enumerable.Range(0, ComboPairs.Length).Any(pair => tick == ComboPairs[pair] + (pair % 2 == 0 ? 0 : ComboSecondHit));

    private static bool ShootsAt(int tick) =>
        Enumerable.Range(0, ComboPairs.Length).Any(pair => tick == ComboPairs[pair] + (pair % 2 == 0 ? ComboSecondHit : 0));

    // Ghouls of `health` that stand still around the player, each group at its yaw (degrees) and spread around it; with
    // `warden` also a crypt warden that far straight ahead, out of the swing's reach - a life bar under the messages.
    private static GameWorld GhoulsAround(
        Balance balance, int health, (float Yaw, float[] Spread)[] groups, float metres, float? warden = null)
    {
        var still = Still(balance, health);
        var count = groups.Sum(group => group.Spread.Length);

        // The ghouls are written into the last row of cells and then set where the scene wants them.
        var symbols = Hall.Select(row => row.ToCharArray()).ToArray();
        for (var i = 0; i < count; i++)
        {
            symbols[Hall.Length - 2 - (i / 7)][1 + (i % 7)] = 'G';
        }

        // The warden has no symbol in a map: its cell is named, and it is moved to its distance like the ghouls.
        var level = LevelParser.Parse(string.Join('\n', symbols.Select(row => new string(row))))
            .WithEnemies(Cells(symbols), [], null, warden is null ? [] : [(Hall[0].Length / 2, 1)]);
        var world = new GameWorld(level, PhotoStudio.Seed, still) { Surfaces = SurfaceVariants.Plain };

        var player = world.Player;
        var start = player.View.YawRadians;
        var yaws = groups.SelectMany(group => group.Spread.Select(spread => start + (float.DegreesToRadians(group.Yaw + spread))));
        foreach (var (enemy, yaw) in world.Ghouls.Zip(yaws))
        {
            Place(enemy, player, yaw, metres);
        }

        if (warden is { } far)
        {
            Place(world.CryptWardens.Single(), player, start, far);
        }

        return world;
    }

    private static IEnumerable<(int X, int Z)> Cells(char[][] symbols) =>
        from z in Enumerable.Range(0, symbols.Length)
        from x in Enumerable.Range(0, symbols[z].Length)
        where symbols[z][x] == 'G'
        select (x, z);

    private static void Place(IEnemy enemy, Player player, float yaw, float metres)
    {
        var place = player.Position + (new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)) * metres);
        enemy.PlaceAt(place with { Y = enemy.Body.Position.Y });
    }
}
