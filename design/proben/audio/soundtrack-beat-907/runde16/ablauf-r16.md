# Hörprobe Runde 16 (Issue #907): Tick (r15-c) etwas lauter, zwei Stufen

Urteil des Menschen zu Runde 15: „c ist es, aber bitte ein ticken lauter“. Lesart der Leitung (nicht nachgefragt): nur der Ersatzklang (Snare und Geisterschlag der Fassung c) wird lauter, nicht das ganze Stück. Runde 15 liegt in `runde15/`. Gebaut mit `bauen_r16.py` (nutzt `bauen_r15.py`).

Geändert gegenüber r15-c ist nur der Pegel der beiden Tick-Stimmen im Kit; Klang, Länge (40 / 30 ms), Grundton 235 Hz, Noten, Kit der übrigen Stimmen, Mischkette und die Lautheit (-23.10 LUFS des Vergleichsstücks) sind gleich.

| Datei | Änderung gegenüber r15-c |
|---|---|
| `hub-r16-a-2x.ogg` | Snare und Geisterschlag +2 dB (Abgleich-Trimm -4 statt -6 dB gegen den Effektivwert der alten Stimme) |
| `hub-r16-b-2x.ogg` | Snare und Geisterschlag +4 dB (Trimm -2 dB) |

Vergleichsstück: `runde15/hub-r15-c-2x.ogg`.

## Pegel des Ticks (Fensterpegel der Snare-Spur, Snare plus Geisterschlag, nach Pan und Hall, vor der PS1-Kette, Takt-Fenster wie Regel 19)

| Stück | Snare-Spur dBFS | Abstand zur Chorfläche dB | Abstand Toms zur Chorfläche | Kick zur Chorfläche |
|---|---|---|---|---|
| r9-b (alte Snare, nur zum Vergleich) | -34.6 | -11.5 | -11.7 | -1.4 |
| r15-c (Nachbau, Trimm -6) | -40.6 | -17.5 | -11.7 | -1.4 |
| r16-a (+2 dB) | -38.6 | -15.5 | -11.7 | -1.4 |
| r16-b (+4 dB) | -36.6 | -13.5 | -11.7 | -1.4 |

Chorfläche bei allen -23.1 dBFS; alle übrigen Spuren (Kick, Toms, Hi-Hat, Bass, Glocke, Motiv) haben in allen Stücken denselben Fensterpegel. Der Tick wird in beiden Stufen genau um die angesetzten 2 und 4 dB lauter (Messung der Einheiten, nicht Hörurteil). Er bleibt in beiden Stufen 13.5 bis 15.5 dB unter dem Bett und liegt damit weiter unter der alten Snare von r9-b (-11.5 dB). Regel 19 (2) (Schlagwerk steht nicht vor dem Bett) ist in keiner Stufe berührt: Kein Tick-Pegel liegt über dem des Bettes; der Kick liegt mit -1.4 dB unter der Fläche wie zuvor und wird nicht verändert. Die Stufe b nähert den Tick den Toms bis auf 1.8 dB an (Toms -11.7, Tick -13.5).

Die Lautheitsnachregelung der ganzen Stücke ist jeweils -0.01 dB (a) und -0.02 dB (b); der Pegel des Ticks im fertigen Stück liegt also um diesen Betrag niedriger als in der Tabelle (Tabelle vor Nachregelung). Der Pegel des Ticks allein im fertigen Stück wurde nicht getrennt gerendert.

## Wirkung auf Kette und Stück

| Stück | Lautheit LUFS | Spitze dBFS | Naht | Schlagwerk-Kompressor (höchstens / 95 % / Mittel dB) | Trimm Schlagwerk dB | Bett-Duck (höchstens / 95 % / Mittel dB, Anteil Zeit) |
|---|---|---|---|---|---|---|
| r15-c (Datei) | -23.10 | -6.35 | ok | 3.5 / 2.5 / 1.8 | +1.52 | 3.8 / 0.3 / 1.2, 4 % |
| r16-a | -23.09 | -6.37 | ok (Sprung 0.00106 und 0.00202) | 3.5 / 2.5 / 1.8 | +1.49 | 3.8 / 0.5 / 1.3, 5 % |
| r16-b | -23.09 | -6.45 | ok (Sprung 0.00104 und 0.00201) | 3.5 / 2.5 / 1.8 | +1.46 | 3.8 / 0.7 / 1.3, 6 % |

(Bett-Duck und Schlagwerk-Kompressor von r15-c aus dem Nachbau `c0`, der gleich gebaut wurde.) Der Schlagwerk-Kompressor ändert sich nicht, weil der Kick ihn bestimmt; der Tick liegt weit darunter. Der Bett-Duck wird häufiger: mit lauterem Tick überschreiten mehr Einsätze die Schwelle (Anteil der Zeit 4, 5, 6 %, 95-%-Wert 0.3, 0.5, 0.7 dB); der Höchstwert bleibt 3.8 dB (kommt von den Toms). Der Bass-Duck (Kick) bleibt unverändert. Endpegel der Stems, RMS dBFS: Bett -27.2 / -27.3, Schlagwerk -29.6 / -29.5 (a / b; Nachbau c0: -27.2 und -29.6). Bänder und Korrelation siehe `messwerte.md`.

## Offene Punkte

- Nur gemessen, nicht gehört. Wie viel „ein ticken“ ist, wurde nicht gefragt; darum zwei Stufen.
- Der Nachbau `c0` ist nicht bitgleich mit `runde15/hub-r15-c-2x.ogg`: Lautheit -23.09 gegen -23.10 LUFS, Spitze -6.35 dBFS gleich, aber der Unterschied der Signale beträgt -35 dB gegen das Stück (größte Abweichung 0.03 Vollaussteuerung). Ursache nicht untersucht (der Zwischenspeicher wurde neu erzeugt). a und b sind mit demselben Zwischenspeicher gebaut wie `c0`; der Vergleich a, b gegen `c0` ist also der sauberste, gegen die Datei r15-c gilt der Unterschied von -35 dB zusätzlich.
- Befund aus Runde 15: In `bauen_r15.py` setzte die Schleife `B8.MIX0.update(R.MIX)` vor jedem Stück, obwohl `R.MIX` schon durch das vorige Stück verschoben war. Nach dem Code (nicht durch Nachbau gemessen) trugen dadurch die jeweils zweiten und dritten Stücke eines Laufs (r15-b, r15-d, r15-ohne) die Pegelstufen von r9-b doppelt. Richtig gebaut waren r15-a und r15-c (je erstes Stück ihres Laufs). `bauen_r16.py` setzt `MIX0` nur einmal; die Stücke aus Runde 16 sind richtig. Auswirkung auf das Urteil: Der Mensch hat c gewählt, das richtig gebaut war; die Urteile über b, d und ohne beruhen aber auf falsch gemischten Stücken.
