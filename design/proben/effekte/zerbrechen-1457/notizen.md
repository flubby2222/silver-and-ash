# Zerbrechen (Eimer, Tisch, Stuhl, Kistenstapel): Probe zu #1457

Stand 2026-12-23. Die Filme sind echte Spielbilder (Debug-Fassung, verstecktes Fenster, ohne Ton). Anfang und Ende sind die angenommenen Modelle aus `grafik/props-paket1-1399/` und `grafik/props-zerbrochen-1418/`. Der Code liegt unter `src/SilverAndAsh.Game/Probe/`, ist **nicht für main** und enthält keine Spielregel: Hieb oder Schuss starten nur das Bild. Setzt #1449 (Fass, Urne, Kürbis, angenommen) fort; es gibt eine Fassung je Gegenstand, keine drei Varianten.

## Ansehen

| Datei | Inhalt |
|---|---|
| `eimer.mp4`, `tisch.mp4`, `stuhl.mp4`, `kistenstapel.mp4` | je 11 s aus 2 m: erst Hieb, dann Schuss, dann der Hieb noch einmal in Viertelgeschwindigkeit |
| `bogen.png` | 1500 px breit, je Gegenstand zwei Zeilen (Hieb); Zahl = Bild der Zeitlupe (Tick) |

Nachbauen: `dotnet build src/SilverAndAsh.Game`, dann `<Blender-Python> -I mach_filme.py` (braucht NumPy und ffmpeg; etwa 10 Minuten).

## Kurzauftrag

1. Was: das Zerbrechen von Eimer, Tisch, Stuhl und Kistenstapel, vom Treffer bis zum angenommenen Trümmerbild.
2. Wo: an der Stelle des Stücks, im Dungeon, meist im Halbdunkel.
3. Wer: ein Jäger, mit Klinge oder Pistole.
4. Alter: altes, trockenes Holz mit Eisenreifen.
5. Stimmung: kurz und wuchtig; jedes Stück gibt nach, wie es gebaut ist.
6. Dazu: Bewegung, Splitter, Holzstaub. Klang gehört dazu, ist hier aber nicht gebaut.
7. Lesbar: Man erkennt an der Bewegung, welche Teile nachgegeben haben.
8. Tabu: Blut-Rot, Beutefarben, weiche Partikel, Leuchten.

## Ablauf in Ticks (60 je Sekunde)

Treffer H: beim Hieb 8 Ticks nach `MeleeSwung`, beim Schuss 1 Tick nach `ShotFired`.

| | Eimer | Tisch | Stuhl | Kistenstapel |
|---|---|---|---|---|
| Ansatz (ruckt, blitzt in Holzfarbe) | H bis H+1 | H bis H+3 | H bis H+2 | H bis H+4 |
| Bruch | ab H+2: oberer Reif springt im Bogen ab, unterer rutscht, vordere Dauben fächern auf, Rückwand bleibt stehen | ab H+4: Platte knickt in der Mitte ein, rechter Bock kippt als Stück, linke Beine brechen, Gedeck rutscht gestaffelt | ab H+3: bäumt sich mit dem Treffer auf, Beine fliegen, Lehne und Sitz sacken als ein Stück auf die Stümpfe | ab H+5: vordere Kiste knickt ein; H+20: die obere schlägt auf und platzt; H+27: die seitliche gibt nach |
| Endzustand erreicht (nach H) | 46 Ticks (0,77 s) | 59 Ticks (0,98 s) | 54 Ticks (0,90 s) | 71 Ticks (1,18 s) |

Richtung: Lose Teile fliegen mit dem Schlag, beim Hieb schräg nach rechts, beim Schuss nach hinten. Beim Schuss kommen 14 helle Splitter dazu, die seitlich und nach oben wegfliegen, damit man ihn von vorn sieht; der Stuhl kippt beim Schuss zusätzlich zur Seite.

## Teile und Dreiecke

| | Eimer | Tisch | Stuhl | Kistenstapel |
|---|---|---|---|---|
| Liegt still (Trümmermodell) | 3 | 4 | 0 | 15 |
| Wandert vom heilen an den Endplatz | 8 | 30 | 19 | 24 |
| Aus dem heilen Netz geschnitten, fliegt weg (Dreiecke) | 15 (284) | 7 (128) | 8 (116) | 79 (966) |
| Kleinteile Hieb (Dreiecke) | 20 (64) | 36 (112) | 26 (84) | 84 (260) |
| Kleinteile Schuss (Dreiecke) | 36 (128) | 50 (168) | 40 (140) | 98 (316) |
| Dreiecke am Ende | 1090 | 916 | 320 | 680 |
| Obergrenze (Ende + alle losen Teile, Schuss) | 1502 | 1212 | 576 | 1962 |

Die geschnittenen Teile werden zweimal gezeichnet (Innenseite hell, Außenseite), ihre Dreiecke zählen beim Zeichnen also doppelt.

## Messwerte

Gemessen gegen dieselbe Szene mit von Anfang an zerbrochenem Modell (gleiche Waffe, gleiche Kamera); gespeicherte Bilder 1280 × 720, Spielbild 854 × 480.

| | Eimer | Tisch | Stuhl | Kistenstapel |
|---|---|---|---|---|
| Letztes Bild: abweichende Pixel (von 921600) | 0 | 0 | 0 | 2 |
| Fadenkreuz frei, Ticks nach H (Hieb / Schuss) | 34 / 33 | 36 / 35 | 32 / 31 | 50 / 49 |
| Alles liegt still, Ticks nach H (Hieb / Schuss) | 48 / 47 | 54 / 53 | 50 / 51 | 70 / 69 |
| Lose Teile 12–24 Ticks nach H, längste Seite in Spielpixeln: Median / größtes | 3 / 51 | 2 / 124 | 3 / 73 | 3 / 131 |

Die 2 Pixel beim Kistenstapel (größter Unterschied 42 von 255) sind ein einziger Punkt des Spielbilds an einer Brettkante, vermutlich Rundung; im Film nicht zu sehen. Der Median der losen Teile zählt auch Rasterreste mit.

## Was gegenüber #1449 anders ist

- Jedes Stück bricht nach seinem Bau statt nach Material: kippende Gruppen, nachgebende Bretter, eine Kette von drei Kisten.
- Aufgeschnittene Teile zeigen helles, frisches Holz statt dunkler Innenflächen.
- Der Schuss hat ein eigenes Zeichen (helle Splitter zur Seite und nach oben).

## Für den Einbau

- Auslöser muss ein Ereignis aus `Core` sein (Ort, Richtung, Art des Gegenstands). Eigenes Issue für eine Code-Sitzung.
- Die Teile werden hier an Dreieckszahl und Lage erkannt. Das bricht bei jeder Modelländerung; für den Einbau sollten die Modelle benannte Teile bekommen.
- Wände sind nicht abgefragt (die Probehalle ist frei).
- Die offene Seite des Trümmermodells zeigt hier immer zum Spieler; im Spiel muss die Drehung beim Aufstellen oder beim Treffer festgelegt werden.
- Zufall mit festem Wert (`ChestReveal.Hash`); der Lauf ist bei jeder Wiederholung gleich.

## Schwächen

- Der Trefferrauch der Pistole (große graue Quadrate, vorhandener Effekt des Spiels) verdeckt beim Schuss aus 2 m die Mitte des Bruchs.
- Der Eimer ist klein, sein Trümmerbild dunkel; nach dem Bruch bleibt wenig zu sehen.
- Der Stuhl sieht am Ende von vorn noch fast wie ein niedriger Stuhl aus: Die Vorneigung des angenommenen Trümmermodells verkürzt sich zum Betrachter hin.
- Der Kistenstapel ist in der Mitte des Ablaufs (H+25 bis H+40) ein dichtes Brettergewirr.
- Die Flugrichtung beim Schuss läuft in die Tiefe und bleibt schwach lesbar.
- Kein Klang, keine Kollision, kein Beben oder Treffer-Stopp.
