// Fotos zur Probe #1802: der Gruftwaechter in einem echten Raum von Level 0, ohne am Spielcode des Zweigs etwas zu aendern.
// Laeuft gegen eine Wegwerf-Kopie von src/ und assets/ (tmp/build), in der CryptWardenViews zusaetzlich das Modell
// assets/models/mark_<MARK>.glb mit den Matrizen des Rumpfes zeichnet (core mit LevelShader.SetGlow(1)).
//   MARK=a Fotoprobe --photo h-8m --hidden --window 854x480 --out <leerer Ordner>
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

// name, Abstand, Winkel des Spielers zur Vorderseite des Waechters (180 = im Ruecken), Blickhoehe, Haltung
(string Name, float Metres, float Angle, float Aim, string Pose)[] views =
[
    ("h-2m", 2f, 180f, 1.75f, "ruhe"),
    ("h-5m", 5f, 180f, 1.6f, "ruhe"),
    ("h-8m", 8f, 180f, 1.5f, "ruhe"),
    ("sh-4m", 4f, 130f, 1.6f, "ruhe"),
    ("s-4m", 4f, 90f, 1.6f, "ruhe"),
    ("v-4m", 4f, 0f, 1.6f, "ruhe"),
    ("ausholen", 4f, 165f, 1.6f, "ausholen"),
    ("schlag", 4f, 165f, 1.6f, "schlag"),
    ("ring", 5f, 165f, 1.6f, "ring"),
    // Runde 2: nah und das Taumeln nach einem schweren Treffer (Haltung ueber TAUMELN=1, siehe aufbauen.py)
    ("nah-h", 1.6f, 180f, 1.5f, "ruhe"),
    ("nah-l", 1.8f, 215f, 1.5f, "ruhe"),
    ("nah-r", 1.8f, 145f, 1.5f, "ruhe"),
    ("sh2-4m", 4f, 230f, 1.6f, "ruhe"),
    ("v-2m", 2.2f, 0f, 1.75f, "ruhe"),
    ("taumeln", 4f, 165f, 1.6f, "ruhe"),
];

var photos = views.Select(view => new PhotoScene(view.Name, "Probe #1802", studio => Setup(studio, view.Metres, view.Angle, view.Aim, view.Pose))).ToList();
Replace(PhotoScenes.All, photos);
Assembly.Load("SilverAndAsh.Game").EntryPoint!.Invoke(null, [args]);
return Environment.ExitCode;

static PhotoSetup Setup(PhotoStudio studio, float metres, float angle, float aim, string pose)
{
    var (world, warden, direction) = Find(studio);
    // ohne den Level-Namen quer ueber dem Bild
    typeof(GameWorld).GetField("<LevelName>k__BackingField", All)!.SetValue(world, null);
    return new PhotoSetup(world)
    {
        StopWhen = current =>
        {
            // Nach dem Tick: die anderen Gegner weg, der Waechter da und gedreht, der Spieler auf der freien Linie.
            foreach (var enemy in current.Ghouls.Cast<object>().Concat(current.Bats).Concat(current.CrossbowSkeletons)
                .Concat(current.CryptWardens.Where(other => other != warden)))
            {
                var emergence = enemy.GetType().GetProperty("Emergence")!.GetValue(enemy)!;
                typeof(Emergence).GetMethod("Hide", All)!.Invoke(emergence, [new Vector3(0f, -10f, 0f)]);
            }

            typeof(Emergence).GetMethod("Start", All)!.Invoke(warden.Emergence, [0]);
            var facing = Vector3.Transform(direction, Matrix4x4.CreateRotationY(angle * MathF.PI / 180f));
            typeof(CryptWarden).GetProperty("Facing")!.GetSetMethod(true)!.Invoke(warden, [facing]);
            Pose(warden, pose);
            typeof(Player).GetMethod("PlaceAt", All, [typeof(Vector3)])!.Invoke(current.Player, [warden.Position + (direction * metres)]);
            PhotoStudio.Face(current.Player, warden.Position + new Vector3(0f, aim, 0f));
            Console.WriteLine($"FOTO seed-raum {Room(current, warden)!.TemplateName} zustand {warden.State}");
            return true;
        },
    };
}

static void Pose(CryptWarden warden, string pose)
{
    var type = typeof(CryptWarden);
    int Ticks(string field) => (int)type.GetField(field, All)!.GetValue(warden)!;
    (CryptWardenState State, int Left) set = pose switch
    {
        "ausholen" => (CryptWardenState.WindingUp, (int)(Ticks("_windUpTicks") * (1f - (49f / 60f)))),
        "schlag" => (CryptWardenState.Recovering, (int)(Ticks("_recoverTicks") * (1f - (13f / 84f)))),
        "ring" => (CryptWardenState.WindingUpRing, 20),
        _ => (CryptWardenState.Advancing, 0),
    };
    type.GetProperty("State")!.GetSetMethod(true)!.Invoke(warden, [set.State]);
    type.GetField("_stateTicksLeft", All)!.SetValue(warden, set.Left);
}

static RoomState? Room(GameWorld world, CryptWarden warden) => world.Rooms.FirstOrDefault(room =>
    room.Cells.Contains(((int)MathF.Floor(warden.Position.X / Level.CellSize), (int)MathF.Floor(warden.Position.Z / Level.CellSize))));

// Der erste Lauf von Level 0 mit einem Waechter in einem Raum, hinter dem 9 m ebener, freier Boden liegen.
static (GameWorld World, CryptWarden Warden, Vector3 Direction) Find(PhotoStudio studio)
{
    var levelZero = (LevelZero)typeof(PhotoStudio).GetField("_levelZero", All)!.GetValue(studio)!;
    var wanted = int.TryParse(Environment.GetEnvironmentVariable("SEED"), out var given) ? given : 1;
    for (var seed = wanted; seed < wanted + 3000; seed++)
    {
        var world = levelZero.NewRun(seed, studio.Balance);
        foreach (var warden in world.CryptWardens)
        {
            if (Room(world, warden) is not { } room)
            {
                continue;
            }

            for (var k = 0; k < 16; k++)
            {
                var direction = new Vector3(MathF.Sin(k * MathF.PI / 8f), 0f, MathF.Cos(k * MathF.PI / 8f));
                var side = new Vector3(direction.Z, 0f, -direction.X);
                var free = true;
                for (var s = -1.2f; s <= 9f && free; s += 0.2f)
                {
                    foreach (var lateral in new[] { -0.9f, 0f, 0.9f })
                    {
                        var p = warden.Position + (direction * s) + (side * lateral);
                        var cell = ((int)MathF.Floor(p.X / Level.CellSize), (int)MathF.Floor(p.Z / Level.CellSize));
                        free &= room.Cells.Contains(cell)
                            && MathF.Abs(world.Level[cell.Item1, cell.Item2].FloorHeight - warden.Position.Y) < 0.01f;
                    }
                }

                if (free)
                {
                    Console.WriteLine($"FOTO seed {seed} raum {room.TemplateName} richtung {k}");
                    return (world, warden, direction);
                }
            }
        }
    }

    throw new InvalidOperationException("kein Raum gefunden");
}

static void Replace<T>(IReadOnlyList<T> list, IReadOnlyList<T> with)
{
    var items = list as IList<T> is { IsReadOnly: false } own ? own : list.GetType()
        .GetFields(BindingFlags.NonPublic | BindingFlags.Instance).Select(field => field.GetValue(list)).OfType<IList<T>>().First();
    for (var i = 0; i < with.Count; i++)
    {
        items[i] = with[i];
    }
}
