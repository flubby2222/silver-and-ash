# Truhen-Enthüllung · Runde 2

[Hörprobe](filme/hoerprobe.mp4) · [Prüfung](pruefung.md)

Vampiric beginnt mit A aus Runde 1. a1 folgt bei 6,63 s, a2 bei 13,27 s. Ab 19,90 s kommen die vier übrigen Stufen als Paare. Der Film verwendet durchgehend Faktor 0,95 und zeigt die normalen Funde. Für den Erstfund prüft das Skript zusätzlich die Summe mit dem unveränderten Freischaltklang.

## Was sich verändert

Die synthetischen A-Dateien aus Runde 1 liefern den ursprünglichen Achtelschritt-Lauf mit acht Positionen je Abschnitt, den trockenen Anschlag und die Auflösung in a-Moll. Während des Aufbaus spielt diese Spur mit 78 Prozent Amplitude. Die neuen Stimmen gehen nach dem letzten Schlag innerhalb von 24 Ticks zurück. Beim Platzen des Filters und beim Schweben bleibt die ursprüngliche Schlussfigur.

- **a1** füllt zuerst die letzten zwei Zwischenräume im Lauf. Mit jeder Stufe beginnt diese Bewegung früher. Tiefe Gegenakzente, ein ansteigender Oberton und zwei gestimmte Stimmen am Schlag erweitern den Umfang.
- **a2** setzt schon vor dem ersten Schlag mehr Gegenakzente. Eine zweite, länger ansteigende Stimme öffnet den Klang über 18 Ticks. Ab Rare kommen versetzte Quinten dazu, ab Epic eine kurze hohe Figur im letzten Teil jedes Abschnitts.
- Beide nutzen feste Schlaggewichte mit weichen Übergängen. Bei Vampiric steigt der RMS der ersten vier Ticks je Schlag von −21,31 auf −17,89 dBFS bei a1 und von −21,36 auf −17,20 dBFS bei a2. Im letzten Abschnitt liegen A, a1 und a2 bei 14,4, 22,2 und 31,1 Einsatzzeitpunkten pro Sekunde.

## Grenzen

Common liegt im Mittel rund 1 dB unter A. Ob die zusätzlichen Stimmen dort genügend Intensität vermitteln und ob die hohe Figur bei a2 noch klar bleibt, ist ohne Hörurteil offen. Die Zählung erfasst geplante Einsätze, auch wenn sie einander verdecken. Kein Abspielen, keine Hörbewertung.

Die höchste Sample-Spitze mit und ohne Freischaltklang beträgt −7,28 dBFS. Bei genau 7 dB Anhebung bleiben mindestens 0,28 dB bis Vollaussteuerung. Diese Rechnung berücksichtigt weder andere Spielgeräusche noch Spitzen zwischen den Samples. Die Anhebung ist in den WAVs nicht enthalten.

## Nachbauen

In diesem Ordner mit Python 3.12 und ffmpeg im Pfad ausführen. Der Film verwendet die vorhandene Windows-Schrift Arial Bold. Die erste Runde und die Vorlage werden nur gelesen.

```
python -B bauen.py
python -B film.py
python -B -X utf8 pruefen.py
```

Der Prüflauf synthetisiert die PCM-Daten erneut. Zwei vollständige Bauaufrufe ergaben bei der Lieferung außerdem für alle zehn WAVs identische SHA-256-Prüfsummen.
