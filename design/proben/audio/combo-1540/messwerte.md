# Hörprobe #1540: Mehrfach-Kill und Treffer nach dem Handwechsel

Niemand hat diese Klänge gehört. Alle Angaben sind Aufbau und Messwerte.

## Nachbauen

    dotnet build -m:3
    sh design/proben/audio/combo-1540/werkzeug/aufnehmen.sh
    python design/proben/audio/combo-1540/bauen.py
    python design/proben/audio/combo-1540/film.py

`bauen.py` (nur Standardbibliothek, feste Seeds) liefert bei zwei Läufen dieselben Bytes (`wav.sha256`).
Gemessen mit `tools/audio/messen_ordner.py` vom Branch `chore/zerbrechen-klang-1458` (nicht auf `main`).

## Aufbau

| Fassung | Datei | Aufbau |
|---|---|---|
| Mehrfach A, Gruftchor | `mehrfach-a.wav` | Sargschlag (Sinus 120 auf 55 Hz, dunkles Rauschen) und Männerchor in e-Moll, Vokal öffnet von o nach a, ohne Vibrato; kleiner Steinhall |
| Mehrfach B, Totenglocke | `mehrfach-b.wav` | ein Glockenschlag E3 mit Moll-Terz, Klöppelrauschen, leiserer Sargschlag; Steinhall |
| Handwechsel A, Stahlkreuz | `handwechsel-a-1..3.wav` | steigender Rauschschleifer 70 ms, vier rau angeregte unharmonische Metallmoden, Klick |
| Handwechsel B, Knochenstoß | `handwechsel-b-1..3.wav` | gesättigter fallender Stoß (258 auf 68 Hz), drei trockene Knacke in 13 ms, Knirschrauschen |

## Messwerte (neu und Bestand zum Vergleich)

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `handwechsel-a-1.wav` | 0.22 | -6.4 | -22.5 | -70.0 | 0 | 93 | 7 | 0.11 | -64 |
| `handwechsel-a-2.wav` | 0.22 | -6.2 | -22.5 | -70.0 | 0 | 94 | 6 | 0.11 | -63 |
| `handwechsel-a-3.wav` | 0.22 | -6.3 | -22.5 | -70.0 | 0 | 92 | 7 | 0.11 | -64 |
| `handwechsel-b-1.wav` | 0.28 | -10.5 | -23.4 | -70.0 | 83 | 17 | 0 | 0.16 | -69 |
| `handwechsel-b-2.wav` | 0.28 | -9.3 | -23.4 | -70.0 | 85 | 15 | 0 | 0.16 | -69 |
| `handwechsel-b-3.wav` | 0.28 | -10.5 | -23.4 | -70.0 | 81 | 19 | 0 | 0.16 | -69 |
| `mehrfach-a.wav` | 1.25 | -6.3 | -19.9 | -19.4 | 32 | 68 | 0 | 0.85 | -102 |
| `mehrfach-b.wav` | 1.35 | -4.0 | -21.5 | -23.4 | 60 | 40 | 0 | 1.13 | -74 |
| `p1-treffer-1.wav` | 0.45 | -4.5 | -27.6 | -24.3 | 2 | 40 | 58 | 0.10 | -74 |
| `p1-gorm-treffer-kopf.wav` | 0.40 | -4.5 | -26.1 | -25.7 | 21 | 71 | 8 | 0.13 | -64 |
| `levelaufstieg.wav` | 0.96 | -12.9 | -23.0 | -22.4 | 0 | 100 | 0 | 0.85 | -200 |
| `p1-aufheben-ausruestung.wav` | 1.30 | -8.0 | -28.9 | -29.3 | 66 | 34 | 0 | 0.31 | -200 |
| `p1-schuss-1.wav` | 0.60 | -1.5 | -19.7 | -19.3 | 12 | 82 | 7 | 0.37 | -56 |
| `p1-ghul-sterben.wav` | 1.30 | -1.5 | -21.9 | -21.1 | 21 | 74 | 5 | 1.09 | -58 |

LUFS -70 bei den Handwechsel-Dateien heißt: kürzer als das Messfenster von 0,4 s, kein Wert. Deshalb zusätzlich:

| Lautestes 100-ms-Fenster | dBFS (Datei, ohne MasterVolume) |
|---|---|
| Mehrfach A, B | -14,0 |
| Handwechsel A / B | -19,1 / -19,0 |
| Klingentreffer 1 | -21,1 |
| Kopftreffer (Gruftwächter) | -20,2 |
| Levelaufstieg | -18,5 |
| Fund (Ausrüstung) | -18,5 |
| Ghul stirbt | -14,8 |
| Pistolenschuss 1 | -12,5 |

Spektrogramme: `bilder/`. Unterschied zum Bestand, soweit messbar: Der Levelaufstieg ist eine steigende Tonfolge in sechs
Stufen (100 % zwischen 300 und 3000 Hz), der Fund ein Stoß mit nachklappernden Einzelteilen, der Kopftreffer ein breiter
Rauschschlag von 0,13 s. Mehrfach A ist ein stehender Akkord, Mehrfach B ein einzelner langer Ton mit 60 % unter 300 Hz,
Handwechsel A schmale Metalllinien ohne Tiefen, Handwechsel B fast nur Tiefen (83 bis 85 % unter 300 Hz).

## Film

`hoerprobe-combo.mp4` (960x660, h264 yuv420p 60 fps, AAC mono), 56.8 s, Spitze der Tonspur vor AAC -0.9 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.70 | 4.95 | Mehrfach-Kill A allein |
| 5.55 | 6.80 | Mehrfach-Kill A allein |
| 8.30 | 9.65 | Mehrfach-Kill B allein |
| 10.25 | 11.60 | Mehrfach-Kill B allein |
| 13.10 | 13.32 | Handwechsel A-1 allein |
| 13.93 | 14.15 | Handwechsel A-2 allein |
| 14.77 | 14.99 | Handwechsel A-3 allein |
| 16.50 | 16.78 | Handwechsel B-1 allein |
| 17.38 | 17.66 | Handwechsel B-2 allein |
| 18.27 | 18.55 | Handwechsel B-3 allein |
| 19.35 | 22.70 | Mehrfach-Kill A im Kampf |
| 22.70 | 26.05 | Mehrfach-Kill B im Kampf |
| 26.05 | 29.07 | Handwechsel A im Kampf |
| 29.07 | 32.08 | Handwechsel B im Kampf |
| 32.08 | 41.60 | Handwechsel A zehnmal |
| 41.60 | 51.12 | Handwechsel B zehnmal |
| 51.78 | 52.18 | Vergleich Kopftreffer |
| 53.18 | 54.14 | Vergleich Levelaufstieg |
| 55.15 | 56.45 | Vergleich Fund (Ausrüstung) |

## Hörbarkeit in der Kampfszene

Pegel des neuen Klangs gegen die Summe der Spielklänge zur selben Zeit (Handwechsel erste 80 ms, Mehrfach-Kill erste 400 ms), ohne Musik. Band: Mehrfach 150–3000 Hz, Handwechsel A 1–5 kHz, B unter 300 Hz. Positiv = der neue Klang ist lauter als der Rest.

| Einsatz | neu dB | Rest dB | Abstand ganz dB | Abstand im Band dB |
|---|---|---|---|---|
| Mehrfach-Kill A im Kampf (Tick 41) | -18.6 | -19.6 | +1.1 | +1.0 |
| Mehrfach-Kill B im Kampf (Tick 41) | -20.0 | -19.6 | -0.4 | -0.9 |
| Handwechsel A im Kampf (Tick 47) | -21.2 | -22.8 | +1.6 | +5.8 |
| Handwechsel B im Kampf (Tick 47) | -21.3 | -22.8 | +1.5 | +13.9 |
| Handwechsel A zehnmal (Tick 35) | -21.2 | -20.4 | -0.8 | +5.5 |
| Handwechsel A zehnmal (Tick 79) | -21.2 | -21.9 | +0.7 | +4.6 |
| Handwechsel A zehnmal (Tick 123) | -21.2 | -22.9 | +1.7 | +6.1 |
| Handwechsel A zehnmal (Tick 167) | -21.2 | -23.0 | +1.8 | +5.9 |
| Handwechsel A zehnmal (Tick 211) | -21.2 | -21.9 | +0.7 | +4.6 |
| Handwechsel A zehnmal (Tick 254) | -21.2 | -15.3 | -5.9 | -3.7 |
| Handwechsel A zehnmal (Tick 298) | -21.2 | -15.2 | -6.0 | -3.8 |
| Handwechsel A zehnmal (Tick 342) | -21.2 | -15.2 | -6.0 | -3.6 |
| Handwechsel A zehnmal (Tick 386) | -21.2 | -15.3 | -5.9 | -3.7 |
| Handwechsel A zehnmal (Tick 430) | -21.2 | -15.2 | -6.0 | -3.8 |
| Handwechsel B zehnmal (Tick 35) | -21.3 | -20.4 | -0.9 | +4.8 |
| Handwechsel B zehnmal (Tick 79) | -21.3 | -21.9 | +0.6 | +13.6 |
| Handwechsel B zehnmal (Tick 123) | -21.3 | -22.9 | +1.6 | +15.6 |
| Handwechsel B zehnmal (Tick 167) | -21.3 | -23.0 | +1.7 | +15.4 |
| Handwechsel B zehnmal (Tick 211) | -21.3 | -21.9 | +0.6 | +13.6 |
| Handwechsel B zehnmal (Tick 254) | -21.3 | -15.3 | -6.0 | +3.1 |
| Handwechsel B zehnmal (Tick 298) | -21.3 | -15.2 | -6.1 | +2.9 |
| Handwechsel B zehnmal (Tick 342) | -21.3 | -15.2 | -6.1 | +2.5 |
| Handwechsel B zehnmal (Tick 386) | -21.3 | -15.3 | -6.0 | +3.1 |
| Handwechsel B zehnmal (Tick 430) | -21.3 | -15.2 | -6.1 | +2.9 |

## Schwächen

1. **Handwechsel, wenn die Pistole den Bonus auslöst** (Einsätze 6 bis 10): Der Schuss liegt im selben Tick und ist
   6 dB lauter. A wird im eigenen Band um etwa 4 dB verdeckt, B liegt dort nur 3 dB darüber. Gemessene Abhilfe: in diesem
   Fall 90 ms später anspielen (A +3 dB, B +8 dB gegen den ausklingenden Schuss). Nicht eingebaut und nicht im Film:
   Es wäre ein Nachschlag (Audio Bible Regel 1) und bräuchte Code.
2. **Handwechsel A** hat drei sichtbare Tonlinien. Gefahr, dass es als helles „Ding“ ankommt.
3. **Handwechsel B** lebt unter 300 Hz; auf Laptop-Lautsprechern bleibt vor allem das Knacken.
4. **Mehrfach A** ist 4,5 dB lauter als der Levelaufstieg (lautestes Fenster). Der Chor ist rein additiv erzeugt und kann
   nach Orgel klingen.
5. **Mehrfach B:** Eine Glocke wurde beim Skillpunkt schon einmal abgelehnt („Passt nicht zur Stimmung“).
6. Beide Mehrfach-Fassungen beginnen mit demselben Sargschlag und liegen im Kampf nur bei +1 bzw. -1 dB zum Rest
   (Todesschreie, Schwung), ohne Musik gemessen.
7. **Film:** Gestellte Kämpfe (Ghule festgehalten, Leben und Magazin aufgefüllt), Goldrahmen und Text nur angedeutet,
   gezeigt wird nur ein Dreifach-Kill. Als Kopftreffer dient der Klang des Gruftwächters; bei Ghulen gibt es keinen.

## Vorhersage (kein Hörurteil)

Mehrfach **A** (am nächsten an dem einmal angenommenen „Schlag mit Chor“), Handwechsel **B** (trocken, kein heller Ton,
gegen den Schuss besser zu messen als A).
