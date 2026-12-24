using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The crypt warden's death (issue #1546), filmed: a warden with one point of health in a bare hall, shot after half a
/// second, then the whole fall until he is gone. Where he stands and where it is seen from are those of the films of the
/// accepted probe #1264, so both can be laid side by side. His silver is not drawn to the player here, so it stays in
/// sight.
/// </summary>
internal static class CryptWardenDeathScenes
{
    // The tick of the shot, and how many ticks are filmed from it on: a little longer than he lies.
    private const int Shot = 29;
    private const int After = 165;

    public static IEnumerable<MotionScene> Clips() =>
    [
        Death("crypt-warden-death", "in front of the player, 3.6 m away", new(9f, 0f, 11f), new(9f, 0f, 7.4f)),
        Death("crypt-warden-death-side", "seen from his side", new(9f, 0f, 11f), new(9f, 0f, 7.4f), Extra.Side),
        Death("crypt-warden-death-far", "8 m away", new(9f, 0f, 13f), new(9f, 0f, 5f)),
        Death("crypt-warden-death-wall", "close to a wall", new(2.55f, 0f, 11f), new(3.7f, 0f, 7.3f)),
        Death("crypt-warden-death-column", "where a column stands in the way of his staff", new(9f, 0f, 11f), new(10.8f, 0f, 7.5f), Extra.Column),
        Death("crypt-warden-death-blow", "while he draws back for his blow", new(9f, 0f, 9f), new(9f, 0f, 6.5f), Extra.Blow),
        Death("crypt-warden-death-ring", "while he announces the light ring, which flickers out", new(9f, 0f, 11f), new(9f, 0f, 6.5f), Extra.Ring),
    ];

    private enum Extra
    {
        None,
        Side,
        Column,
        Blow,
        Ring,
    }

    private static MotionScene Death(string name, string where, Vector3 stands, Vector3 from, Extra extra = Extra.None) => new(
        name,
        $"A crypt warden dies {where}: he goes down on his knees, his loot falls from his belt, the lantern goes out, he falls apart (issue #1546).",
        studio =>
        {
            var world = Hall(studio.Balance, stands, from, extra);
            var warden = world.CryptWardens[0];
            var shot = int.MaxValue;
            return new PhotoSetup(world)
            {
                Ticks = 400,
                ShowsOnlyTheWorld = true,
                Input = tick =>
                {
                    if (tick == 0)
                    {
                        world.Player.PlaceAt(from);
                    }

                    // He is held in place until the shot, so every film shows him where it is meant to.
                    if (tick <= shot)
                    {
                        warden.PlaceAt(stands);
                    }

                    var fire = shot == int.MaxValue && ReadyToDie(warden, tick, extra);
                    if (fire)
                    {
                        shot = tick;
                    }

                    if (tick <= shot)
                    {
                        PhotoStudio.Face(world.Player, stands + new Vector3(0f, 1.1f, 0f));
                    }
                    else if (tick == shot + 1)
                    {
                        Watch(world.Player, stands, from, extra);
                    }

                    return PlayerInput.None with { Shoot = fire };
                },
                StopWhen = ran => warden.IsDead && ran.Ticks >= shot + After,
            };
        });

    private static bool ReadyToDie(CryptWarden warden, int tick, Extra extra) => extra switch
    {
        Extra.Blow => warden is { State: CryptWardenState.WindingUp, WindUpProgress: >= 0.8f },
        Extra.Ring => warden is { State: CryptWardenState.WindingUpRing, RingProgress: >= 0.6f },
        _ => tick >= Shot,
    };

    // After the shot the camera looks a little lower, at the kneeling figure; from the side, without the staff in the way.
    private static void Watch(Player player, Vector3 stands, Vector3 from, Extra extra)
    {
        var ahead = Vector3.Normalize(from - stands);
        var middle = stands;
        if (extra == Extra.Side)
        {
            middle += ahead * 0.5f;
            player.PlaceAt(middle - (new Vector3(ahead.Z, 0f, -ahead.X) * 3.6f));
        }

        PhotoStudio.Face(player, middle + new Vector3(0f, 0.8f, 0f));
    }

    // A hall of 9 by 10 cells (walls up to x = 2 m and from x = 16 m on).
    private static GameWorld Hall(Balance studio, Vector3 stands, Vector3 from, Extra extra)
    {
        var text = string.Join('\n', Enumerable.Range(0, 10).Select(z => new string(
            [.. Enumerable.Range(0, 9).Select(x => x == 0 || z == 0 || x == 8 || z == 9 ? '#' : x == 4 && z == 2 ? 'P' : '.')])));
        var level = LevelParser.Parse(text).WithEnemies([], [], null, [((int)(stands.X / Level.CellSize), (int)(stands.Z / Level.CellSize))]);
        if (extra == Extra.Column)
        {
            var ahead = Vector3.Normalize(from - stands);
            var at = stands + (new Vector3(ahead.Z, 0f, -ahead.X) * 0.95f) + (ahead * 1.05f);
            level = level.WithColumns([new Column(at.X, at.Z)]);
        }

        var warden = studio.CryptWarden with { MaxHealth = 1 };
        if (extra == Extra.Ring)
        {
            warden = warden with { RingInterval = 0.1f, RingIntervalHurtAllies = 0.1f };
        }

        var balance = studio with { CryptWarden = warden, Silver = studio.Silver with { CollectDelay = 1000f } };
        return new GameWorld(level, PhotoStudio.Seed, balance) { Surfaces = SurfaceVariants.Plain };
    }
}
