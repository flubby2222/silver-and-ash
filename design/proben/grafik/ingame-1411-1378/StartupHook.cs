// Picture tool only: adds close-up photo scenes of the showroom hunter to the running (hidden) photo process
// without touching a source file. Loaded with DOTNET_STARTUP_HOOKS=<Nah.dll>.
// NAH_SCENES="name,azimuthDeg,distance,sideOffset,lookHeight;..." (azimuth 0 = straight in front of him).
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Showroom;

internal class StartupHook
{
    public static void Initialize() => Nah.Add(Environment.GetEnvironmentVariable("NAH_SCENES") ?? "");
}

internal static class Nah
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public static void Add(string spec)
    {
        var list = Backing(PhotoScenes.All);
        foreach (var entry in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = entry.Split(',');
            var v = part.Skip(1).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            list.Add(new PhotoScene(part[0], "close-up of the showroom hunter", studio => Setup(studio, v[0], v[1], v[2], v[3], v.Length > 4 ? v[4] : 0f)));
        }
    }

    private static List<PhotoScene> Backing(object wrapper)
    {
        if (wrapper is List<PhotoScene> direct) return direct;
        var field = wrapper.GetType().GetFields(Hidden).Single(f => f.FieldType == typeof(List<PhotoScene>));
        return (List<PhotoScene>)field.GetValue(wrapper)!;
    }

    private static PhotoSetup Setup(PhotoStudio studio, float azimuth, float distance, float side, float height, float drop)
    {
        Func<ShowroomPiece, bool> isHunter = piece => piece is HunterPiece;
        var before = typeof(PhotoScenes).GetMethod("BeforeEquipment", Hidden)!;
        var world = (GameWorld)before.Invoke(null, [studio, isHunter])!;
        var hunter = world.Showroom!.Hunters[0];
        var right = new Vector3(hunter.Facing.Z, 0f, -hunter.Facing.X);
        var target = hunter.Position + (right * side) + new Vector3(0f, height, 0f);
        var a = azimuth * MathF.PI / 180f;
        var direction = (hunter.Facing * MathF.Cos(a)) + (right * MathF.Sin(a));
        var feet = new Vector3(target.X, hunter.Position.Y, target.Z) + (direction * distance);
        var place = typeof(Player).GetMethod("PlaceAt", Hidden)!;
        place.Invoke(world.Player, [feet]);
        PhotoStudio.Face(world.Player, target);
        // drop lowers the camera after the tick (the tick itself would put the player back on the floor).
        return new PhotoSetup(world)
        {
            ShowsOnlyTheWorld = true,
            StopWhen = drop == 0f ? null : w =>
            {
                place.Invoke(w.Player, [feet - new Vector3(0f, drop, 0f)]);
                PhotoStudio.Face(w.Player, target);
                return true;
            },
        };
    }
}
