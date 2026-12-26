using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The counter (issue #1087) as a player sees it: the star in the enemy's eyes, a blow that comes too early and one that
/// counters. The enemies come on and strike by the rules; only their health is changed (and once the reach of a ghoul, so
/// that it shows its star from far away).
/// </summary>
internal static class CounterScenes
{
    // A good blow: so many ticks after the star's first picture. The one too early comes as soon as the enemy announces its
    // attack, so that the blade also arrives in the picture before the star flashes.
    private const int Reaction = 8;

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("counter-ghoul", "The silver blade against a ghoul: a charged blow too early, then one on the star - it breaks the blow off and hurls the ghoul back (issue #1087).",
            studio => Fight(studio, WeaponKind.SilverBlade, 'G', 5, 300, 2)),
        new("counter-strong-ghoul", "The same against the strong ghoul, which flies only a little.",
            studio => Fight(studio, WeaponKind.SilverBlade, 'V', 5, 320, 2)),
        new("counter-warden", "The same against a crypt warden.",
            studio => Fight(studio, WeaponKind.SilverBlade, 'W', 2, 420, 2)),
        new("counter-bat", "A whip blow on the star of a bat about to spit: it is flung away and pulled in.",
            studio => Fight(studio, WeaponKind.Whip, 'B', 3, 170, 1)),
        new("counter-whip-wall", "The whip on the star of a ghoul with a wall behind it: against the wall, then pulled in.",
            studio => Fight(studio, WeaponKind.Whip, 'G', 1, 160, 1, depth: 6)),
        new("counter-star-far", "Two ghouls 8 m away flash their stars in bright candlelight; nobody strikes.",
            studio => Far(studio, lit: true)),
        new("counter-star-far-dark", "The same without candles, by the lantern alone.",
            studio => Far(studio, lit: false)),
    ];

    private static PhotoSetup Fight(PhotoStudio studio, WeaponKind weapon, char kind, int cells, int ticks, int blows, int depth = 12)
    {
        var world = Hall(studio.Balance, kind, [(4, 2 + cells)], depth, lit: true);
        world.Player.EquipMelee(weapon);
        var enemy = world.Enemies.Single();
        var full = SimulationClock.SecondsToTicks(world.Balance.Melee(weapon).ChargeTime) + 1;
        var (held, openFor, struck) = (0, 0, 0);
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = _ =>
            {
                Aim(world, enemy);
                openFor = enemy.CounterWindow.IsOpen ? openFor + 1 : 0;
                var now = struck < blows - 1 ? Announces(enemy) && openFor == 0 : openFor >= Reaction;
                var letsGo = held >= full && now;
                struck += letsGo ? 1 : 0;
                var press = world.Player.MeleeCharge.IsCharging ? !letsGo : struck < blows && world.Player.MeleeCooldown.IsReady;
                held = press ? held + 1 : 0;
                return PlayerInput.None with { Melee = press };
            },
        };
    }

    private static PhotoSetup Far(PhotoStudio studio, bool lit)
    {
        var balance = studio.Balance with { Ghoul = studio.Balance.Ghoul with { AttackReach = 9f } };
        var world = Hall(balance, 'G', [(4, 6), (5, 6)], 12, lit: false);
        if (lit)
        {
            // Close before both of them, so the light falls on their faces.
            var level = world.Level.WithLights(
                [new(new Vector3(8f, 1.05f, 12f), RoomLightKind.Candelabrum), new(new Vector3(10f, 1.05f, 12f), RoomLightKind.Candelabrum), new(new Vector3(12f, 1.05f, 12f), RoomLightKind.Candelabrum)]);
            world = new GameWorld(level, PhotoStudio.Seed, world.Balance);
        }

        PhotoStudio.Face(world.Player, world.Level.CellCenter(4, 6) + new Vector3(0f, 0.8f, 0f));
        return new PhotoSetup(world) { Ticks = 100 };
    }

    private static bool Announces(IEnemy enemy) => enemy switch
    {
        Ghoul ghoul => ghoul.IsAnnouncingBlow,
        Bat bat => bat.SpitWindUpProgress > 0f,
        CryptWarden warden => warden.IsAnnouncingBlow || warden.IsAnnouncingRing,
        _ => false,
    };

    private static void Aim(GameWorld world, IEnemy enemy) =>
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height * 0.55f, 0f));

    // A hall 7 cells wide and depth cells long inside its walls, the player at one end, with or without candle stands along it.
    private static GameWorld Hall(Balance balance, char kind, (int X, int Z)[] at, int depth, bool lit)
    {
        var chance = kind == 'V' ? 1f : 0f;
        balance = balance with
        {
            Ghoul = balance.Ghoul with { MaxHealth = 100_000 },
            Bat = balance.Bat with { MaxHealth = 100_000 },
            CryptWarden = balance.CryptWarden with { MaxHealth = 100_000, RingTriggerRange = 0.01f },
            Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = chance, ChancePerStep = 0f, MaxChance = chance } },
        };
        var map = string.Join('\n', Enumerable.Range(0, depth).Select(z => string.Concat(Enumerable.Range(0, 9).Select(
            x => x is 0 or 8 || z == 0 || z == depth - 1 ? '#' : x == 4 && z == 2 ? 'P' : '.'))));
        var level = LevelParser.Parse(map).WithEnemies(kind is 'G' or 'V' ? at : [], kind == 'B' ? at : [], null, kind == 'W' ? at : []);
        if (lit)
        {
            level = level.WithLights(
            [
                .. from z in Enumerable.Range(1, depth - 2).Where(z => z % 3 == 1)
                   from x in new[] { 2.6f, 15.4f }
                   select new RoomLight(new Vector3(x, 1.05f, (z * World.Level.CellSize) + 1f), RoomLightKind.Candelabrum),
            ]);
        }

        return new GameWorld(level, PhotoStudio.Seed, balance);
    }
}
