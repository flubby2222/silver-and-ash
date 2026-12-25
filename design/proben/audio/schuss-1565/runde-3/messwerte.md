# Gewehr Runde 3: A4 (Issue #1565)

Urteil zu Runde 2: „A2 ist besser aber ein wenig dumpf für einen schuss“. A4 ist A2 mit mehr Höhen im Knall: Aufbau, Länge
und Lautheit gleich, weiter ein einziger Knall. **Vorläufig: A4 hat noch niemand gehört.** Alle Werte sind gemessen.

Bauen: `python design/proben/audio/schuss-1565/runde-3/bauen.py` (Prüfsumme in `wav.sha256`).

Anteil an der gesamten Energie in dB (näher an 0 = mehr davon), `tools/audio/klanganalyse.py`:

| Klang | über 3 kHz | 1–3 kHz | unter 300 Hz | Anschlag über 4 kHz | Wiederanstiege |
|---|---|---|---|---|---|
| Gewehr A2 | −23,1 | −16,9 | −0,3 | −8,1 | 0 |
| **Gewehr A4** | **−12,5** | **−12,7** | **−0,8** | **−4,2** | **0** |
| Pistole (`p1-schuss-1`, `-2`) | −9,4 / −10,0 | −2,8 | | −23,3 | |
| Donnerbüchse A | −21,0 | | | −14,6 | |

A4: 0,48 s, Spitze −1,5 dBFS, lauteste 100 ms −10,0 (wie A2), nach 0,30 s 40 dB unter der Spitze.

Beim Anteil über 3 kHz liegt A4 zwischen Pistole und Donnerbüchse A, näher an der Pistole. Von der Donnerbüchse ist A4 damit
weiter weg als A2 (A2 und Donnerbüchse: 2,1 dB, A4 und Donnerbüchse: 8,5 dB).
