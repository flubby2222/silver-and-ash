// Startet das Spiel mit eigenen Szenen fuer den Gruftwaechter (Issue #1445), ohne am Spielcode etwas zu aendern:
// Die Szenen ersetzen nur in diesem Prozess die ersten Eintraege der beiden Szenenlisten.
//   Fotoprobe --photo w-ruhe-3m --hidden --window 854x480 --out <leerer Ordner>
//   Fotoprobe --clip w-film --hidden --window 854x480 --out <leerer Ordner>
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

(string Name, float Metres, float Aim)[] views = [("kopf", 1.1f, 2.05f), ("3m", 3f, 1.35f), ("10m", 10f, 1.3f)];
var near = false;
(string Name, Func<CryptWarden, bool> Until)[] stances =
[
    // From near he strikes at once: the rest there is the last moment after a blow, when he stands as in the rest again.
    ("ruhe", warden => near is false || warden is { State: CryptWardenState.Recovering, RecoverProgress: >= .97f }),
    ("ausholen", warden => warden is { State: CryptWardenState.WindingUp, WindUpProgress: >= 49f / 60f }),
    ("treffer", warden => warden is { State: CryptWardenState.Recovering }),
];

var photos = new List<PhotoScene>();
foreach (var (stance, until) in stances)
{
    foreach (var (view, metres, aim) in views)
    {
        photos.Add(new PhotoScene($"w-{stance}-{view}", "Probe #1445", studio => { near = metres < 2f; return new PhotoSetup(Before(studio, until, metres, aim)) { ShowsOnlyTheWorld = true }; }));
    }
}

// The blow from all sides, to look for parts that stick through each other: the film ticks 61, 67, 73 and 91.
foreach (var (tick, progress) in new[] { (61, .01f), (67, .083f), (73, .155f), (91, .37f) })
{
    foreach (var degrees in new[] { 0, 90, 180, 270 })
    {
        photos.Add(new PhotoScene($"w-schlag-{tick}-{degrees}", "Probe #1445", studio => new PhotoSetup(Before(studio,
            warden => warden is { State: CryptWardenState.Recovering } && warden.RecoverProgress >= progress, 3f, 1.1f, degrees)) { ShowsOnlyTheWorld = true }));
    }
}

MotionScene[] clips =
[
    new("w-film", "Probe #1445: Gehen, Flaechenangriff, Schlag.", studio => new PhotoSetup(studio.ArenaCryptWarden(10)) { Ticks = 1200, ShowsOnlyTheWorld = true }),
];

Replace(PhotoScenes.All, photos);
Replace(MotionScenes.All, clips);
// No life bars in these pictures: seen from near they cover the brow of the warden. Only in this process.
var styles = (System.Collections.IDictionary)typeof(SilverAndAsh.Core.Presentation.EnemyLifeBarLayout)
    .GetField("Styles", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
styles.Clear();
Assembly.Load("SilverAndAsh.Game").EntryPoint!.Invoke(null, [args]);
return Environment.ExitCode;

// The hall with its warden fought until `until` holds, then the player put `metres` away, `degrees` round from its front.
static GameWorld Before(PhotoStudio studio, Func<CryptWarden, bool> until, float metres, float aim, float degrees = 0f)
{
    var world = studio.ArenaCryptWarden(metres > 5f ? 10 : 4);
    var warden = world.CryptWardens[0];
    if (!until(warden))
    {
        PlaceAt(world, warden.Position + (Vector3.Normalize(world.Player.Position - warden.Position) * 1.8f));   // it fights where it stands
    }

    for (var tick = 0; tick < 1200 && !until(warden); tick++)
    {
        world.Tick(SilverAndAsh.Core.Input.PlayerInput.None);
    }

    PlaceAt(world, warden.Position + (Vector3.Transform(warden.Facing, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f)) * metres));
    PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, aim, 0f));
    return world;
}

// PlaceAt is internal to Core; the starter calls it by name instead of changing Core.
static void PlaceAt(GameWorld world, Vector3 place) =>
    typeof(Player).GetMethod("PlaceAt", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(Vector3)])!.Invoke(world.Player, [place]);

static void Replace<T>(IReadOnlyList<T> list, IReadOnlyList<T> with)
{
    // The compiler wraps a collection expression in a read-only list around an array or a List<T>.
    var items = list as IList<T> is { IsReadOnly: false } own ? own : list.GetType()
        .GetFields(BindingFlags.NonPublic | BindingFlags.Instance).Select(field => field.GetValue(list)).OfType<IList<T>>().First();
    for (var i = 0; i < with.Count; i++)
    {
        items[i] = with[i];
    }
}
