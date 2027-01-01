using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The clips of what a fight tells without a sound. <c>feedback-kills</c> (issue #1015): the messages over the crosshair for
/// two, three and five enemies killed with one attack - the last with a level up at the same time. <c>feedback-combo-…</c>
/// (issue #1017): a whole combo of both hands with the arc beside the crosshair, once before a near wall in the light of the
/// lantern and once in a wide hall that ends in the dark. The enemies hold still and do not strike, so the picture shows the
/// feedback alone.
/// </summary>
internal static class CombatFeedbackScenes
{
    /// <summary>The ticks at which the three swings of <c>feedback-kills</c> are pressed.</summary>
    public static readonly int[] KillSwings = [12, 100, 190];

    // A quarter turn to the right takes this many ticks, starting this many ticks after a swing.
    private const int TurnTicks = 20;
    private const int TurnAfterSwing = 48;

    // Metres to the crypt warden that watches the kills, alive: in front of the first group, beyond the swing.
    private const float WardenDistance = 5f;

    // Metres from the player to the ghouls.
    private const float KillDistance = 2.2f;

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

    /// <summary>
    /// The ticks of the hits of the combo clips, the hands in turn and a shot first: a ghoul falls to the 4th, the 8th and
    /// the 12th, so every tier (from the 3rd, 6th and 10th on) has a kill of its own. The 13th is a shot at a group.
    /// </summary>
    public static readonly int[] ComboHits =
        [.. Enumerable.Range(0, 12).Select(hit => 60 + (hit * 30) + (hit / 4 * 40)), 540];

    /// <summary>
    /// The ticks between which the blow at the group is charged - a little longer than it needs, so the time of the combo
    /// is seen to stand and to run on.
    /// </summary>
    public static readonly (int Press, int Release) ComboCharge = (570, 655);

    /// <summary>The ticks of the last two shots: the second is the same hand again and breaks the combo; then the time runs out.</summary>
    public static readonly (int Counts, int Breaks) ComboLastShots = (725, 790);

    /// <summary>
    /// The hits of the two clips of the Red Thread (issue #1830): a shot first and the hands in turn up to the second tier;
    /// the 7th uses the hand of the 6th again, and the three after it take turns as before.
    /// </summary>
    public static readonly (int Tick, bool Shot)[] ThreadHits =
        [(60, true), (90, false), (120, true), (150, false), (180, true), (210, false), (260, false), (300, true), (330, false), (360, true)];

    // The turns of the combo clips: the tick each starts at. They take TurnTicks.
    private static readonly int[] ComboTurns =
        [ComboHits[3] + 25, ComboHits[7] + 25, ComboHits[11] + 25, ComboCharge.Release + 25];

    // Where the three single ghouls, the group and the last ghoul stand, in degrees from the first look (to the right).
    private static readonly float[] ComboYaws = [0f, -70f, -140f, -235f, -310f];

    // How many of the ghouls stand alone before the group, and how many are in it.
    private const int LoneGhouls = 3;
    private const int GroupGhouls = 5;

    // The last ghoul is only shot at: it stands out of the reach of the swings at the others.
    private const float LastGhoulDistance = 4.6f;

    // The height the player aims at, as a share of a ghoul's: low, for it stoops and its head hangs in the middle.
    private const float AimShare = 0.25f;

    /// <summary>The clips.</summary>
    public static MotionScene[] Clips() =>
    [
        new("feedback-kills", "Two, three and five ghouls killed with one swing each, turning right in between: the message over the crosshair, the last with a level up at the same time (issue #1015).", Kills),
        new("feedback-combo-bright", "A combo of both hands before a near wall: a kill on every tier, a charged blow, the same hand twice, the time running out (issue #1017).", studio => Combo(studio, RoomOf(5))),
        new("feedback-combo-dark", "The same combo in a wide hall that ends in the dark (issue #1017).", studio => Combo(studio, RoomOf(17))),
        new("feedback-combo-red-thread", "A combo up to the second tier, then the same hand twice with the Red Thread: it drops one tier and goes on (issue #1830).", studio => SameHandTwice(studio, thread: true)),
        new("feedback-combo-no-thread", "The same hits without the Red Thread: the same hand twice ends the combo (issue #1830).", studio => SameHandTwice(studio, thread: false)),
    ];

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
            ShowsEnemyBars = true,   // the warden's bar under the messages, also for a player who has switched the setting off (#1578)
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

    // Both weapons do the same damage and the magazine never runs dry, so the hits alone decide when a ghoul falls; nobody
    // levels up in between. The times and tiers of the combo are those of the game.
    private static PhotoSetup Combo(PhotoStudio studio, string[] hall)
    {
        const int damage = 10;
        var balance = studio.Balance with
        {
            Blade = studio.Balance.Blade with { Angle = 88, Range = 3.5f, Damage = damage },
            Pistol = studio.Balance.Pistol with { Damage = damage, MagazineSize = 40 },
            Experience = studio.Balance.Experience with { LevelCosts = [new(0, 1_000_000)] },
        };
        var world = GhoulsAround(balance, 4 * damage,
        [
            (ComboYaws[0], [0f]),
            (ComboYaws[1], [0f]),
            (ComboYaws[2], [0f]),
            (ComboYaws[3], [-36f, -18f, 0f, 18f, 36f]),
            (ComboYaws[4], [0f]),
        ], KillDistance, room: hall);

        // The group is hurt already: a shot and one charged blow end it. No warden here: it would heal them.
        foreach (var ghoul in world.Ghouls.Skip(LoneGhouls).Take(GroupGhouls))
        {
            ghoul.TakeDamage((5 * damage) / 2, []);
        }

        var player = world.Player;
        var start = player.View.YawRadians;
        Place(world.Ghouls[^1], player, start + float.DegreesToRadians(ComboYaws[^1]), LastGhoulDistance);
        var aim = (world.Ghouls[0].Body.Height * AimShare) + player.Position.Y - player.EyePosition.Y;
        return new PhotoSetup(world)
        {
            Ticks = ComboLastShots.Breaks + 190,
            Input = tick =>
            {
                var (from, to, done) = ComboTurnAt(tick);
                LookAlong(player, start + float.DegreesToRadians(float.Lerp(ComboYaws[from], ComboYaws[to], done)), float.Lerp(PitchTo(from), PitchTo(to), done));
                var hit = Array.IndexOf(ComboHits, tick);
                return PlayerInput.None with
                {
                    Shoot = (hit >= 0 && hit % 2 == 0) || tick == ComboLastShots.Counts || tick == ComboLastShots.Breaks,
                    Melee = hit % 2 == 1 || (tick >= ComboCharge.Press && tick < ComboCharge.Release),
                };
            },
        };

        float PitchTo(int target) => MathF.Atan2(aim, target == ComboYaws.Length - 1 ? LastGhoulDistance : KillDistance);
    }

    // One ghoul that never falls, so only the hands and the times decide the combo.
    private static PhotoSetup SameHandTwice(PhotoStudio studio, bool thread)
    {
        const int damage = 10;
        var balance = studio.Balance with
        {
            Blade = studio.Balance.Blade with { Damage = damage },
            Pistol = studio.Balance.Pistol with { Damage = damage, MagazineSize = 40 },
        };
        var world = GhoulsAround(balance, 100 * damage, [(0f, [0f])], KillDistance, room: RoomOf(5));
        var player = world.Player;
        if (thread)
        {
            player.Take(ItemKind.RedThread);
        }

        var ahead = player.View.YawRadians;
        var pitch = MathF.Atan2((world.Ghouls[0].Body.Height * AimShare) + player.Position.Y - player.EyePosition.Y, KillDistance);
        return new PhotoSetup(world)
        {
            ShowsEnemyBars = true,   // the damage of every hit is seen to follow the tier
            Ticks = ThreadHits[^1].Tick + 220,
            Input = tick =>
            {
                LookAlong(player, ahead, pitch);
                var hit = Array.FindIndex(ThreadHits, entry => entry.Tick == tick);
                return PlayerInput.None with { Shoot = hit >= 0 && ThreadHits[hit].Shot, Melee = hit >= 0 && !ThreadHits[hit].Shot };
            },
        };
    }

    // Between which of the targets the player looks and how far they have turned (0 to 1), starting and ending softly.
    private static (int From, int To, float Done) ComboTurnAt(int tick)
    {
        var turn = Array.FindLastIndex(ComboTurns, start => tick >= start);
        if (turn < 0)
        {
            return (0, 0, 0f);
        }

        var done = MathF.Min(1f, (float)(tick - ComboTurns[turn]) / TurnTicks);
        return (turn, turn + 1, done * done * (3f - (2f * done)));
    }

    private static void LookAlong(Player player, float yaw, float pitch) =>
        PhotoStudio.Face(player, player.EyePosition
            + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)));

    // A square room of `cells` by `cells` cells, the player in its middle looking along +Z.
    private static string[] RoomOf(int cells)
    {
        var wall = new string('#', cells + 2);
        var row = $"#{new string('.', cells)}#";
        var middle = $"#{new string('.', cells / 2)}P{new string('.', cells / 2)}#";
        return [wall, .. Enumerable.Range(0, cells).Select(z => z == cells / 2 ? middle : row), wall];
    }

    private static bool Turning(int tick) =>
        KillSwings.Take(KillSwings.Length - 1).Any(swing => tick >= swing + TurnAfterSwing && tick < swing + TurnAfterSwing + TurnTicks);

    // Ghouls of `health` that stand still around the player, each group at its yaw (degrees) and spread around it; with
    // `warden` also a crypt warden that far straight ahead, out of the swing's reach - a life bar under the messages.
    private static GameWorld GhoulsAround(
        Balance balance, int health, (float Yaw, float[] Spread)[] groups, float metres, float? warden = null, string[]? room = null)
    {
        var hall = room ?? Hall;
        var inside = hall[0].Length - 2;
        var still = Still(balance, health);
        var count = groups.Sum(group => group.Spread.Length);

        // The ghouls are written into the last row of cells and then set where the scene wants them.
        var symbols = hall.Select(row => row.ToCharArray()).ToArray();
        for (var i = 0; i < count; i++)
        {
            symbols[hall.Length - 2 - (i / inside)][1 + (i % inside)] = 'G';
        }

        // The warden has no symbol in a map: its cell is named, and it is moved to its distance like the ghouls.
        var level = LevelParser.Parse(string.Join('\n', symbols.Select(row => new string(row))))
            .WithEnemies(Cells(symbols), [], null, warden is null ? [] : [(hall[0].Length / 2, 1)]);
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
