# Ablauf Runde 23 (Issue #907): drei Ambience-Flaechen ohne Beat

Auftrag: drei deutlich verschiedene Flaechen aus den Klaengen von r19/r18-b, ohne Schlagwerk, Tick, Chor-Motiv und Glocke. Sie sollen spaeter als unterste Schicht fuer Kampf und Boss dienen (Wortlaut des Menschen, Lesart der Leitung).

## Aufbau (alle drei gleich, nur die Chor-Flaeche von r18-b)

Chor-Ensemble (`B6._chor_note`) mit Vokalformung, Hochpass 80 Hz, Senken, Seite unter 160 Hz weg, Hall, PS1-Kette, danach Lautheits-Nachregelung. Vier lang gehaltene Toene je Akkord, keine Melodie. Erzeuger `bauen_r23.py`, Konfiguration `stuecke_r23.py`. Die Flaeche steckt in der wiederverwendbaren Funktion `bauen_r23.flaeche(pool, nr, tmp)` (liefert die Stereo-Schleife, Laenge `R.N`); ein spaeteres `stuecke_*.py` kann sie als unterste Schicht laden und Beat und Stimmen darueberlegen.

## Raster (fuer das Darueberlegen)

Alle drei: 60 BPM, 4/4, Takt = 4,0 s, 24 Takte = 96,0 s je Schleife (ein Vielfaches von 8 Takten). Akkordwechsel liegen auf Taktgrenzen, die Schleife schliesst am Taktende. Geliefert als 2 Schleifen (192 s). Die Flaeche ist nicht an 60 BPM gebunden: 120 BPM ergaebe einen Beat im Halbtakt-Raster (ein Flaechen-Takt = 2 Beat-Takte).

| Stueck | Tonart | Takte | Akkord | Toene (MIDI) |
|---|---|---|---|---|
| 1 Tiefe | C-Moll | 1-16 | Cm | C2 G2 C3 Eb3 (36 43 48 51) |
| 1 Tiefe | C-Moll | 17-24 | Ab/C | C2 Ab2 C3 Eb3 (36 44 48 51) |
| 2 Wiegen | E-Moll | 1-12 | Em | E2 B2 E3 G3 (40 47 52 55) |
| 2 Wiegen | E-Moll | 13-24 | C/E | E2 C3 E3 G3 (40 48 52 55) |
| 3 Weite | D-Dur | 1-8 | Dadd9 | D3 A3 E4 F#4 (50 57 64 66) |
| 3 Weite | D-Dur | 9-16 | Gmaj7 | G3 D4 F#4 B4 (55 62 66 71) |
| 3 Weite | D-Dur | 17-24 | A | A3 E4 A4 C#5 (57 64 69 73) |

Die Wechsel ueberlappen weich (Notenlaenge = Akkordlaenge + 0,3 s); danach schliesst die Schleife am Taktende des 24. Taktes.

## Unterschiede

| Stueck | Register | Akkordwechsel | Helligkeit (Formantgewichte / Low / Vokalzyklen) |
|---|---|---|---|
| 1 Tiefe | Pedal C2, Akkord bis Eb3 | fast still: ein Wechsel nach 64 s | dunkel (0,3 / 0,09 / 0,02, Low 0,8, 1 Zyklus) |
| 2 Wiegen | Pedal E2, Akkord bis G3 | zwei Akkorde, Wechsel nach 48 s | wie r18-b (0,3 / 0,15 / 0,06, Low 0,5, 2 Zyklen) |
| 3 Weite | ab D3, Akkord bis C#5, kein Bass-Pedal | drei Akkorde, Wechsel alle 32 s | heller und offener (0,3 / 0,2 / 0,12, Low 0,35, 3 Zyklen) |

## Platz im Frequenzbild (Flaeche je Band, RMS dBFS, Mono-Mischung, aus `messwerte.md`)

Stueck 1 und 2 belegen 60-250 Hz (Pedal) mit etwa -32 dBFS und fallen darueber steil ab; fuer Kick (50-100 Hz) und Bass bleibt dort nur das Pedal, das der Bass der spaeteren Stuecke ersetzen oder in dieselbe Grundnote spielen muss (C bzw. E). Stueck 3 hat unter 120 Hz fast nichts (-37,6 dBFS bei 60-120 Hz, -48 dBFS unter 60 Hz): dort liegt der Platz fuer Kick und Bass frei; die Mitte (250-1000 Hz) ist mit -34 bis -39 dBFS dichter besetzt, eine Mittenstimme muss dort heller (ab 1 kHz) oder ueber den Chor gesetzt werden. In Stueck 1 und 2 sind 500 Hz bis 2 kHz leer (-48 bis -62 dBFS): dort liegt der Platz fuer eine Mittenstimme. Nach der Regel 18 (2)/19 (2) ist die Flaeche das Bett, alles andere kommt darueber.

## Lautheit

Ziel -26 LUFS, nicht das -23,1 LUFS von r18-b. Begruendung: Eine reine Flaeche hat einen kleinen Spitzenfaktor und keine Pausen, ist bei gleichen LUFS also dichter als ein Stueck mit Beat. Ob -26 LUFS das richtige Mass ist, habe ich nicht gegen den Bett-Anteil im r18-b-Mix gemessen (das waere ein Stem-Lauf); es ist der von der Leitung genannte Vorgabewert. Wer die Stuecke lauter oder leiser will: `--ziel`. Die drei Stuecke haben alle -25,9 LUFS (ffmpeg), so dass der Mensch nur Klangunterschiede hoert, keine Lautstaerkeunterschiede.

## Vorhersage (kein Hoerurteil)

Ich erwarte, dass **Stueck 2 (Wiegen)** am ehesten traegt. Grund: Es verwendet die Formung, die im r18-b-Bett und in r19 getragen hat, ohne die Extreme (nichts Dunkles, das untergeht, nichts Offenes, das wie ein anderes Instrument wirkt), und seine zwei Akkorde geben ein langsames Wiegen als Rueckgrat fuer einen spaeteren Beat. Schwaeche: Stueck 1 und 2 sind sich im Spektrum aehnlich (Schwerpunkt 142 und 146 Hz, Bandmitten grob); sie unterscheiden sich vor allem durch Tonart, Akkordwechsel und Helligkeit ab 500 Hz (2 ist dort 2 bis 3 dB heller).

## Besser als zuletzt / als Naechstes

Besser: die Flaeche ist eine eigene wiederverwendbare Funktion statt eines Zweigs im grossen Stueck-Skript, und die Unterschiede liegen im Klang (Register, Wechseltempo, Helligkeit), nicht in der Stimmenzahl. Als Naechstes: den Bett-Anteil im Mix messen (Stem), statt die Lautheit nach Vorgabe zu setzen.
