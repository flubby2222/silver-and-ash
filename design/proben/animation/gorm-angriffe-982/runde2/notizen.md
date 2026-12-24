# Gorms Angriffe, Runde 2 (Probe zu #982)

Urteil zu Runde 1: „Bei Gorm Können die animationen gerne nochmal üerholt werden. Die Deutbarkeit soll darunter aber nicht leiden.“
Die Haltungen stehen in `src/SilverAndAsh.Core/Presentation/GormStrikes2.cs` (Probe, **NICHT FÜR MAIN**). Runde 1 ist unverändert.
Core-Zeiten, Trefferflächen, Reichweiten und Schadenszeitpunkte sind unberührt. Kein Modell, keine Textur, kein Balancing.

## Was anders ist als in Runde 1

- **Versetzt statt im Gleichtakt:** Füße und Hüfte laufen den Schlüsselhaltungen voraus, die Brust folgt kurz, Kopf und Unterarme
  (mit Keule und Haken) hängen nach und holen auf. Zum Treffer-Tick ist alles dort, wo der Schlüssel es will.
- **Gegenbewegung:** Beim Wirbeln kreisen Hüfte und Schultern gegen den Haken, der Kopf bleibt beim Spieler; beim Schwung läuft die
  Hüfte dem Kettenarm voraus und der Kopf hinterher.
- **Nachschwingen und Zurückkommen:** Nach jedem Angriff ein Abfangen, ein sichtbares Schnaufen, dann erst der Stand.

### Hammer (Ausholen 48 Ticks, Phase 2: 34)

| Tick | Haltung | Verlauf |
| --- | --- | --- |
| 0-10 | Zurücknehmen, Gewicht auf das hintere Bein | weich |
| 10-17 | Keule hochreißen | beschleunigt |
| 17-25 | Scheitel, Keule über der Keulenschulter und leicht nach vorn | abgebremst |
| 25-39 | Spannen (die Ausholpose) | weich |
| 39-43 | Schlag außen herum, am Gesicht vorbei | beschleunigt |
| 43-48 | Einschlag tief vorn, Kettenarm fliegt nach außen | gleichmäßig |
| Slamming 0-4 / 12 / 24 | Stauchen, Zurückfedern, Setzen, Atmen | abgebremst, weich |
| Stuck | drei Zerrer (0,32 / 0,60 / 0,95 der Dauer), Losreißen erst in Recovering | |

### Kettenschwung (Ausholen 36 Ticks, Phase 2: 26)

Einrollen (0-4), Hakenhand kommt tief vor der Brust durch (4-9), hoch (9-15), Wirbeln mit Gegenkreisen (15-29), Laden (29-36),
in den letzten Ticks Kette auf Trefferhöhe ziehen. Schwung 36 Ticks folgt Core's Winkel. Danach Durchschwingen, Stolperschritt,
Schnaufen, Stand.

### Hakenwurf (Ausholen 30 Ticks, Phase 2: 21)

Schritt (0-6), Spannen mit Haken weit außen und Keule tief als Gegengewicht (6-14), Halten (14-22), Überreißen (22-26, beschleunigt),
Loslassen (26-30). Beim Fliegen Nachschwingen und Stehenbleiben, beim Einholen Zug aus Hüfte und Rücken.

## Bekannte Schwächen aus Runde 1

- **Einschlag sah aus wie heute:** Die Keule liegt jetzt tief vorn seitlich, der Kettenarm fliegt weit heraus, der Rumpf steht gedreht.
  Auf dem Weg dorthin (Tick 39-43) sind beide Arme für wenige Bilder waagrecht ausgestreckt; im Standbild wirkt das wie eine T-Pose.
- **Keule wirkt von vorn kurz:** In der Ausholpose steht sie jetzt aufrecht, in voller Länge und leicht nach vorn, also näher am
  Spieler. Sie ist damit etwa so groß wie heute, im dunklen Raum aber weiter wenig kontrastreich. Beim Einschlag und beim Wurf zeigt
  sie zeitweise mit dem Kopfende zum Betrachter und wirkt dann kurz.
- **Keulenarm vor dem Gesicht:** Aus 4 m verdeckt er die Maske nie, außer beim Schwung in Phase 1 (32 % in einem Tick).

## Messung (`messung.txt`, Tick für Tick im echten Ablauf)

- Durchdringungen über 2 cm: **keine** in allen acht Läufen (Runde 1: einmal 2 cm Kette im Kopf; heute mehrere).
- Sohlen -0,000 bis 0,090 m, Rutschen im Stand höchstens 0,011 m. Keulenkopf im Boden höchstens 5 cm (Hammer, Keule steckt).
- Größter Sprung je Tick: **1,00 bis 1,55 m** (Runde 1: 0,76 bis 1,13; heute 2,3 bis 4,6). Höher als Runde 1: Das ist der Preis für
  die kürzeren, härteren Schläge und in Phase 2 am deutlichsten.
- Trefferkopf im Core-Zylinder: Einschlag 89/91 Ticks, mit steckender Keule 207/211 (Runde 1: 86/91 und 206/211; heute alle).

## Deutbarkeit: was gehalten ist und was nicht

Silhouetten nebeneinander: `silhouetten.png`. Zahlen je Angriff: `messung.txt`, Abschnitte „Deutbarkeit“.

| Runde 1 → Runde 2 | Hammer | Schwung | Wurf |
| --- | --- | --- | --- |
| Phase 1: Unterschied ab Tick (0,35), 4 m | 3 → 2 | 3 → 2 | 3 → 2 |
| Phase 1: Unterschied ab Tick (0,35), 9 m | 4 → 2 | 4 → 2 | 3 → 2 |
| Phase 1: ab Tick (0,50), 4 m mit Kette | 4 → **6** | 4 → 3 | 4 → **6** |
| Phase 1: ab Tick (0,50), 9 m mit Kette | 25 → 5 | 27 → 26 | 27 → 26 |
| Phase 1: mittlerer Unterschied, 4 m mit Kette | 0,56 → **0,55** | 0,57 → 0,57 | 0,57 → **0,54** |
| Phase 1: mittlerer Unterschied, 9 m mit Kette | 0,50 → 0,54 | 0,51 → 0,54 | 0,51 → 0,51 |
| Phase 1: Ausholpose steht (Ticks) | 11 → 14 | 5 → **4** | 11 → 12 |
| Phase 2: ab Tick (0,50), 4 m mit Kette | 3 → **12** | 3 → **12** | 3 → **4** |
| Phase 2: ab Tick (0,50), 9 m mit Kette | 16 → 4 | 16 → **19** | 3 → **19** |
| Phase 2: mittlerer Unterschied, 4 m mit Kette | 0,56 → **0,53** | 0,56 → **0,54** | 0,57 → **0,53** |
| Phase 2: Ausholpose steht (Ticks) | 8 → 9 | 4 → **3** | 8 → 9 |

**Ehrlich:** Früh erkennbar (Schwelle 0,35) ist jeder Angriff früher als in Runde 1, und bei 9 m ist er im Mittel so eindeutig oder
eindeutiger. Die Vorgabe ist aber **nicht in jeder Zahl** erfüllt (fett): Aus 4 m liegt der mittlere Unterschied bei Hammer und Wurf
um 0,01 bis 0,04 darunter, die hohe Schwelle 0,50 wird teils später dauerhaft gehalten (am stärksten in Phase 2), und die
Schwungpose steht einen Tick kürzer, weil der Körper beim Wirbeln bewusst gegen den Haken kreist. Grund für das 4-m-Bild: Die
Gegenbewegungen ziehen in den ersten Ticks bei allen drei Angriffen den Körper ähnlich tief und seitlich.

## Weitere Schwächen

- Schwung und Wurf zeigen um Tick 6 bis 12 beide einen Arm seitlich; erst die Kette und das Heben trennen sie deutlich.
- Die Ausholpose des Wurfs hält von Tick 9 bis 20 fast still und kann in Zeitlupe wie eingefroren wirken.
- Silhouetten-Werte stammen aus Bildern im Seitenverhältnis des Spiels (16:9, 70 Grad); Runde-1-Zahlen sind damit neu gerechnet
  und weichen von der Messung in Runde 1 ab.
- Gemessen wurde mit einem Nachbau der Darstellung ohne Fenster (`mess/`), nicht im Spiel selbst; die Filme kommen aus dem Spiel.
- In den Phase-2-Szenen bekommt der Spieler nach dem Vorlauf volle Gesundheit; sonst starb er im Hammer-Film an der Welle.
  Am Ende des Phase-2-Hammerfilms beginnt schon der nächste Angriff.
- Die vier Probeszenen für Phase 2 kommen zu `MotionScenes` hinzu. Zwei Tests in `MotionSceneTests` sind deshalb rot (wie schon in
  Runde 1), sie wurden nicht angepasst.
- Die Kette ist wie in Runde 1 eine gerechnete Lage ohne Schwerkraft; im Film kann sie steif wirken.

## Dateien

- `hammer_`, `hammer-stuck_`, `swing_`, `throw_` je `normal` und `zeitlupe` (heute | Runde 1 | Runde 2), dazu `phase2_*`.
- `phasenblatt.png`, `phasenblatt_phase2.png`, `silhouetten.png`, `messung.txt`.
- `filme.py`, `beschriften.ps1`: Filme und Blätter neu erzeugen (braucht den Probe-Einbau und ffmpeg).
- `mess/`: Messung und Vorschau ohne Fenster.
  `dotnet build design/proben/animation/gorm-angriffe-982/runde2/mess -c Release`, dann
  `mess/bin/Release/net10.0/SilverAndAsh.Core.Tests.exe <Wurzelordner> messen <ziel.txt>` (auch `sheet`, `silhouetten`).
