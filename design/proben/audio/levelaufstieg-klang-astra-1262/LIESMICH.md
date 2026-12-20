# Levelaufstieg · Astra · #1262

Die Dateien `satz-d-folge.wav`, `satz-e-folge.wav` und `satz-f-folge.wav` enthalten jeweils Aufstieg, Kartenwahl und Skillpunkt mit je einer Sekunde Pause. Alle Klänge sind synthetisiert und technisch geprüft, ohne Hörtest.

## D · Nachtjagd — gebundene Bogenstriche in d-Moll

- **d1** Über einem tiefen D streift die Melodie kurz das Gis, beschleunigt bis zum hohen E und löst sich nach D auf.
- **d2** Die Kartenwahl greift den Aufstieg A–C–D in drei weichen Strichen auf.
- **d3** Beim Skillpunkt zieht das Gis zum A und fällt auf das F über dem tiefen D zurück.

## E · Blutsiegel — gestimmte Felle in a-Moll

- **e1** Tiefe und hohe Fellschläge wechseln sich in immer kürzeren Abständen ab, bevor sie gemeinsam auf einem a-Moll-Dreiklang landen.
- **e2** Zur Kartenwahl springen drei kurze Schläge von E über C zum höheren E, das ein tiefer A-Schlag auffängt.
- **e3** Beim Skillpunkt führen zwei absteigende Schläge in einen kompakten Doppelanschlag aus A und C.

## F · Nebelschrift — anschwellende Luftklänge in e-Moll

- **f1** Aus leisem Luftgeräusch steigen überlappende Tonwellen von H bis G auf und sinken auf ein langes E zurück.
- **f2** Die Kartenwahl verdichtet die erste Welle auf H–C–E über einem ruhenden H.
- **f3** Beim Skillpunkt öffnet sich die Halbtonbewegung Fis–G in eine tiefer liegende Quinte E–H.

## Nachbauen

Im Probeordner erzeugt `python -B bauen.py` alle WAVs und über `tools/audio/messen_ordner.py` die [Messwerte](messwerte.md). Dafür werden Python und ffmpeg im Suchpfad benötigt. Der Pegel wird je Einzelklang mit einem konstanten Faktor eingestellt. Die Folgen übernehmen die PCM-Daten unverändert. −200 dBFS steht hier für digitale Stille.
