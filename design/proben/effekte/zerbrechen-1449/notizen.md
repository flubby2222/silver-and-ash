# Zerbrechen (Fass, Urne, Kürbis): Probe zu #1449

Stand 2026-12-23. Die Filme sind echte Spielbilder (Debug-Fassung, verstecktes Fenster, ohne Ton). Anfang und Ende sind die angenommenen Modelle aus `grafik/props-paket1-1399/` und `grafik/props-zerbrochen-1418/`. Der Code dazu liegt unter `src/SilverAndAsh.Game/Probe/`, ist **nicht für main** und enthält keine Spielregel: Hieb oder Schuss starten nur das Bild. Es gibt eine Fassung je Material, keine drei Varianten (das Issue verlangt je Beispiel einen Film).

## Ansehen

| Datei | Inhalt |
|---|---|
| `fass-…`, `urne-…`, `kuerbis-…` `nahkampf-2m.mp4` | Hieb aus 2 m |
| `…-schuss-2m.mp4` | Schuss aus 2 m |
| `…-schuss-10m.mp4` | Schuss aus 10 m |
| `…-zeitlupe.mp4` | Hieb aus 2 m, jeder Tick, ein Viertel der Geschwindigkeit |
| `bogen.png` | Die wichtigsten Momente, je Material zwei Zeilen; Zahl = Bild der Zeitlupe (Tick) |

Nachbauen: `dotnet build src/SilverAndAsh.Game`, dann `<Blender-Python> -I mach_filme.py` (braucht NumPy und ffmpeg; etwa 7 Minuten).

## Kurzauftrag

1. Was: das Zerbrechen von Fass, Urne und Kürbis, vom Treffer bis zum abgenommenen Trümmerbild.
2. Wo: an der Stelle des Stücks, im Dungeon, meist im Halbdunkel.
3. Wer: ein Jäger, mit Klinge oder Pistole.
4. Alter: altes Holz, alter Ton, ein mürber Kürbis.
5. Stimmung: kurz und wuchtig; der Treffer sitzt, der Weg ist frei.
6. Dazu: Bewegung, Splitter, Staub oder Fruchtfleisch. Klang gehört dazu, ist hier aber nicht gebaut.
7. Lesbar: Man erkennt das Material an der Art des Bruchs, nicht nur an der Farbe.
8. Tabu: Blut-Rot, Beutefarben, weiche Partikel, Leuchten.

## Ablauf in Ticks (60 je Sekunde)

Treffer H: beim Hieb 8 Ticks nach dem Loslassen der Klinge (`MeleeSwung`), beim Schuss 1 Tick nach `ShotFired`.

| | Fass (Holz) | Urne (Ton) | Kürbis (weich) |
|---|---|---|---|
| Ansatz | H bis H+1: ruckt, kippt, blitzt in Holzfarbe auf | H: kippt, blitzt in Tonfarbe auf | H bis H+3: gibt nach, wird 22 % breiter und 32 % flacher |
| Bruch | ab H+2: Dauben knicken in zwei Längen und platzen nach außen, zwei Reifen springen ab, Deckelhälften fallen, Holzsplitter | ab H+1: die Vorderseite zerspringt in viele Scherben, der Deckel hüpft, Staub | ab H+4: Schale klappt in Keilen auf, Kappe und Stiel springen, Fruchtfleisch und Kerne klatschen flach auf den Boden |
| Nachlauf | Teile rutschen aus und schrumpfen weg | Scherben rieseln, Staub sinkt | Brocken liegen kurz als Fladen, dann weg |
| Endzustand erreicht (nach H) | 56 Ticks (0,93 s) | 52 Ticks (0,87 s) | 69 Ticks (1,15 s) |

Richtung: Alle losen Teile fliegen mit dem Schlag; was auf den Spieler zu flöge, ist gebremst. Beim Hieb geht es schräg nach rechts (die Klinge streicht von links nach rechts) und breiter, beim Schuss gerade nach hinten und schneller.

## Teile und Dreiecke

| | Fass | Urne | Kürbis |
|---|---|---|---|
| Liegt still (Trümmermodell) | 2 | 3 | 3 |
| Wandert vom heilen an den Endplatz | 7 | 4 | 6 |
| Aus dem heilen Netz geschnitten, fliegt weg | 22 (598) | 21 (627) | 7 (450) |
| Kleinteile (Dreiecke) | 36 bis 40 (116 bis 132) | 44 (116) | 48 (276) |
| Dreiecke am Ende | 1060 | 704 | 696 |
| Dreiecke höchstens gleichzeitig | 1790 | 1447 | 1422 |

## Messwerte

- **Ende ohne Sprung:** letztes Filmbild gegen dasselbe Bild mit von Anfang an zerbrochenem Modell (921600 Pixel): Fass 0, Urne 0, Kürbis 6 Pixel abweichend (größter Unterschied 33 von 255, Ursache nicht geklärt, im Film nicht zu sehen).
- **Fadenkreuz frei** (72 × 72 Pixel in der Mitte wie im Endbild), in Ticks nach dem Tastendruck: Fass 40 (Hieb) und 32 (Schuss), Urne 36 und 26, Kürbis 52 und 50.
- **Teilchengrößen aus 2 m**, auf 480 Zeilen berechnet: Holzsplitter 17 bis 38 px lang und 5 bis 8 px breit, Tonkrümel 3 bis 5 px, Fruchtfleisch 10 bis 21 px, Kerne 5 px, Staub 3 bis 10 px. Kleinstes Teilchen auf jede Entfernung 2 px.

## Was die übrigen Gegenstände übernehmen

Das Rezept ist für alle gleich, je Stück braucht es nur eine Teileliste:

1. Ein kurzer Ansatz (1 bis 4 Ticks): zucken, kippen oder nachgeben, dazu Aufblitzen in der Farbe des frischen Bruchs.
2. Teile des Trümmermodells wandern vom alten Platz an ihren Endplatz und liegen dort exakt.
3. Was im Trümmermodell fehlt, wird aus dem heilen Netz geschnitten, fliegt mit dem Schlag und schrumpft weg.
4. Kleinteile je Material: Splitter (Holz), Krümel und Staub (Ton), flache Fladen (weich).

- **Eimer:** wie das Fass, leichter: weniger Splitter, die Reifen als Hauptsignal.
- **Tisch:** Platte bricht und sackt, Beine kippen; Holzsplitter wie beim Fass.
- **Stuhl:** Lehne und Sitz sacken als ein Stück (wandern), die Beine fliegen.
- **Kistenstapel:** obere Kiste fällt im Bogen, Bretter fliegen; schwerer: länger zucken, mehr Staub.

## Für den Einbau

- Auslöser muss ein Ereignis aus `Core` sein (Ort, Richtung, Art des Gegenstands). Das ist ein eigenes Issue für eine Code-Sitzung.
- Die Teile werden hier an ihrer Dreieckszahl erkannt. Das bricht bei jeder Modelländerung; für den Einbau sollten die Modelle benannte Teile bekommen.
- Wände sind nicht abgefragt (die Probehalle ist frei). Ein Stück an der Wand würde Teile hindurchwerfen.
- Die offene Seite des Trümmermodells zeigt hier immer zum Spieler. Im Spiel muss die Drehung beim Aufstellen oder beim Treffer festgelegt werden.
- Wiederverwendet aus dem Spiel: Zufall mit festem Wert (`ChestReveal.Hash`), die Flächenhelligkeit der Modelle (`SmoothShading`) und das Aufblitzen im Level-Shader; der Lauf ist bei jeder Wiederholung gleich.

## Schwächen

- Die Urne ist klein und dunkel; aus 2 m trägt der Staub mehr als die Scherben, beim Verkleinern auf 1/8 ist ihr Bruch kaum zu lesen.
- Aus 10 m sind alle drei im Halbdunkel schwach; man sieht vor allem, dass die Höhe zusammenfällt.
- Beim Schuss läuft die Flugrichtung in die Tiefe und ist von hinten kaum zu erkennen.
- Fliegende Holzteile zeigen teils dunkle Innenflächen.
- Kein Klang, keine Kollision, keine Silberbeute, kein Beben oder Treffer-Stopp.
