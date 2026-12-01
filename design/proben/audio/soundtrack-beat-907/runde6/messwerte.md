# Messwerte Runde 6 (#907): Hub-Stück aus r5-a, zwei Tempi, härterer Tonwechsel im Motiv

Gemessen, nicht gehört. Runde 5 liegt unverändert in `runde5/`. Messungen mit `tabelle.md` (`messen.py`), den Pegeln aus `bauen_r6.py` (Log) und `messen_uebergang_r6.py`.

## Dateien

| Datei | Länge | Spitze | Mittel | Lautheit | Naht Mischung (einfach / doppelt gegen 99,9-%-Nachbar) |
|---|---|---|---|---|---|
| `hub-r6-108.ogg` (108 BPM) | 106,67 s (48 Takte zu 2,222 s) | -5,8 dBFS | -24,0 dBFS | -23,8 LUFS | 0,00082 / 0,00005 gegen 0,0154 / 0,0155: ok |
| `hub-r6-112.ogg` (112 BPM) | 102,86 s (48 Takte zu 2,143 s) | -5,2 dBFS | -24,0 dBFS | -23,7 LUFS | 0,00041 / 0,00018 gegen 0,0161 / 0,0162: ok |
| `motiv-uebergang-r6.ogg` (Vergleich, 108 BPM, kein Loop) | 16,03 s | -12,3 dBFS | -27,3 dBFS | -25,4 LUFS | Ein- und Ausblenden 0,4 s / 2,5 s, Ende -84 dBFS |

Das Stück ist nicht in Tempo, Tonhöhe und Klang gestreckt: nur die Ereigniszeiten (Takt, Schritt) folgen dem Tempo, die Töne sind dieselben Erzeuger wie in r5-a (Chorbett, Chorstimme, Kick, Toms, Snare, Hats, Bass).

Naht je Stem (108 BPM, einfach / doppelt, Sprung gegen 99,9-%-Nachbar): Bett 0,00073 / 0,00028 gegen 0,0028 / 0,0026; Schlagwerk 0,00004 / 0,00006 gegen 0,0154 / 0,0155; Bass 0,00006 / 0,00006 gegen 0,0034 / 0,0034; Motiv 0,00016 / 0,00017 gegen 0,0041 / 0,0050; alle ok.

## Pegel je Teil (RMS / Spitze in dBFS, Datei im Endpegel)

| Teil | Takte | 108 Mischung | 112 Mischung | 108 Bett | 108 Schlagwerk | 108 Bass | 108 Motiv |
|---|---|---|---|---|---|---|---|
| A Raum | 1-8 | -26,8 / -14,1 | -26,7 / -14,1 | -27,6 / -14,1 | -47,0 / -17,5 | -72,0 | -35,4 / -19,6 |
| B Einsatz | 9-16 | -22,3 / -6,7 | -22,3 / -6,5 | -27,6 / -14,7 | -30,4 / -12,2 | -24,8 / -13,2 | -37,4 / -20,5 |
| C Chor und Beat | 17-24 | -23,2 / -6,9 | -23,3 / -5,2 | -33,7 / -14,5 | -30,3 / -12,4 | -24,6 / -13,2 | -35,4 / -19,8 |
| D Bass und Beat | 25-32 | -23,7 / -7,6 | -23,7 / -7,4 | -40,5 / -23,8 | -30,4 / -12,4 | -24,6 / -13,2 | -121,1 (still) |
| E Solo | 33-40 | -30,4 / -14,6 | -30,3 / -16,7 | -32,7 / -20,4 | -47,0 / -17,6 | -72,0 | -34,5 / -21,1 |
| F Voll | 41-48 | -22,3 / -5,8 | -22,2 / -6,1 | -28,0 / -14,5 | -30,4 / -12,1 | -24,8 / -13,2 | -34,7 / -19,0 |

Die leisen Teile A und E liegen 4 bis 8 dB unter den vollen Teilen (A -26,8, E -30,4 gegen B/F -22,3 dBFS RMS). Der Mittelwert der Datei (-24,0 dBFS) ist auf die ganze Länge gesetzt, nicht je Teil. Teil D: das Bett ist aus (Gain 0), der Rest im Bett-Stem (-40,5 dBFS) ist Hallschwanz und Restwert aus dem Ausblenden; im Teil D schweigt das Motiv (-121 dBFS).

Schlagwerk: die Spitze des Schlagwerk-Stems liegt bei -12,1 dBFS (Teile B bis F). Bassdrum bleibt unverändert die Spitze der Schlagwerkschicht (Pegel, Form und Anschlag wie in r5-a, nicht angefasst); Snare 0,596 wie r5-a. Motiv wie r5-a bei -11 dB gegen die Rohspur.

## Tonwechsel im Chor-Motiv (Nachtrag des Menschen: „etwas härtere Übergänge“)

Das Motiv hat kein Gleiten: jeder Ton ist eine eigene Stimme (gleicher Erzeuger, gleiche Samen), der nächste Ton setzt auf dem Schritt ein, während der vorige noch ausklingt (Überblendung). Geändert nur die Hüllkurve des Motivtons (Kosinus-Einsatz und -Ausklang); das Bett ist unverändert.

Messung an einer einzelnen Note E4 (1,4 s) nach der Vokalformung, als Verstärkungsverlauf (Hülle der Note geteilt durch die Hülle derselben Note mit 1 ms Einsatz und 3 s Halten, Glättung 8 ms; das Schweben der drei Quellen kürzt sich heraus):

| | r5-a | Runde 6 |
|---|---|---|
| Einsatz in der Hüllkurve (nominell, Kosinus) | 0,16 s | 0,06 s |
| Anstiegszeit 10 bis 90 % (gemessen) | 95 ms | 36 ms |
| Ausklang in der Hüllkurve (nominell) | 0,50 s | 0,18 s |
| Abfallzeit 90 bis 10 % (gemessen) | 295 ms | 106 ms |
| Überblendzeit am Tonwechsel (Abfall des alten Tons, 90 bis 10 %) | 295 ms | 106 ms |
| Überlappung des alten Tons mit dem neuen (ganzer Ausklang) | 500 ms | 180 ms |

Der neue Ton setzt auf dem Schritt ein (Halten bis zum Schritt, danach Ausklang); der Hall (Send 0,5 wie bei r5-a) bleibt gleich und verschmiert die Wechsel weiter, in beiden Fassungen gleich.

Knackser-Prüfung an der trockenen Frage (Spur auf Spitze 1 normiert, nach Vokalformung), größter Sprung zwischen zwei Samples:

| | in ±60 ms um die Einsätze | sonst in der Spur | 99,9-%-Nachbar der Spur |
|---|---|---|---|
| r5-a | 0,0569 | 0,0704 | 0,0438 |
| Runde 6 | 0,0471 | 0,0412 | 0,0294 |

An den Tonwechseln liegt kein Sprung über dem, was die Spur sonst hat (r5-a: unter dem Maximum außerhalb; Runde 6: 1,14-faches des Maximums außerhalb der Einsatzfenster, 0,047 der Spitze). Im Motiv-Stem der Datei (nach Hall und Skalierung, Vollaussteuerung 1,0): größter Sprung um die Einsätze 0,0057, sonst 0,0060, 99,9-%-Nachbar 0,0045. Das ist kein Hinweis auf einen Knackser.

`motiv-uebergang-r6.ogg`: Takte 1-2 die Frage (E G Fis E H) mit Einsatz und Ausklang wie r5-a, Takte 4-5 dieselbe Frage mit dem neuen Übergang; darunter dasselbe Bett (Ausschnitt aus Teil B), kein Schlagwerk. Beide Fassungen sind mit demselben Faktor skaliert (kein Pegelunterschied durch das Normieren), die Vokalformung steht an der Stelle des Stücks (Takte 9-14).

## Zeitabhängige Hüllkurven, die nicht mit dem Tempo mitgehen (Sekunden, nicht Schritte)

Chorbett Einsatz 1,6 s / Ausklang 1,8 s; Motivstimme 0,06 s / 0,18 s (Runde 6; r5-a 0,16 / 0,5 s); Glocke 7 s; Abfall von Kick, Toms, Snare, Hats; Vibrato (Hz); Hallschwanz 4 s; Zeitversatz der Hats und Toms (Jitter 1,5 ms). Bei 112 gegen 108 BPM sind Tonlängen des Motivs (in Schritten) um 3,6 % kürzer, die Hüllen in Sekunden gleich: die Töne klingen nach 112 BPM dichter aufeinander, die Bettflächen und Glocke ragen relativ weiter in den nächsten Takt.
