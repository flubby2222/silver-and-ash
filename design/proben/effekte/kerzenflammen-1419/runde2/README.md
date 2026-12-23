# Kerzenflammen, Runde 2: Licht (#1419)

Stand: **angenommen** ist das kräftige Licht **ohne** Leuchtpunkte („Ja, übernehmen“, 23.12.2026, auf die Frage
„Kräftiges Kerzenlicht ohne Leuchtpunkte übernehmen?“). Einbau: #1446.
**Alle Bilder sind aus dem echten Spiel** (verborgenes Fenster, 854 x 480, Laterne, Nebel und 15-Bit-Punktmuster wie
im Spiel). Die Bewegung der Flammen ist die angenommene aus Runde 1, Größe vorläufig B (12,1 cm, Wahl der Leitung).

## Was man sieht

| Datei | Inhalt |
|---|---|
| `angenommen-3m.mp4`, `angenommen-10m.mp4` | **das Ergebnis**: kräftig ohne Leuchtpunkte, 6 s, nahtlos |
| `kerzen-3m-vergleich.mp4` | Vorlage: ohne Licht, dezent, kräftig nebeneinander (noch mit Leuchtpunkten) |
| `kerzen-detail.png` | ohne Licht, kräftig mit Leuchtpunkten, kräftig ohne (4-fach) |
| `messwerte.txt` | alle Zahlen, vom Skript gemessen |

Der Designer hatte „kräftig, **mit** Leuchtpunkten“ empfohlen; übernommen ist die Fassung ohne Punkte. Die Art Bible bleibt
unverändert: kein Leuchtschein um Flammen und Funken.

## Neu erzeugen

`erzeugen.py` braucht den Probe-Einbau (`src/SilverAndAsh.Game/Probe/`, Ergänzung in `assets/shaders/level.fs`,
Commit 98a4c07e). Er gehört nicht nach `main`; das Skript läuft deshalb nur auf dem Branch
`chore/kerzenflammen-probe-1419`, der erhalten bleibt. Dort entstehen auch die übrigen Bilder und Clips der Runde.

## Messwerte

| | ohne | dezent | kräftig |
|---|---|---|---|
| Wand neben den Kerzen, 3 m (Helligkeit von 255) | 79 | 108 (+36 %) | 130 (+63 %) |
| Boden davor, 3 m | 60 | 76 (+28 %) | 89 (+50 %) |
| Wand neben den Kerzen, 10 m | 34 | 45 (+31 %) | 54 (+56 %) |
| Flackern an der Wand, Spitze zu Spitze | – | 3,2 % | 4,7 % |
| größter Sprung von Bild zu Bild (20 Bilder/s) | – | 1,2 % | 1,8 % |

Flamme: 7 x 11 bis 12 px aus 3 m, 3 x 4 px aus 10 m. Eine Schleife dauert 2 s (120 Ticks), der Clip 6 s. Die
Messflächen an Wand und Boden liegen außerhalb der Punktringe; die Werte gelten ohne Leuchtpunkte genauso.

## Vorgaben für den Einbau (#1446, Raumlicht #1409)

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

- **Kein dunkler Raum aus 3 m:** Die Laterne des Spielers leuchtet dort mit 0,89. Das Kerzenlicht wirkt erst ab etwa
  6 m als Insel. Frage für #1409: Soll die Laterne in Räumen mit festem Licht schwächer sein?
- **Kein Schattenwurf:** Licht reicht durch Wände auf Flächen, die ihm zugewandt sind (Boden des Nachbarraums).
  #1409 muss die Lichter je Raum begrenzen.
- **Flammen im Nebel:** Aus 10 m sind sie so abgedunkelt wie alles andere und wirken matt. Möglich: Flammen nur halb
  durch den Nebel (eigener Wert im Shader, hier nicht gebaut).
- Nur **ein** Ständer ist angesehen; wie sich mehrere Lichter im selben Raum addieren, ist nicht geprüft.
