# Hub-Stück (#907), Runde 12: nur die Toms durch einen anderen synthetischen Trommelklang ersetzt

Ausgangspunkt ist r9-b. Urteil des Menschen zu Runde 11: "Sollte nur die Drum ersetzen....", auf Nachfrage "Nur die Toms"; dazu der Nachtrag "nicht mit einem literal instrument. Einfach ein anderes synthetisches sample" und "selber pitch". Keine Fassung aus Runde 11 war angenommen; das Pizzicato ist verworfen. Offen und von mir nicht gedeutet: wie "Nur die Toms" zum früheren "das Rasseln des Schlagwerks gefällt mir nicht" steht. Snare, Ghost und Hi-Hat sind unverändert wie in r9-b.

Ich habe nicht gehört, was ich gebaut habe. Alles hier ist Aufbau und Messung.

## 1. Die beiden Fassungen

Beide ersetzen nur Tom E (82,4 Hz) und Tom B (61,8 Hz), gleicher Rhythmus, gleiche Einsatzzeiten, Anschlagstärken, Samen und Jitter (`bauen_r12.py`, nutzt `bauen_r11.drums_neu`). Ein Klang ist kein Instrument-Nachbau, sondern ein elektronischer Tom aus Sinus und Hüllkurve. Keine Rauschquelle, kein Zufall.

| Fassung | Datei | Ersatz-Tom |
|---|---|---|
| a | `hub-r12-a-2x.ogg` | Sinus-Tom (Art Drumcomputer): ein Sinus mit dem Tonhöhenabfall der alten Toms (+8 % am Anfang, Zeitkonstante 30 ms), ein einziger Abfall, leichte Sättigung (tanh) |
| b | `hub-r12-b-2x.ogg` | FM-Tom: Träger auf dem Grundton (gleicher Tonhöhenabfall), Modulator im Verhältnis 2,76, Modulationsindex fällt von 3,15 auf 0,15 (Zeitkonstante 18 ms): heller, metallischer Anschlag, der in einen fast reinen Sinus ausklingt |

Je zwei Durchläufe (192,00 s). Einzel-Stems in `stems/hub-r12-<a|b>-<bett|schlag|bass|motiv>.ogg`.

Worin sich jeder vom r9-b-Tom unterscheidet (Quelle `messen_r12_toms.py`, trockener Einzelklang; Tom E / Tom B):

- a: Der r9-b-Tom ist ein Fell (Grundton plus Teiltöne 1,82 / 2,75 / 3,66 / 5,67, zwei Abfallstufen, Rauschklick). a hat nur den Grundton: Obertonanteil 0,3 / 1,8 % statt 14,1 / 14,1 %, Schwerpunkt 254 / 208 Hz (231 / 230), Anschlag/RMS 16,0 / 16,6 dB (20,7 / 21,7), kein Klick.
- b: Der Grundton wird durch Seitenbänder (Modulator 2,76) im Anschlag aufgehellt: Schwerpunkt 320 / 242 Hz, Obertonanteil 2,5 / 3,8 %, die Seitenbänder liegen bei 145,5 / 310,8 Hz (Tom E) und 109,3 / 233,4 Hz (Tom B), also nicht auf den Teiltönen des Fells (150,1 / 226,9 Hz). Danach fast reiner Sinus. Maximum der Hüllkurve erst bei 5 / 6 ms (alt 1 / 2 ms): weicherer Einsatz.

## 2. Tonhöhe, Ausklingzeit, Rauschanteil je Einzelklang

Quelle: `messen_r12_toms.py` (Hüllkurve 1 ms RMS; Abfall = Zeit vom Maximum bis zum letzten Überschreiten von −20 dB; Obertonanteil = Energie außerhalb f0 ±12 %, 40 Hz bis 16 kHz; Rauschanteil nach `messen_r11.py`).

| Klang | Grundton | Verlauf der Spitze nahe f0 (0-25 / 25-60 / 60-150 / 150-300 ms) | Abfall auf −20 dB | Rauschanteil | Obertonanteil |
|---|---|---|---|---|---|
| Tom E r9-b | 82,4 Hz | 91,5 / 83,4 / 83,4 / 83,4 | 116 ms | 2,4 % | 14,1 % |
| Tom E a | 82,6 Hz | 86,1 / 83,4 / 83,4 / 83,4 | 115 ms | 3,0 % | 0,3 % |
| Tom E b | 82,5 Hz | 118,4 / 83,4 / 83,4 / 83,4 | 112 ms | 3,8 % | 2,5 % |
| Tom B r9-b | 61,8 Hz | 61,9 / 64,6 / 61,9 / 61,9 | 98 ms | 3,5 % | 14,1 % |
| Tom B a | 62,0 Hz | 64,6 / 61,9 / 61,9 / 61,9 | 97 ms | 2,8 % | 1,8 % |
| Tom B b | 61,9 Hz | 88,8 / 64,6 / 61,9 / 61,9 | 102 ms | 3,0 % | 3,8 % |

Tonhöhenverlauf: Die alten Toms fallen im Anschlag (bauen_r3.tom3: +8 % mit Zeitkonstante 30 ms, also von etwa 89 auf 82,4 Hz bei Tom E). Beide Ersatzklänge haben diesen Verlauf genau. Die Fenster-Messung ist bei 25 ms grob (Auflösung rund 40 Hz); in b liegt im ersten Fenster die stärkste Spitze bei 118,4 / 88,8 Hz statt am Grundton, weil die Seitenbänder des FM-Anschlags dort stärker sind als der Träger. Danach ab 25 ms liegen alle Klänge auf der Tonhöhe der alten Toms.

Ausklingzeit (Befund 1 aus Runde 11): auf die der alten Toms abgeglichen. Abweichung a −1 / −1 ms, b −4 / +4 ms (Tom E / Tom B). Die Hüllkurve schwankt beim 82-Hz-Ton mit der Schwingung, deshalb sind die Zahlen auf wenige ms genau, nicht besser. Der Rauschanteil des Maßes ist bei einem Ton mit Tonhöhenabfall nicht null (Zeitkonstante 30 ms verbreitert die Linie); er liegt bei den Ersatzklängen auf der Höhe der alten Toms. Eine Rauschquelle enthalten sie nicht.

## 3. Tonhöhe in der Tom-Spur (Befund 2 aus Runde 11)

Quelle: `messen_r12_stems.py` (trockene Spur aller 54 Tom-Einsätze, Fenster 8192, 5,4 Hz je Bin):

| Spur | stärkste Spitzen 40 bis 200 Hz | Rauschanteil | Flachheit |
|---|---|---|---|
| r9-b | 84,2 / 153,1 Hz | 6,3 % | −47,7 dB |
| r12-a | 84,1 / 197,2 Hz | 3,5 % | −61,4 dB |
| r12-b | 82,6 / 149,3 Hz | 49,0 % | −60,2 dB |

Die stärkste Spitze ist in a (84,1) und b (82,6) innerhalb eines Bins (5,4 Hz) von r9-b (84,2). Der Rauschanteil von 49 % für b ist ein Artefakt des Maßes: Die FM-Seitenbänder (Linien dicht beieinander, wechselnd mit zwei Grundtönen) fallen nicht unter "Spitze über dem 10fachen des Medians", werden also als Rauschen gezählt, obwohl keine Rauschquelle im Klang ist; im Einzelklang (65536er Fenster) sind es 3,8 und 3,0 %. Im ganzen Schlag-Stem (alle Stimmen) ist der Unterschied klein (siehe `messwerte.md`).

Stem-Spitze im ganzen Schlagwerk: 50,3 / 241,3 / 383,8 Hz in a und b, wie in r9-b (50,3 / 241,2 / 383,8). Die Kick-Tonhöhe, die in Runde 11 wanderte, bleibt hier, weil die Kick nicht angefasst ist.

## 4. Abstand zur Chorfläche, Lautheit, Naht

Quelle: `bauen_r12.py` (Fenster Takte 13 bis 16). Jeder Ersatz-Tom ist auf den Effektivwert der alten Toms (ganze Spur) gebracht; Fassung b zusätzlich um −0,25 dB gesenkt, weil sie nach dem Abgleich bei −11,5 statt −11,7 dB lag und damit lauter als die alten Toms war.

| Teil | r9-b | r12-a | r12-b |
|---|---|---|---|
| Kick | −1,4 | −1,4 | −1,4 |
| Snare | −11,5 | −11,5 | −11,5 |
| Toms | −11,7 | −11,7 | −11,8 |
| Hi-Hat | −28,9 | −28,9 | −28,9 |
| Bass | −0,7 | −0,7 | −0,7 |
| Glocke | −3,1 | −3,1 | −3,1 |
| Motiv | −5,6 | −5,6 | −5,6 |

Die Toms stehen also nicht vor dem Bett (Regel 19 (2) zweiter Teil, Regel 22 (3)). Die gemeinsame Gruppen-Skalierung (`R.schichten`) bleibt die von r9-b: `MIX["drums"]` a −0,72 dB, b −0,53 dB, weil die Spitze des Schlagwerks sich ändert (r9-b 1,3207, a 1,2154, b 1,2424).

Lautheit (an den Dateien gemessen, Ziel r9-b −23,13): a −23,12 LUFS, b −23,12 LUFS. Nachregelung nach dem Bau a +0,12 dB, b +0,11 dB. Naht der Doppelung: Sprung a 0,00080, b 0,00077 gegen 99,9-%-Nachbar 0,0178 beziehungsweise 0,0178: ok. Alle Stem-Nähte ok.

## 5. Nachweis: nur die Toms sind anders

Quelle: `messen_r12_stems.py`.

1. Stimmen: Das Kit der beiden Fassungen ist dasselbe Objekt wie in r9-b für kick, snare, ghost, hat und alle Stoß- und Bass-Klänge; ersetzt sind nur tomE und tomB. Die Hi-Hat-Spur ist Sample für Sample gleich (größte Abweichung 0). Glocke, Chor, Bass und Motiv sind dieselben Objekte aus dem Zwischenspeicher (identisch).
2. Schlagwerk-Spur: Die Differenz zu r9-b ist außerhalb der Fenster [Einsatz − 10 ms, Einsatz + 0,82 s] der 54 Tom-Einsätze genau 0 (die Spur ist eine Schleife, Klänge am Ende laufen an den Anfang durch). Innerhalb: größte Abweichung a 0,465, b 0,806.
3. Fertige Stems gegen r9-b (nach Abzug der besten Verstärkung, Rest in dB gegen den Stem): bett a −32,7 / b −33,7, bass −36,2 / −37,1, motiv −47,4 / −48,2. Diese Reste sind Codec-Rauschen des OGG und kein Unterschied im Inhalt: Dieselben Stems aus r11-a gegen r11-b (inhaltsgleich, nur anderer Gain) zeigen −27,4 / −32,4 / −44,8 dB. Die Verstärkung gegen r9-b ist −0,01 bis −0,03 dB (gemeinsamer Lautheitsabgleich). Der Schlag-Stem weicht erwartungsgemäß mehr ab (a −18,2, b −14,3 dB), weil sich dort die Toms ändern (samt Hall).
4. Prüfsummen der Roh-WAV: `wav-r12.sha256`. Die WAV unterscheiden sich von r9 in der Verstärkung, deshalb sind die Hashes von bett, bass und motiv nicht gleich; der Nachweis ist 1. bis 3.

## 6. Offen

- Die Fenster-Messung der Tonhöhe im Anschlag (0 bis 25 ms) ist bei b nicht auf f0, sondern auf FM-Seitenbänder; die Tonhöhe des Trägers (Synthese) ist f0 mit dem Abfall der alten Toms.
- Die Ausklingzeit liegt in b bis 4 ms neben der der alten Toms.
- Das Maß "Rauschanteil" zählt FM-Seitenbänder in der Spur als Rauschen (49 %); eine Rauschquelle gibt es in keinem Ersatz.
- Ob a oder b wie ein "anderes synthetisches Sample" klingt, entscheidet nur der Mensch.

## 7. Vorhersage (kein Hörurteil)

Ich erwarte, dass der Mensch **Fassung a** nimmt. Er hat "einfach ein anderes synthetisches Sample" verlangt; a ist der einfachste elektronische Tom (ein Sinus mit demselben Tonhöhenabfall), b ist die auffälligere Abweichung vom alten Tom (andere Obertonstruktur, helle Seitenbänder im Anschlag). Meine Vorhersage in Runde 11 war b und lag daneben; ich habe deshalb diesmal die zurückhaltendere Fassung gewählt. Rückfall ist b, falls a zu weich wirkt.

Besser als zuletzt: Nur das Verlangte ist angefasst, mit Nachweis (Stimmen, Spur, Stems); die Ausklingzeit ist diesmal an die ersetzte Stimme angeglichen statt abgewichen; die Tonhöhe ist auch auf Spurebene gegen r9-b geprüft. Als Nächstes: den Tonhöhenverlauf im Anschlag mit einem besseren Verfahren messen (Phase statt Fenster-FFT).
