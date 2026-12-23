using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Probe;

// PROBE, not for main (issue #1464): three takes on the pistol's smoke, filmed from the real game.
// SILVER_SMOKE_PROBE = heute | a | b picks the take; SILVER_SMOKE_LAYER = all | nosmoke | nohit | clean | empty switches
// layers off for measuring only (nosmoke: no muzzle smoke; nohit: no hit effect at the target; clean: neither;
// empty: clean and without the target, to find the target's pixels). The flash and the light of the shot always stay.
internal static class SmokeProbe
{
    public const int Rest = 12;
    private const int After = 60;

    public static string Variant => (Environment.GetEnvironmentVariable("SILVER_SMOKE_PROBE") ?? "").ToLowerInvariant();

    public static bool Active => Variant.Length > 0;

    private static string Layer => Environment.GetEnvironmentVariable("SILVER_SMOKE_LAYER") is { Length: > 0 } layer ? layer : "all";

    public static bool Smoke => !Active || Layer is "all" or "nohit";

    public static bool Hit => !Active || Layer is "all" or "nosmoke";

    public static bool Target => !Active || Layer != "empty";

    public static IReadOnlyList<MotionScene> Scenes() =>
    [
        TableScene("tisch-2m"),
        GhoulScene("ghul-2m", 2),
        GhoulScene("ghul-6m", 6),
    ];

    // The breakable table of probe #1457 with one shot into its top: it keeps standing and shows its damage.
    private static MotionScene TableScene(string name) =>
        BreakProbe.SmokeScene(name, new BreakConfig("tisch", 2f, Melee: false) { Aims = [BreakProbe.Middle], Gap = 60 }, Rest + After);

    // A ghoul that cannot walk and does not die of the one shot, so every take sees the same figure.
    private static MotionScene GhoulScene(string name, int metres) =>
        new(name, "probe: " + name, studio =>
        {
            var still = studio.Balance with { Ghoul = studio.Balance.Ghoul with { Speed = 0f, MaxHealth = 100000 } };
            var figure = studio.Arena('G', metres, balance: still);
            var body = figure.Ghouls.Single().Body;
            var aim = body.Position + new Vector3(0f, body.Height / 2f, 0f);
            var world = figure;   // the empty layer only leaves the ghoul undrawn (WorldPainter)
            PhotoStudio.Face(world.Player, aim);
            return new PhotoSetup(world)
            {
                Ticks = Rest + After,
                Input = tick => PlayerInput.None with { Shoot = tick == Rest },
            };
        }, 1);

    // ----- The takes -----

    // The squares of one cloud as take heute, a or b shows them.
    public static int Squares(MuzzleSmokeCloud cloud, Span<WorldSquare> squares)
    {
        var tick = cloud.Tick;
        var count = 0;
        for (var index = 0; index < MuzzleBlast.PuffCount; index++)
        {
            var shown = Variant switch
            {
                "a" => Short(index, tick),
                "b" => Aside(index, tick),
                _ => MuzzleBlast.Puff(index, tick),
            };
            if (shown is not { } square)
            {
                continue;
            }

            var offset = (cloud.Along * square.Along) + (cloud.Across * square.Side) + (cloud.Up * square.Rise);
            if (Variant == "b")
            {
                offset += Drift(cloud, index, tick);
            }

            squares[count++] = new WorldSquare(cloud.Origin + (offset * cloud.Scale), square.Size * cloud.Scale, square.Shade);
        }

        return count;
    }

    // Take A, "kurz": the same burst for the first ticks, then the squares go one after the other, the last at tick 19;
    // each one steps through the greys on its own shorter life and shrinks in its last three ticks.
    private static readonly int[] ShortEnd = [13, 16, 11, 18, 12, 19, 15, 10, 17, 14];

    private static BlastSquare? Short(int index, int tick)
    {
        var end = ShortEnd[index];
        if (tick >= end || MuzzleBlast.Puff(index, tick) is not { } square)
        {
            return null;
        }

        var left = end - tick;
        var size = square.Size * (left > 3 ? 1f : left > 1 ? 0.7f : 0.45f);
        var shade = tick < MuzzleBlast.FlashTicks ? square.Shade
            : ((float)tick / end) switch
            {
                < 0.4f => BlastShade.SmokeYoung,
                < 0.6f => BlastShade.SmokeMiddle,
                < 0.8f => BlastShade.SmokeOld,
                _ => BlastShade.SmokeLast,
            };
        return Together(square, tick, ShortEnd, 0.5f * Ease((tick - 9) / 6f)) with { Size = size, Shade = shade };
    }

    // The square drawn towards the common middle of those still there, so what is left stays one thing instead of
    // single squares hanging in the air.
    private static BlastSquare Together(BlastSquare square, int tick, int[] ends, float how)
    {
        var middle = Vector3.Zero;
        var alive = 0;
        for (var other = 0; other < MuzzleBlast.PuffCount; other++)
        {
            if (tick < ends[other] && MuzzleBlast.Puff(other, tick) is { } puff)
            {
                middle += new Vector3(puff.Along, puff.Side, puff.Rise);
                alive++;
            }
        }

        middle /= Math.Max(1, alive);
        var at = Vector3.Lerp(new Vector3(square.Along, square.Side, square.Rise), middle, how);
        return square with { Along = at.X, Side = at.Y, Rise = at.Z };
    }

    // Take B, "zur Seite": the same burst for the first ticks, then the cloud is blown off the line of sight, out to the
    // side of the gun, as one thinner wisp: smaller squares that draw together, four of the ten going early, the rest
    // gone by tick 30.
    private static BlastSquare? Aside(int index, int tick)
    {
        var end = WispEnd[index];
        if (tick >= end || MuzzleBlast.Puff(index, tick) is not { } square)
        {
            return null;
        }

        var shrink = 1f - (0.45f * Ease((tick - 5) / 10f));
        var left = end - tick;
        var size = square.Size * shrink * (left > 3 ? 1f : left > 1 ? 0.7f : 0.5f);

        return Together(square, tick, WispEnd, 0.4f * Ease((tick - 6) / 10f)) with { Size = size };
    }

    // The tick at which each square of take B is gone.
    private static readonly int[] WispEnd = [28, 12, 30, 10, 25, 14, 29, 22, 17, 27];

    private static Vector3 Drift(MuzzleSmokeCloud cloud, int index, int tick)
    {
        // Screen right in the cloud's own vectors (its picture plane at the shot).
        var right = (cloud.Along * Vector3.Dot(cloud.Up, cloud.Across)) - (cloud.Across * Vector3.Dot(cloud.Up, cloud.Along));
        var age = Math.Max(0, tick - 4);

        // Quick at first, then slower: probe pixels of the 480 lines picture at the muzzle.
        var out_ = (135f + (4f * (index % 4))) * (1f - MathF.Exp(-age / 9f));
        var down = 18f * (1f - MathF.Exp(-age / 9f));
        return ((right * out_) - (cloud.Up * down)) * MuzzleBlast.PixelMetres;
    }

    private static float Ease(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }
}
