# Levelaufstieg · Runde 2 · #1262

Jede Folge spielt Aufstieg, Kartenwahl und Skillpunkt mit je einer Sekunde Pause. Die drei Jingles bleiben einstimmig. Der letzte Ton steht jeweils 245 ms für sich, einschließlich der weichen Ausblendung.

## [G · Rückkehr](satz-g-folge.wav)

**H3–E4–G4–Fis4–H3–E4.** Zwei kurze Schritte, ein längeres G und ein kurzer Abstieg führen zurück zum gleichen Quartensprung H–E. Die Kartenwahl verkürzt die Figur auf H–E–G–E. Beim Skillpunkt bleibt nur der Sprung H–E.

## [H · Gegenruf](satz-h-folge.wav)

**E4–D4–H3–E4–G4–H4.** Auf die fallende Frage antwortet ein Aufstieg bis zur Quinte eine Oktave über dem tiefen H. Die Kartenwahl übernimmt H–E–G–H, der Skillpunkt die Frage E–D–H. Der kürzeste Einsatz der drei Klangfarben und ein stärkerer Registeranteil setzen die Töne deutlicher ab.

## [I · Doppelsprung](satz-i-folge.wav)

**G3–H3–E4 / G3–H3–A4–E4.** Beim zweiten Anlauf springt die Melodie über das erwartete E hinaus und landet erst einen Schlag später darauf. Die Karte bekommt den ersten Ruf G–H–E, der Punkt den Schluss A–E.

## Bezug zum Spiel

- Hauptmenü und Katakomben verwenden in `musik_erzeugen.py` natürliches e-Moll mit E, Fis, G, A, H, C und D bei 60 BPM. Boss und Händler teilen laut `musik_boss_haendler.py` die Tonart. Die Audio Bible nennt 120 BPM für den Bosskampf R43. Die 125 ms in G und I entsprechen dort einem Sechzehntel. Eine Synchronisation mit dem Spieltakt gibt es in diesen Dateien nicht.
- Aus `musik_klang.py` stammen die dreistimmige Chorquelle und die harmonischen Orgelregister. Beide spielen dieselbe Note. Die Vokalfilter aus `musik_erzeugen.choir_post` verwenden die Katakomben-Gewichte. Nach Spitzenabgleich mische ich Chor und Register für G zu 78/22, H 15/85 und I 50/50. Tiefpässe bei 780, 1850 und 950 Hz runden die Höhen ab. Die unharmonische Musikglocke, die Tropfen des Ambientes und der lange Raumhall bleiben außen vor.
- Wie bei der Musik führt `ps1_klang.process` über 22 050 Hz, ADPCM und Gauß-Interpolation zurück zu 44 100 Hz. Die Ausgaben sind mono, PCM 16 Bit. Ein konstanter Faktor pro Datei stellt den RMS ein. Die Folgen übernehmen die Samples unverändert.
- Bei den Beuteklängen aus `paket1/paket1.py` setzt der Schlüssel E–H–E im Abstand von 110 ms. Die Phiole steigt G–H in 120 ms. Daraus kommen die kurzen Abstände und der Beginn von I. Vom Brunnen-Glück übernehme ich die Bewegung nach oben, vom Menüklick die knappe Rückmeldung. Für die Melodie verwende ich einzelne Tonstufen ohne Glissando.
- In `chore/kisten-klaenge-astra-1310` spielt B2 E4–A4–C5–A5 mit 120/120/180 ms Abstand. F3 setzt C4–E4–A4 mit weichem Einsatz und leisem Abbröckeln. Von B2 kommen die ungleichen Abstände, von F3 die weiche Ansprache. Die neuen Motive lösen sich in e-Moll auf und verzichten auf Geräuschschichten.
- Gemessene Effektpegel reichen beim Brunnen von −36,2 bis −18,9 dBFS RMS, beim Aufheben von −31,4 bis −27,1. Der Menüklick liegt bei −34,5 und der bisherige Skillpunkt bei −23,0. Letzterer setzt den Maßstab für den Aufstieg. Die beiden kürzeren Antworten liegen jeweils 2 dB darunter.

## Nachbauen und prüfen

Im Probeordner mit Python 3.12 und ffmpeg im Suchpfad ausführen.

```powershell
python -B bauen.py
python -B pruefen.py
```

Der erste Lauf der [Rückmessung](pruefung.md) zeigte bei G wechselnde Maxima zwischen Grundton und erster Oberwelle. Andere Startphasen und der tiefere Filter stabilisieren die Tonhöhe. H2 lag mit 95,36 % Mitten über dem Vergleichsmaximum von 89,99 %. Der Auftakt H3 aus H1 ergänzt jetzt den Aufstieg. Die Prüfgrenzen blieben gleich. [Messwerte aller WAVs](messwerte.md).

Es wurde nichts abgespielt. Welchen Ruf erkennt man nach zweimaligem Hören am besten wieder?
