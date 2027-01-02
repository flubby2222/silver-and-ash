using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Throws of a throwing knife at every enemy it can stick in, in real worlds (issue #1875): for the tests of the seat and for
/// the measuring tool <c>tools/SilverAndAsh.KnifeSeat</c>, so it takes nothing but what Core shows to everyone.
/// </summary>
internal static class KnifeThrows
{
    /// <summary>Everybody a knife can stick in.</summary>
    public static IReadOnlyList<string> Enemies { get; } = ["ghoul", "strong-ghoul", "bat", "skeleton", "warden", "gorm", "dummy"];

    /// <summary>
    /// A hall 7 cells wide with <paramref name="enemy"/> about <paramref name="distance"/> metres before the player, who dies as
    /// little as the enemy does. Not <paramref name="awake"/>: it stays where it is (but strikes all the same). A
    /// <paramref name="mortal"/> enemy has the health it has in the game.
    /// </summary>
    public static GameWorld World(string enemy, bool awake, int distance, int seed, bool mortal = false)
    {
        var balance = Balance.Default;
        var slow = awake ? 1f : 0f;
        var strong = enemy == "strong-ghoul" ? 1f : 0f;
        int Health(int inTheGame) => mortal ? inTheGame : 1_000_000;
        balance = balance with
        {
            Player = balance.Player with { MaxHealth = 1_000_000 },
            Ghoul = balance.Ghoul with { Speed = balance.Ghoul.Speed * slow, MaxHealth = Health(balance.Ghoul.MaxHealth) },
            GhoulLeap = awake ? balance.GhoulLeap : balance.GhoulLeap with { MinDistance = 1000f, MaxDistance = 1000f },
            Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = strong, ChancePerStep = 0f, MaxChance = strong } },
            Dummy = balance.Dummy with { MaxHealth = Health(balance.Dummy.MaxHealth) },
            Bat = balance.Bat with
            {
                CircleSpeed = awake ? balance.Bat.CircleSpeed : 0.001f, FlySpeed = awake ? balance.Bat.FlySpeed : 0.001f, SightRange = awake ? balance.Bat.SightRange : 0f,
                MaxHealth = Health(balance.Bat.MaxHealth),
            },
            CrossbowSkeleton = balance.CrossbowSkeleton with { WalkSpeed = balance.CrossbowSkeleton.WalkSpeed * slow, EvadeSpeed = balance.CrossbowSkeleton.EvadeSpeed * slow, MaxHealth = Health(balance.CrossbowSkeleton.MaxHealth) },
            CryptWarden = balance.CryptWarden with { Speed = balance.CryptWarden.Speed * slow, MaxHealth = Health(balance.CryptWarden.MaxHealth) },
            Gorm = balance.Gorm with { Speed = balance.Gorm.Speed * slow, MaxHealth = Health(balance.Gorm.MaxHealth) },
        };

        // The player in the third row, the enemy whole cells of 2 m before them.
        var row = 2 + (distance / 2);
        char? symbol = enemy switch { "ghoul" or "strong-ghoul" => 'G', "bat" => 'B', "gorm" => 'T', "dummy" => 'D', _ => null };
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, row + 6).Select(z => string.Concat(Enumerable.Range(0, 7).Select(
            x => (x, z) == (3, 2) ? 'P' : (x, z) == (3, row) && symbol is { } there ? there : '.')))));
        (int, int)[] cell = [(3, row)];
        level = enemy switch
        {
            "skeleton" => level.WithEnemies([], [], skeletonCells: cell),
            "warden" => level.WithEnemies([], [], wardenCells: cell),
            _ => level,
        };
        return new GameWorld(level, seed, balance);
    }

    /// <summary>The player gets throwing knives; the slot to select, or none if there is nothing to select.</summary>
    public static int Take(GameWorld world)
    {
        world.Give(world.Player, GiveOptions.Find("throwingknives"));
        return Enumerable.Range(0, world.Player.RangedSlots.Count).First(index => world.Player.RangedSlots[index]?.Kind == WeaponKind.ThrowingKnives);
    }

    /// <summary>
    /// The player looks at some point of the first enemy's round bodies, past it by about <paramref name="error"/> (radians,
    /// the spread of a normal distribution). False if there is none to hit.
    /// </summary>
    public static bool Aim(GameWorld world, Random random, float error)
    {
        if (world.Targets.FirstOrDefault(target => target.IsHittable) is not { } target)
        {
            return false;
        }

        var off = new Vector2(Normal(random), Normal(random)) * error;
        var body = target.ShotBodies[random.Next(target.ShotBodies.Count)];
        var to = body.Position + new Vector3(0f, body.Height * random.NextSingle(), 0f) - world.Player.EyePosition;
        var (yaw, pitch) = (MathF.Atan2(to.X, to.Z) + off.X, MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) + off.Y);
        PhotoStudio.Face(
            world.Player, world.Player.EyePosition + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)));
        return true;
    }

    private static float Normal(Random random) =>
        MathF.Sqrt(-2f * MathF.Log(1f - random.NextSingle())) * MathF.Cos(MathF.Tau * random.NextSingle());
}
