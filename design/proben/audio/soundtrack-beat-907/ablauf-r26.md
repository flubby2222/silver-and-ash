# Ablauf Runde 26 (Issue #907): fünf Lieder auf den Ambience-Flächen von r25

Bestandsaufnahme und fünf Leitlinien: `bestand-r26.md`. Erzeuger: `bauen_r26.py` (Aufruf `python bauen_r26.py --stueck N --tmp <Ordner> --aus runde26`), Konfiguration `stuecke_r26.py`. Die Chorfläche ist je Fläche die von r25 unverändert (Akkorde, Formant, Vokalzyklen); sie hängt nur an Sekunden und wird je Fläche einmal gerechnet. Darüber liegen Kick, Tick (Hann-Sinusstoß in der Tonart), Hi-Hat, leise Tom und Bass. Keine Glocke, kein Chor-Motiv, nichts Hohes. Alle Lieder sind 96-s-Schleifen (als Doppelschleife 192 s). Mischpegel: Kick und Bass im Fenster auf die Abstände von r18-b zur Chorfläche kalibriert (Kick -1,4 dB, Bass -0,7 dB), danach Lautheit wie `runde15/hub-r15-c-2x.ogg` (-23,1 LUFS).

Warum 60/90/120 BPM: Die Fläche wechselt alle 4 bis 7 s den Akkord (bei 60 BPM je 1 Takt = 4 s). Bei 90 BPM (3:2) wird der Plan x1,5, bei 120 BPM (2:1) x2 gestreckt, so dass jeder Akkordwechsel exakt auf eine Taktgrenze fällt und die Fläche in Sekunden identisch bleibt.

## Übersicht

| Lied | Fläche | Tonart | BPM | Takte | Akkorde (Stufe, Takte) | Beat-Figur | Solo |
|---|---|---|---|---|---|---|---|
| 1 Wiegen 90 | F2 Wiegen | e-Moll | 90 | 36 | Em 9, C/E 6, Am/E 6, G 6, D 9 | Kick 1 und 3-und, Tick auf 3, Hi-Hat Achtel (nur Off-Beats), leise Tom auf 2-und/4-und | keins |
| 2 Leerlauf 60 | F1 Tiefe | c-Moll | 60 | 24 | Cm 7, Ab/C 4, Fm/C 4, Eb 4, Bb 5 | Herzschlag-Kick (gerade/ungerade Takte wechseln), Tick nur in ungeraden Takten, ein Hi-Hat-Schlag | Bass, Takte 15-20 |
| 3 Markt 120 | F3 Weite | D-Dur | 120 | 48 | Dadd9 10, Bm7 10, Gmaj7 10, Em7 8, A 10 | Kick 1 und 3, Tick leise 2/laut 4, Hi-Hat Achtel, ein leiser Tom | Bass, Takte 26-33 |
| 4 Hub 120 | F1 Tiefe | c-Moll | 120 | 48 | Cm 14, Ab/C 8, Fm/C 8, Eb 8, Bb 10 | Kick 1 und 3-und, Tick auf 3, zwei Hi-Hats, Geisterschlag | Toms, Takte 26-33 |
| 5 Pedal 60 | F2 Wiegen | e-Moll | 60 | 24 | Em 6, C/E 4, Am/E 4, G 4, D 6 | Kick synkopiert (1, 2-e, 4-e), Tick auf 3, zwei Hi-Hats, leise Tom | keins |

Aufbau je Lied (Teile, Taktzahlen in `stuecke_r26.py`, Feld `teile`): Fläche allein, Einsatz (Kick/Bass, dann Tick, dann Hi-Hat), Zug oder Solo, Ausklang, in dem der Beat vor der Schleifennaht wieder ausblendet. Die Fläche allein umrahmt jedes Lied, damit die Schleife ohne Beat-Schlag an der Naht anschließt.

## Welche Leitlinie aus Teil A, wie

1. Wiegen 90: Leitlinie 1 (Heimat e-Moll) und 5 (90 = 3:2 zu 60). Fläche F2 in e-Moll, Tick auf H3, Bass auf den Grundtönen E, C, A, G, D.
2. Leerlauf 60: Leitlinie 5 (Herzschlag-Raster der Menü- und Katakomben-Stücke, 60 BPM) und 2 (nur Chor als Quelle, ein einziger Hi-Hat-Schlag, hohe Pegel bleiben unten). Abweichung zu Leitlinie 1: c-Moll als Nachbar (wie r21-3).
3. Markt 120: Leitlinie 4 (Register) als bewusste Abweichung: D-Dur-Fläche liegt höher; der Bass zieht den Schwerpunkt nach unten (gemessen 210 Hz statt 302 Hz der Fläche, aber über 120 bis 170 Hz). Tempo 2:1 zu 60.
4. Hub 120: Leitlinie 3 (Lautheit/Dynamik wie r18-b bis r22) und 5: c-Moll, Beat-Pegel wie r18-b, Tom-Solo statt Motiv.
5. Pedal 60: Leitlinie 2 (kein Glanz über der Fläche) und 5: die einfachste Figur auf der e-Moll-Fläche, die Synkope kommt nur vom Kick.

## Messwerte

Siehe `messwerte.md`, Abschnitt Runde 26. Spektrogramme: `runde26/song-r26-N-2x-spektrogramm.png`. Prüfsummen der WAV-Fassungen: `runde26/wav-r26-N.sha256` (WAV selbst nicht im Repository).
