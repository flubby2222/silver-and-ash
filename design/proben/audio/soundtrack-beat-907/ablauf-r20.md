# Ablauf Runde 20 (Issue #907): Stuecke 3, 4 und 5 harmonisch bereinigt und vereinfacht

Auftrag (Urteil des Menschen zu Runde 19): "1 und 2 sind mir zu chaotisch. die fliegen raus. 3, 4 und 5 gehen in die richtige Richtung, benoetigen aber noch harmonische Nacharbeit. Zudem sind einige Stellen etwas ueberladen. Da bitte nach dem Motto keep it simple ran." Runde 20 liefert je Stueck eine Fassung: `runde20/ruhig-r20-3-2x.ogg` (Marsch), `-4-2x.ogg` (Puls), `-5-2x.ogg` (Pedal). Erzeuger: `bauen_r20.py` (Kopie von `bauen_r19.py`) mit den Stueckdaten aus `stuecke_r20.py`; Analyse: `analyse_r20.py`, `analyse_motiv_pegel_r20.py`.

Unveraendert gegen Runde 19: Klangquellen, Mischung (Abstaende zur Chorflaeche), Tick-Pegelabgleich, Chor-Ensemble, Tempo (92 / 108 / 100 BPM), Laenge, Zyklus, Teile und Gewichtskurven, Schlagmuster (Kick, Tick, Geisterschlag, Hi-Hat), Bass-Solo in Stueck 4 (nur Grundton, Quinte, Oktave, keine Zusatzstimmen).

## Was ich geaendert habe (und warum)

1. **Zwei Akkorde je Stueck statt drei.** 3: Cm - Ab (r19: C-phrygisch mit Des-Akkord), 4: Gm - Es (r19: Gm, Es, D), 5: Fis-Moll - D/Fis (Orgelpunkt auf Fis bleibt). Die Zyklenlaenge bleibt gleich. Abweichung, die ich nennen muss: Stueck 3 ist damit nicht mehr phrygisch, sondern C-Moll mit tiefer sechster Stufe. Grund: Tom-Stimmung und Flaeche liessen sich mit dem Wechsel Cm - Des nicht frei von kleinen Sekunden halten (siehe Tabelle der Reibungen vor der Aenderung). Der Grundcharakter (Moll, Tempo, Lage, Teile) bleibt.
2. **Motivtoene nur Akkordtoene des Akkords, der zu dem Zeitpunkt klingt.** Phrasen haben drei statt fuenf Toene mit einem langen Schlusston (Frage, Antwort, Wendung je mit Varianten fuer den zweiten Akkord). Uebergangstakte nutzen nur Toene, die in beiden Akkorden liegen. Motivtoene gesamt: 45 / 48 / 45 (r19) auf je 27.
3. **Bass nur Grundton und Quinte;** die Quinte wird im letzten Takt vor einem Akkordwechsel ausgelassen (ihr Nachklang von 1,1 s hing sonst in den neuen Akkord, im ersten Durchlauf D2 in den Es-Akkord, Cis in den D-Akkord). Bass-Solo nur 0 / 7 / 12 Halbtoene ueber der Wurzel.
4. **Toms und Glocken nur auf Toenen, die in beiden Akkorden liegen** (3: C; 4: G; 5: Fis). Eine Fuellfigur je Zyklus, nur ein Tom-Schlag.
5. **Tick-Tonhoehe.** 235 Hz = Bb3 +14 Cent (233,08 Hz). In C-Moll (Stueck 3): Bb ist Tonleiterton (kleine Septime), kein Akkordton von Cm oder Ab, aber ohne Reibung (grosse Sekunde zu C und Ab). In G-Moll (Stueck 4): Bb ist Akkordton von Gm und Es. In Fis-Moll (Stueck 5): kein Ton der Tonart; naechste Toene A3 (220,0 Hz, -114 Cent) und H3 (246,9 Hz, +85 Cent). Messung im Kit: Spitze bei 235 Hz (3, 4) bzw. 220 Hz (5, Bestaetigung per DFT, "gewollt 220 Hz"). **Offengelegte Abweichung von Regel 26 (3) ("gleiche Tonhoehe"):** Der Tick in Stueck 5 liegt jetzt bei 220 Hz (A3, Akkordton von Fis-Moll und D/Fis), also 6,8 % tiefer als in r18-b und in den anderen Stuecken. Er ist weiter ein Hann-Sinus-Burst; der Pegelabgleich auf die alte Snare (RMS) blieb. Die Chorsenke bei 241 Hz blieb unveraendert (r19-Verhalten).

## Ursache des schwachen Motivs in Stueck 3 (roh 14,6 dB unter der Flaeche)

Gemessen an den Zwischenspeichern von Runde 19 (`analyse_motiv_pegel_r20.py`, Effektivwert je Motivnote nach der Vokalformung): Das Kalibrierfenster (Takt 19 bis 21) traf die lange Schlussnote C4 (262 Hz). Sie liegt unter dem ersten Formantband (310 bis 450 Hz) der Chorstimme und kommt deshalb deutlich leiser durch. Motiv-RMS nach Lage (dBFS): MIDI 60 etwa -43 bis -45, 63: -38, 65: -37, 67: -35, 68: -33. Die Formanten erklaeren nur einen Teil des Unterschieds (2 bis 5 dB); wie gross der Rest ist, habe ich nicht aufgeklaert. Aenderung in r20: Schlussnoten auf G4 oder Es4. Folge: Der Motiv-Mischpegel liegt statt +8,35 dB nur noch +2,89 dB ueber r18-b.

## Tick-Pegel in Stueck 4

In r19 nahm der Bus-Kompressor dem Tick 1,62 dB, weil Kick und Tick auf denselben Schritt fallen (Abstand zur Chorflaeche -16,2 dB gegen -12,9 bis -14,3 in den anderen). r20 hebt den Eingang des Ticks in Stueck 4 um 1,7 dB an (`--trim 1.7`). Ergebnis: Tick-Abstand zur Chorflaeche **-14,5 dB** (r19: -16,2; Stuecke 3 und 5: -14,3 und -13,3). Die Kennzahl "wirkliche Aenderung am Tick durch den Bus" ignoriert den Eingangstrimm und steht deshalb weiter bei -0,50 dB (r19: -0,52); der Abstand zur Flaeche ist das Mass.

## Reibungen vorher und nachher

Definition und Zaehlweise stehen im Kopf von `analyse_r20.py`: Aus den Ereignissen (Kick ausgenommen, siehe unten) wird je 16tel geprueft, welche gleichzeitig klingenden Toene ein Intervall von kleiner Sekunde, grosser Septime oder Tritonus bilden oder als Motivton auf schwerer Zeit ausserhalb des Akkords liegen. Die Glocke wird mit ihren Teiltoenen gerechnet; "Fläche" ist der Chorakkord. Die vollstaendigen Tabellen mit Takten und Sekunde der ersten Stelle stehen unten im Anhang.

| Stueck | Reibungspaare (verschieden) vorher / nachher | Taktstellen vorher / nachher | Motivtoene auf schwerer Zeit ausserhalb des Akkords vorher / nachher |
|---|---|---|---|
| 3 Marsch | 41 / 1 | 200 / 8 | 9 / 0 |
| 4 Puls | 75 / 3 | 271 / 18 | 7 / 0 |
| 5 Pedal | 38 / 1 | 195 / 7 | 13 / 0 |
| r18-b (Hub, Bezug) | 41 | 290 | 5 |

Uebrig bleiben vier Paare, alle von Teiltoenen der Glocke (Quelle unveraendert, auch in r18-b vorhanden):
- 3: Glocke E4 / Flaeche Es3, kleine Sekunde (Takte 1, 4, 9, 11, 17, 20, 33, 35; erste Stelle bei 0 s). Teilton 2,514 der Glocke ist eine grosse Terz ueber dem Glockenton und reibt immer etwa 0,9 s an der kleinen Terz eines Moll-Akkords.
- 4: Glocke H3 / Flaeche B3 (Takte 1, 7, 15, 17, 23, ...), Glocke H3 / Toms B2, Glocke H3 / Motiv B4 (grosse Septime): gleiche Ursache (Teilton ueber der Quinte).
- 5: Glocke B3 / Flaeche A3 (Takte 1, 3, 15, 24, 27, 36, 39).
Ich habe die Glocke nicht umgebaut (Klangquelle bleibt) und die Glockenschlaege nur auf den Akkordgrundton gelegt. Ob diese Stellen hoerbar stoeren, kann ich nicht beurteilen.

**Nicht gemessen und offen: die Kick.** Ihre Grundfrequenz (E1) bleibt, die Quelle ist unveraendert. Gegen die Akkordgrundtoene ergibt das: Stueck 3 grosse Terz zu C (4 Halbtoene) und 8 zu Ab; Stueck 4 9 Halbtoene zu G und 1 Halbton (kleine Sekunde E gegen Es) auf dem Es-Akkord, 54 Taktstellen; Stueck 5 10 Halbtoene zu Fis (grosse Sekunde, 81 Taktstellen). Der Stoss ist ein kurzer tiefer Schlag; ob er stoert, ist ein Hoerurteil. Die Stelle in Stueck 4 war schon in r19 so (54).

## Stimmen je Takt vorher und nachher

Gezaehlt werden die aktiven Stimmen (Flaeche, Kick, Tick, Geisterschlag, Hi-Hat, Toms, Bass, Glocke, Motiv). Zusatzstimmen = Glocke, Motiv, Bass (Richtwert des Auftrags: neben Chorflaeche und Schlagwerk hoechstens zwei zugleich).

| Stueck | Takte | Stimmen je Takt (Mittel / Maximum) | Zusatzstimmen je Takt (Mittel) | gleichzeitige Zusatzstimmen je 16tel (Mittel / Maximum) | 16tel mit mehr als 2 Zusatzstimmen | Motivtoene gesamt | Motivtoene je Takt mit Motiv |
|---|---|---|---|---|---|---|---|
| r18-b (Hub) | 48 | 6,23 / 8 | 2,08 | 1,95 / 3 | 169 | 56 | 2,55 |
| r19-3 | 40 | 6,70 / 8 | 2,58 | 2,23 / 3 | 238 | 45 | 2,14 |
| **r20-3** | 40 | 6,58 / 8 | 2,45 | 1,88 / 3 | 161 | 27 | 1,50 |
| r19-4 | 48 | 6,54 / 8 | 2,48 | 2,36 / 3 | 351 | 48 | 2,67 |
| **r20-4** | 48 | 6,06 / 8 | 2,25 | 1,91 / 3 | 153 | 27 | 1,50 |
| r19-5 | 48 | 5,79 / 8 | 2,35 | 2,17 / 3 | 266 | 45 | 2,50 |
| **r20-5** | 48 | 5,40 / 8 | 2,04 | 1,65 / 3 | 152 | 27 | 1,50 |

Ehrlich zum Richtwert: Im Mittel liegen alle drei unter 2 Zusatzstimmen je 16tel (1,88 / 1,91 / 1,65), also auf dem Niveau von r18-b (1,95) oder darunter. Es bleiben aber Stellen mit drei Zusatzstimmen (je Stueck etwa 150 16tel, r18-b: 169); der Richtwert "hoechstens zwei" ist damit nicht an jeder Stelle eingehalten. Das Maximum von 8 Stimmen je Takt bleibt in allen Fassungen (Teile C und E, alle Instrumente). Weitere Ausduennung waere moeglich (Glocke an Stellen mit Motiv weglassen), aendert aber den Grundcharakter staerker, daher nicht ohne Rueckmeldung.

## Mischpegel gegen r18-b (R.MIX, dB, positiv = leiser)

r18-b: bell -6,0, choir -1,0, bass -11,0, drums -1,8, motiv -10,0. Kalibrierung wie r19: Kick -1,4, Bass -0,7, Glocke -3,1, Motiv -6,3 dB zur Chorflaeche (Fensterpegel vor der Kette). Mischpegel (Abweichung gegen r18-b in Klammern; drums vor der Schlagwerk-Korrektur, diese betraegt 3: 0,00, 4: +1,33, 5: 0,00 dB):

| N | bell | choir | bass | drums | motiv | vs. r19 (motiv) |
|---|---|---|---|---|---|---|
| 3 | -5,13 (+0,87) | -1,0 (0) | -5,97 (+5,03) | +2,70 (+4,50) | -7,11 (+2,89) | r19: -1,65 (+8,35) |
| 4 | -4,70 (+1,30) | -1,0 (0) | -7,21 (+3,79) | -1,58 (+0,22) | -11,45 (-1,45) | r19: -9,10 (+0,90) |
| 5 | -7,60 (-1,60) | -1,0 (0) | -6,69 (+4,31) | +2,29 (+4,09) | -10,16 (-0,16) | r19: -10,93 (-0,93) |

Lautheits-Nachregelung: 3 -0,08, 4 +0,15, 5 +0,37 dB.

## Vorhersage (kein Hoerurteil)

Am ehesten ohne Nacharbeit angenommen wird nach den bisherigen Urteilen **Stueck 4 (Puls)**. Grund: Es hat die meisten Reibungen abgebaut (75 auf 3 Paare), laesst die Quinte-Bewegung des Basses und den Charakter von G-Moll unveraendert (der Mensch hat 4 als "in die richtige Richtung" bezeichnet), und der Tick sitzt jetzt mit -14,5 dB im Bereich der anderen. Risiko: Die Kick (E1) reibt dort weiterhin auf dem Es-Akkord (kleine Sekunde), und das Bass-Solo ist unveraendert ein Versuch. Stueck 3 hat die groesste Aenderung (Tonart-Charakter, Motiv-Lage); bei Stueck 5 ist der Tick bei 220 Hz erstmals tiefer als im Hub-Stueck.

## Nicht geprueft

Alles Klangliche (ob der Tick bei 220 Hz in Stueck 5 anders wirkt, ob die Bass-Quinte oder die Kick hoerbar reiben, ob die Phrasen mit drei Toenen zu karg sind). Regel 27 (PR 930) nicht gesondert geprueft. Die Tonhoehen beziehen sich auf die gesetzten Noten, nicht auf eine Tonhoehenmessung der fertigen Datei (ausser dem Tick im Kit).

## Dateien

`runde20/ruhig-r20-3-2x.ogg`, `ruhig-r20-4-2x.ogg`, `ruhig-r20-5-2x.ogg`; Spektrogramme `runde20/ruhig-r20-N-2x.png`; Pruefsummen der WAV `runde20/wav-r20-N.sha256`; Skripte `bauen_r20.py`, `stuecke_r20.py`, `analyse_r20.py`, `analyse_motiv_pegel_r20.py`, Haken in `bauen_r7.py` (`SILVERASH_MODUL`, Standard `stuecke_r19`). Zwischenspeicher: `D:\SilverAsh-Audio-Cache-R19` (wird behalten).

## Anhang: Reibungen je Stueck, vorher (r19) und nachher (r20)

#### r19-3: Reibungen und Toene ausserhalb des Akkords (erste Stelle in Sekunden der ersten Schleife)

| Stimmen | Toene | Intervall | Takte (1-basiert) | erste Stelle (s) |
|---|---|---|---|---|
| Glocke / Toms | Cis/Des3 / C2 | kleine Sekunde | 5,6,7,8,13,14,15,16,21,22,23,24,37,38 ... (16 Takte) | 10.4 |
| Toms / Fläche | C2 / Cis/Des3 | kleine Sekunde | 5,6,7,8,13,14,15,16,21,22,23,24,37,38 ... (16 Takte) | 10.4 |
| Glocke / Toms | Cis/Des3 / G1 | Tritonus | 5,6,7,8,13,14,15,21,22,23,37,38,39 | 10.4 |
| Toms / Fläche | G1 / Cis/Des3 | Tritonus | 5,6,7,8,13,14,15,21,22,23,37,38,39 | 10.4 |
| Bass / Toms | Cis/Des2 / G1 | Tritonus | 5,6,13,14,21,22,29,30,37,38 | 10.4 |
| Glocke / Toms | Cis/Des2 / G1 | Tritonus | 5,6,13,14,21,22,37,38 | 10.4 |
| Glocke / Toms | Cis/Des2 / C2 | kleine Sekunde | 5,6,13,14,21,22,37,38 | 10.4 |
| Toms / Fläche | G1 / Cis/Des2 | Tritonus | 5,6,13,14,21,22,37,38 | 10.4 |
| Toms / Fläche | G1 / As2 | kleine Sekunde | 5,6,13,14,21,22,37,38 | 10.4 |
| Toms / Fläche | C2 / Cis/Des2 | kleine Sekunde | 5,6,13,14,21,22,37,38 | 10.4 |
| Glocke / Motiv | Cis/Des3 / C4 | große Septime | 5,7,21,23,37,38,39 | 10.4 |
| Motiv / Fläche | C4 / Cis/Des3 | große Septime | 5,7,21,23,37,38,39 | 10.4 |
| Glocke / Tick | E3 / B3 | Tritonus | 13,14,21,22,37,38 | 31.3 |
| Bass / Toms | As2 / G1 | kleine Sekunde | 6,14,22,30,38 | 13.0 |
| Glocke / Motiv | Cis/Des2 / C4 | große Septime | 5,21,37,38 | 10.4 |
| Motiv / Bass | C4 / Cis/Des2 | große Septime | 5,21,28,37 | 10.4 |
| Glocke / Fläche | E4 / Es3 | kleine Sekunde | 1,9,17,33 | 0.0 |
| Glocke / Fläche | E3 / F3 | kleine Sekunde | 5,13,21,37 | 10.4 |
| Glocke / Fläche | Fis4 / F3 | kleine Sekunde | 5,13,21,37 | 10.4 |
| Glocke / Fläche | D4 / Cis/Des3 | kleine Sekunde | 7,14,22,39 | 15.7 |
| Motiv / Fläche | C4 / Cis/Des2 | große Septime | 5,21,37,38 | 10.4 |
| Glocke / Motiv | Cis/Des3 / G4 | Tritonus | 6,22,37 | 13.0 |
| Glocke / Motiv | Cis/Des4 / C4 | kleine Sekunde | 5,21,37 | 10.4 |
| Glocke / Motiv | Fis4 / C4 | Tritonus | 5,21,37 | 10.4 |
| Motiv / Bass | G4 / As2 | große Septime | 6,22,37 | 13.0 |
| Motiv / Bass | Cis/Des4 / G2 | Tritonus | 11,12,35 | 26.1 |
| Motiv / Fläche | G4 / As2 | große Septime | 6,22,37 | 13.0 |
| Motiv / Fläche | G4 / Cis/Des3 | Tritonus | 6,22,37 | 13.0 |
| Motiv / Fläche | Cis/Des4 / G2 | Tritonus | 11,33,35 | 26.1 |
| Motiv / Fläche | Cis/Des4 / C3 | kleine Sekunde | 11,33,35 | 26.1 |
| Glocke / Motiv | E3 / Es4 | große Septime | 37,38 | 93.9 |
| Glocke / Motiv | C3 / Cis/Des4 | kleine Sekunde | 33 | 83.5 |
| Glocke / Motiv | G3 / Cis/Des4 | Tritonus | 33 | 83.5 |
| Glocke / Motiv | G3 / As4 | kleine Sekunde | 33 | 83.5 |
| Glocke / Motiv | C4 / Cis/Des4 | kleine Sekunde | 33 | 83.5 |
| Glocke / Motiv | G4 / Cis/Des4 | Tritonus | 33 | 83.5 |
| Glocke / Motiv | E3 / F4 | kleine Sekunde | 37 | 93.9 |
| Glocke / Motiv | As3 / G4 | große Septime | 37 | 93.9 |
| Glocke / Motiv | Cis/Des4 / G4 | Tritonus | 37 | 93.9 |
| Glocke / Motiv | Fis4 / G4 | kleine Sekunde | 37 | 93.9 |
| Glocke / Motiv | As4 / G4 | kleine Sekunde | 37 | 93.9 |
| Motiv auf schwerer Zeit außerhalb des Akkords | Cis/Des4, Es4, F4, G4 | - | 3/0,6/8,11/8,19/0,22/8,35/0,35/8,37/0,37/8 | Takt/Schritt je Eintrag, s. Spalte Takte |

#### r20-3: Reibungen und Toene ausserhalb des Akkords (erste Stelle in Sekunden der ersten Schleife)

| Stimmen | Toene | Intervall | Takte (1-basiert) | erste Stelle (s) |
|---|---|---|---|---|
| Glocke / Fläche | E4 / Es3 | kleine Sekunde | 1,4,9,11,17,20,33,35 | 0.0 |

#### r19-4: Reibungen und Toene ausserhalb des Akkords (erste Stelle in Sekunden der ersten Schleife)

| Stimmen | Toene | Intervall | Takte (1-basiert) | erste Stelle (s) |
|---|---|---|---|---|
| Glocke / Bass | Es2 / D2 | kleine Sekunde | 5,7,13,15,20,23,31,36,38,39,45,47 | 8.9 |
| Glocke / Bass | Es3 / D2 | kleine Sekunde | 5,7,13,15,20,23,31,36,38,39,45,47 | 8.9 |
| Glocke / Tick | A3 / B3 | kleine Sekunde | 15,16,23,24,31,32,39,40,47,48 | 31.1 |
| Tick / Fläche | B3 / A2 | kleine Sekunde | 15,16,23,24,31,32,39,40,47,48 | 31.1 |
| Glocke / Bass | Es2 / A2 | Tritonus | 7,15,23,31,39,47 | 13.3 |
| Glocke / Toms | Es2 / D2 | kleine Sekunde | 6,14,22,30,38,46 | 11.1 |
| Glocke / Bass | Es3 / A2 | Tritonus | 7,15,23,31,39,47 | 13.3 |
| Glocke / Toms | Es3 / D2 | kleine Sekunde | 6,14,22,30,38,46 | 11.1 |
| Bass / Tick | A2 / B3 | kleine Sekunde | 15,23,31,32,39,47 | 31.1 |
| Glocke / Fläche | Es2 / D2 | kleine Sekunde | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | Es2 / A2 | Tritonus | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | Es2 / D3 | große Septime | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | Es3 / D2 | kleine Sekunde | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | Es3 / A2 | Tritonus | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | Es3 / D3 | kleine Sekunde | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | Fis3 / G3 | kleine Sekunde | 5,13,20,29,36,45 | 8.9 |
| Glocke / Fläche | As4 / G3 | kleine Sekunde | 5,13,20,29,36,45 | 8.9 |
| Glocke / Fläche | F3 / Fis3 | kleine Sekunde | 7,15,23,31,38,47 | 13.3 |
| Glocke / Fläche | G4 / Fis3 | kleine Sekunde | 7,15,23,31,38,47 | 13.3 |
| Toms / Fläche | D2 / Es2 | kleine Sekunde | 6,14,22,30,38,46 | 11.1 |
| Toms / Fläche | D2 / Es3 | kleine Sekunde | 6,14,22,30,38,46 | 11.1 |
| Toms / Fläche | G2 / Fis3 | große Septime | 8,16,24,32,40,48 | 15.6 |
| Glocke / Bass | A3 / B2 | große Septime | 7,15,23,38,47 | 13.3 |
| Glocke / Bass | A4 / B2 | große Septime | 7,15,23,38,47 | 13.3 |
| Motiv / Tick | A4 / B3 | große Septime | 13,18,34,38,45 | 26.7 |
| Glocke / Fläche | H3 / B3 | kleine Sekunde | 1,17,25,33,40 | 0.0 |
| Motiv / Fläche | Fis4 / G3 | große Septime | 6,13,22,38,43 | 11.1 |
| Bass / Fläche | D2 / Es2 | kleine Sekunde | 5,13,20,36,45 | 8.9 |
| Bass / Fläche | D2 / Es3 | kleine Sekunde | 5,13,20,36,45 | 8.9 |
| Bass / Fläche | B2 / A2 | kleine Sekunde | 7,15,23,38,47 | 13.3 |
| Glocke / Motiv | Fis3 / G4 | kleine Sekunde | 5,6,22,45 | 8.9 |
| Motiv / Toms | Fis4 / G2 | große Septime | 6,14,22,38 | 11.1 |
| Bass / Fläche | A2 / B3 | kleine Sekunde | 9,17,25,40 | 17.8 |
| Glocke / Motiv | B2 / A4 | große Septime | 2,18,34 | 2.2 |
| Glocke / Motiv | Fis3 / C5 | Tritonus | 5,21,37 | 8.9 |
| Glocke / Motiv | Es3 / A4 | Tritonus | 13,38,45 | 26.7 |
| Glocke / Motiv | B3 / A4 | große Septime | 13,38,45 | 26.7 |
| Glocke / Motiv | Es4 / A4 | Tritonus | 13,38,45 | 26.7 |
| Glocke / Bass | B2 / A2 | kleine Sekunde | 17,25,40 | 35.6 |
| Motiv / Fläche | A4 / B3 | große Septime | 2,18,34 | 2.2 |
| Motiv / Fläche | A4 / B2 | große Septime | 13,38,45 | 26.7 |
| Motiv / Fläche | A4 / Es3 | Tritonus | 13,38,45 | 26.7 |
| Glocke / Motiv | Fis4 / G4 | kleine Sekunde | 7,23 | 13.3 |
| Glocke / Motiv | F3 / Fis4 | kleine Sekunde | 15,38 | 31.1 |
| Glocke / Motiv | G4 / Fis4 | kleine Sekunde | 15,38 | 31.1 |
| Glocke / Bass | Fis3 / G2 | große Septime | 29,30 | 62.2 |
| Glocke / Bass | F3 / Fis2 | große Septime | 31,32 | 66.7 |
| Motiv / Bass | A4 / B2 | große Septime | 38,45 | 82.2 |
| Motiv / Fläche | G4 / Fis3 | kleine Sekunde | 7,23 | 13.3 |
| Glocke / Motiv | As4 / A4 | kleine Sekunde | 13 | 26.7 |
| Glocke / Motiv | B4 / A4 | kleine Sekunde | 13 | 26.7 |
| Glocke / Bass | D2 / Es2 | kleine Sekunde | 31 | 66.7 |
| Glocke / Bass | D3 / Es2 | große Septime | 31 | 66.7 |
| Glocke / Bass | F3 / E2 | kleine Sekunde | 32 | 68.9 |
| Glocke / Bass | A3 / Es2 | Tritonus | 31 | 66.7 |
| Glocke / Bass | D4 / Es2 | große Septime | 31 | 66.7 |
| Glocke / Motiv | Es3 / D5 | große Septime | 36 | 77.8 |
| Glocke / Motiv | Es4 / D5 | große Septime | 36 | 77.8 |
| Glocke / Motiv | As4 / D5 | Tritonus | 36 | 77.8 |
| Glocke / Motiv | G2 / Fis4 | große Septime | 43 | 93.3 |
| Glocke / Motiv | Es2 / D4 | große Septime | 46 | 100.0 |
| Glocke / Motiv | Es3 / D4 | große Septime | 46 | 100.0 |
| Glocke / Motiv | As4 / G4 | kleine Sekunde | 45 | 97.8 |
| Motiv / Bass | D4 / Es2 | große Septime | 46 | 100.0 |
| Bass / Toms | Es2 / D2 | kleine Sekunde | 30 | 64.4 |
| Bass / Toms | Fis2 / G2 | kleine Sekunde | 32 | 68.9 |
| Motiv / Fläche | D5 / Es3 | große Septime | 36 | 77.8 |
| Motiv / Fläche | Fis4 / G2 | große Septime | 43 | 93.3 |
| Motiv / Fläche | D4 / Es2 | große Septime | 46 | 100.0 |
| Motiv / Fläche | D4 / Es3 | große Septime | 46 | 100.0 |
| Bass / Fläche | Es2 / D2 | kleine Sekunde | 31 | 66.7 |
| Bass / Fläche | Es2 / A2 | Tritonus | 31 | 66.7 |
| Bass / Fläche | Es2 / D3 | große Septime | 31 | 66.7 |
| Bass / Fläche | F2 / Fis3 | kleine Sekunde | 31 | 66.7 |
| Bass / Fläche | C3 / Fis3 | Tritonus | 31 | 66.7 |
| Motiv auf schwerer Zeit außerhalb des Akkords | A4, C5, D4, Fis4 | - | 12/8,13/0,13/8,37/8,38/0,38/8,46/8 | Takt/Schritt je Eintrag, s. Spalte Takte |

#### r20-4: Reibungen und Toene ausserhalb des Akkords (erste Stelle in Sekunden der ersten Schleife)

| Stimmen | Toene | Intervall | Takte (1-basiert) | erste Stelle (s) |
|---|---|---|---|---|
| Glocke / Fläche | H3 / B3 | kleine Sekunde | 1,7,15,17,23,25,31,33,38,40,47 | 0.0 |
| Glocke / Toms | H3 / B2 | kleine Sekunde | 17,25,33,40 | 35.6 |
| Glocke / Motiv | H3 / B4 | große Septime | 7,23,38 | 13.3 |

#### r19-5: Reibungen und Toene ausserhalb des Akkords (erste Stelle in Sekunden der ersten Schleife)

| Stimmen | Toene | Intervall | Takte (1-basiert) | erste Stelle (s) |
|---|---|---|---|---|
| Tick / Fläche | B3 / A3 | kleine Sekunde | 13,14,15,16,17,18,19,20,23,24,25,26,27,28 ... (29 Takte) | 28.8 |
| Bass / Fläche | Cis/Des2 / D3 | kleine Sekunde | 5,6,7,8,17,18,19,20,29,30,31,32,41,42 ... (16 Takte) | 9.6 |
| Glocke / Tick | E2 / B3 | Tritonus | 21,22,23,33,34,35,45,46,47 | 48.0 |
| Glocke / Tick | E3 / B3 | Tritonus | 21,22,23,33,34,35,45,46,47 | 48.0 |
| Motiv / Tick | A4 / B3 | große Septime | 16,20,21,23,32,38,39,43,47 | 36.0 |
| Glocke / Bass | D2 / Cis/Des2 | kleine Sekunde | 5,6,17,18,29,30,41,42 | 9.6 |
| Glocke / Bass | D3 / Cis/Des2 | kleine Sekunde | 5,6,17,18,29,30,41,42 | 9.6 |
| Glocke / Bass | G3 / Cis/Des2 | Tritonus | 9,10,21,22,33,34,45,46 | 19.2 |
| Motiv / Tick | E4 / B3 | Tritonus | 16,17,18,32,33,34 | 36.0 |
| Tick / Fläche | B3 / E3 | Tritonus | 21,22,33,34,45,46 | 48.0 |
| Tick / Fläche | B3 / H3 | kleine Sekunde | 21,22,33,34,45,46 | 48.0 |
| Glocke / Bass | F3 / Fis1 | große Septime | 5,6,17,29,41 | 9.6 |
| Motiv / Tick | H4 / B3 | kleine Sekunde | 21,25,39,44,45 | 48.0 |
| Glocke / Toms | D2 / Cis/Des2 | kleine Sekunde | 6,18,30,42 | 12.0 |
| Glocke / Toms | D3 / Cis/Des2 | kleine Sekunde | 6,18,30,42 | 12.0 |
| Glocke / Tick | A2 / B3 | kleine Sekunde | 25,26,37,38 | 57.6 |
| Glocke / Fläche | F3 / Fis2 | große Septime | 5,17,29,41 | 9.6 |
| Glocke / Fläche | F3 / Fis3 | kleine Sekunde | 5,17,29,41 | 9.6 |
| Glocke / Fläche | G4 / Fis3 | kleine Sekunde | 5,17,29,41 | 9.6 |
| Glocke / Fläche | G3 / Fis2 | kleine Sekunde | 9,21,33,44 | 19.2 |
| Glocke / Fläche | G3 / As3 | kleine Sekunde | 9,21,33,44 | 19.2 |
| Glocke / Fläche | A4 / As3 | kleine Sekunde | 9,21,33,44 | 19.2 |
| Motiv / Fläche | Cis/Des5 / D3 | große Septime | 7,20,31,43 | 14.4 |
| Toms / Fläche | Cis/Des2 / D3 | kleine Sekunde | 6,18,30,42 | 12.0 |
| Glocke / Tick | A3 / B3 | kleine Sekunde | 17,29,41 | 38.4 |
| Glocke / Tick | H3 / B3 | kleine Sekunde | 21,33,45 | 48.0 |
| Glocke / Tick | E4 / B3 | Tritonus | 21,33,45 | 48.0 |
| Glocke / Fläche | B3 / A3 | kleine Sekunde | 1,24,36 | 0.0 |
| Motiv / Fläche | As4 / A3 | große Septime | 16,32,47 | 36.0 |
| Glocke / Motiv | F3 / Fis4 | kleine Sekunde | 5,41 | 9.6 |
| Glocke / Motiv | G4 / Fis4 | kleine Sekunde | 5,41 | 9.6 |
| Glocke / Motiv | G3 / Cis/Des5 | Tritonus | 21,46 | 48.0 |
| Glocke / Motiv | F3 / E4 | große Septime | 17 | 38.4 |
| Glocke / Motiv | G3 / Fis4 | große Septime | 21 | 48.0 |
| Glocke / Motiv | B3 / H4 | kleine Sekunde | 24 | 55.2 |
| Motiv / Fläche | A4 / As3 | kleine Sekunde | 21 | 48.0 |
| Motiv / Fläche | As4 / D3 | Tritonus | 32 | 74.4 |
| Motiv / Fläche | D5 / As3 | Tritonus | 46 | 108.0 |
| Motiv auf schwerer Zeit außerhalb des Akkords | As4, Cis/Des5, D5, H4 | - | 3/0,8/8,15/0,16/8,20/8,24/8,31/8,32/8,39/0,44/8,46/0,46/8,47/8 | Takt/Schritt je Eintrag, s. Spalte Takte |

#### r20-5: Reibungen und Toene ausserhalb des Akkords (erste Stelle in Sekunden der ersten Schleife)

| Stimmen | Toene | Intervall | Takte (1-basiert) | erste Stelle (s) |
|---|---|---|---|---|
| Glocke / Fläche | B3 / A3 | kleine Sekunde | 1,3,15,24,27,36,39 | 0.0 |
