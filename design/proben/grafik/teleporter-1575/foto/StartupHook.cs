// Picture tool only (issue #1575): free cameras around a teleporter of level 0 or of the empty hall, and a film once around it,
// in the running hidden photo process and without touching a source file. See foto.sh.
//   TELE="name,site,distance,angle,state,look,hands;..."
//     site      start | gate | midway | hall   (the three fixed places of issue #979, or the empty hall of the photo scenes)
//               corner | cornerstraight: the start room's corner to the right of the exit, as seen by a player who looks at the
//               exit; the show side looks out of the corner (diagonal) or straight away from the wall of the exit
//     distance  metres from the middle; angle in degrees from its show side; state u(nlocked) | l(ocked)
//     look      height of the point looked at; hands 1 | 0. optional 8th: eye lifted by so many metres
//   TELE_FILM="name,distance,look,state"   one turn in 6 seconds in the hall (--clip name)
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

internal class StartupHook
{
    public static void Initialize() => TeleporterSzenen.Add();
}

internal static class TeleporterSzenen
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    private const int Turn = 360;

    public static void Add()
    {
        var photos = Backing(PhotoScenes.All);
        photos.Clear();                                              // --photo all then takes only these
        foreach (var entry in Split("TELE"))
        {
            var p = entry.Split(',');
            photos.Add(new PhotoScene(p[0], "teleporter, free camera", studio =>
            {
                var (world, one) = Find(studio, p[1], p[4] == "u");
                Stand(world, one, F(p[2]), F(p[3]), F(p[5]), p.Length > 7 ? F(p[7]) : 0f);
                return new PhotoSetup(world) { ShowsOnlyTheWorld = p[6] != "1" };
            }));
        }

        var films = Backing(MotionScenes.All);
        foreach (var entry in Split("TELE_FILM"))
        {
            var p = entry.Split(',');
            films.Add(new MotionScene(p[0], "once around the teleporter", studio =>
            {
                var (world, one) = Find(studio, "hall", p[3] == "u");
                var tick = 0;
                Stand(world, one, F(p[1]), 0f, F(p[2]), 0f);
                return new PhotoSetup(world)
                {
                    Ticks = Turn,
                    ShowsOnlyTheWorld = true,
                    StopWhen = _ =>
                    {
                        Stand(world, one, F(p[1]), ++tick * 360f / Turn, F(p[2]), 0f);
                        return false;
                    },
                };
            }));
        }
    }

    private static (GameWorld World, Teleporter One) Find(PhotoStudio studio, string site, bool unlocked)
    {
        var world = site == "hall" ? studio.TeleporterHall(6f, true) : studio.AtAntechamberEntrance();
        foreach (var name in new[] { "_ghouls", "_bats", "_wardens" })     // nobody else in the picture
        {
            (typeof(GameWorld).GetField(name, Hidden)!.GetValue(world) as System.Collections.IList)?.Clear();
        }

        var plan = site switch { "gate" => TeleporterSite.BossGate, "midway" => TeleporterSite.Midway, _ => TeleporterSite.Start };
        foreach (var each in world.Teleporters)
        {
            typeof(Teleporter).GetProperty(nameof(Teleporter.IsUnlocked))!.GetSetMethod(true)!.Invoke(each, [unlocked]);
        }

        var one = world.Teleporters.First(each => each.Plan.Site == plan);
        if (site.StartsWith("corner", StringComparison.Ordinal))
        {
            ToTheCorner(world, one, diagonal: site == "corner");
        }

        return (world, one);
    }

    // From its cell left of the exit along the wall of the exit to the last floor cell on the right.
    private static void ToTheCorner(GameWorld world, Teleporter one, bool diagonal)
    {
        var plan = one.Plan;
        var away = Vector2.Normalize(plan.Facing);                             // from the wall of the exit into the room
        var right = new Vector2(away.Y, -away.X);                              // right-hand side of somebody who looks at the exit
        var (x, z) = (plan.X, plan.Z);
        while (!world.Level[x + (int)MathF.Round(right.X), z + (int)MathF.Round(right.Y)].IsSolid)
        {
            (x, z) = (x + (int)MathF.Round(right.X), z + (int)MathF.Round(right.Y));
        }

        var facing = diagonal ? Vector2.Normalize(away - right) : away;
        SetBacking(one, nameof(Teleporter.Plan), plan with { X = x, Z = z, Facing = facing });
        SetBacking(one, nameof(Teleporter.Position), world.Level.CellCenter(x, z));
    }

    private static void SetBacking(object owner, string property, object value) =>
        owner.GetType().GetField($"<{property}>k__BackingField", Hidden)!.SetValue(owner, value);

    private static void Stand(GameWorld world, Teleporter one, float distance, float angle, float look, float lift)
    {
        var front = one.Facing.LengthSquared() > 0.1f ? Vector3.Normalize(one.Facing) : Vector3.UnitZ;
        var away = Vector3.Transform(front, Matrix4x4.CreateRotationY(angle * MathF.PI / 180f));
        typeof(Player).GetMethod("PlaceAt", Hidden)!.Invoke(world.Player, [one.Position + (away * distance) + new Vector3(0f, lift, 0f)]);
        PhotoStudio.Face(world.Player, one.Position + new Vector3(0f, look, 0f));
    }

    private static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static string[] Split(string name) => (Environment.GetEnvironmentVariable(name) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper) =>
        wrapper as List<T> ?? (List<T>)wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType)).GetValue(wrapper)!;
}
