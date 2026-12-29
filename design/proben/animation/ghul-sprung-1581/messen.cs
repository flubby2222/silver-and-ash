#:project ../../../../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false
// Misst am Probe-Einbau (spiel/), Tick fuer Tick mit echter Spiellogik: bis wann nach dem Absprung ein Spieler noch ausweichen kann, je Abstand und Art.
// Aufruf aus diesem Ordner, nachdem der Einbau eingehaengt ist: dotnet run messen.cs -- <Repository>/assets/rooms
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;

var studio = new PhotoStudio(SilverAndAsh.Core.World.RoomTemplateParser.LoadAll(args[0]));

(bool? Hit, int Start, float Top) Run(char version, GhoulLeapFilm.Way way, int after, float startsAt)
{
    var setup = GhoulLeapFilm.Scene(studio, version, way, after, startsAt);
    var ghoul = setup.World.Ghouls[0];
    var leap = ghoul.Leap!;
    var start = -1;
    var top = 0f;
    for (var tick = 0; tick < setup.Ticks && leap.Hit is null; tick++)
    {
        setup.World.Tick(setup.Input!(tick));
        top = MathF.Max(top, ghoul.Position.Y);
        if (start < 0 && leap.Tick >= 0)
        {
            start = tick;
        }
    }

    if (leap.Hit == false && args.Contains("drehung"))
    {
        for (var tick = 0; tick < 29; tick++)
        {
            setup.World.Tick(setup.Input!(tick));
        }

        Console.WriteLine($"  {version} {way} {after}: beim Drehen steht der Spieler {leap.TurnTo(setup.World.Player, ghoul.Position) * 180f / MathF.PI:F1} Grad zur Seite des Sprungs");
    }

    return (leap.Hit, start, top);
}

if (args.Contains("drehung"))
{
    Run('D', GhoulLeapFilm.Way.Dash, 10, GhoulLeapFilm.StartsInStep);
    return;
}

foreach (var version in "ND")
{
    var flight = new GhoulLeapProbe(version, 1f).FlightTicks;
    var still = Run(version, GhoulLeapFilm.Way.Stands, 0, GhoulLeapFilm.StartsAt);
    Console.WriteLine($"Fassung {version}: Ansage {GhoulLeapProbe.AnnounceTicks}, Flug {flight}; stehen bleiben: Treffer {still.Hit}; im Film beginnt die Ansage bei Tick {still.Start}, Fussbahn hoechstens {still.Top:F2} m");
    foreach (var way in new[] { GhoulLeapFilm.Way.Dash, GhoulLeapFilm.Way.Dodge, GhoulLeapFilm.Way.Walk })
    {
        foreach (var distance in new[] { 4f, 5.5f, 7f })
        {
            var latest = Enumerable.Range(0, flight).Where(after => Run(version, way, after, distance).Hit == false).DefaultIfEmpty(-1).Max();
            Console.WriteLine($"  {way,-6} ab {distance} m: spaetestens {latest} Ticks nach dem Absprung ({flight - latest} vor dem Aufkommen)");
        }
    }
}
