# Runde 51: drei Extreme (Issue #907)

Auftrag nach dem Urteil zu Runde 50 („Da steckt keine Action drin“): drei grob verschiedene Fassungen, jede treibt eine Achse weit hinaus. Gemessen, nicht gehört.

| Kennzahl | r50-a (Vergleich) | a Tempo | b Schlagzeug vorn | c Bass und Zerre |
|---|---|---|---|---|
| BPM (Viertel) | 120 | 157,5 (+31,2 %) | 120 | 120 |
| Takte in 64 s | 32 | 42 | 32 | 32 |
| Ereignisse je Takt (Plan) | 22,0 | 24,0 | 20,0 | 23,5 |
| Ereignisse je Sekunde (Plan) | 11,0 | 15,75 (+43 %) | 10,0 | 11,75 |
| Onsets je Takt (Audio-Detektor, Schlagwerk-Probe) | 15,5 | 14,0 | 7,0 | 8,25 |
| Energie unter 150 Hz (Stück) | 69,6 % | 68,1 % | 56,7 % (-18 %) | 71,8 % |
| Energie über 4 kHz (Stück) | 0,64 % | 0,96 % (+51 %) | 3,45 % (+442 %) | 0,056 % (-91 %) |
| Energie unter 150 Hz / über 4 kHz (Schlagwerk-Probe) | 94,1 % / 1,74 % | 90,8 % / 2,73 % | 59,4 % / 4,34 % | 83,1 % / 0,002 % |
| Lautheit (LUFS) | -23,0 | -23,0 | -23,1 | -23,0 |
| Lautheitsbereich (LRA, LU) | 2,0 | 2,0 | 2,7 (+35 %) | 3,0 (+50 %) |
| Spektraler Fluss je Sekunde (relativ) | 8,31 | 7,87 | 6,81 | 6,38 |
| Pegel Schlagwerk gegen Basis (dB) | -5 | -5 | +3 | +3 |

Hinweise zur Messung (Werkzeug `tools/audio/messen_kennzahlen.py`):

* Der Audio-Detektor (Spitzen des spektralen Flusses, Mindestabstand 35 ms) zählt dichte Muster zu niedrig (b: Plan 20 je Takt, gefunden 7). Verlässlich ist die Zahl aus dem Plan.
* Der spektrale Fluss zeigt für keine der drei Fassungen mehr als für Runde 50; er ist eine relative, auf die Frame-Summe normierte Größe und sagt nichts über den Höreindruck.
* Fassung a unterscheidet sich vom Vergleich durch das Tempo; Lautheit, LRA und Spektrum bleiben nahe an Runde 50, das ist die Absicht der Achse.

Prüfung (`pruefen_r51.py`, Ergebnis in `pruefen51.log`):

* Alle Fassungen: Länge 64,0 s, Lautheit -23,0 bis -23,1 LUFS, Spitze unter -9 dBFS, Naht ok, Basis unverändert (SHA, Mischung), Spitze am Kettenanfang 0,499, Pegel des Satzes wie vorgegeben.
* a: alle Regeln erfüllt, Knistern 0 / 0, Klicks 0.
* b: Klicks strikt 48 L / 35 R, Knistern 0,875 / 0,938 je Sekunde gegen 0,197 / 0,181, Ogg gegen Mischung 19,4 dB (Regel 25): ROT. Außerhalb der Anschlagfenster 0 Klicks und 0 Knistern.
* c: Klicks 0, Knistern strikt 8,1 / 8,2 je Sekunde: ROT. Außerhalb der Anschlagfenster 0,06 / 0,03 je Sekunde. Die Anschlagfenster (-2 bis +40 ms) decken bei Sechzehnteln fast die ganze Zeit ab.
* Die Gegenprobe mit Klick-Impuls löste bei a erst mit Amplitude 0,25 aus (bei 0,06, wie in Runde 50, nicht); sie ist darum auf 0,25 gesetzt.

Abgeleitet: Für b und c ist das Knistern-Maß der harten Schläge und der Verzerrung wegen rot; ob das hörbar als Störung gilt oder als gewollte Härte, entscheidet der Mensch.
