# Messwerte #1582 (ungehört, alles gemessen)

Tonspur des Films = Summe wie im Spiel (Master 0,7, Entfernung und Seite aus SoundCues). Über 0 dBFS schneidet auch das Spiel hart ab.

| von s | bis s | was | Spitze der Summe dBFS | übersteuerte Abtastwerte |
|---|---|---|---|---|
| 3.5 | 16.5 | heute hf-gorm | -0.6 | 0 |
| 16.5 | 29.5 | a hf-gorm | +1.5 | 52 |
| 29.5 | 42.5 | b hf-gorm | -0.2 | 0 |
| 42.5 | 49.2 | heute hf-truhe | -13.2 | 0 |
| 49.2 | 55.8 | a hf-truhe | -5.1 | 0 |
| 55.8 | 62.4 | b hf-truhe | -8.2 | 0 |

Gleichlauf: Truhen-Klang A und B liegen im fertigen mp4 0,0 ms neben dem Bild, in dem der Deckel offen ist (per Kreuzkorrelation).

## Aufbau und Schwächen

Gemessen ist die Lautheit im Spielmix (`tools/audio/spielmix.py`), nicht gehört. Die Dateien sind aus den heutigen abgeleitet
(Verstärkung und Begrenzer, `bauen.py`), der Klang selbst ist unverändert.

| gegenüber dem Rest des Spiels lauter um (dB) | A | B |
|---|---|---|
| Bossmusik (Lautheit ganzes Stück) | +4,7 | +6,9 |
| Gorm (Median) | +3,9 | +7,9 |
| Truhen-Enthüllung (Median) | +10,0 | +11,0 |

Schwächen:
- A übersteuert an einigen Stellen des Bosskampfs (Werte unten): Bossmusik, Gorms Aufschlag und Schuss fallen zusammen. Für A braucht das
  Spiel einen Begrenzer auf der Summe (Code), Dateien allein reichen nicht.
- B übersteuert nicht, macht aber das ganze übrige Spiel leiser; wer die Systemlautstärke nicht nachzieht, hört Boss und Gorm
  absolut weniger laut als in A.
- Gorm-Dateien, die heute schon fast am Anschlag liegen (Aufschlag, Wurf-Ankündigung, Sterben), gewinnen nur +5 dB statt +7 und klingen
  durch den Begrenzer dichter.

Vorhersage (kein Hörurteil): Fassung B - der Auftrag ist "viel lauter" bei sauberem Ton, und B hat den größeren Abstand zum Rest ohne Übersteuern.

# Lautheit im Spielmix (tools/audio/spielmix.py, direkt beim Spieler, Master 0,7)

## Heute

| Gruppe | Dateien | Median lauteste 400 ms (LUFS) | von | bis | höchste Spitze dBFS |
|---|---|---|---|---|---|
| Aufheben/Level | 7 | -28.3 | -31.5 | -24.6 | -11.1 |
| Gegner: Ghul/Fledermaus | 13 | -21.2 | -36.2 | -15.8 | -4.6 |
| Gorm | 14 | -24.7 | -31.5 | -18.5 | -4.6 |
| Schuss/Nachladen | 10 | -21.5 | -34.9 | -19.8 | -4.6 |
| Spieler: Schritt/Sprung/Schmerz | 9 | -37.9 | -38.1 | -29.3 | -14.1 |
| Treffer (eigene Waffe) | 10 | -25.9 | -30.6 | -22.9 | -7.6 |
| Truhe: Enthüllung | 6 | -27.0 | -33.3 | -26.4 | -15.5 |
| Waffe: Hieb/Schwung/Aufladen | 10 | -27.6 | -29.7 | -21.1 | -7.6 |
| Welt und Menü | 16 | -24.5 | -40.4 | -17.3 | -5.6 |

| Musik | Lautheit ganzes Stück (LUFS) | lauteste 400 ms | Spitze dBFS |
|---|---|---|---|
| Titel | -27.3 | -21.3 | -12.8 |
| Katakomben | -25.6 | -21.9 | -13.7 |
| Händler | -25.7 | -20.8 | -13.8 |
| Vorraum | -26.1 | -21.2 | -13.4 |
| Bosskampf | -20.3 | -17.5 | -5.8 |

## Vorschlag A (Dateien: Boss +5 dB, Gorm je Datei bis +7 dB lauter, Truhe +10 dB; alles andere 0 dB)

| Gruppe | Dateien | Median lauteste 400 ms (LUFS) | von | bis | höchste Spitze dBFS |
|---|---|---|---|---|---|
| Aufheben/Level | 7 | -28.3 | -31.5 | -24.6 | -11.1 |
| Gegner: Ghul/Fledermaus | 13 | -21.2 | -36.2 | -15.8 | -4.6 |
| Gorm | 14 | -20.8 | -25.0 | -12.5 | -6.6 |
| Schuss/Nachladen | 10 | -21.5 | -34.9 | -19.8 | -4.6 |
| Spieler: Schritt/Sprung/Schmerz | 9 | -37.9 | -38.1 | -29.3 | -14.1 |
| Treffer (eigene Waffe) | 10 | -25.9 | -30.6 | -22.9 | -7.6 |
| Truhe: Enthüllung | 6 | -17.0 | -23.3 | -16.4 | -5.5 |
| Waffe: Hieb/Schwung/Aufladen | 10 | -27.6 | -29.7 | -21.1 | -7.6 |
| Welt und Menü | 16 | -24.5 | -40.4 | -17.3 | -5.6 |

| Musik | Lautheit ganzes Stück (LUFS) | lauteste 400 ms | Spitze dBFS |
|---|---|---|---|
| Titel | -27.3 | -21.3 | -12.8 |
| Katakomben | -25.6 | -21.9 | -13.7 |
| Händler | -25.7 | -20.8 | -13.8 |
| Vorraum | -26.1 | -21.2 | -13.4 |
| Bosskampf | -15.6 | -13.2 | -5.3 |

## Vorschlag B (Dateien: Boss +3 dB, Gorm je Datei bis +5 dB lauter, Truhe +7 dB; alles andere -4 dB)

| Gruppe | Dateien | Median lauteste 400 ms (LUFS) | von | bis | höchste Spitze dBFS |
|---|---|---|---|---|---|
| Aufheben/Level | 7 | -32.3 | -35.5 | -28.6 | -15.1 |
| Gegner: Ghul/Fledermaus | 13 | -25.2 | -40.2 | -19.8 | -8.6 |
| Gorm | 14 | -20.8 | -26.5 | -13.8 | -6.6 |
| Schuss/Nachladen | 10 | -25.5 | -38.9 | -23.8 | -8.6 |
| Spieler: Schritt/Sprung/Schmerz | 9 | -41.9 | -42.1 | -33.3 | -18.1 |
| Treffer (eigene Waffe) | 10 | -29.9 | -34.6 | -26.9 | -11.6 |
| Truhe: Enthüllung | 6 | -20.0 | -26.3 | -19.4 | -8.5 |
| Waffe: Hieb/Schwung/Aufladen | 10 | -31.6 | -33.7 | -25.1 | -11.6 |
| Welt und Menü | 16 | -28.5 | -44.4 | -21.3 | -9.6 |

| Musik | Lautheit ganzes Stück (LUFS) | lauteste 400 ms | Spitze dBFS |
|---|---|---|---|
| Titel | -31.3 | -25.3 | -16.8 |
| Katakomben | -29.6 | -25.9 | -17.7 |
| Händler | -29.7 | -24.8 | -17.8 |
| Vorraum | -30.1 | -25.2 | -17.4 |
| Bosskampf | -17.4 | -14.6 | -5.4 |
