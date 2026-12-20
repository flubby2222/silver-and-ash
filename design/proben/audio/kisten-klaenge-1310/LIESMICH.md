# Kisten-Klänge, Hörprobe (Issue #1310)

Fünf Schläge, je Stufe einer, dazu Begleitklänge und fünf zusammengesetzte Abläufe nach der abgenommenen Öffnungsanimation (#1309, Runde 5). Alles per Synthese-Skript (`bauen.py`, Bausteine aus `tools/audio/synth.py`), nichts gehört: Weder Leitung noch Audiodesigner können hören, die Zahlen unten sind Messungen. Einzige Frage an den Menschen: **Steigert sich der Klang von Stufe zu Stufe so, wie die Kiste es braucht?**

## Reihenfolge zum Anhören

1. Die fünf Schläge einzeln: `schlag-1-common.wav` bis `schlag-5-vampiric.wav`.
2. Die Abläufe im Zusammenhang: `ablauf-1-fund-common.wav` (nur Schlag 1) bis `ablauf-5-fund-vampiric.wav` (alle fünf, mit Scherben des schwarzen Filters). Ein Fund der Stufe n hört die Schläge 1 bis n nacheinander im Abstand von 0,9 s.
3. Mit Bild: `clips/r5_front_stufe1_common-mit-klang.mp4`, `r5_front_stufe3_epic-mit-klang.mp4`, `r5_front_stufe5_vampiric_schwarz-mit-klang.mp4` (die stummen Clips der Animationsprobe, Bild unverändert kopiert, Ton aus dem passenden Ablauf; gleiche Länge).

## Zeiten (Ticks, 60 je s; Quelle `r4_zeitverlauf.md`, Runde 5 ändert sie nicht)

| Tick | Ereignis | Klang |
|---|---|---|
| 0-10 | Knacken | `begleit-knacken-deckel.wav` (Knacken, Deckel schwingt auf, Anschlag Tick 24, Nachfedern 30 / 39,5 / 45) |
| 12-62 (je Stufe bis kurz vor dem letzten Schlag) | Blitzfolge, Abstand 4-10 Ticks | ein hoher Tick je Blitz, Tonhöhe steigt über die Folge (1,7 auf 3,2 kHz); Ticks aus `flash_starts` der Animationsprobe; kein Blitzklang auf dem Schlag-Tick selbst |
| 74 / 128 / 182 / 236 / 290 | Schläge 1-5 | `schlag-1` bis `schlag-5` |
| Schlag + 26 | Fund taucht bei Schlag + 18 auf, Schimmer ab + 26 | `begleit-funkeln.wav`, zwei Durchgänge im Wechsel, Periode 1,73 s |
| Schlag 5 + 76 | Scherben des schwarzen Filters (Fund noch nicht freigeschaltet) | `begleit-scherben.wav`, nur im Ablauf Vampiric |

Ereignisliste je Ablauf mit Ticks: `ablauf-ereignisse.txt`. Messwerte, Spektrogramme (`spektrogramme/`), Pegel-Tabelle: `messwerte.md`.

## Was jede Stufe vom vorigen unterscheidet

Gleiche Familie (Schlag auf Holz und Eisenbeschlag, trocken, kurzer kalter Hall), je Stufe von drei Dingen mehr: **Gewicht** (Körperton fällt tiefer und klingt länger, Sättigung nimmt zu), **Helligkeit des Anschlags** (Tiefpass 1,1 / 1,5 / 2,0 / 2,7 / 3,3 kHz, Anschlag klingt länger), **Ausklang** (Eisenbeschlag: kein / 1 / 3 / 4 / 5 unharmonische Teiltöne, bei Vampiric tief um 98 Hz wie eine dunkle Glocke, dazu Sub 36 Hz). Spitze steigt von -10 auf -3,5 dBFS in Schritten von 1,5 dB. Länge der Datei 0,5 / 0,65 / 0,8 / 1,0 / 1,8 s: Schlag 1 bis 4 sind vor oder kurz nach dem nächsten Einsatz (0,9 s) leise, nur der letzte (Vampiric) darf lange ausklingen.

## Offen

- Nur **eine** Richtung gebaut (keine Varianten a/b): Der Auftrag fragt nach fünf Dateien und ihrer Steigerung; hilft die Richtung nicht, folgt Runde 2 mit anderem Charakter (zum Beispiel mehr Metall, weniger Holz).
- Scherben- und Funkeln-Klang sind einfache Platzhalter, ihr Zeitpunkt folgt der Animationsprobe (Scherben ab Schlag 5 + 76 Ticks, ihr Flug 56 Ticks). Wie die Scherben in anderen Stufen klingen, wenn dort ebenfalls ein nicht freigeschalteter Fund liegt, ist nicht festgelegt.
- Die Blitzfolge nimmt für alle Stufen denselben Blitzklang; Common hat 8, Vampiric 45 Blitze (ohne die Schlag-Ticks).
- Regel 1 der Audio Bible (ein Geräusch = ein Ereignis) gilt für die Schläge. `begleit-knacken-deckel.wav`, `begleit-blitzfolge-common.wav` und `begleit-funkeln.wav` sind bewusst Folgen; im Spiel würden sie je Ereignis einzeln gespielt.
- Nicht beurteilbar ohne Gehör: ob die Steigerung angenehm statt aufdringlich ist, ob Vampiric zu laut gegenüber vorhandenen Klängen ist (vorhanden: Spitze um -7 bis -8 dBFS), ob die Teiltöne nach Eisen oder nach Glocke klingen.
