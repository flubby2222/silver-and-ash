# Ablauf Runde 19 (Issue #907): fuenf neue ruhige Stuecke nach dem Rezept von r18-b

Auftrag: Das Hub-Stueck r18-b ist angenommen. Der Mensch will vor dem Kampfstueck fuenf weitere Stuecke "mit diesem Rezept". Gewaehlt: fuenf neue ruhige Stuecke (Hauptmenue, Haendler, Idle; die Zuordnung trifft der Mensch).

Rezept wie r18-b: Klangquellen und Abmischung Runde 14, Tick (Kit "a", r17, +6 dB) statt Snare und Geisterschlag, Chor-Motiv als Ensemble aus acht Stimmen (`B18.FN["b"]`), Motiv hinter der Chorflaeche, Lautheit -23,10 LUFS (Ziel aus `runde15/hub-r15-c-2x.ogg`). Neu je Stueck: Tonart/Modus, Akkordfolge, Motiv (Frage, Antwort, Wendung), Tempo, Aufbau. Alle Stuecke entstehen mit `bauen_r19.py --stueck N` aus den Angaben in `stuecke_r19.py`; die Pipeline (Rohspuren, Kette, Bus) ist die von Runde 18. Datei je Stueck: zwei Durchlaeufe der Schleife (`runde19/ruhig-r19-N-2x.ogg`).

## Die fuenf Stuecke

| N | Name | Tonart | Tempo | Takte (1x) | Akkordzyklus | Laenge 2x | Besonderheit |
|---|---|---|---|---|---|---|---|
| 1 | Wacht | A-Moll (aeolisch) | 104 | 48 | 16 Takte | 221,5 s | kein Solo |
| 2 | Gang | D-Moll (dorisch) | 116 | 48 | 12 Takte | 198,6 s | Tom-Solo |
| 3 | Marsch | C-Moll (phrygisch) | 92 | 40 | 8 Takte | 208,7 s | Tom-Marsch, Flaeche und Glocke setzen in Teil D aus |
| 4 | Puls | G-Moll (harmonisch) | 108 | 48 | 8 Takte | 213,3 s | Bass-Solo |
| 5 | Pedal | Fis-Moll, Orgelpunkt auf Fis | 100 | 48 | 12 Takte | 230,4 s | Kick setzt in Teil C teils aus |

Tempo 92 bis 116 BPM, vier Modi (aeolisch, dorisch, phrygisch, harmonisch Moll) und ein Orgelpunkt, drei Zyklenlaengen (8, 12, 16 Takte).

## Aufbau je Stueck (Takte 1-basiert, einfache Schleife)

**1 Wacht:** A Raum 1-8 (Flaeche, Glocke, Motiv Frage/Antwort, Kick und Bass blenden ein; kein Tick, keine Hi-Hat). B Einsatz 9-16 (Tick blendet 9-12 ein, Motiv Wendung, Glocke 9 und 15, Wirbel 8). C Zug 17-32 (alle acht, Hi-Hat 17-20 ein, Motiv Frage/Antwort/Wendung, Glocke 25 und 31). D Duenn 33-40 (ohne Kick und Hi-Hat, Motiv ueber Bass, Tick, Toms, Flaeche, Glocke; Wirbel 40). E Rueckkehr 41-48 (alle acht, Ausblenden 45-48).

**2 Gang:** A Raum 1-12 (ohne Tick, Hi-Hat; Wirbel 12). B Gehen 13-24 (Tick ein 13-16, Hi-Hat 19-22). C Tom-Solo 25-36 (ohne Hi-Hat und Motiv, Toms spielen ein eigenes Muster). D Voll und Ausklang 37-48 (Hi-Hat zurueck 36-37, Motiv Frage/Antwort/Wendung, Ausblenden 45-48).

**3 Marsch:** A Raum 1-8 (Tom-Marsch, Kick, Bass). B Einsatz 9-16 (Tick ein 9-12, Glocke 9/13/15). C Zug 17-24 (alle acht, Hi-Hat ein 15-18). D Ohne Flaeche 25-32 (Flaeche blendet 23-26 aus und 31-34 wieder ein, keine Glocke, Motiv ueber Beat und Bass, Wirbel 32). E Rueckkehr 33-40 (alles zurueck, Ausblenden 37-40).

**4 Puls:** A Raum 1-8, B Einsatz 9-16, C Zug 17-24 (Hi-Hat ein 15-18, Wirbel 24). D Bass-Solo 25-32 (siehe unten). E Voll 33-40 (Hi-Hat zurueck 31-33). F Ausklang 41-48 (Ausblenden 45-48).

**5 Pedal:** A Raum 1-12 (Wirbel 12). B Einsatz 13-24 (Tick ein 13-16, Hi-Hat 19-22). C Weite 25-36 (Kick blendet 27-30 aus, kehrt 35-39 zurueck, Wirbel 36). D Pedal 37-48 (alles zurueck, Ausblenden 41-48).

## Soli (zurueckgestellter Wunsch "einzelne Instrumente als untermalte Solo-Abwechslung")

Genutzt in zwei Stuecken, je einmal pro Schleife (also zweimal in der 2x-Datei):
- **Stueck 2 (Gang), Tom-Solo:** Takt 27 bis 34, Zeit 53,8 s bis 70,3 s (zweite Schleife +99,3 s: 153,1 s bis 169,6 s). Die Toms spielen ein eigenes Zweitakt-Muster (tomE/tomB, 16tel-Raster); Kick, Tick, Bass, Flaeche und Glocke begleiten; Motiv und Hi-Hat fehlen (zwei Instrumente, Regel 21 (2)).
- **Stueck 4 (Puls), Bass-Solo:** Takt 25 bis 32, Zeit 53,3 s bis 71,1 s (zweite Schleife +106,7 s: 160,0 s bis 177,8 s). Der Bass spielt eine gestimmte Figur ueber Gm, Es, D (MIDI-Samples `bm<midi>`); Motiv und Hi-Hat fehlen (zwei Instrumente).
- Stueck 3 hat keinen Solo-Abschnitt, aber in Teil D (Takt 25 bis 32, 62,6 s bis 83,5 s) keine Flaeche und keine Glocke (zwei Instrumente fehlen).
- Kein Glocken-Solo (Regel 17 (1)).

## Mischpegel gegen r18-b (R.MIX, dB, positiv = leiser)

r18-b: bell -6,0, choir -1,0, bass -11,0, drums -1,8, motiv -10,0. Die Kalibrierung stellt Kick, Bass, Glocke und Motiv auf dieselben Abstaende zur Chorflaeche wie in r18-b (Kick -1,4, Bass -0,7, Glocke -3,1, Motiv -6,3 dB, Fensterpegel vor der Kette). Weil jedes Stueck anders klingt, weichen die Mischpegel ab (in Klammern die Abweichung gegen r18-b):

| N | bell | choir | bass | drums | motiv |
|---|---|---|---|---|---|
| 1 | -5,71 (+0,29) | -1,0 (0) | -9,17 (+1,83) | +0,10 (+1,90) | -13,65 (-3,65) |
| 2 | -7,55 (-1,55) | -1,0 (0) | -9,01 (+1,99) | +0,83 (+2,63) | -6,60 (+3,40) |
| 3 | -3,84 (+2,16) | -1,0 (0) | -7,47 (+3,53) | +2,16 (+3,96) | -1,65 (+8,35) |
| 4 | -6,10 (-0,10) | -1,0 (0) | -7,24 (+3,76) | -2,13 (-0,33) | -9,10 (+0,90) |
| 5 | -8,14 (-2,14) | -1,0 (0) | -7,14 (+3,86) | +1,54 (+3,34) | -10,93 (-0,93) |

Auffaellig ist Stueck 3: Das Motiv musste um 8,35 dB gegen r18-b angehoben werden, weil die Motivspur im Fenster (Takt 19 bis 21, 0-basiert 18 bis 21) roh 14,6 dB unter der Flaeche lag (Stueck 1: -2,7 dB). Eine Ursache habe ich nicht gesondert geprueft. Bei Stueck 4 nimmt der Schlagwerk-Bus-Kompressor dem Tick 1,62 dB; nach dem Trimm bleibt am Tick eine Aenderung von -0,52 dB (die anderen vier: +1,10 bis +1,36 dB). Der Tick ist dort also relativ leiser; Tick-Abstand zur Chorflaeche -16,2 dB gegen -12,9 bis -14,3 dB (Stueck 1 bis 3 und 5: -14,2 / -12,9 / -14,3 / -13,3).

## Tonartgebundene Anpassungen (offengelegt)

- EQ-Senken des Chors folgen der Tonart: erste Senke immer 241 Hz, zweite Senke Stueck 1 451 Hz, 2 301 Hz, 3 536 Hz, 4 402 Hz, 5 379 Hz. Der Tick bleibt bei 235 Hz.
- Das Motiv hat je Stueck eigene Melodien (Frage, Antwort, Wendung) und einen eigenen Einsatzplan; die Lage ist hoeher als im Hub-Stueck.
- Das Chor-Motiv ist in allen Stuecken dasselbe Ensemble wie in r18-b (acht Stimmen).

## Regeln

- Regel 18 (2) / 24 (1) (Motiv hinter dem Bett): Abstand Chor-Motiv zur Chorflaeche -6,3 dB in allen fuenf (kalibriert, Fensterpegel vor der Kette). Gemessen ist nur der Pegel.
- Regel 21 (2): in keinem Teil fehlen mehr als zwei Instrumente zugleich (siehe Soli).
- Regel 17 (1): kein Glocken-Solo.
- Regel 27 (PR 930) nicht gesondert geprueft.

## Vorhersage (kein Hoerurteil)

Das Stueck, das nach den bisherigen Urteilen am ehesten ohne Nacharbeit angenommen wird, ist **1 (Wacht)**. Grund: Es kommt dem angenommenen Hub-Stueck am naechsten (aeolisch, 104 BPM, 48 Takte, keine Sonderstelle), der Tick wird wie in 2, 3 und 5 um etwa 1,1 dB vom Bus angehoben (Stueck 4: -0,52 dB), und der Mensch hat bisher meist die dezente Fassung gewaehlt. Risiko: Das Motiv musste 3,65 dB leiser gestellt werden als in r18-b, weil die Motivspur roh lauter lag; die Wirkung hinter der Flaeche kann anders sein als im Hub-Stueck. Die Soli in 2 und 4 sind ein Versuch; ob der Mensch sie als Abwechslung oder als Stoerung hoert, ist offen.

## Dateien

`runde19/ruhig-r19-1-2x.ogg` bis `ruhig-r19-5-2x.ogg`, Spektrogramme `.png` daneben, Pruefsummen der WAV `wav-r19-N.sha256`; Skripte `bauen_r19.py`, `stuecke_r19.py`, Haken in `bauen_r7.py` (`setup()` ruft `stuecke_r19.anwenden`, wenn `SILVERASH_STUECK` gesetzt ist). Zwischenspeicher: `D:\SilverAsh-Audio-Cache-R19` (wird behalten).
