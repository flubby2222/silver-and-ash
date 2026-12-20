# Kistenklänge · Astra · #1310

## Runde 6

Die Freischaltung antwortet bei **6,100 s** auf die B2-Fanfare. Bis Tick 366 bleiben Lauf, Schläge und Fanfare samplegenau erhalten. Danach klingen A5 und der letzte Stufenschlag weiter aus.

| Fassung | Klangidee | Allein | Im Bild |
|---|---|---|---|
| F1 · Antwort | C4, E4 und A4 steigen mit weichem Anschlag zum Grundton auf, eine Oktave unter dem Ende der Fanfare. | [WAV](r6-frei-f1.wav) | [Clip](clips/r6_front_stufe5_vampiric_f1.mp4) |
| F2 · Aufgehen | Ein gefilterter Luftschwall öffnet sich und mündet in einen einzelnen runden A5-Ton. | [WAV](r6-frei-f2.wav) | [Clip](clips/r6_front_stufe5_vampiric_f2.mp4) |
| F3 · Abfallen | Hinter dem Motiv aus F1 deuten sechs kurze, bei 320 Hz tiefpassgefilterte Geräusche mit höchstens −35 dBFS das Abfallen im Bild an. | [WAV](r6-frei-f3.wav) | [Clip](clips/r6_front_stufe5_vampiric_f3.mp4) |

Der alte Splitterklang aus `fracture(True)` kombiniert acht Plattenanschläge mit unharmonischen Teiltönen beim 2,39- und 4,18-Fachen der Grundfrequenz. Der Anstieg in 0,7 ms und die Rauschimpulse um 4,1 kHz können den metallischen Eindruck verstärken. Die neuen Töne verwenden nur den Grundton und die zweite und dritte Harmonische.

In PowerShell erzeugt `python -B bauen.py --runde 6` alle drei Proben. `--runde 5` erhält die frühere Fassung mit Splittern. Die neuen MP4s verwenden verlustfreies ALAC, damit ihr Ton exakt der jeweiligen WAV entspricht. Bei fehlender ALAC-Unterstützung stehen die vollständigen Abläufe als [F1](r6-ablauf-5-fund-vampiric-f1.wav), [F2](r6-ablauf-5-fund-vampiric-f2.wav) und [F3](r6-ablauf-5-fund-vampiric-f3.wav) bereit.

Die [Messwerte](messwerte.md#runde-6) belegen den Vergleich mit B2. Ich habe nichts abgespielt. Welche Antwort am deutlichsten eine Freischaltung vermittelt, bleibt der Hörprobe überlassen.

## Runde 5

**Woher könnte das Tropfen kommen?** Die Fanfare B in `runde4.endings()` hatte kein Delay. Die tiefere Oktavstimme brachte beim letzten A5 das zuvor gespielte A4 zurück. Außerdem mischte `bauen.py` mit `glint()` sechs schmale Rauschimpulse über den Fund. Sie beginnen 0, 150, 400, 817, 1333 und 1550 ms nach dem Fund. Gerade die letzten drei könnten wie einzelne Tropfen nach der Fanfare wirken. Welche Stelle gemeint war, bleibt ohne Hörvergleich offen.

Alle drei Fassungen spielen E4, A4, C5 und A5 jeweils einmal mit den bisherigen Einsätzen. Die Oktavstimme entfällt. Kürzere Übergänge und ein glatter, exponentieller Ausklang des A5 ersetzen die überlappenden langen Ausklänge. Die Einzeldateien enthalten jeweils auch die gewählte Begleitung.

| Fassung | Begleitung | Fund allein | Vampiric |
|---|---|---|---|
| B1 | sechs ursprüngliche Funkelimpulse | [WAV](r5-fund-b1.wav) | [Clip](clips/r5_front_stufe5_vampiric_b1.mp4) |
| B2 | keine, nur die Fanfare | [WAV](r5-fund-b2.wav) | [Clip](clips/r5_front_stufe5_vampiric_b2.mp4) |
| B3 | ein weicher Rauschschimmer mit durchgehender Hüllkurve | [WAV](r5-fund-b3.wav) | [Clip](clips/r5_front_stufe5_vampiric_b3.mp4) |

Beim Vergleich von B1 mit B2 lässt sich das Funkeln isolieren. [Common B1](clips/r5_front_stufe1_common_b1.mp4) zeigt es ohne Scherben. Die Vampiric-WAVs stimmen bis zum Fund bei Tick 316 samplegenau mit Runde 4 B überein. Lauf, Schläge und Scherben bleiben unverändert.

In PowerShell erzeugt `python -B bauen.py --runde 5` die Probe aus den Syntheseskripten und den Bildspuren von Runde 4. `python -B pegel.py 5` erneuert die [Messwerte](messwerte.md). Der höchste True Peak beträgt −12,48 dBTP. Ich habe nichts abgespielt.

## Runde 4

### Drei Schlüsse zum Vergleichen

Die drei Vampiric-Mischungen sind bis Tick 316 (5,267 s) identisch. Der Fundklang setzt 26 Ticks nach dem letzten Schlag ein, wenn das Stück schwebt.

- **A · [Clip](clips/r4_front_stufe5_vampiric_a.mp4) · [Einzelklang](r4-fund-a.wav)** Ein heller a-Moll-Akkord öffnet sich von der tiefen Saite zur hohen Oktave und klingt gut zwei Sekunden aus.
- **B · [Clip](clips/r4_front_stufe5_vampiric_b.mp4) · [Einzelklang](r4-fund-b.wav)** Eine kurze Fanfare steigt über E4, A4 und C5 nach A5 und greift das letzte Sechzehntelraster auf.
- **C · [Clip](clips/r4_front_stufe5_vampiric_c.mp4) · [Einzelklang](r4-fund-c.wav)** Über einem tiefen, weich absinkenden Schlag auf A schwebt ein heller Schimmer aus leicht gegeneinander verstimmten Tönen.

Die Abläufe ohne Buchstaben verwenden A, ebenso [Common](clips/r4_front_stufe1_common_a.mp4) und [Epic](clips/r4_front_stufe3_epic_a.mp4). Das ist eine Zuordnung für den Vergleich, die Auswahl bleibt offen.

### Beschleunigung

Im [Unterbau allein](r4-unterbau-5-vampiric.wav) verkürzt sich ein Sechzehntel von 82,2 auf 60 ms. Jeder Abschnitt umfasst einen Takt und endet mit dem nächsten Stufenschlag. Die BPM beziehen sich auf Viertel.

| Bis zum Schlag | Tick | Takt | BPM | Hinzu kommt |
|---|---:|---|---:|---|
| Common | 74 | 15/16 | 182,43 | gezupfter Bass in durchlaufenden Sechzehnteln |
| Rare | 128 | 12/16 | 200 | tiefe Trommel auf den Zwischenzeiten |
| Epic | 182 | 13/16 | 216,67 | aufsteigende Gegenstimme in Dreiergruppen |
| Legendary | 236 | 14/16 | 233,33 | leise Eisenplatte zwischen den Sechzehnteln |
| Vampiric | 290 | 15/16 | 250 | Wirbel über den letzten sechs Sechzehnteln |

Die fünf weichen Schläge aus Runde 3 bleiben unverändert bei −13 dBFS. Der Unterbau erreicht −21 dBFS, der Fundklang −16 dBFS. Der höchste True Peak der Abläufe und Clips liegt bei −12,39 dBTP gegenüber −12,30 dBTP in Runde 3. Keine Sättigung, kein Limiter.

In PowerShell erzeugt `python -B bauen.py --runde 4` alle Dateien mit dem Bildmaterial aus Runde 2. `python -B pegel.py 4` erneuert [Messwerte](messwerte.md) und [Spektrogramm](r4-spektrum.png). Ich habe nichts abgespielt. Ob der Lauf genügend antreibt, alle Stimmen unterscheidbar bleiben und welcher Abschluss am besten zum Schweben passt, kann nur die Hörprobe klären.

## Runde 3

Im [Vampiric-Clip](clips/r3_r5_front_stufe5_vampiric_schwarz.mp4) läuft die Begleitung durch alle fünf Stufen. Zum Gegenhören gibt es den [Unterbau allein](r3-unterbau-5-vampiric.wav), die [Tonfolge allein](r3-tonfolge.wav) sowie die kürzeren Clips [Common](clips/r3_r5_front_stufe1_common.mp4) und [Epic](clips/r3_r5_front_stufe3_epic.mp4).

**Warum Runde 2 hart wirken konnte.** Die Mischung blieb selbst bei Vampiric unter 0,422 von 1,0. Beim Nachrechnen entsprachen alle WAV-Samples der Rundung auf 16 Bit. Auch nach AAC gab es keinen Anschlag. Die Zwischenklänge endeten bereits vor dem nächsten Schlag. Der lauteste 50-ms-Abschnitt bei Vampiric begann bei 4,835 s, lange vor Schimmer und Scherben. Die wahrscheinliche Ursache liegt im Klang selbst. Runde 2 sättigte erst den Stein und dann den gesamten Schlag mit tanh. Die zweite Sättigung nahm über die Stufen zu. Dazu kamen 1,6 ms Einschwingzeit und bei A5 ein kräftiger Teilton um 4074 Hz.

| True Peak in dBTP | Runde 2 | Runde 3 |
|---|---:|---:|
| Common WAV und Clip | −11,00 / −11,01 | −12,99 / −12,99 |
| Rare WAV | −9,99 | −12,30 |
| Epic WAV und Clip | −9,00 / −8,99 | −12,30 / −12,30 |
| Legendary WAV | −8,00 | −12,30 |
| Vampiric WAV und Clip | −7,49 / −7,49 | −12,30 / −12,30 |
| Tonfolge | −7,49 | −12,99 |

Die Schläge schwingen jetzt über 23 ms ein, ohne Sättigung oder Limiter. Alle fünf erreichen −13 dBFS. C5, E5, F5, Gis5 und A5 behalten ihre Reibung bis zum Fund. Dort öffnet sich die tiefere Saite. Der höchste Metallteilton entfällt. Beim Vampiric-Schlag sank der RMS-Pegel der ersten 200 ms hinter zwei 3-kHz-Hochpässen von −26,5 auf −58,1 dBFS. Funkeln und Scherben bleiben bei −29 und −19 dBFS.

**166⅔ BPM im 5/8-Takt.** Fünf Achtel à 180 ms ergeben genau 54 Spielticks. Der Auftakt führt zum ersten Taktanfang bei Tick 74. Gedämpfte Saite, Holz und Trommel betonen die Gruppierung 3+2. Pro Stufe kommt ein weiterer Sechzehntelimpuls hinzu. Für jede Fundstufe beginnt die separate Spur bei Tick 0 und endet weich auf dem Fundtick. Ihre Spitze liegt 11 dB unter den Schlägen.

In PowerShell erzeugt `python -B bauen.py --runde 3` die Probe mit den Bildspuren der vorhandenen Runde-2-Clips. `python -B pegel.py` erneuert die [Messwerte](messwerte.md) und das [Spektrogramm](r3-spektrum.png). Ich habe nichts abgespielt. Offen bleiben die wahrgenommene Härte, der Druck des Rhythmus und mögliche Verzerrungen in der Wiedergabekette.

## Runde 2

Die [Tonfolge](r2-tonfolge.wav) enthält nur die fünf Schläge im Abstand von 54 Ticks (0,9 s). Im [Vampiric-Clip](clips/r2_r5_front_stufe5_vampiric_schwarz.mp4) kommt der ganze Ablauf dazu. Zum Vergleich enden [Common](clips/r2_r5_front_stufe1_common.mp4) und [Epic](clips/r2_r5_front_stufe3_epic.mp4) bereits auf dem ersten und dritten Ton.

Die eigene Folge steht in **harmonischem a-Moll**. Die Halbtonschritte E–F und Gis–A sollen den Zug nach oben verstärken. Über dem Stein und dem tiefen Puls aus Runde 1 schwingt jetzt eine angeschlagene Eisenplatte. Ihre leicht gespreizten Obertöne halten von Stufe zu Stufe länger an.

| Fund | Tick | Ton | Hz | Schwerpunkt des Schlussklangs |
|---|---:|---|---:|---:|
| Common | 74 | C5 | 523,25 | 808 Hz |
| Rare | 128 | E5 | 659,26 | 928 Hz |
| Epic | 182 | F5 | 698,46 | 1042 Hz |
| Legendary | 236 | Gis5 | 830,61 | 1434 Hz |
| Vampiric | 290 | A5 | 880,00 | 1786 Hz |

Auf dem Weg zum Fund reibt sich der Hauptton mit einem leisen Ton einen Halbton darüber. Die Platte wird vor dem nächsten Schlag abgedämpft. Beim Fund entfällt die Reibung und eine tiefere Saite schwingt mit. So endet Common mit der kleinen Terz A–C, Legendary mit E–Gis und Vampiric mit der Oktave A–A. Die fünf einzelnen Schlagdateien enthalten jeweils diesen Schluss. Die Scherben sind um 9 dB zurückgenommen und in den Höhen gedämpft, das Funkeln um 5 dB abgesenkt.

In PowerShell erzeugt `python -B bauen.py --runde 2` die neuen Dateien. `python -B messen.py 2` aktualisiert die Messung und das [Spektrogramm](r2-spektrum.png). Für Runde 1 gilt `--runde 1` oder der Aufruf ohne Schalter.

Ich habe nichts abgespielt. Tonhöhen, Einsatzzeiten, Pegel und Spektren sind geprüft. Ob die Reibung Spannung erzeugt, die kurzen Abläufe geschlossen wirken und die Scherben genug Platz lassen, muss die Hörprobe zeigen.

## Runde 1

Im [Vampiric-Clip](clips/r5_front_stufe5_vampiric_schwarz.mp4) steckt der ganze Bogen. Der Deckel schlägt mit hohlen Brettern und einem kurzen Eisenklang auf. Über den wechselnden Gegenständen streicht ein trockenes Rascheln. Dann soll es wirken, als würde unter der Truhe etwas lebendig.

Der Audiodesigner steigert den Schlag auf den Beschlag bis zur dunklen Glocke. Hier bleibt das Eisen am Deckel. Die Stufen beginnen mit einem kurzen Steinbruchgeräusch. Bei Rare tritt der tiefe Druck hervor, bei Epic wird der Stein rau, bei Legendary vibriert er länger. Bei Vampiric bleibt ein verzerrter Puls mit 68 Hz stehen. Der Schwerpunkt fällt von 1519 auf 751 Hz, während der RMS-Pegel um 8 dB steigt. Selbst die letzte Spitze bleibt 3 dB unter den beiden gemessenen Waffentreffern.

Die Schläge liegen auf Tick 74, 128, 182, 236 und 290 bei 60 Hz. Die einzelne Blitzfolge zeigt alle 45 Wechsel von Vampiric ab dem ersten Blitz. Die kürzeren Abläufe berechnen ihre eigenen Abstände ab Tick 12. Nach dem letzten Schlag verstreichen 26 Ticks bis zum leisen, körnigen Schimmer. Nur Vampiric zeigt einen neuen Fund. Dort brechen ab Tick 366 große, einzeln nachschwingende Scherben ab.

## Nachbauen

In Windows PowerShell 5.1 im Probeordner `python -B bauen.py` ausführen. Benötigt Python 3, das enthaltene Projektmodul `tools/audio/synth.py`, ffmpeg und ffprobe. Standardmäßig kommen die R5-Clips aus dem benachbarten Worktree anim-1309. Ein anderer Clipordner kann als erstes Argument folgen. `python -B messen.py` erneuert nur [Messwerte](messwerte.md) und [Spektrogramm](spektrum.png).

Die WAVs entsprechen den Spielgeräuschen unter `assets/audio/` (PCM mono, 16 Bit, 44,1 kHz). Geprüft wurden Signalwerte, Spektrogramm und Spurlängen. Ich kann die Probe nicht hören und habe nichts abgespielt. Offen bleibt besonders, ob Rare und Common auch auf kleinen Lautsprechern klar auseinanderliegen und ob die Scherben dem letzten Schlag zu viel Aufmerksamkeit nehmen.
