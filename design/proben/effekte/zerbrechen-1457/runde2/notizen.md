# Zerbrechen, Runde 2: Tisch hält mehr aus, Kisten brechen einzeln (#1457)

Stand 2026-12-23. Urteil zu Runde 1: „Der tisch sollte mehr aushalten. Die kisten sollten einzeln zerbrochen werden können“. Eimer und Stuhl sind unverändert. Die Filme sind echte Spielbilder (Debug-Fassung, `--hidden`, 1280 × 720, 30 fps, ohne Ton). Der Code unter `src/SilverAndAsh.Game/Probe/` ist **nicht für main** und enthält keine Spielregel.

## Ansehen

| Datei | Inhalt |
|---|---|
| `tisch.mp4` (14,5 s) | drei Hiebe bis zum Bruch, dann drei Schüsse, dann der letzte Hieb in Viertelgeschwindigkeit |
| `kisten.mp4` (15,7 s) | (a) obere, große, seitliche Kiste; (b) große zuerst, die obere fällt herunter und wird unten zerschlagen, dann die seitliche; (b) in Viertelgeschwindigkeit |
| `bogen.png` | Zeile 1 Tisch mit Hieb, Zeile 2 mit Schuss (heil, Schaden 1, Schaden 2, Bruch, Ende), Zeile 3 Kisten (a), Zeile 4 Kisten (b); Zahl = Tick |

Nachbauen: `dotnet build src/SilverAndAsh.Game`, dann `<Blender-Python> -I mach_runde2.py` (NumPy und ffmpeg). `../mach_filme.py` zeigt mit diesem Stand das neue Verhalten; die Filme der Runde 1 entstehen aus Commit `ae85f9b8`.

## Tisch

Treffer je Art: `BlowsToBreak` in `BreakDamage.cs` (Tisch 3, Kiste 1, alles andere 1).

Die Trefferstelle wählt den Schaden. Ein zweiter Treffer auf dieselbe Stelle nimmt die nächste Art.

| Stelle | Schaden, der bleibt | Maß |
|---|---|---|
| Mitte | die zwei vorderen Bretter reißen zu einem V, der Krug kippt | rund 10 cm Durchhang an der Bruchstelle |
| links vom Spieler | vorderes Bein knickt ein, die Ecke sackt | linke Kante rund 11 cm tiefer |
| rechts vom Spieler | Bock grätscht weg, Längssteg reißt aus dem Zapfen, das Gedeck rutscht | rechte Kante rund 12 cm, Steg-Ende rund 19 cm tiefer |

Ablauf je Treffer: 2 Ticks Aufblitzen in Holzfarbe, 9 Ticks Zittern (bis 3 cm), der Schaden fällt in 8 Ticks an seinen Platz und schwingt einmal nach (8 Ticks), 8 Splitter und 6 Staubteilchen an der Stelle. Der dritte Treffer bricht wie in Runde 1 (ab Tick 4), ausgehend vom beschädigten Bild.

## Kisten

- Jede der drei Kisten ist ein eigenes Stück und bricht beim ersten Treffer, der sie trifft (die erste im Zielstrahl).
- Bricht die große Kiste unter der oberen, beginnt 4 Ticks später der Fall: 70 cm Höhe, 0,8 m nach links vom Spieler, eine Vierteldrehung, 31 Ticks Flug, dann 16 Ticks Nachwippen (5 cm Hüpfer, 9 und 4 Grad). Liegt still 51 Ticks nach dem Treffer. Während des Falls ist sie nicht treffbar.
- Die Fallbahn ist gerechnet, nicht simuliert. Eindringen in die stehenbleibenden Trümmer der großen Kiste und in die seitliche Kiste: 0,0 cm ab dem dritten Flug-Tick (Punktprobe gegen die Netze, vor dem Filmen).

## Dreiecke

| | obere Kiste | große Kiste | seitliche Kiste | Tisch |
|---|---|---|---|---|
| Aus dem heilen Netz geschnitten, fliegt | 192 | 408 | 240 | 128 |
| Kleinteile beim Bruch | 84 | 76 | 84 | 112 (Hieb), 168 (Schuss) |
| Trümmerbild am Ende | 0 (siehe unten) | 416 | 216 | 916 |

## Gemessen

Letztes Bild gegen dieselbe Szene mit von Anfang an zerbrochenem Modell, gleiche Waffe und Kamera (921600 Pixel):

| Szene | abweichende Pixel (größter Schritt von 255) | Endbild erreicht nach dem letzten Treffer |
|---|---|---|
| Tisch, Hieb | 0 | 52 Ticks |
| Tisch, Schuss | 6 (17) | 53 Ticks |
| Kisten (a) | 12 (49) | 54 Ticks |

## Besser als in Runde 1, und was als Nächstes

Besser: Der Tisch erzählt seine Treffer, jeder Schaden sitzt dort, wo man hingeschlagen hat. Die Fallbahn wurde vor dem Filmen auf Eindringen nachgerechnet (die erste Fassung steckte 14 cm in den Trümmern). Als Nächstes: benannte Teile im Modell statt Erkennen an Lage und Größe, und Trümmer, die an liegenden Stücken abprallen.

## Schwächen

- Der Rauch der Pistole (vorhandener Effekt) verdeckt beim Schuss rund 45 Ticks lang die getroffene Stelle. Der Schaden ist erst danach gut zu sehen.
- Die zerbrochene große Kiste behält im angenommenen Trümmermodell einen fast voll hohen Rahmen und kann wie „steht noch“ wirken. Das zu ändern wäre eine Modellrunde.
- Von der oberen Kiste behält das angenommene Trümmermodell nur zwei Bretter, passend für einen Stapel, der als Ganzes fiel. Wird sie am Boden zerschlagen, bleiben bis zu 6 Bretter aus dem **heilen** Netz liegen. Sie sind abgeleitet, nicht angenommen.
- Die wegfliegenden Bretter der großen Kiste gehen durch die fallende Kiste hindurch.
- Die Fallbahn ist nur für diese eine Aufstellung ausgesucht; Wände und andere Stücke werden nicht geprüft.
- Die eingebackenen Schatten unter verrutschtem Gedeck sehen wie dunkle Flecken aus.

## Was in `Core` gehört

- Trefferzahl je Gegenstand (`assets/balance.json`), der Schadensstand als Spielzustand, die Trefferstelle im Ereignis.
- Welche Kiste auf welcher steht, was beim Bruch fällt, wohin (Wand, andere Stücke, Figuren), wie lange.
- Trefferfläche und Hindernis am neuen Platz, Treffer während des Falls, Beute, und ob eine fallende Kiste Schaden macht.
