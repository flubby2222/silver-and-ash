# Truhen-Enthüllung · #1640

Auf `main` liegen die Skripte beider Runden, die A-Fassungen (Eingabe für Runde 2) und die abgenommene a1. B, a2 und die Filme liegen auf dem Zweig `chore/truhenklang-astra-1640`; `film.py` und `pruefen.py` brauchen sie dort und vergleichen mit dem damaligen Spielstand.

[Hörprobe](filme/hoerprobe.mp4) · [Referenz](referenz.md) · [Messwerte](pruefung.md)

Der Film beginnt mit Vampiric. Heute startet bei 0 s, A bei 8,53 s und B bei 17,07 s. Ab 25,60 s folgen Common, Rare, Epic und Legendary jeweils als Paar A/B. Am Ende steht der Holzvergleich aus #1458 gemäß Audio Bible 9. Sein Standbild zeigt weiterhin die Truhe. Die Enthüllung beginnt nach der Deckelbewegung. Die kurze Materialgeste dient als Maßstab für die Anschläge, die Gesamtdauer folgt der Spielanimation.

Alle Vergleichsspuren laufen mit Faktor 0,95. Für Heute ist die vollständige Spiel-WAV unter das Bild gelegt. Das letzte Bild bleibt stehen, damit auch das längere Original ausläuft. F3 bleibt wie im Spiel ein eigener Zusatz für Erstfunde. Der Film isoliert die normalen Funde. Die Messung berücksichtigt zusätzlich die Summe mit F3.

## Aufbau

Heute liegen schneller Lauf, Blitze, weiche Schläge und eine separat einsetzende Fanfare übereinander. Hier trägt ein durchgehender Puls den Lauf. Der letzte Schlag beendet das Schlagwerk. Eine kurze Sechserfigur mündet vor dem Filterplatzen in a-Moll. Die Töne klingen exponentiell ab, ohne verzögerte Wiederholungen.

- **A** kombiniert einen kurzen Bassimpuls, einen hellen Lauf mit ganzzahligen Obertönen und trockene Rauschakzente. Die steigende Frequenz vor jedem Schlag greift die Lichtbewegung auf.
- **B** verlegt den Lauf eine Oktave tiefer. Teilfrequenzen beim 2,71- und 4,14-Fachen erzeugen den Metallanteil. Ein tiefer fallender Stoß und gefiltertes Rauschen bilden den Steinanschlag. Die hohen Teiltöne der Glocken verklingen zuerst.

Zwischen zwei Schlägen liegen acht Schritte von 112,5 ms gegenüber etwa 107 ms in der Referenz. Der Auftakt ist auf 50 Ticks verdichtet. Die Ausgangstöne steigen von A über C, D und E bis zum nächsten A. Ab Epic kommen kurze Zwischentöne hinzu, ab Legendary eine zweite Stimme. Der Beginn jeder Fassung bleibt bis zur Entscheidung samplegleich. Der Pegelverlauf ist für alle fünf Stufen gemeinsam festgelegt.

## Grenzen der Übertragung

Die Referenz hält das Gewinnbild viel länger. Das Spiel gibt dafür nur 0,83 bis 4,43 s bis zum letzten Schlag. Der Clip zeigt keine isolierten Stufen. Die gewählte Steigerung ist deshalb eine Interpretation. Kein eindeutiger Widerspruch zu den früheren Urteilen. Die helle Spitze von A und die Trennung von Glocke und Freischaltklang bei B sollten besonders beurteilt werden. Keine Wiedergabe oder Hörbewertung. Die Prüfung deckt Pegel, Tonklassen und Timing ab, keine subjektive Verdeckung.

## Nachbauen

In diesem Ordner mit Python 3.12 unter Windows ausführen. ffmpeg muss im Pfad liegen. Der Film nutzt Arial Bold aus dem Windows-Schriftordner und liest den vorhandenen Holzvergleich über Git aus Commit 3cd30d7f. Das Referenzvideo wird zum Bauen nicht benötigt.

```
python -B bauen.py
python -B film.py
python -B -X utf8 pruefen.py
```

Der Wiederholungsvermerk dokumentiert den separaten zweiten Syntheselauf der Lieferung. Die übrigen Messwerte werden bei jedem Prüflauf neu ermittelt.
