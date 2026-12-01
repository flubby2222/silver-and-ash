# Hub-Stück (#907), Runde 11: rasselndes Schlagwerk durch tonale Instrumente ersetzt

Ausgangspunkt ist r9-b (Urteil des Menschen zu Runde 10: "Dumpfer ist es doch nicht. Versuch mal das Schlagwerk durch ein anderes Instrument zu ersetzen, das den selben Pitch hat. r9b ist Ausgangspunkt", dazu: "das Rasseln des Schlagwerks gefällt mir nicht"). Alles außer dem Schlagwerk ist Ton für Ton und im Pegel wie r9-b (Regel 24 (1) und (3)): Bett, Bass, Glocke, Motiv, Rhythmus, 120 BPM, 96 s je Durchlauf, Aufbau und Naht. Es gibt keine Höhenfilter wie in Runde 10, keine Änderung an Mischung oder Raum.

Ich habe nicht gehört, was ich gebaut habe. Alles hier ist Messung und Aufbau, keine Hörprobe.

## 1. Messung vorab: welche Stimmen rasseln, welche Tonhöhe haben sie

Quelle: `messen_r11.py` (trockene Einzelklänge des Kits `kit5a`, das r9-b nutzt). Rauschanteil = Anteil der Energie zwischen 40 Hz und 16 kHz, der nicht in Spektralspitzen liegt (Spitze = Bin über dem 10fachen des laufenden Medians, samt Nachbarn bis 13 dB darunter). Flachheit = geometrisches durch arithmetisches Mittel der Leistung, 100 Hz bis 12 kHz (0 dB = weißes Rauschen, stark negativ = Linien).

| Stimme | Rauschanteil | Flachheit | Grundton | Schwerpunkt | Urteil nach Messung |
|---|---|---|---|---|---|
| Kick | 5,4 % | −72,4 dB | 41,7 Hz | 224 Hz | tonal |
| Snare | 10,1 % | −15,5 dB | 235,5 Hz | 566 Hz | rasselt (Teppich 1,4 bis 6,5 kHz) |
| Ghost-Snare | 16,2 % | −12,8 dB | 236,2 Hz | 846 Hz | rasselt |
| Tom E | 2,4 % | −63,7 dB | 82,4 Hz | 231 Hz | tonal |
| Tom B | 3,5 % | −56,5 dB | 61,8 Hz | 230 Hz | tonal |
| Hi-Hat | 95,8 % | −7,5 dB | keine (Schwerpunkt 8182 Hz) | 8182 Hz | reines Rauschen |

Hinweis zur Hi-Hat: Sie hat keinen Grundton. Die Tonhöhe des Ersatzes ist eine Deutung von mir: H7 = 3951 Hz, eine Oktave unter ihrem Schwerpunkt, der nächstliegende Ton einer Stimmung auf B. Risiko: ein heller Ping, wo vorher Zischen war.

## 2. Die beiden Fassungen

| Fassung | Datei | ersetzt |
|---|---|---|
| a | `hub-r11-a-2x.ogg` | nur die rasselnden Stimmen: Snare, Ghost-Snare, Hi-Hat. Kick und Toms bleiben unverändert (sie sind nach Messung tonal). |
| b | `hub-r11-b-2x.ogg` | das ganze Schlagwerk: zusätzlich Kick, Tom E, Tom B. |

Jede Datei ist zwei Durchläufe zu je 96 s (192 s). Einzel-Stems liegen in `stems/hub-r11-<a|b>-<bett|schlag|bass|motiv>.ogg`.

### Die Ersatzinstrumente (Synthese, keine Rauschquelle in diesen Stimmen)

Begründung aus Setting und Audio Bible: Das Stück steht in Katakomben und Schlosshalle, also in steinernem Raum mit Hall; dort tragen Saiten, Fell und Holz mehr als synthetische Zischlaute. Eine Quelle ohne Rauschen hat eine Tonhöhe und kann deshalb nicht rasseln. Alles ist additiv gebaut (Teiltöne mit eigener Abklingzeit), mit festem Aufbau und ohne Zufall. Ob es passt, entscheidet der Mensch.

| Stimme | Ersatz | Aufbau | Grundton |
|---|---|---|---|
| Snare | gedämpftes Pizzicato einer tiefen Saite (Cello-Lage) | Teiltöne mit leichter Inharmonizität, Anzupfstelle bei 18 %, höhere Teiltöne klingen schneller ab, Zeitkonstante 0,10 s | 235,5 Hz |
| Ghost-Snare | dasselbe, kürzer und leiser angezupft | Zeitkonstante 0,06 s | 236,2 Hz |
| Hi-Hat | kurzer Holzstab-Tick | Grundton und 3,99facher Teilton (Anteil 0,3), Zeitkonstante 7 ms | 3951 Hz (Deutung, s. o.) |
| Kick (nur b) | Pauke ohne Klick | Moden 1 / 1,5 / 1,99 / 2,44 mit 0,16 / 0,09 / 0,06 / 0,04 s, 30 % Tonhöhenabfall in 14 ms, 2 ms Anstieg, leichte Sättigung | 41,7 Hz |
| Tom E (nur b) | Kontrabass-Pizzicato | wie Snare-Saite, Zeitkonstante 0,17 s | 82,4 Hz |
| Tom B (nur b) | Kontrabass-Pizzicato | wie Tom E | 61,8 Hz |

Rhythmus, Einsatzzeiten, Anschlagstärken und das Jitter (1,5 ms, gleiche Seeds) sind die von r9-b. Jede Ersatzstimme ist auf den Effektivwert der ersetzten Stimme (ganze Spur, trocken) gebracht, danach über die korrigierte Abstandsmessung geprüft (Abschnitt 4). Dabei ändert sich die Spitze des Schlagwerks; die gemeinsame Skalierung der Gruppe (`R.schichten`) ist per `MIX["drums"]` auf den Faktor von r9-b gehalten (a: +0,01 dB, b: −4,22 dB).

## 3. Rauschanteil und Tonhöhe, vorher und nachher

Quelle: `messen_r11_ersatz.py` (Einzelklänge, trocken). Die Zahlen für die Spuren in der Mischung stehen in `messwerte.md`.

| Stimme | Rauschanteil alt, neu | Flachheit alt, neu | Grundton alt, neu |
|---|---|---|---|
| Snare | 10,1 %, 2,3 % | −15,5, −42,5 dB | 235,5, 235,5 Hz |
| Ghost | 16,2 %, 2,6 % | −12,8, −36,2 dB | 236,2, 236,2 Hz |
| Hi-Hat | 95,8 %, 3,5 % | −7,5, −75,4 dB | keiner, 3951 Hz (Deutung) |
| Kick (b) | 5,4 %, 2,0 % | −72,4, −64,8 dB | 41,7, 41,7 Hz |
| Tom E (b) | 2,4 %, 3,1 % | −63,7, −51,0 dB | 82,4, 82,4 Hz |
| Tom B (b) | 3,5 %, 2,0 % | −56,5, −55,9 dB | 61,8, 61,8 Hz |

## 4. Pegelabstand zur Chorfläche (korrigierte Messung, wie Runde 10)

Quelle: `bauen_r11.py --pegel` (Fenster Takte 13 bis 16, Drums über `R.pan`). Die Ersatzstimme steht in jedem Fall nicht vor dem Bett (Regel 19 (2) zweiter Teil, Regel 22 (3)): gleicher Abstand wie die ersetzte Stimme in r9-b oder tiefer.

| Teil | r9-b | r11-a | r11-b |
|---|---|---|---|
| Kick | −1,4 | −1,4 | −2,1 (tiefer) |
| Snare | −11,5 | −11,5 | −11,5 |
| Toms | −11,7 | −11,7 | −11,8 (tiefer) |
| Hi-Hat | −28,9 | −28,9 | −28,9 |
| Bass | −0,7 | −0,7 | −0,7 |
| Glocke | −3,1 | −3,1 | −3,1 |
| Motiv | −5,6 | −5,6 | −5,6 |

Die Kick in b liegt damit 0,7 dB tiefer als in r9-b. Das ist so gewollt (nicht lauter als vorher) und weicht von "Pegel wie r9-b" nur in diese Richtung ab.

## 5. Lautheit und Naht

Ziel ist r9-b (−23,13 LUFS, `runde9/hub-r9-b-2x.ogg`). Gemessen an den Dateien: r11-a −23,12 LUFS, r11-b −23,12 LUFS. Nachregelung nach dem Bau: a +0,12 dB, b +0,49 dB (gemeinsamer Gewinn auf alles). Naht an der Doppelung (96 s): Sprung 0,00087 (a) und 0,00087 (b) gegen 99,9-%-Nachbar 0,00878 und 0,00903, beide ok; Pegel ±1 s um die Naht a −26,3 dBFS, b −26,0 dBFS.

## 6. Regel 20 (2) (offene Frage aus #751): hat das Schlagwerk in r9-b den Maßstab gehalten?

Quelle: `messen_r11_stems.py`. Snare-Einzelklang, Kit von r9-b gegen die Vorlage r4-b (`R4.snare4()` Standard):

| Kennzahl | r4-b | r9-b | Maßstab der Regel (r5-a) |
|---|---|---|---|
| Spitze | −0,2 dB | −4,8 dB (also −4,6 dB gegen r4-b) | −4,6 dB |
| Abfall auf −20 dB | 102 ms | 74 ms | 74 ms |
| Anteil über 3 kHz | 13,4 % | 8,5 % | 8 % |

Ja: Die Snare von r9-b liegt auf dem Maßstab von r5-a (gleiche Stimme, `kit5a`). Sie ist nicht dumpfer als dieser Maßstab, was Regel 24 (2) verlangt hatte; das war der Grund für Runde 10 und ist jetzt nicht mehr der Weg.

Die Ersatz-Snare der neuen Fassungen hat bewusst eine andere Hüllkurve: Abfall auf −20 dB 198 ms (länger als der Maßstab 74 ms), Anteil über 3 kHz 2,4 %, Schwerpunkt 359 Hz statt 773 Hz. Das ist ein Klang mit längerem Nachschwingen als die Rasselsnare. Der Höhenanteil ist deutlich kleiner; die längere Abklinglänge weicht vom Maßstab ab. Ich nenne das hier und habe es in dieser Runde nicht angeglichen.

## 7. Was ich nicht erreicht oder nicht belegt habe

- Kick in b: Das Kick-Maximum im Schlag-Stem liegt in r9-b bei 50,3 Hz, in b bei 42,1 Hz. Der Einzelklang misst bei beiden 41,7 Hz; die alte Kick wandert im Anschlag (Tonhöhenabfall) und bleibt in der gemittelten Stem-Messung bei etwa 50 Hz. Die Pauke ruht stärker auf 42 Hz. "Gleicher Pitch" gilt also für den Grundton des Einzelklangs, nicht für das gemittelte Stem-Maximum.
- Das Stem-Rauschmaß springt kaum (r9-b 3,8 %, a 3,4 %, b 3,7 %), weil im Schlag-Stem Kick und Toms die Energie tragen und Rasseln bei 0,5 % der Energie über 1,4 kHz lag. Deutlicher zeigt es die Flachheit (−20,5, −39,0, −35,8 dB) und der Anteil über 1,4 kHz (0,5 %, 0,2 %, 0,2 %). Ein Maß, das das Rasseln im Stem sicher trennt, habe ich nicht; die Aussage trägt der Einzelklang (Abschnitt 3).
- Hi-Hat-Ersatz: Tonhöhe gedeutet, kein Hörurteil möglich.

## 8. Vorhersage (kein Hörurteil)

Ich erwarte, dass der Mensch **Fassung b** nimmt. Gründe: Er hat verlangt, "das Schlagwerk" durch ein Instrument gleicher Tonhöhe zu ersetzen, und b setzt das für alle Stimmen um; in a bleiben Kick und Toms aus dem alten Kit, ohne dass sie nach Messung gestört hätten. Das Rasseln (Snare, Ghost, Hi-Hat) ist in beiden weg. Unsicher bleibt, ob die Pauke und das Saiten-Pizzicato die Rolle des Schlagwerks im Gefüge tragen oder zu weich wirken; dann wäre a die Rückfallebene.

Besser als zuletzt: Die rasselnden Stimmen sind diesmal gemessen statt vermutet, und der Pegelabgleich läuft über die korrigierte Abstandsmessung. Als Nächstes: ein Maß, das das Rasseln im Stem direkt trennt (Energie in Teppichband relativ zum Grundton), und die Abklinglänge der Ersatz-Snare an den Maßstab angleichen.
