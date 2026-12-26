# Nachtwache C1 · Synkopen

Ich habe Solo und Mischung vollständig abgehört. Die Eins und die Und nach zwei sind sofort greifbar. In der zweiten Takthälfte schiebt die Kick die Zupfer an, der zweite Takt lässt am Ende Luft. Im tiefen Abschnitt um 0:32 wirkt die Lücke nach der Eins etwas lang.

Ich bevorzuge C1. Die Kick lässt dem Zupfer mehr Raum, und der wiederkehrende Akzent auf 2 und ist leicht mitzuklopfen.

## Schlagmuster

Gezählt wird je Viertel „1 e und a“. In allen 16 Taktpaaren gilt dieselbe Kickfigur. Nur ihre Positionen und Anschlagstärken unterscheiden sich von B4. 48 von 128 Vierteln tragen eine Kick, zuvor alle 128. Klangquellen, Chor, Noten, Luftstöße, Panorama und Zielpegel bleiben wie in B4.

| Takte | Kick |
|---|---|
| 1, 3, 5 … 31 | 1 · 2 und · 3 und · 4 e |
| 2, 4, 6 … 32 | 1 · 2 und · 3 · 3 a |

Der zweite Schlagklang ist der Luftstoß aus B4. In jedem Takt liegt er auf 1 und · 2 · 2 und · 3 · 3 und · 4 · 4 und. In den Takten 3, 4, 7 und 8 jedes Achtblocks kommen 2 e · 2 a · 4 e dazu. Die stärksten Luftstöße liegen auf den vier Und-Zählzeiten.

## Prüfung nach OGG-Dekodierung

120 BPM, 4/4, 32 Takte à 2 Sekunden, Stereo 44.100 Hz. Die Basis läuft bei 60 BPM positionsgleich weiter. Ein Einstieg ist an jeder Taktgrenze möglich. Beide Hälften beginnen auf der Eins, die Ausklänge bleiben im Takt. Alle 32 Schnittstellen gemessen, größter absoluter Samplewert direkt am Schnitt 0,000664. Beim Abhören einzelner Ein- und Ausstiege in beiden Takthälften und über die Naht höre ich keinen abgeschnittenen Ton, kein Klicken und kein Knistern. Kein Test im Spiel.

| Spur | Sekunden | LUFS | Spitze dBFS | Sprung an der Naht |
|---|---:|---:|---:|---:|
| Basis | 64 | −22,5 | −10,574 | 0,000505 |
| Solo | 64 | −27,4 | −12,607 | 0,000669 |
| Mischung | 64 | −23,0 | −9,898 | 0,001316 |

Abstand 4,9 LU, gemeinsame Absenkung der Mischung 1,6 dB. Seite zu Mitte solo −19,17 dB. Kein Kanal überschreitet die Impulsgrenze von 0,09 für die absolute zweite Differenz. Der Test kann leises Knistern nicht sicher ausschließen.

Neubau im Repository mit `python -B design/proben/audio/soundtrack-beat-907/codex-c1/bauen.py`. Python-Standardbibliothek, lokale Synthesemodule, ffmpeg und die vorhandene Katakomben-Basis genügen.