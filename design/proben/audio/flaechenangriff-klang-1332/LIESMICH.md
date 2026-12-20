# Hörprobe: Flächenangriff des Gruftwächters (#1332)

Urteil des Menschen: „er sollte noch einen AOE angriff haben, der verbündete heilt und dem spieler schaden macht.“
Vorläufige Festlegung: Der Wächter stößt den Laternenstab auf den Steinboden; nach etwa 1,2 s geht ein Lichtring von der Laterne aus; Spieler nehmen Schaden, Verbündete werden geheilt.

Drei Sätze (A, B, C) zu je drei Klängen und einer Folge-Datei. Alle Dateien: WAV, 44,1 kHz, 16 Bit, mono. Es hat noch niemand gehört; die Messwerte stehen in `messwerte.md`.

| Datei | Länge | Inhalt |
|---|---|---|
| `x-1-ankuendigung.wav` | 1,45 s | Stabstoß bei 0 s, danach gleichförmiges Anschwellen bis 1,2 s (Gipfel), Ausklang bis 1,35 s |
| `x-2-ausloesung.wav` | 1,30 s | Lichtring; Einsatz bei 0 s der Datei |
| `x-3-heilung.wav` | 0,80 s | Heilung eines Verbündeten, kurz, leiser |
| `x-folge.wav` | 2,60 s | alle drei in Spielabfolge: Ankündigung bei 0 s, Ring bei 1,2 s, Heilung bei 1,65 s (0,45 s nach dem Ring) |

## Aufbau der Sätze

- **A, Stein und Eisen:** Stoß = tiefer Steinschlag (62 Hz, Resonanzen 118/190 Hz) mit kurzem Holz-/Eisenklick. Anschwellen = Sinus 48 auf 96 Hz plus Oktave und aufgehendes Rauschen. Ring = tiefer Boller (120 auf 42 Hz) mit Rauschwoge. Heilung = weiche Quinte aufwärts (392 auf 588 Hz).
- **B, Chorlicht:** Stoß = Holzklopfen (Resonanzen 140/262/410 Hz, hellerer Klick). Anschwellen = Vokal „a“ in einer Tonhöhenfahrt (Quarte, 130 auf 174 Hz), feste Obertonverhältnisse, Vibrato mit aufsummierter Phase. Ring = Chor-Blüte (Grundton, Quinte, Oktave) mit leisem Boller. Heilung = Quinte oben (523/784 Hz), kurz.
- **C, Glut:** Stoß = Eisenspitze auf Stein (Körper 85 Hz, Klick bei 2,4 kHz, gedämpft). Anschwellen = flackerndes Bandrauschen (220 auf 1800 Hz) über leisem Sinus. Ring = Flammenstoß (Rauschen 350 auf 3000 auf 600 Hz, flackernd) mit Boller. Heilung = warmes Leuchten (262 auf 392 Hz, weicher Einsatz).

## Unterscheidung Schaden und Heilung (gemessen)

Ring: 55 bis 88 % der Energie unter 300 Hz, tiefer Boller. Heilung: 89 bis 99 % zwischen 300 und 3000 Hz, aufsteigender Ton, um 4 bis 5 dB niedrigerer Spitzenpegel. Im Kampf ist der Unterschied also Tonhöhe und Richtung (Ring fällt, Heilung steigt).

## Pegel

Spitze Ankündigung −7, Ring −7,5 bis −8,5, Heilung −13 dBFS; alle ≤ −6. Mittelwerte −22 bis −26 dBFS, im Bereich der vorhandenen Gegnerklänge (−18 bis −23 dBFS) und teils etwas darunter, weil das Anschwellen erst am Ende laut wird. Die Folgen tragen die Einzeldateien unverändert und liegen bei −6,3 bis −7,0 dBFS.

## Bau

`python bauen.py [Zielordner]` (nur Python-Standardbibliothek und `tools/audio/synth.py`, fester Seed, zwei Läufe bitgleich). `pruefen.py` zählt Einsätze und Clipping und braucht `tools/audio/messen_ordner.py` (liegt auf dem Branch zu #1262, noch nicht auf `main`).

## Fragen an den Menschen

Je Satz: Warnt die Ankündigung rechtzeitig? Ist der Ring als Schaden und die Heilung als Gutes klar zu unterscheiden? Welcher Satz?
