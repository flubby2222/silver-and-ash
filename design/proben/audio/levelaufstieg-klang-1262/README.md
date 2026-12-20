# Hörprobe Levelaufstieg-Klänge (Issue #1262, Teil Klang)

Stand 2026-12-20. Ungehört: Alles hier ist gemessen, nicht gehört; den Ton beurteilt allein der Mensch. Keine Empfehlung.

Drei Sätze (A, B, C) mit je drei Klängen: **1 Levelaufstieg** (das Fenster geht auf), **2 Boon gewählt**, **3 Skillpunkt vergeben**.
Je Satz eine Datei zum Durchhören: `satz-a-folge.wav`, `satz-b-folge.wav`, `satz-c-folge.wav` (Klang 1, 1,0 s Pause, Klang 2, 1,0 s Pause, Klang 3; Pegel unverändert aus den Einzeldateien).

Regeln aus den Urteilen des Menschen, nach denen gebaut wurde: weich statt übersteuert (Kistenklänge Runde 2), melodisch, aufsteigend und spannungssteigernd mit höheren Tönen (Kistenklänge Runde 1), kein Metall beim Freischalten (Runde 5), kein tropfendes Echo (Runde 4), kein Vibrato und keine Verstimmung der Stimmen (Skillpunkt, Regel 6), kein helles Schlussereignis. Alle drei Sätze stehen in a-Moll. Die Musik wird im Levelaufstieg halb so laut und dumpfer (#1269): Die Klänge tragen ihre Energie im Band 300 bis 3000 Hz (59 bis 89 %, bei Skillpunkt heute 31 %), nicht im Tiefbass.

## Sätze

**A, Chor.** Weitergedacht aus dem angenommenen „Schlag mit Chor“: tiefer Schlag plus gesungene Stimmen (Obertöne mit Formant um 620 Hz, ohne Vibrato).
- `a1-levelaufstieg`: Tiefer Schlag, darunter setzen fünf Stimmen nacheinander ein (A2, E3, A3, C4, E4, alle 0,16 s) und wachsen zu einem hohen, offenen a-Moll-Akkord; er klingt gegen Ende aus.
- `a2-boon-gewaehlt`: Kurzer, leichter Schlag, zwei Stimmen im Abstand einer Quinte (E3, H3), kurz gehalten.
- `a3-skillpunkt-vergeben`: Schlag wie beim heutigen Skillpunkt-Klang, darüber eine Quinte (A3, E4), kürzer.

**B, Orgel.** Weiche Pfeifen (Teiltöne 1, 2, 3, 4, 6, kurzes Luftgeräusch am Einsatz, Tiefpass 2,6 kHz), kein Schlag.
- `b1-levelaufstieg`: Aufsteigende Arpeggio-Töne A3, C4, E4, A4 im Abstand von 0,17 s, die als Akkord stehen bleiben, dazu ein tiefer Orgelton A2.
- `b2-boon-gewaehlt`: Zwei kurze Töne aufwärts, E4 dann A4 (Quarte aufwärts), ein tiefer Begleitton A3.
- `b3-skillpunkt-vergeben`: Zwei Töne abwärts, E4 dann A3 mit A2 darunter (Auflösung nach unten, wie ein Einrasten ohne helles Schlussereignis).

**C, Zupfsaiten.** Dunkle, holzige Zupftöne (Karplus-Strong, Anregung tiefpassgefiltert, starke Dämpfung) mit Herzschlag, schneller im Tempo.
- `c1-levelaufstieg`: Zwei tiefe Schläge wie ein Herzschlag (0,19 s auseinander), dann ein schneller Lauf A3, C4, E4, A4, C5, E5 (alle 0,075 s), der in einen gezupften a-Moll-Akkord übergeht.
- `c2-boon-gewaehlt`: Leichter Schlag, zwei Zupftöne E4 und H4 kurz hintereinander.
- `c3-skillpunkt-vergeben`: Schlag, ein tiefer Zupfton A2, kurz darauf A3.

## Messwerte

`tools/audio/messen_ordner.py` (neu, mit Pfadparametern): Spitze, Mittelwert (RMS), Lautheit (LUFS, EBU R128), Energieanteile in drei Bändern, Zeit bis dauerhaft unter −40 dBFS, Pegel der letzten 50 ms. Spektrogramme: `spektrogramme/*.png`. Die letzten beiden Zeilen sind der Bezug aus dem Spiel (`assets/audio/skillpunkt.wav`, `p1-kiste-oeffnen.wav`).

Pegel: Klang 1 auf Mittelwert −23,0 dBFS gesetzt (heutiger Skillpunkt-Klang: −23,0 dBFS, LUFS −25,4), Klang 2 und 3 auf −25,0 dBFS. Die Spitzen liegen mit −11 bis −18 dBFS weit unter der Grenze von −1 dBFS: Die Klänge sind weich und halten ihren Pegel (Spitze gegen Mittelwert 8 bis 12 dB, beim heutigen Skillpunkt 20 dB); bei gleichem Mittelwert wirkt das lauter als ein Klang mit hoher Einzelspitze, ist aber im Pegel nach LUFS angeglichen.

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `a1-levelaufstieg.wav` | 1.45 | -14.7 | -23.0 | -22.9 | 14 | 86 | 0 | 1.31 | -70 |
| `a2-boon-gewaehlt.wav` | 0.75 | -15.3 | -25.0 | -24.6 | 17 | 83 | 0 | 0.61 | -73 |
| `a3-skillpunkt-vergeben.wav` | 0.75 | -15.4 | -25.0 | -25.0 | 21 | 79 | 0 | 0.57 | -76 |
| `b1-levelaufstieg.wav` | 1.45 | -15.8 | -23.0 | -23.1 | 41 | 59 | 0 | 1.25 | -83 |
| `b2-boon-gewaehlt.wav` | 0.75 | -17.8 | -25.0 | -24.3 | 10 | 89 | 0 | 0.60 | -76 |
| `b3-skillpunkt-vergeben.wav` | 0.75 | -17.9 | -25.0 | -24.7 | 49 | 51 | 0 | 0.62 | -67 |
| `c1-levelaufstieg.wav` | 1.45 | -11.2 | -23.0 | -23.0 | 33 | 65 | 1 | 1.35 | -58 |
| `c2-boon-gewaehlt.wav` | 0.75 | -12.2 | -25.0 | -24.9 | 24 | 72 | 4 | 0.66 | -78 |
| `c3-skillpunkt-vergeben.wav` | 0.75 | -14.4 | -25.0 | -24.9 | 39 | 58 | 3 | 0.63 | -81 |
| `satz-a-folge.wav` | 5.25 | -14.7 | -26.4 | -24.3 | 16 | 84 | 0 | 4.77 | -200 |
| `satz-b-folge.wav` | 5.25 | -15.8 | -26.4 | -24.8 | 37 | 63 | 0 | 4.82 | -200 |
| `satz-c-folge.wav` | 5.25 | -11.2 | -26.4 | -24.7 | 33 | 65 | 2 | 4.83 | -200 |

Alle Enden laufen auf Stille aus (letzte 50 ms unter −50 dBFS, Regel 7). Je Datei Pegelverlauf in 100-ms-Schritten: `python pegelverlauf.py <datei>`.

## Bauen und prüfen

```
python design/proben/audio/levelaufstieg-klang-1262/bauen.py
python tools/audio/messen_ordner.py design/proben/audio/levelaufstieg-klang-1262/*.wav --bilder design/proben/audio/levelaufstieg-klang-1262/spektrogramme
```
Zwei Läufe ergeben dieselben Dateien (`wav.sha256`, geprüft mit `sha256sum -c`). Bausteine aus `tools/audio/synth.py`, nur Standardbibliothek, nichts heruntergeladen, keine Samples.

## Offene Punkte

- Nichts davon ist gehört. Ob die Klänge über leiserer, dumpferer Musik tragen, ist nur über die Bandanteile (Mitte 51 bis 89 %) abgeschätzt, nicht geprüft.
- Core-Ereignisse: `LevelUp` (heute auf `SkillPoint` gelegt), `BoonChosen` und `SkillPointGained` gibt es als Ereignistypen (Namen aus dem Quelltext gelesen, Auslösezeitpunkt nicht geprüft); ob „Skillpunkt vergeben“ ein eigenes Ereignis hat, klärt die Leitung.
