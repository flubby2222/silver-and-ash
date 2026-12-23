# Kerzenflammen, Runde 2: Licht und Schein (#1419)

Stand: Urteil offen. **Alle Bilder sind aus dem echten Spiel** (verborgenes Fenster, 854 x 480, Laterne, Nebel und
15-Bit-Punktmuster wie im Spiel). Die Bewegung der Flammen ist die angenommene aus Runde 1, Größe vorläufig B
(12,1 cm). Der Einbau ist eine **Probe** in einem eigenen Commit (`src/SilverAndAsh.Game/Probe/`, Ergänzung in
`assets/shaders/level.fs`) und gehört nicht nach `main`.

## Was man sieht

| Datei | Inhalt |
|---|---|
| `kerzen-3m-vergleich.mp4` / `.png` | ohne Licht, dezent, kräftig nebeneinander, aus 3 m |
| `kerzen-3m-dezent.mp4`, `kerzen-3m-kraeftig.mp4` | volles Bild aus 3 m, 6 s, nahtlos |
| `kerzen-10m-kraeftig.mp4`, `kerzen-10m-vergleich.png` | aus 10 m |
| `kerzen-detail.png` | ohne Licht, kräftig mit Schein, kräftig ohne Schein (4-fach) |
| `kerzen-streifen.png` | zehn Bilder aus einer Sekunde, oben dezent, unten kräftig |
| `messwerte.txt` | alle Zahlen, vom Skript gemessen |

Neu erzeugen: `python design/proben/effekte/kerzenflammen-1419/runde2/erzeugen.py`.

## Empfehlung: kräftig, mit Schein

Dezent ist aus 10 m kaum zu sehen und liest sich aus 3 m eher als andere Wandfarbe denn als Licht. Kräftig macht den
Ständer zur Lichtquelle, und das Flackern bleibt ruhig (4,7 % Spitze zu Spitze an der hellsten Stelle).

## Messwerte

| | ohne | dezent | kräftig |
|---|---|---|---|
| Wand neben den Kerzen, 3 m (Helligkeit von 255) | 79 | 108 (+36 %) | 130 (+63 %) |
| Boden davor, 3 m | 60 | 76 (+28 %) | 89 (+50 %) |
| Wand neben den Kerzen, 10 m | 34 | 45 (+31 %) | 54 (+56 %) |
| Flackern an der Wand, Spitze zu Spitze | – | 3,2 % | 4,7 % |
| größter Sprung von Bild zu Bild (20 Bilder/s) | – | 1,2 % | 1,8 % |

Flamme: 7 x 11 bis 12 px aus 3 m, 3 x 4 px aus 10 m. Schein: zwei harte Punktringe, 6 und 9,5 cm Radius (aus 3 m rund
11 px, aus 10 m 3 px), die einen dunklen warmen Ton **dazuzählen**. Eine Schleife dauert 2 s (120 Ticks), der Clip 6 s.

## Vorgaben für #1409

- **Reichweite** 3,2 m, Abfall `smoothstep(0, 1, 1 - Abstand / Reichweite)`, ohne Stufen.
- **Farbe** Messing 5 (1,0 / 0,794 / 0,299), auf die Oberfläche gezählt, mal `1 - Nebel`, Summe höchstens 1,2.
- **Stärke** je Kerzenständer 0,8 (kräftig) oder 0,45 (dezent); der Ständer selbst bekommt davon 40 %, sonst wird das
  Wachs weiß und die Flammen verschwinden.
- **Flackern** Faktor 0,92 bis 1,05 aus der Haltungsfolge der Flammen, über 8 Ticks gemittelt, die drei Kerzen um 0, 3
  und 7 Haltungen versetzt. Kein eigener Zufall für das Licht.
- **Anzahl** ein Licht je Ständer. Feld im Shader: 16. Zeit je Bild bei 2560 x 1440 mit 0/1/4/8/16 Lichtern:
  0,55 / 0,60 / 0,56 / 0,57 / 0,64 ms (Median; Streuung 0,48 bis 0,74 ms). Der Unterschied liegt im Messrauschen dieses
  Rechners; eine schwache Grafikkarte ist nicht gemessen. Vorschlag: die 8 nächsten, im Spiel nachmessen.

## Schwächen und offene Fragen

- **Schein gegen Art Bible:** Dort steht „Kein Leuchtschein um Flammen und Funken“. Er ist hier auf Auftrag gebaut, als
  harte Punkte. Wird er angenommen, braucht die Regel eine Ausnahme; sonst gilt „ohne Schein“ (`kerzen-detail.png`).
- **Kein dunkler Raum aus 3 m:** Die Laterne des Spielers leuchtet dort mit 0,89. Das Kerzenlicht wirkt erst ab etwa
  6 m als Insel. Frage für #1409: Soll die Laterne in Räumen mit festem Licht schwächer sein?
- **Kein Schattenwurf:** Licht reicht durch Wände auf Flächen, die ihm zugewandt sind (Boden des Nachbarraums).
  #1409 muss die Lichter je Raum begrenzen.
- **Flammen im Nebel:** Aus 10 m sind sie so abgedunkelt wie alles andere und wirken matt. Möglich: Flammen nur halb
  durch den Nebel (eigener Wert im Shader, hier nicht gebaut).
- Nur **ein** Ständer ist angesehen; wie sich mehrere Lichter im selben Raum addieren, ist nicht geprüft.
