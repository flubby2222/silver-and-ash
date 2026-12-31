using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The counter (issue #1087) as a player sees it: the flash in the enemy's eyes, a blow that comes too early and one that
/// counters. The enemies come on and strike by the rules; only their health is changed (and once the reach of a ghoul, so
/// that it shows its star from far away).
/// </summary>
internal static class CounterScenes
{
    // A good blow: so many ticks after the star's first picture. The one too early comes as soon as the enemy announces its
    // attack, before the star - with a short warning (a ghoul's) the blade arrives when the star already stands.
    private const int Reaction = 8;

    // So much health that no blow of a scene kills.
    private const int Tough = 100_000;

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
        new("counter-blade", "One counter with the blade against a ghoul, every tick a picture; the player looks on: flash, impact, zoom, flight.",
            studio => Blow(studio, WeaponKind.SilverBlade), FrameEvery: 1),
        new("counter-axe", "The same with the hunter's axe.",
            studio => Blow(studio, WeaponKind.HuntersAxe), FrameEvery: 1),
        new("counter-club", "The same with the club.",
            studio => Blow(studio, WeaponKind.Club), FrameEvery: 1),
        new("counter-whip", "The same with the whip, which then pulls the ghoul in.",
            studio => Blow(studio, WeaponKind.Whip), FrameEvery: 1),
        new("counter-blade-strong-ghoul", "The same with the blade against the strong ghoul.",
            studio => Blow(studio, WeaponKind.SilverBlade, 'V'), FrameEvery: 1),
        new("counter-kill-axe", "The axe counters a ghoul and kills it with the same blow; the ghoul has the health of the game.",
            studio => Blow(studio, WeaponKind.HuntersAxe, kills: true), FrameEvery: 1),
        new("counter-kill-blade", "The same with the blade, against a ghoul that is nearly dead.",
            studio => Blow(studio, WeaponKind.SilverBlade, kills: true), FrameEvery: 1),
        new("counter-kill-whip", "The same with the whip.",
            studio => Blow(studio, WeaponKind.Whip, kills: true), FrameEvery: 1),
        new("counter-kill-bat", "The same against a nearly dead bat about to spit: it is hit in the air and only falls once the whip arrives.",
            studio => Fight(studio, WeaponKind.Whip, 'B', 3, 170, 1, looksOn: true, health: 1), FrameEvery: 1),
        new("counter-eyes-2m", "A ghoul 2 m away draws back and its eyes flash, every tick a picture; nobody strikes.",
            studio => Eyes(studio, 'G', 1, 34), FrameEvery: 1),
        new("counter-eyes-4m", "The same from 4 m.",
            studio => Eyes(studio, 'G', 2, 34), FrameEvery: 1),
        new("counter-eyes-8m", "The same from 8 m.",
            studio => Eyes(studio, 'G', 4, 34), FrameEvery: 1),
        new("counter-eyes-strong-ghoul", "The eyes of the strong ghoul from 4 m.",
            studio => Eyes(studio, 'V', 2, 34), FrameEvery: 1),
        new("counter-eyes-warden", "The one eye of the crypt warden from 4 m.",
            studio => Eyes(studio, 'W', 2, 64), FrameEvery: 1),
        new("counter-eyes-bat", "The eyes of a bat from 4 m before it spits.",
            studio => Eyes(studio, 'B', 2, 160), FrameEvery: 1),
        new("counter-eyes-crossbow-skeleton", "The sockets of the crossbow skeleton from 6 m, just before it shoots (issue #334).",
            studio => Eyes(studio, 'S', 3, 110), FrameEvery: 1),
        new("counter-whip-crossbow-skeleton", "The whip counters the crossbow skeleton from 6 m: it breaks the shot off, is hurled a little and then pulled in.",
            studio => Fight(studio, WeaponKind.Whip, 'S', 3, 260, 1), FrameEvery: 1),
    ];

    private static PhotoSetup Fight(PhotoStudio studio, WeaponKind weapon, char kind, int cells, int ticks, int blows, int depth = 12, bool looksOn = false, int health = Tough)
    {
        var world = Hall(studio.Balance, kind, [(4, 2 + cells)], depth, lit: true, health);
        world.Player.EquipMelee(weapon);
        var enemy = world.Enemies.Single();
        var full = SimulationClock.SecondsToTicks(world.Balance.Melee(weapon).ChargeTime) + 1;
        var (held, openFor, struck) = (0, 0, 0);
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = _ =>
            {
                if (!looksOn || struck == 0)
                {
                    Aim(world, enemy);
                }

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

    // After the blow the player looks on without following the enemy: what moves then is the camera's answer alone.
    private static PhotoSetup Blow(PhotoStudio studio, WeaponKind weapon, char kind = 'G', bool kills = false)
    {
        var health = !kills ? Tough : weapon == WeaponKind.HuntersAxe ? studio.Balance.Ghoul.MaxHealth : 1;
        return Fight(studio, weapon, kind, 5, 215, 1, looksOn: true, health: health);
    }

    // One enemy so many cells away that stands where it is and announces its attack from there at once; the ticks reach just past the window.
    private static PhotoSetup Eyes(PhotoStudio studio, char kind, int cells, int ticks)
    {
        var balance = studio.Balance with
        {
            Ghoul = studio.Balance.Ghoul with { AttackReach = 9f },
            CryptWarden = studio.Balance.CryptWarden with { AttackReach = 9f },
        };
        var world = Hall(balance, kind, [(4, 2 + cells)], 12, lit: true);
        var enemy = world.Enemies.Single();
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = _ =>
            {
                Aim(world, enemy);
                return PlayerInput.None;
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
        CrossbowSkeleton skeleton => skeleton.State == CrossbowSkeletonState.Announcing,
        _ => false,
    };

    internal static void Aim(GameWorld world, IEnemy enemy) =>
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height * 0.55f, 0f));

    // A hall 7 cells wide and depth cells long inside its walls, the player at one end, with or without candle stands along it.
    internal static GameWorld Hall(Balance balance, char kind, (int X, int Z)[] at, int depth, bool lit, int health = Tough)
    {
        var chance = kind == 'V' ? 1f : 0f;
        balance = balance with
        {
            Ghoul = balance.Ghoul with { MaxHealth = health },
            Bat = balance.Bat with { MaxHealth = health },
            CryptWarden = balance.CryptWarden with { MaxHealth = health, RingTriggerRange = 0.01f },
            CrossbowSkeleton = balance.CrossbowSkeleton with { MaxHealth = health },
            GhoulLeap = balance.GhoulLeap with { Chance = 0f },   // the leap of the strong ghoul has scenes of its own (GhoulLeapScenes)
            Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = chance, ChancePerStep = 0f, MaxChance = chance } },
        };
        var map = string.Join('\n', Enumerable.Range(0, depth).Select(z => string.Concat(Enumerable.Range(0, 9).Select(
            x => x is 0 or 8 || z == 0 || z == depth - 1 ? '#' : x == 4 && z == 2 ? 'P' : '.'))));
        var level = LevelParser.Parse(map).WithEnemies(kind is 'G' or 'V' ? at : [], kind == 'B' ? at : [], kind == 'T' ? at : null, kind == 'W' ? at : [], kind == 'S' ? at : []);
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
