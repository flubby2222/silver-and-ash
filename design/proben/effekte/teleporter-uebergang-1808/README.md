# Probe: Übergang beim Teleportieren (#1808, 30.12.2026)

Frage an den Menschen (Spieltest: „Übergang Teleporter animation: Übergang beim hinein steppen“): Wie soll der
Übergang aussehen? Nur Probe, kein Einbau. Beide Fassungen dauern **45 Ticks (0,75 s)**, Abgang und Ankunft zusammen.
Der Klang ist unverändert (`teleporter-abreise.wav` und `teleporter-ankunft.wav`, beide ab dem Reise-Tick).

| Fassung | Gedanke |
|---|---|
| **A, durch den Spiegel gehen** | Der hohe Sargspiegel kommt auf einen zu (Umriss aus `teleporter_in_use.glb`, ineinander liegende Spitzbögen wie auf seinem Glas). Im innersten Bogen steht schon das Ziel; man geht durch die Bögen hindurch und ist dort. Die Hände bleiben vorn. |
| **B, die Scheibe zieht durch** | Eine Spiegelkante fährt durch das Bild. Dahinter ist der alte Ort sein eigenes Spiegelbild (seitenverkehrt, Silber der Eisen-Reihe, zwei Glanzstreifen), samt Händen. Eine zweite Kante gibt das Ziel frei. |

**Empfehlung: A.** Sie ist die einzige, die den Wortlaut trifft (man bewegt sich in den Spiegel hinein), benutzt die
Form der vorhandenen Spiegel und zeigt das Ziel vom ersten Bild an. B liest sich eher wie ein Bildschirmwischer.

## Dateien

- `ergebnis/teleporter-uebergang-film.mp4`: 1280x720, 60 Bilder/s: heute, A, B mit Ton, danach A und B in Viertel-Zeitlupe.
- `ergebnis/bogen-{heute,a,b}.png`: letztes Bild davor und 11 Bilder über die 45 Ticks.
- `ergebnis/uebergang-{heute,a,b}.gif`: eine Sekunde um die Reise, 30 Bilder/s.
- `ergebnis/helligkeit.txt`, `ergebnis/passage.txt`: Messwerte.
- `probe.patch`: der gesamte Probe-Einbau (Szene `probe-teleport`, `TeleportPassageProbe.cs`); auf `main` ist nichts davon.
- `erzeugen.py`: baut, filmt und setzt alles neu zusammen (Stand `17aa87902`).

## Messwerte

Bildpunkte gelten im kleinen Bild 854x480; im Fenster 1280x720 mal 1,5.

| | heute | A | B |
|---|---|---|---|
| Dauer | 0 Ticks (harter Schnitt) | 45 Ticks | 45 Ticks |
| Mittlere Helligkeit 0-255: davor / höchste im Übergang / danach | 72,5 / 61,3 / 61,3 | 72,5 / 76,4 / 61,3 | 72,5 / 85,6 / 61,3 |
| Größter Sprung zwischen zwei Bildern | 11,2 | 5,1 | 4,3 |
| Ziel sichtbar bei Tick 0 / 12 / 24 / 30 / 36 | ganz | 0,5 / 2,9 / 17 / 29 / 51 % | 0 / 0 / 0 / 21 / 70 % |

- A: Glas bei Tick 0 etwa 76 x 356 Bildpunkte (so groß wie der echte Spiegel vor einem), Tick 10: 153 x 712,
  Tick 20: 346 breit; die hellen Linien sind, von der Spiegelmitte aus gemessen, mindestens 3 Bildpunkte breit.
- B: Kante 18 Bildpunkte (Fase 4, Grat 4, Fase 4, Schatten 6), Glanzstreifen 45 und 13 breit im Raster von 3.
- Kein Aufblitzen: A höchstens 5 % heller als das Bild davor, B 18 %.
- Farben nur aus der Hauptpalette (Eisen, Stein), mit dem 5-Bit-Raster des Spiels; keine weichen Kanten.

## Was der Spieler nicht sieht, und was ihm geschehen kann

Nur das Bild: Welt, Eingaben und Gegner laufen weiter, niemand wird angehalten oder geschützt. Der alte Ort ist ein
Standbild, der neue läuft live dahinter. HUD (Leben, Karte, Munition) und die Randeffekte (Treffer, wenig Leben)
bleiben oben sichtbar. Die Karte zeigt den neuen Ort sofort.

- **A:** In den ersten 24 Ticks (0,4 s) sieht man vom Ziel höchstens ein Sechstel, erst nach 36 Ticks die Hälfte.
- **B:** 24 Ticks lang sieht man vom Ziel nichts.
- **Kartenreise** ist gesperrt, solange ein Gegner den Spieler bemerkt hat, und in versiegelte Räume geht keine Reise.
- **Reise vom Teleporter aus (T)** ist auch während eines Kampfes möglich (nur versiegelte Räume sperren). Im
  ungünstigsten Fall steht am Ziel ein Gegner direkt daneben, bemerkt den Ankommenden sofort und sagt im ersten Tick
  an: Sein Schlag käme dann nach 0,4 bis 0,5 s (kürzeste Vorwarnungen in `balance.json`), also noch im Übergang, wenn
  A erst ein Sechstel bis ein Viertel des Ziels zeigt und B gar nichts. Die Ansage ist hörbar. Aus den Werten
  gerechnet, nicht im Spiel nachgestellt. Abhilfe beim Einbau, falls nötig: den Übergang auf 0,4 bis 0,5 s kürzen.

## Schwächen

- A: Zwischen Tick 23 und 36 sind die Bögen so groß, dass nur schräge Balken zu sehen sind; das liest sich eher wie
  Vorhänge als wie Glas. Der Steinrahmen der Probe zeigt ein deutliches Raster und ist glatter als der echte.
- A: Sieht das Ziel wie der Start aus (Mauer), fällt der innerste Bogen am Anfang kaum auf.
- A: Das Standbild des alten Orts enthält die Waffen von damals, darüber liegen die echten. Im Film steht der Spieler
  vor der Reise still; reist er im Gehen, können die Waffen kurz doppelt erscheinen. Der Einbau muss deshalb das Bild
  ohne Waffen aufheben.
- A: Der Spiegel steht immer in der Bildmitte. Wer von der Karte aus reist oder zur Seite schaut, dem erscheint er
  dort, auch wenn kein Spiegel vor ihm steht.
- B: Zwischen Tick 18 und 24 steht das Bild fast still; die seitenverkehrten Hände können wie ein Fehler wirken;
  über 0,4 s ist nichts vom Ziel zu sehen.
- Die Probe rechnet jeden Bildpunkt auf der CPU (Debug, Median A 69 ms, B 10 ms je Bild). Im Spiel muss das ein
  Shader tun; die Filme zeigen das Aussehen, nicht die Bildrate.
- Den Ton habe ich nicht gehört, nur den Zeitpunkt gemessen (Einsatz genau am Reise-Tick).

## Neu erzeugen

```
git apply --ignore-whitespace design/proben/effekte/teleporter-uebergang-1808/probe.patch
python design/proben/effekte/teleporter-uebergang-1808/erzeugen.py tmp/roh
```

Danach den Probe-Einbau wieder verwerfen. Das Spiel läuft nur in Debug und mit `--hidden`.

## Gegenüber dem letzten Effektstück

Diesmal ist der Übergang aus der Form des vorhandenen Modells gebaut (Umriss aus der GLB gelesen) statt frei
gezeichnet, mit gemessener Helligkeit je Bild und Film samt Ton. Als Nächstes: die großen Bögen in A auch bei voller
Größe als Glas lesbar machen (Glanzkante je Bogen statt Balken).
