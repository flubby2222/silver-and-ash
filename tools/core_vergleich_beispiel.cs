// Beispiel fuer "python tools/core_vergleich.py --frage tools/core_vergleich_beispiel.cs -- 1 50" (Issue #1496):
// Sieht ein Spieler am Start in beiden Staenden dasselbe? Kein Teil eines Projekts - das Werkzeug baut diese Datei
// zweimal, einmal gegen die alte und einmal gegen die neue Core.dll.
//
// Regeln fuer ein eigenes Pruefprogramm:
// - Das Arbeitsverzeichnis ist der jeweilige Stand: "assets/rooms" und "assets/balance.json" sind seine eigenen.
// - Jede Zeile der Ausgabe wird verglichen, der Reihe nach. Nichts Zufaelliges ausgeben (Zeit, Pfad, Zufall ohne Seed).
// - Bei Millionen Fragen nicht jede Antwort ausgeben, sondern je Seed eine Zeile mit Pruefsumme (wie hier).
// - Fliesskommawerte bitgenau vergleichen: BitConverter.SingleToInt32Bits statt gerundeter Text.
using System.Numerics;
using System.Security.Cryptography;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

var from = args.Length > 0 ? int.Parse(args[0]) : 1;
var to = args.Length > 1 ? int.Parse(args[1]) : from + 19;
var balance = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance;
var zero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));

for (var seed = from; seed <= to; seed++)
{
    var level = zero.Build(seed, balance).Level;
    var eyes = level.PlayerStartPosition + new Vector3(0, 1.6f, 0);
    var answers = new List<byte>();
    var clear = 0;

    // A fan of rays round the start: every 2 degrees, several distances, three heights.
    for (var degrees = 0; degrees < 360; degrees += 2)
    {
        var direction = new Vector3(MathF.Cos(degrees * MathF.PI / 180), 0, MathF.Sin(degrees * MathF.PI / 180));
        for (var distance = 1f; distance <= 16; distance += 1)
        {
            foreach (var height in new[] { -1.5f, 0f, 1.5f })
            {
                var target = eyes + (direction * distance) + new Vector3(0, height, 0);
                var width = level.Width * Level.CellSize;
                var depth = level.Depth * Level.CellSize;
                if (target.X < 0 || target.Z < 0 || target.X >= width || target.Z >= depth)
                {
                    continue;
                }

                var sees = LineOfSight.IsClear(level, eyes, target);
                clear += sees ? 1 : 0;
                answers.Add(sees ? (byte)1 : (byte)0);
            }
        }
    }

    var hash = Convert.ToHexString(SHA256.HashData(answers.ToArray()))[..16];
    Console.WriteLine($"seed {seed}: {clear} of {answers.Count} rays clear, {hash}");
}
