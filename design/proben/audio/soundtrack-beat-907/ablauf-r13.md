# Hub-Stück (#907), Runde 13: nur Snare und Geisterschlag durch einen elektronischen Klang ersetzt

Ausgangspunkt ist r9-b. Urteil des Menschen zu den Einzelproben: "snare und geisterschlag sinds. Versuch die durch was synthetisches zu ersetzen." Weiter gelten "nicht mit einem literal instrument. Einfach ein anderes synthetisches sample" und "selber pitch" (Annahme der Leitung: Grundton der alten Snare), sowie früher "das Rasseln des Schlagwerks gefällt mir nicht". Messung zu Letzterem: Rauschanteil der alten Snare 10,1 %, des alten Geisterschlags 16,2 % (Teppich 1,4 bis 6,5 kHz plus Stockanschlag). Runde 12 liegt jetzt in `runde12/`.

Ich habe nicht gehört, was ich gebaut habe. Alles hier ist Aufbau und Messung.

## 1. Die beiden Fassungen

Beide ersetzen nur `snare` und `ghost` im Kit; gleiche Einsätze, Anschlagstärken, Samen und Jitter (`bauen_r13.py`, nutzt `bauen_r11.drums_neu`). Kick, Toms, Hi-Hat, Stoß-Klänge, Bett, Bass, Glocke, Motiv sind r9-b (Nachweis in Abschnitt 5). Keine Rauschquelle, kein Zufall, kein Instrument-Nachbau. Grundton 235 Hz (Körperton der alten Snare, gemessen 235,5 / 236,2 Hz).

| Fassung | Datei | Aufbau |
|---|---|---|
| a | `hub-r13-a-2x.ogg` | Tonaler Synth-Schlag: Sinus (70 %) plus Dreieck (30 %) auf 235 Hz, Tonhöhe +35 % am Anfang, fällt mit 10 ms; dazu ein oberer Teilton bei 2,14 x (wie der dritte Fellmodus der alten Snare), halbe Ausklingzeit; leichte Sättigung (tanh). Kein Rauschen, kein heller Anteil. |
| b | `hub-r13-b-2x.ogg` | FM-Schlag: Träger auf 235 Hz (Tonhöhe +15 %, 12 ms), Modulator im unganzzahligen Verhältnis 3,41, Index fällt von 6,2 auf 0,2 (5 ms): metallisch-heller Anschlag, danach fast reiner Sinus; dazu ein Sinus-Klick bei 2,9 kHz (1 ms). Kein Rauschen. |

Geisterschlag: dieselbe Bauart, Körper-Zeitkonstante kürzer (a 21 statt 30 ms, b 19 statt 26 ms), Pegel 0,9, Dauer 0,2 s. Je zwei Durchläufe (192,00 s). Stems in `stems/hub-r13-<a|b>-<bett|schlag|bass|motiv>.ogg`.

## 2. Einzelklänge (trocken)

Quelle: `messen_r13.py` (Hüllkurve 1 ms RMS; Abfall = Zeit vom Maximum bis zum letzten Überschreiten von −20 dB; Obertonanteil = Energie außerhalb f0 ±12 %, 40 Hz bis 16 kHz; Rauschanteil nach `messen_r11.py`).

| Klang | Grundton | Abfall auf −20 dB | Rauschanteil | Obertonanteil | Schwerpunkt | Anschlag/RMS | Energie über 1,4 kHz |
|---|---|---|---|---|---|---|---|
| Snare r9-b | 235,5 Hz | 72 ms | 10,1 % | 11,9 % | 566 Hz | 16,1 dB | 6,9 % |
| Snare a | 235,3 Hz | 73 ms | 4,3 % | 0,9 % | 239 Hz | 16,8 dB | 0,0 % |
| Snare b | 235,3 Hz | 70 ms | 3,9 % | 2,3 % | 249 Hz | 16,0 dB | 0,0 % |
| Geist r9-b | 236,2 Hz | 51 ms | 16,2 % | 18,0 % | 846 Hz | 15,1 dB | 13,0 % |
| Geist a | 235,8 Hz | 47 ms | 4,3 % | 1,3 % | 240 Hz | 15,6 dB | 0,0 % |
| Geist b | 235,7 Hz | 51 ms | 4,0 % | 3,2 % | 254 Hz | 14,7 dB | 0,1 % |

Der "Rauschanteil" des Maßes ist bei einem Ton mit Tonhöhenabfall nicht null (die Linie verbreitert sich); bei a und b liegt er bei 4 bis 4,3 %, es ist keine Rauschquelle im Klang. Die Ausklingzeit ist auf die alten Stimmen abgeglichen (Abweichung a +1 / −4 ms, b −2 / 0 ms; Snare / Geist). Tonhöhenverlauf (Fenster-Messung, grob): ab 25 ms alle bei 236,9 / 234,2 Hz wie r9-b; im ersten Fenster a 261 Hz (Abfall +35 %), b 245 Hz, alt 250 Hz.

Unterschiede: a ist fast ein reiner Ton (Schwerpunkt 239 Hz, kein Anteil über 1,4 kHz). b ist im Anschlag durch die FM-Seitenbänder heller (Spitze bei 568 Hz), liegt im Einzelklang aber auch fast ganz unter 1,4 kHz: der 2,9-kHz-Klick ist nach Energie sehr klein. Im ganzen Schlag-Stem ist b hörbar heller als a (Abschnitt 3). Der alte Klang hat 6,9 / 13,0 % Energie über 1,4 kHz; beide neuen Fassungen haben deutlich weniger Höhen als r9-b.

## 3. Spur und Stem

Quelle: `messen_r13_stems.py` (trockene Spur aller 137 Snare- und Geisterschlag-Einsätze, Fenster 8192).

| Spur | Spitzen 100 bis 1000 Hz (Hz / dB) | Rauschanteil | Flachheit |
|---|---|---|---|
| r9-b | 240,8 / 384,0 / 518,9 | 18,6 % | −11,5 dB |
| r13-a | 243,2 / 562,6 / 509,6 | 6,2 % | −46,3 dB |
| r13-b | 237,5 / 584,8 / 726,0 | 30,9 % | −17,5 dB |

Die stärkste Spitze liegt in a (243,2) und b (237,5) innerhalb eines Bins (5,4 Hz) von r9-b (240,8). Der Rauschanteil 30,9 % für b ist ein Artefakt des Maßes: die dicht liegenden FM-Seitenbänder zählen als "kein Peak", obwohl keine Rauschquelle im Klang ist (wie bei Runde 12). Schlag-Stem insgesamt (Kick, Toms, Hi-Hat, Snare): Schwerpunkt r9-b 475 Hz, a 296 Hz, b 752 Hz; Energie über 1,4 kHz r9-b 0,5 %, a 0,0 %, b 1,6 %; RMS −26,2 / −26,1 / −26,2 dBFS; Kick-Spitze 50,3 Hz in allen dreien.

## 4. Abstand zur Chorfläche, Lautheit, Naht

Quelle: `bauen_r13.py`, Fenster Takte 13 bis 16. Jede Ersatzstimme ist auf den Effektivwert der ersetzten Stimme (ganze Spur) gebracht (Faktoren a Snare 0,717, Geist 0,734; b 0,650 / 0,642). Die Spitze der Schlagwerk-Gruppe bleibt dadurch (r9-b 1,3207, a 1,3207, b 1,3208), `MIX["drums"]` unverändert (0,00 dB).

| Teil | r9-b | r13-a | r13-b |
|---|---|---|---|
| Kick | −1,4 | −1,4 | −1,4 |
| Snare (inkl. Geisterschlag) | −11,5 | −11,5 | −11,5 |
| Toms | −11,7 | −11,7 | −11,7 |
| Hi-Hat | −28,9 | −28,9 | −28,9 |
| Bass | −0,7 | −0,7 | −0,7 |
| Glocke | −3,1 | −3,1 | −3,1 |
| Motiv | −5,6 | −5,6 | −5,6 |

Lautheit (Datei, Ziel r9-b −23,13): a −23,12 LUFS, b −23,12 LUFS; Nachregelung nach dem Bau +0,13 / +0,09 dB. Mittel a −23,87, b −23,91 dBFS; Spitze −6,03 / −6,07 dBFS. Naht der Doppelung: Sprung 0,00089 / 0,00084 gegen 99,9-%-Nachbar 0,0070 / 0,0284: ok. Alle Stem-Nähte ok.

## 5. Nachweis: nur Snare und Geisterschlag sind anders

Quelle: `messen_r13_stems.py`.

1. Stimmen: Im Kit sind kick, hat, tomE, tomB und alle Stoß-Klänge dieselben Objekte wie r9-b, ersetzt sind nur snare und ghost. Die Hi-Hat-Spur ist Sample für Sample gleich (Abweichung 0). Glocke, Chor, Bass, Motiv sind dieselben Objekte aus dem Zwischenspeicher.
2. Schlagwerk-Spur: Die Differenz zu r9-b ist außerhalb der Fenster [Einsatz − 10 ms, Einsatz + 0,42 s] der 137 Snare- und Geisterschlag-Einsätze genau 0. Innerhalb: größte Abweichung a 0,670, b 0,668.
3. Fertige Stems gegen r9-b (nach bester Verstärkung, Rest gegen den Stem): bett a −32,3 / b −32,6 dB, bass −36,2 / −37,4, motiv −47,1 / −48,4. Das ist Codec-Rauschen des OGG, kein Inhaltsunterschied (Boden in Runde 12 gemessen: −27 bis −45 dB für inhaltsgleiche Stems). Verstärkung −0,03 bis +0,02 dB. Schlag-Stem a −8,1, b −11,7 dB (hier ändern sich die Stimmen).
4. Prüfsummen der Roh-WAV: `wav-r13.sha256`.

## 6. Einzelproben

`einzelproben-r13/{a-snare,a-geisterschlag,b-snare,b-geisterschlag}.ogg`: vier Schläge, Kette wie im Stück (Pan Mitte, Hall Send 0,10, PS1-Kette), jede Datei auf −20 LUFS (Verstärkung a Snare −2,15, a Geist −0,35, b Snare −4,25, b Geist −2,85 dB; Spitzen −5,2 bis −3,4 dBFS). Geisterschlag mit Anschlagstärke 0,5 wie im Stück. Zum Vergleich die alten: `einzelproben-r9b/03-snare.ogg`, `04-geisterschlag.ogg`. Erzeuger `bauen_einzelproben_r13.py`.

## 7. Offen

- Bei b ist der Klick (2,9 kHz) nach Energie klein; ob der Anschlag als hell empfunden wird, entscheidet der Mensch. Wenn nicht: Klick lauter oder Index höher.
- Ob ein Snare-Schlag ohne jedes Rauschen im Beat noch als Snare lesbar ist, kann ich nicht beurteilen; a hat keinen Anteil über 1,4 kHz (Gefahr: sehr weich, tom-ähnlich neben den Toms bei 82 Hz).
- Tonhöhe im Anschlag nur per Fenster-FFT gemessen (grob).

## 8. Vorhersage (kein Hörurteil)

Ich erwarte **Fassung b**. Der Mensch hat das Rasseln beanstandet, nicht den Schlag; b behält einen hellen Anschlag (Schwerpunkt im Schlag-Stem 752 Hz gegen 475 bei r9-b, 1,6 % über 1,4 kHz gegen 0,5 %) und bleibt dadurch als Rückschlag im Beat erkennbar, ohne Rauschen. a ist leiser im Obertonbereich und nähert die Snare den Toms an (alles unter 600 Hz). Rückfall ist a, falls b zu metallisch wirkt.
Besser als zuletzt: Die Ausklingzeit ist wieder auf die ersetzte Stimme abgeglichen und diesmal auch der Geisterschlag einzeln gemessen; der Nachweis zeigt Fenster, in denen die Spur exakt 0 abweicht; zusätzlich ist der Anteil über 1,4 kHz (das Teppichband) als Maß für "Rasseln" aufgenommen. Als Nächstes: den Tonhöhenverlauf im Anschlag per Phase statt Fenster messen und den Klick von b nach Energie so einstellen, dass das Maß ihn zeigt.
