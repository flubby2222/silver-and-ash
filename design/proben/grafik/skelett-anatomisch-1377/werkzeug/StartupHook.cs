// Spielbilder des Armbrust-Skeletts aus freiem Abstand, ohne Quellen zu patchen (Issue #1453; Muster: ghule-248/werkzeug).
// Ablauf: nah.csproj bauen (-p:CoreDll=<Debug-SilverAndAsh.Core.dll>), dann foto.sh.
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;

internal class StartupHook
{
    // NAH="name,Rest|Announce,distance,figureTurnDeg,cameraYawDeg;..."
    public static void Initialize()
    {
        const BindingFlags all = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        var wrapper = PhotoScenes.All;
        var list = wrapper as List<PhotoScene> ?? (List<PhotoScene>)wrapper.GetType().GetFields(all).Single(f => typeof(IList<PhotoScene>).IsAssignableFrom(f.FieldType)).GetValue(wrapper)!;
        foreach (var entry in (Environment.GetEnvironmentVariable("NAH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = entry.Split(',');
            var stance = Enum.Parse<CrossbowSkeletonStance>(p[1]);
            var v = p.Skip(2).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            list.Add(new PhotoScene(p[0], "skeleton, free distance", studio =>
            {
                var from = PhotoScenes.All.Single(s => s.Name == (stance == CrossbowSkeletonStance.Rest ? "crossbow-skeleton-rest-4m" : "crossbow-skeleton-announce-4m"));
                var build = from.GetType().GetProperties(all).Select(x => x.GetValue(from)).OfType<Func<PhotoStudio, PhotoSetup>>().Single();
                var world = build(studio).World;
                var showroom = world.Showroom!;
                var shown = showroom.CrossbowSkeletons.First(s => s.Stance == stance);
                var eye = world.Player.Position;
                var away = Vector3.Transform(-shown.Facing, Matrix4x4.CreateRotationY(v[2] * MathF.PI / 180f));
                var position = shown.Position + (eye - shown.Position) with { Y = 0f } + (away * v[0]);
                var facing = Vector3.Transform(-away, Matrix4x4.CreateRotationY(v[1] * MathF.PI / 180f));
                showroom.GetType().GetProperty("CrossbowSkeletons")!.SetValue(showroom, new[] { shown with { Position = position, Facing = facing } });
                PhotoStudio.Face(world.Player, position + new Vector3(0f, CrossbowSkeletonLook.Height * 0.55f, 0f));
                return new PhotoSetup(world) { ShowsOnlyTheWorld = true };
            }));
        }
    }
}
