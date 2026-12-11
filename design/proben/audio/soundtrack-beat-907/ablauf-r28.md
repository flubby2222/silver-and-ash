# Runde 28 – Kampf-Stück (Issue #907)

Auftrag des Menschen: verzerrter Bass, harte Drums, E-Gitarre Richtung Metal; drei Tempi (120, 140, 160 BPM); Fläche hinten wie in r27-3-c.

**Aufbau (32 Takte, in allen Tempi gleich):** Untergrund ist die Chorfläche r25-1 (Cm, Ab/C, Fm/C, Cm, Eb, Bb, Cm), je Tempo neu gerendert.
| Takte | Teil | Was spielt |
|---|---|---|
| 1-4 | A | nur Fläche |
| 5-8 | B Einsatz | Gitarre, gedämpfte Achtel auf C, offener Akkord in Takt 6 und 8; Kick und Bass ab Takt 7 |
| 9-16 | C Riff 1 | Gitarre im Gleichschritt mit Kick und Bass, Snare auf 2 und 4, Hi-Hat Achtel, Tom-Fülle in Takt 16 |
| 17-20 | D Gitarre allein | langsamer Lauf (C Es G F B As), Drums und Bass schweigen, Tom-Wirbel Takt 20 |
| 21-28 | E Riff 2 | doppelte Bassdrum, Hi-Hat nur Viertel, Gitarre dichter, Eb und Bb, Fülle in Takt 24 und 28 |
| 29-32 | F Ausklang | alles blendet aus, Fläche bleibt |

**Klänge (`klang_r28.py`, nur Synthese):** Gitarre = additive Saite (Teiltöne, nach oben schneller abfallend, Anschlagsposition als Kamm), Kraftakkord aus Grundton, Quinte, Oktave, zwei tanh-Verzerrerstufen mit Hochpass dazwischen, Gehäuse-Kette (Hochpass 75 Hz, zweimal Tiefpass 3,4 bis 4 kHz, Präsenzband 2,2 kHz), gedämpft = kurzer Abfall plus Vor-Tiefpass; Lauf mit leichtem Vibrato. Bass = Sägezahn bis 2,4 kHz plus Sinus, tanh, Tiefpass, unverzerrter Sinus darunter. Kick = 170 auf 52 Hz, kurz, Klick 3,5 kHz. Snare = 200-Hz-Körper, Rauschband 1,4 bis 8 kHz, Klick. Keine Samples; Cymatics-Ordner wurde nicht gelesen.
**Pipeline:** Gitarre im Motiv-Platz (Hochpass 90 Hz, Kompressor, Hall-Send 0,18), Kalibrierung gegen die Fläche im Fenster (Kick -1,4, Bass -0,7, Gitarre -3,0 dB), Fläche danach 5,7 dB leiser, Lautheit -23,1 LUFS wie r15-c.
**Unterschied der Tempi:** nur die Taktlänge (2,0 / 1,714 / 1,5 s); Noten, Muster, Pegel gleich.
**Besser als zuletzt:** Das Verhältnis Fläche zu Beat wurde diesmal am Stem gemessen und vor dem Bau nachgestellt (Testbau, ein Neubau) statt erst nach dem Hörurteil. **Als Nächstes:** Hi-Hat ist sehr leise (ca. -31 dB zur Fläche), Gitarre klingt vermutlich eher mittig als massiv; wenn der Mensch mehr Wucht will, Gitarrenpegel und Verzerrung getrennt anheben.
