using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The stagger (issue #1086) as a player sees it, next to what it must not be mistaken for (issue #1089): the same ghoul in the same
/// place stunned, staggered and striking, then the other enemies. They come on by the rules; only their health is changed, and the
/// weapon is chosen so that the blow does not move the ghoul.
/// </summary>
internal static class StaggerScenes
{
    // So much health that no blow of a scene kills.
    private const int Tough = 100_000;

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("stagger-ghoul", "A fully charged blow of the silver blade staggers a ghoul that crawls at the player; the player looks on (issue #1089).",
            studio => Blow(studio, 'G', 136), FrameEvery: 1),
        new("stagger-ghoul-stunned", "The same ghoul in the same place stunned instead: it stands, sparks circle above its head.",
            studio => Stunned(studio), FrameEvery: 1),
        new("stagger-ghoul-strikes", "The same ghoul is left alone and strikes the player.",
            studio => Strikes(studio), FrameEvery: 1),
        new("stagger-strong-ghoul", "The blow of the silver blade against the strong ghoul.",
            studio => Blow(studio, 'V', 136), FrameEvery: 1),
        new("stagger-ghoul-axe", "The ghoul staggered by the hunter's axe.",
            studio => Blow(studio, 'G', 144, WeaponKind.HuntersAxe), FrameEvery: 1),
        new("stagger-ghoul-club", "The ghoul staggered by the club, which also pushes it away.",
            studio => Blow(studio, 'G', 142, WeaponKind.Club), FrameEvery: 1),
        new("stagger-ghoul-whip", "The ghoul staggered by the whip, which also pulls it in.",
            studio => Blow(studio, 'G', 132, WeaponKind.Whip), FrameEvery: 1),
        new("stagger-bat", "A bat staggered by the whip, which also pulls it in.",
            studio => Blow(studio, 'B', 132, WeaponKind.Whip), FrameEvery: 1),
        new("stagger-warden", "A crypt warden staggered by the silver blade.",
            studio => Blow(studio, 'W', 289), FrameEvery: 1),
        new("stagger-crossbow-skeleton", "A crossbow skeleton staggered by the whip.",
            studio => Blow(studio, 'S', 136, WeaponKind.Whip), FrameEvery: 1),
        new("stun-gorm-walks", "Gorm walks at the player and is stunned on the way: he does not stop, he only walks slower.",
            GormWalksOn),
    ];

    // The player charges while the enemy comes on and lets go when it is within reach and free to be staggered.
    private static PhotoSetup Blow(PhotoStudio studio, char kind, int ticks, WeaponKind weapon = WeaponKind.SilverBlade)
    {
        var world = CounterScenes.Hall(Tougher(studio.Balance), kind, [(4, 6)], 12, lit: true, Tough);
        world.Player.EquipMelee(weapon);
        var enemy = world.Enemies.Single();
        var full = SimulationClock.SecondsToTicks(world.Balance.Melee(weapon).ChargeTime) + 1;
        var (held, struck) = (0, false);
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = _ =>
            {
                if (struck)
                {
                    return PlayerInput.None;
                }

                CounterScenes.Aim(world, enemy);
                var near = Vector3.Distance(enemy.Body.Position with { Y = 0f }, world.Player.Position with { Y = 0f }) <= Near(kind, weapon);
                struck = held >= full && near;
                held++;
                // The bat and the skeleton keep their distance: the player goes after them.
                return PlayerInput.None with { Melee = !struck, Move = kind is 'B' or 'S' && !near ? Vector2.UnitY : Vector2.Zero };
            },
        };
    }

    // Just inside the reach of the weapon; the enemies that keep away are struck from where they stop.
    private static float Near(char kind, WeaponKind weapon) => (kind, weapon) switch
    {
        ('G' or 'V', WeaponKind.Whip) => 3f,
        ('G' or 'V', WeaponKind.Club) => 2.1f,
        ('G' or 'V', _) => 2.6f,
        (_, WeaponKind.Whip) => 5f,
        _ => 2.2f,
    };

    private static PhotoSetup Stunned(PhotoStudio studio)
    {
        var world = CounterScenes.Hall(Tougher(studio.Balance), 'G', [(4, 6)], 12, lit: true, Tough);
        var enemy = world.Enemies.Single();
        var stunned = false;
        return new PhotoSetup(world)
        {
            Ticks = 136,
            Input = _ =>
            {
                if (!stunned)
                {
                    CounterScenes.Aim(world, enemy);
                    if (Vector3.Distance(enemy.Body.Position with { Y = 0f }, world.Player.Position with { Y = 0f }) <= Near('G', WeaponKind.SilverBlade))
                    {
                        world.ApplyStatus(enemy, StatusKind.Stun, world.Player);
                        stunned = true;
                    }
                }

                return PlayerInput.None;
            },
        };
    }

    private static PhotoSetup Strikes(PhotoStudio studio)
    {
        var world = CounterScenes.Hall(Tougher(studio.Balance), 'G', [(4, 6)], 12, lit: true, Tough);
        var ghoul = world.Ghouls.Single();
        var struck = false;
        return new PhotoSetup(world)
        {
            Ticks = 144,
            Input = _ =>
            {
                struck |= ghoul.State == GhoulState.Recovering;
                if (!struck)
                {
                    CounterScenes.Aim(world, ghoul);
                }

                return PlayerInput.None;
            },
        };
    }

    // He only walks here: his attacks would begin at once and hide what the stun does to his walk.
    private static PhotoSetup GormWalksOn(PhotoStudio studio)
    {
        var balance = studio.Balance with { Gorm = studio.Balance.Gorm with { NearRange = 0.01f, FarRange = 0.02f, ChaseThrowTime = 0f } };
        var world = CounterScenes.Hall(Tougher(balance), 'T', [(4, 8)], 12, lit: true, Tough);
        var gorm = world.Gorm!;
        return new PhotoSetup(world)
        {
            Ticks = 210,
            Input = tick =>
            {
                CounterScenes.Aim(world, gorm);
                if (tick == StunnedAfter)
                {
                    world.ApplyStatus(gorm, StatusKind.Stun, world.Player);
                }

                return PlayerInput.None;
            },
        };
    }

    // So many ticks Gorm walks at his full pace before the stun.
    private const int StunnedAfter = 70;

    private static Balance Tougher(Balance balance) => balance with { Player = balance.Player with { MaxHealth = Tough } };
}
