# Ablauf Runde 21 (Issue #907): Stueck 3 ohne Motiv, Stueck 4 mit neuer Motivstimme, Stueck 5 mit einfacherem, leiserem Motiv

Auftrag (Urteil des Menschen zu Runde 20): Bei 3 den Chor (Motiv) raus; bei 4 den Chor durch ein weniger praegnantes Instrument ersetzen (3 Vorschlaege); bei 5 das Chor-Motiv weniger komplex und etwas weniger dominant. Nachtraege: Stueck 3 geht von **r19-3** aus (nicht r20-3); keine Ersatzstuecke.

Dateien: `runde21/ruhig-r21-3-2x.ogg`, `runde21/ruhig-r21-4-a|b|c-2x.ogg`, `runde21/ruhig-r21-5-a|b-2x.ogg` (je mit PNG-Spektrogramm und WAV-Pruefsumme), Einzelproben `einzelproben-r21/motiv-allein-r21-a|b|c.ogg`. Bau: `bauen_r21.py`, Stimmen `klaenge_r21.py`, Stuecke `stuecke_r21.py`, Messung `messen_r21.py`, Zaehlung `analyse_r21.py`. Alles bis auf die Motivspur wird aus den Zwischenspeichern von r19/r20 uebernommen.

## Was sich je Stueck aendert

**3 (eine Fassung, r19-3 ohne Motiv).** C-phrygisch, Cm - Des, Tempo, Schlagwerk, Bass, Glocken, Flaeche wie r19-3. Die Motivspur ist auf Null gesetzt; Kalibrierung mit dem echten r19-Motiv, damit alle anderen Stimmen genau wie in r19 stehen. Die r19-Reibungen bleiben (siehe unten, 16 Paare), weil nur das Motiv entfiel und nichts harmonisch bereinigt wurde (so der Nachtrag). Lautheit -23,1 LUFS.

**4 (a, b, c; Basis r20).** Gleiche Noten, gleicher Tonumfang, gleiche Einsaetze wie das r20-Chor-Motiv (27 Toene); nur die Stimme ist ersetzt. Alle drei sind synthetisch, ohne Vokalformanten und ohne Nachbau eines echten Instruments; ohne Chor-Nachfilter:
- a Sinus-Flaeche: drei Sinusstimmen (+-5 Cent), dritter Teilton -19 dB, Anstieg 0,55 s, Ausklang 1,1 s.
- b Gedaempfte Saegezahn-Flaeche: Teiltoene 1/n, Tiefpass 2. Ordnung bei 2 x Grundton, vier Stimmen +-7/2,5 Cent, Anstieg 0,30 s, Ausklang 0,8 s, Pegel faellt ueber die Note um 3 dB.
- c Hauch: Rauschen durch Bandpaesse bei f0 (Guete 14) und 2 x f0 (Guete 12, halbes Gewicht) plus Sinus -12 dB, Anstieg 0,35 s, Ausklang 0,7 s.
Kalibrierung wie bisher: das Motiv steht im Fenster (Takte 20-23) -6,3 dB unter der Chorflaeche. Das heisst: **der Fensterpegel ist bei allen drei und bei r20 gleich**; "weniger praegnant" entsteht hier nur durch Einsatz und Spektrum, nicht durch Lautstaerke. Die Rohpegel unten zeigen, warum die Mischregler verschieden stehen.

**5 (a, b; Basis r20).** Motiv einfacher: 7 Phrasen mit je 2 Toenen (r20: 9 mit je 3), Toene 27 -> 14, erste Note 18 Schritte, zweite Note 26 Schritte nach 4 Schritten Pause; nur Akkordtoene F#4, A4, C#5. Groesster Sprung 7 Halbtoene (F#4 -> C#5), Umfang 66..73 (7 Halbtoene; r20: 66..74, 9 Halbtoene). a: Motivpegel 2 dB leiser, b: 4 dB leiser, Noten identisch. Hinweis: Die erste Planung (Phrase A4 -> F#4 in Takt 1 und 37) erzeugte eine neue Reibung Glocke B3 / Motiv A4; ersetzt durch F#4 -> C#5, danach dieselbe Reibungslage wie r20 (1 Paar, 7 Taktstellen).

## Messwerte

Siehe Abschnitt Runde 21 in `messwerte.md`.

Motivstimmen Stueck 4 (Fenster Takte 20-23, laengste Note 466 Hz, `messen_r21.py --messen`):

| Stimme | Anstieg 10-90 % | Abfall | Spektralschwerpunkt | Rohpegel zur Chorflaeche | Mischregler (R.MIX, dB leiser) |
|---|---|---|---|---|---|
| r20 Chor | 68 ms | 452 ms | 727 Hz | -29,4 dB | (r20) |
| a | 332 ms | 944 ms | 482 Hz | -15,2 dB | -13,06 |
| b | 164 ms | 848 ms | 540 Hz | -15,5 dB | -12,23 |
| c | 236 ms | 608 ms | 640 Hz | -15,2 dB | -10,04 |

Der Anstieg ist bei allen drei mehr als doppelt so lang wie beim Chor (a am laengsten); der Schwerpunkt liegt bei allen unter dem des Chors. Der Chor hat den 1.-2. Teilton gleich stark (-1/0 dB), a nur Grundton und einen 3. Teilton bei -18 dB, b und c haben Obertoene bis in die hohen Baender (c breitbandiger: 19,5 dB bei 2-4 kHz).

Einzelproben (Motiv allein, 9 Takte, Hall des Stuecks, Mischpegel wie im Stueck, gemeinsamer Gewinn so dass die lauteste Spitze -3 dBFS): a Mittel -18,1 / Spitze -4,2 dB, b -18,8 / -5,8, c -19,0 / -3,0 (OGG, ffmpeg volumedetect).

## Reibungen und Stimmenzaehlung (alle Fassungen)

Definition im Kopf von `analyse_r21.py` (gleich wie `analyse_r20.py`). r18-b und r19-3 als Vergleich.

### Stimmen je Takt (Mittel über alle Takte; Takte mit Motiv: Motivtöne je Takt)

| Stück | Takte | Stimmen je Takt (Mittel / größte Zahl) | Zusatzstimmen (Glocke, Motiv, Bass) je Takt, Mittel | gleichzeitig Zusatzstimmen je 16tel: Mittel / höchstens | 16tel mit mehr als 2 Zusatzstimmen | Motivtöne gesamt | Motivtöne je Takt mit Motiv |
|---|---|---|---|---|---|---|---|
| r18b | 48 | 6.23 / 8 | 2.08 | 1.95 / 3 | 169 | 56 | 2.55 |
| r19-3 | 40 | 6.70 / 8 | 2.58 | 2.23 / 3 | 238 | 45 | 2.14 |
| r21-3 | 40 | 5.83 / 7 | 1.70 | 1.48 / 2 | 0 | 0 | 0.00 |
| r20-4 | 48 | 6.06 / 8 | 2.25 | 1.91 / 3 | 153 | 27 | 1.50 |
| r21-4-a | 48 | 6.06 / 8 | 2.25 | 1.95 / 3 | 182 | 27 | 1.50 |
| r21-4-b | 48 | 6.06 / 8 | 2.25 | 1.94 / 3 | 172 | 27 | 1.50 |
| r21-4-c | 48 | 6.06 / 8 | 2.25 | 1.93 / 3 | 167 | 27 | 1.50 |
| r20-5 | 48 | 5.40 / 8 | 2.04 | 1.65 / 3 | 152 | 27 | 1.50 |
| r21-5 | 48 | 5.29 / 8 | 1.94 | 1.55 / 3 | 158 | 14 | 1.00 |

### Reibungen und Töne außerhalb des Akkords (gleichzeitig klingend, siehe Definition im Kopf von analyse_r21.py)

| Stück | Reibungen (verschiedene Paare) | Taktstellen insgesamt | Motivtöne auf schwerer Zeit außerhalb des Akkords | Kick E1 gegen Akkordgrundton (Halbtöne: Anzahl) |
|---|---|---|---|---|
| r18b | 41 | 290 | 5 | 0: 81, 5: 9 |
| r19-3 | 41 | 200 | 9 | 3: 20, 4: 34, 6: 12 |
| r21-3 | 16 | 135 | 0 | 3: 20, 4: 34, 6: 12 |
| r20-4 | 3 | 18 | 0 | 1: 54, 9: 123 |
| r21-4-a | 3 | 19 | 0 | 1: 54, 9: 123 |
| r21-4-b | 3 | 19 | 0 | 1: 54, 9: 123 |
| r21-4-c | 3 | 19 | 0 | 1: 54, 9: 123 |
| r20-5 | 1 | 7 | 0 | 10: 81 |
| r21-5 | 1 | 7 | 0 | 10: 81 |

#### r18b: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Bass / Tick | H1 / B3 | große Septime | 7,8,9,10,11,12,13,14,15,16,17,18,19,20 ... (37 Takte) |
| Tick / Fläche | B3 / E2 | Tritonus | 7,8,9,10,11,12,13,14,17,18,19,20,27,28 ... (30 Takte) |
| Tick / Fläche | B3 / E3 | Tritonus | 7,8,9,10,11,12,13,14,17,18,19,20,27,28 ... (30 Takte) |
| Motiv / Tick | E4 / B3 | Tritonus | 7,11,12,15,19,20,21,22,23,33,34,35,36,37 ... (22 Takte) |
| Bass / Fläche | H1 / C3 | kleine Sekunde | 5,6,7,8,11,12,13,14,27,28,29,30,39,40 ... (18 Takte) |
| Tick / Fläche | B3 / H2 | große Septime | 9,10,15,16,17,18,19,20,31,32,33,34,35,36 ... (18 Takte) |
| Tick / Fläche | B3 / A3 | kleine Sekunde | 7,8,13,14,29,30,39,40,45,46 |
| Glocke / Tick | A2 / B3 | kleine Sekunde | 9,10,11,25,26,27,41,42,43 |
| Glocke / Tick | H2 / B3 | große Septime | 15,16,17,31,32,33,34,47,48 |
| Glocke / Tick | E3 / B3 | Tritonus | 9,10,25,26,33,34,41,42 |
| Glocke / Tick | H1 / B3 | große Septime | 15,16,17,31,32,33,47,48 |
| Motiv / Fläche | Fis4 / G3 | große Septime | 3,5,11,19,33,35,41,44 |
| Glocke / Tick | A3 / B3 | kleine Sekunde | 9,10,25,26,33,41,42 |
| Glocke / Bass | C3 / H1 | kleine Sekunde | 9,10,25,26,41,42 |
| Glocke / Tick | H3 / B3 | kleine Sekunde | 15,16,31,32,47,48 |
| Tick / Fläche | B3 / H3 | kleine Sekunde | 15,16,31,32,47,48 |
| Motiv / Tick | H3 / B3 | kleine Sekunde | 12,20,34,40,45 |
| Motiv / Fläche | H3 / C3 | große Septime | 5,12,13,40,45 |
| Motiv / Fläche | Fis4 / C3 | Tritonus | 5,11,39,44,45 |
| Glocke / Tick | E4 / B3 | Tritonus | 15,31,47 |
| Glocke / Tick | E2 / B3 | Tritonus | 33,34,35 |
| Glocke / Fläche | D3 / Es4 | kleine Sekunde | 15,31,47 |
| Glocke / Fläche | E4 / Es4 | kleine Sekunde | 15,31,47 |
| Toms / Fläche | E2 / Es4 | große Septime | 16,32,48 |
| Glocke / Toms | C3 / H1 | kleine Sekunde | 9,41 |
| Glocke / Motiv | Fis3 / G4 | kleine Sekunde | 15,47 |
| Glocke / Motiv | Es4 / E4 | kleine Sekunde | 15,47 |
| Toms / Tick | H1 / B3 | große Septime | 8,40 |
| Glocke / Fläche | As3 / G3 | kleine Sekunde | 1,33 |
| Glocke / Fläche | C3 / H2 | kleine Sekunde | 9,41 |
| Glocke / Fläche | Cis/Des4 / G3 | Tritonus | 9,41 |
| Motiv / Fläche | E4 / Es4 | kleine Sekunde | 15,47 |
| Motiv / Fläche | G4 / Fis3 | kleine Sekunde | 15,47 |
| Bass / Fläche | Fis2 / G3 | kleine Sekunde | 17,33 |
| Toms / Fläche | H1 / C3 | kleine Sekunde | 8,40 |
| Glocke / Motiv | G2 / Fis4 | große Septime | 33 |
| Glocke / Bass | G2 / Fis2 | kleine Sekunde | 33 |
| Glocke / Motiv | As3 / G4 | große Septime | 33 |
| Glocke / Motiv | C3 / H3 | große Septime | 41 |
| Glocke / Motiv | C3 / Fis4 | Tritonus | 41 |
| Glocke / Motiv | Cis/Des4 / G4 | Tritonus | 41 |
| Motiv auf schwerer Zeit außerhalb des Akkords | D4, E4 | - | 6/0,15/0,36/0,42/0,47/0 |

#### r19-3: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Toms | Cis/Des3 / C2 | kleine Sekunde | 5,6,7,8,13,14,15,16,21,22,23,24,37,38 ... (16 Takte) |
| Toms / Fläche | C2 / Cis/Des3 | kleine Sekunde | 5,6,7,8,13,14,15,16,21,22,23,24,37,38 ... (16 Takte) |
| Glocke / Toms | Cis/Des3 / G1 | Tritonus | 5,6,7,8,13,14,15,21,22,23,37,38,39 |
| Toms / Fläche | G1 / Cis/Des3 | Tritonus | 5,6,7,8,13,14,15,21,22,23,37,38,39 |
| Bass / Toms | Cis/Des2 / G1 | Tritonus | 5,6,13,14,21,22,29,30,37,38 |
| Glocke / Toms | Cis/Des2 / G1 | Tritonus | 5,6,13,14,21,22,37,38 |
| Glocke / Toms | Cis/Des2 / C2 | kleine Sekunde | 5,6,13,14,21,22,37,38 |
| Toms / Fläche | G1 / Cis/Des2 | Tritonus | 5,6,13,14,21,22,37,38 |
| Toms / Fläche | G1 / As2 | kleine Sekunde | 5,6,13,14,21,22,37,38 |
| Toms / Fläche | C2 / Cis/Des2 | kleine Sekunde | 5,6,13,14,21,22,37,38 |
| Glocke / Motiv | Cis/Des3 / C4 | große Septime | 5,7,21,23,37,38,39 |
| Motiv / Fläche | C4 / Cis/Des3 | große Septime | 5,7,21,23,37,38,39 |
| Glocke / Tick | E3 / B3 | Tritonus | 13,14,21,22,37,38 |
| Bass / Toms | As2 / G1 | kleine Sekunde | 6,14,22,30,38 |
| Glocke / Motiv | Cis/Des2 / C4 | große Septime | 5,21,37,38 |
| Motiv / Bass | C4 / Cis/Des2 | große Septime | 5,21,28,37 |
| Glocke / Fläche | E4 / Es3 | kleine Sekunde | 1,9,17,33 |
| Glocke / Fläche | E3 / F3 | kleine Sekunde | 5,13,21,37 |
| Glocke / Fläche | Fis4 / F3 | kleine Sekunde | 5,13,21,37 |
| Glocke / Fläche | D4 / Cis/Des3 | kleine Sekunde | 7,14,22,39 |
| Motiv / Fläche | C4 / Cis/Des2 | große Septime | 5,21,37,38 |
| Glocke / Motiv | Cis/Des3 / G4 | Tritonus | 6,22,37 |
| Glocke / Motiv | Cis/Des4 / C4 | kleine Sekunde | 5,21,37 |
| Glocke / Motiv | Fis4 / C4 | Tritonus | 5,21,37 |
| Motiv / Bass | G4 / As2 | große Septime | 6,22,37 |
| Motiv / Bass | Cis/Des4 / G2 | Tritonus | 11,12,35 |
| Motiv / Fläche | G4 / As2 | große Septime | 6,22,37 |
| Motiv / Fläche | G4 / Cis/Des3 | Tritonus | 6,22,37 |
| Motiv / Fläche | Cis/Des4 / G2 | Tritonus | 11,33,35 |
| Motiv / Fläche | Cis/Des4 / C3 | kleine Sekunde | 11,33,35 |
| Glocke / Motiv | E3 / Es4 | große Septime | 37,38 |
| Glocke / Motiv | C3 / Cis/Des4 | kleine Sekunde | 33 |
| Glocke / Motiv | G3 / Cis/Des4 | Tritonus | 33 |
| Glocke / Motiv | G3 / As4 | kleine Sekunde | 33 |
| Glocke / Motiv | C4 / Cis/Des4 | kleine Sekunde | 33 |
| Glocke / Motiv | G4 / Cis/Des4 | Tritonus | 33 |
| Glocke / Motiv | E3 / F4 | kleine Sekunde | 37 |
| Glocke / Motiv | As3 / G4 | große Septime | 37 |
| Glocke / Motiv | Cis/Des4 / G4 | Tritonus | 37 |
| Glocke / Motiv | Fis4 / G4 | kleine Sekunde | 37 |
| Glocke / Motiv | As4 / G4 | kleine Sekunde | 37 |
| Motiv auf schwerer Zeit außerhalb des Akkords | Cis/Des4, Es4, F4, G4 | - | 3/0,6/8,11/8,19/0,22/8,35/0,35/8,37/0,37/8 |

#### r21-3: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Toms | Cis/Des3 / C2 | kleine Sekunde | 5,6,7,8,13,14,15,16,21,22,23,24,37,38 ... (16 Takte) |
| Toms / Fläche | C2 / Cis/Des3 | kleine Sekunde | 5,6,7,8,13,14,15,16,21,22,23,24,37,38 ... (16 Takte) |
| Glocke / Toms | Cis/Des3 / G1 | Tritonus | 5,6,7,8,13,14,15,21,22,23,37,38,39 |
| Toms / Fläche | G1 / Cis/Des3 | Tritonus | 5,6,7,8,13,14,15,21,22,23,37,38,39 |
| Bass / Toms | Cis/Des2 / G1 | Tritonus | 5,6,13,14,21,22,29,30,37,38 |
| Glocke / Toms | Cis/Des2 / G1 | Tritonus | 5,6,13,14,21,22,37,38 |
| Glocke / Toms | Cis/Des2 / C2 | kleine Sekunde | 5,6,13,14,21,22,37,38 |
| Toms / Fläche | G1 / Cis/Des2 | Tritonus | 5,6,13,14,21,22,37,38 |
| Toms / Fläche | G1 / As2 | kleine Sekunde | 5,6,13,14,21,22,37,38 |
| Toms / Fläche | C2 / Cis/Des2 | kleine Sekunde | 5,6,13,14,21,22,37,38 |
| Glocke / Tick | E3 / B3 | Tritonus | 13,14,21,22,37,38 |
| Bass / Toms | As2 / G1 | kleine Sekunde | 6,14,22,30,38 |
| Glocke / Fläche | E4 / Es3 | kleine Sekunde | 1,9,17,33 |
| Glocke / Fläche | E3 / F3 | kleine Sekunde | 5,13,21,37 |
| Glocke / Fläche | Fis4 / F3 | kleine Sekunde | 5,13,21,37 |
| Glocke / Fläche | D4 / Cis/Des3 | kleine Sekunde | 7,14,22,39 |

#### r20-4: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Fläche | H3 / B3 | kleine Sekunde | 1,7,15,17,23,25,31,33,38,40,47 |
| Glocke / Toms | H3 / B2 | kleine Sekunde | 17,25,33,40 |
| Glocke / Motiv | H3 / B4 | große Septime | 7,23,38 |

#### r21-4-a: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Fläche | H3 / B3 | kleine Sekunde | 1,7,15,17,23,25,31,33,38,40,47 |
| Glocke / Motiv | H3 / B4 | große Septime | 7,15,23,38 |
| Glocke / Toms | H3 / B2 | kleine Sekunde | 17,25,33,40 |

#### r21-4-b: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Fläche | H3 / B3 | kleine Sekunde | 1,7,15,17,23,25,31,33,38,40,47 |
| Glocke / Motiv | H3 / B4 | große Septime | 7,15,23,38 |
| Glocke / Toms | H3 / B2 | kleine Sekunde | 17,25,33,40 |

#### r21-4-c: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Fläche | H3 / B3 | kleine Sekunde | 1,7,15,17,23,25,31,33,38,40,47 |
| Glocke / Motiv | H3 / B4 | große Septime | 7,15,23,38 |
| Glocke / Toms | H3 / B2 | kleine Sekunde | 17,25,33,40 |

#### r20-5: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Fläche | B3 / A3 | kleine Sekunde | 1,3,15,24,27,36,39 |

#### r21-5: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)

| Stimmen | Töne | Intervall | Takte |
|---|---|---|---|
| Glocke / Fläche | B3 / A3 | kleine Sekunde | 1,3,15,24,27,36,39 |



## Vorhersage (keine Hoerung)

Ich nenne genau eine Fassung: **4-a** (Sinus-Flaeche). Grund, aus den Urteilen abgeleitet: Der Mensch fand den Chor-Einsatz in 4 zu praegnant; a hat von den drei Stimmen den laengsten Anstieg (332 ms gegen 68 ms), den niedrigsten Schwerpunkt (482 Hz) und praktisch keine Obertoene, ist also messbar am wenigsten markant. Gegenrisiko: Ein reiner Sinus kann als Pfeifton oder Fremdkoerper auffallen; dann traegt b (weicher Saegezahn) eher. Fuer 3 gibt es nur eine Fassung, fuer 5 nenne ich keine Vorhersage.

## Nicht geprueft

Gehoert hat niemand etwas; ob die drei Motivstimmen "weniger praegnant" klingen und ob Stueck 3 ohne Motiv traegt, entscheidet der Mensch. Nicht geprueft: Stueck 3 behaelt die r19-Reibungen (16 Paare), die in r20 bereinigt waren; falls der Mensch r19-3 wegen des Klangs mag, ist das gewollt, falls nicht, braucht es eine Bereinigung. Stueck 3 und 4 und 5 haben keine gemeinsame Hoerreihenfolge im Spiel; nichts im Spiel integriert.

## Was ich besser gemacht habe, was ich als Naechstes versuche

Besser: Vor dem 7-Minuten-Bau habe ich die Reibungsfolgen jeder Planung per `analyse_r21.py` geprueft und so eine neue Reibung in Stueck 5 vor der Abgabe gefunden; die Stimmen sind gemessen (Einsatzzeit, Schwerpunkt, Rohpegel) statt nur beschrieben. Naechstes Mal: die Pegel der neuen Stimmen so vergleichen, dass "weniger praegnant" auch am Verdeckungsgrad gemessen wird (Motivpegel gegen die lokale Flaeche je Frequenzband), nicht nur an Einsatz und Schwerpunkt.

Hinweis zur Tabelle: In 4-a/b/c zaehlt das Modell eine Taktstelle mehr (19 gegen 18, Glocke / Motiv H3 / B4 auch in Takt 15) als in r20-4, weil die Stimmen anders ausklingen; die Noten sind dieselben.
