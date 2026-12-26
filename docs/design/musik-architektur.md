# Musik-Architektur – wie Stücke ineinander übergehen

**Stand:** 2026-12-17. Entwurf zu Issue #1202 vom 2026-12-15; die Entscheidung zum Auslösen der zweiten Phase vom 2026-12-15 ist seit dem Urteil des Menschen vom 2026-12-16 (#1206) **überholt**, umgesetzt mit #1226 (Abschnitt 4: „Das Spiel wartet auf die Musik“). Nach diesem Konzept werden alle weiteren Stücke gebaut und eingebaut. Was mit „Vorschlag“ markiert ist, ist noch nicht entschieden (Liste in Abschnitt 8).

Auftrag des Menschen vom 2026-12-15: Stücke sollen nahtlos ineinander übergehen, und die Bossmusik soll in Phasen zerschnitten werden, die rechtzeitig ausgelöst werden, um die zweite Phase einzuläuten.

## Kurzfassung

1. **Raster:** Jedes Stück hat einen Eintrag in einer Tabelle in Core: Tempo, Schläge je Takt, Länge in Takten, Abschnitte. Jeder Wechsel geschieht an einer Taktgrenze.
2. **Kampf:** Im Kampf löst ein eigenes Stück die Katakomben-Musik ab (#1208). Die frühere Planung einer Kampf-Schicht über den Katakomben ist damit hinfällig; die Technik dafür (Abschnitt 2) steht im Code, spielt aber nichts.
3. **Abschnitte:** Die Bossmusik besteht aus Abschnitten, die reine Schnitte von `boss-r43` an Taktgrenzen sind (Phase 1, Phase-1-Schleife ab Takt 3, Riser, Drop, Phase-2-Schleife, Ausklang). Core legt fest, welcher Abschnitt an welchem Tick beginnt; Game hängt ihn ohne Lücke an.
4. **Auslösen (entschieden 2026-12-16, umgesetzt mit #1226):** Fällt Gorms Lebensenergie auf die Spannungs-Schwelle (`music.tensionHealth` in `assets/balance.json`, seit #1251 67 %, davor 75 % (#1229) und 60 %), beginnt an der ersten Taktgrenze nach dem Vorlauf der Riser, genau einmal, 16 s lang. Gorm wechselt in die zweite Phase in dem Tick, in dem der Drop beginnt, unabhängig von seiner Lebensenergie. **Das Spiel wartet auf die Musik.** Gorms Brüllen bleibt wie bisher (2,0 s).
5. **Eine Uhr: Core.** Core zählt Takte und Schläge in Ticks aus seinem eigenen Zustand, nie aus der Wiedergabe. Jeden Wechsel legt Core mit einem **Vorlauf V** fest (Vorschlag 14 Ticks), damit Game ihn kennt, bevor es die betroffenen Frames schreibt. Game rechnet Core-Ticks in Frames um und zieht seinen Mischer nach, in beide Richtungen.
6. **Game spielt mit einem eigenen Mischer:** Die Messung zeigt, dass zwei Raylib-Musik-Streams nicht verlässlich gemeinsam starten (gelegentlich 10 ms Versatz) und dass ein Stream nicht lückenlos an den nächsten anschließt (140 bis 170 ms Stille). Ein eigener `AudioStream`, den Game selbst füllt, schafft beides auf den Abtastwert genau (0 Frames Versatz, 0 Frames Lücke).

## Begriffe

- **Takt:** die Einheit, in der Musik zählt. Bei 120 Schlägen je Minute (BPM) und vier Schlägen je Takt (4/4) dauert ein Takt 2,0 s.
- **Taktgrenze:** der Anfang eines Taktes. Wechsel dort klingen gewollt, Wechsel mitten im Takt klingen wie ein Fehler.
- **Raster:** die Taktgrenzen eines Stücks, gezählt ab seinem Anfang.
- **Schicht** (englisch *layer* oder *stem*): ein Teil der Musik als eigene Datei, der mit anderen Schichten gleichzeitig läuft, etwa Trommeln über einer Grundfläche.
- **Abschnitt:** ein zusammenhängendes Stück einer Datei von Taktgrenze zu Taktgrenze, etwa die Phase-1-Schleife des Bosses.
- **Riser:** ein Klang, der über einige Takte anschwillt und Spannung aufbaut, bei `boss-r43` ein Chor.
- **Spannungs-Abschnitt** (gestrichen mit #1226): eine kurze Schleife auf dem Höhepunkt des Risers, die so lange laufen sollte, bis Gorm die Phase wechselt.
- **Drop:** der Moment nach dem Riser, an dem die volle Musik einsetzt.
- **Schlag:** ein Viertel eines 4/4-Taktes, bei 120 BPM 0,5 s = 30 Ticks.
- **Vorlauf V:** so viele Ticks legt Core einen Wechsel mindestens in die Zukunft (Abschnitt 6).
- **Frame:** ein Abtastzeitpunkt aller Kanäle; bei 44 100 Hz dauert ein Frame 0,023 ms.
- **Puffer-Unterlauf** (englisch *underrun*): Das Spiel liefert nicht rechtzeitig neue Abtastwerte nach, die Soundkarte spielt Stille.

## 1. Raster

Jedes Stück bekommt einen Eintrag in einer **Tabelle in Core** (keine Datei neben dem Stück: Core muss das Raster ohnehin kennen, und eine Tabelle prüft der Compiler). Ein Eintrag nennt:

| Feld | Beispiel `boss-r43` | Bedeutung |
|---|---|---|
| Datei | `musik-boss-r43.ogg` | im Ordner `assets/audio` |
| Tempo | 120 BPM | aus dem Bau-Skript |
| Schläge je Takt | 4 | aus dem Bau-Skript |
| Takte | 42 | Länge der Datei in Takten |
| Abschnitte | siehe Abschnitt 3 | Name, erster Takt, Zahl der Takte, Folge-Abschnitt |

**Regeln für das Raster:**

1. Jede Datei, die schleift (sich wiederholt), ist ein ganzes Vielfaches eines Taktes lang, auf den Frame genau. Das prüft `tools/audio/musik_raster.py`.
2. Jeder Wechsel – anderes Stück, Schicht an oder aus, nächster Abschnitt – beginnt an der ersten Taktgrenze des laufenden Stücks, die mindestens V Ticks nach dem auslösenden Tick liegt. Wartezeit höchstens V Ticks plus ein Takt (2,23 s bei 120 BPM, 4,23 s bei 60 BPM).
3. **Neue Stücke mit Abschnitten oder Schichten** wählen ein Tempo, bei dem ein Takt eine ganze Zahl von Ticks dauert (ein Tick ist 1/60 s): Dann kann Core die Taktgrenzen selbst zählen, ohne Rundung. Das gilt für 60, 90, 96 und 120 BPM (240, 160, 150 und 120 Ticks je 4/4-Takt), nicht für 92 oder 108 BPM. **Stücke, die auf den Schlag reagieren** (heute nur der Bosskampf), brauchen zusätzlich eine ganze Zahl Ticks je Schlag: 60, 90 und 120 BPM (60, 40 und 30 Ticks), nicht 96 BPM (37,5 Ticks). Ruhige Stücke ohne Abschnitte dürfen jedes Tempo haben.
4. Ein Stück ohne Tempo im Bau-Skript (heute nur `musik-haendler`) hat kein Raster. Es wird nur überblendet, nie an andere Stücke angeschlossen.

### Bestand: alle vorhandenen und abgenommenen Stücke

Tempo und Taktart stammen aus den Bau-Skripten. Die Länge hat `tools/audio/musik_raster.py` gemessen: Es zählt die dekodierten Frames (nicht die gerundete Angabe im Dateikopf) und teilt bei Dateien mit zwei Durchläufen (`-2x`) durch zwei. „Passt“ heißt: Die Länge eines Durchlaufs ist ein ganzes Vielfaches des Taktes, auf 1 ms genau.

| Stück | Wo | Tempo | Taktlänge | Länge eines Durchlaufs | Takte | Passt zum Raster |
|---|---|---|---|---|---|---|
| `musik-hauptmenue` | im Spiel (Titel) | 60 BPM | 4,000 s (4/4 nicht belegt) | 72,000 s | 18 | ja, Taktart nicht belegt |
| `musik-katakomben` | im Spiel (Ebene) | 60 BPM | 4,000 s (4/4 nicht belegt) | 64,000 s | 16 | ja, Taktart nicht belegt |
| `musik-boss` | im Repository, seit #1226 nicht mehr gespielt (soll in den Vorraum, #1210) | 96 BPM | 2,500 s | 40,000 s | 16 | ja |
| `musik-haendler` | im Spiel (Händler) | kein Tempo | – | 40,000 s | – | nein, kein Raster |
| `hub-r18-b` | abgenommen | 120 BPM | 2,000 s | 96,000 s | 48 | ja |
| `ruhig-r21-3` „Marsch“ | abgenommen | 92 BPM | 2,609 s | 104,348 s | 40 | ja (Takt keine ganze Zahl Ticks) |
| `ruhig-r22-4` „Puls“ | abgenommen | 108 BPM | 2,222 s | 106,667 s | 48 | ja (Takt keine ganze Zahl Ticks) |
| `ambience-r25-1` | abgenommen als Grundlage | 60 BPM | 4,000 s | 96,000 s | 24 | ja |
| `ambience-r25-2` | abgenommen als Grundlage | 60 BPM | 4,000 s | 96,000 s | 24 | ja |
| `ambience-r25-3` | abgenommen als Grundlage | 60 BPM | 4,000 s | 96,000 s | 24 | ja |
| `song-r26-1` „Wiegen“ | abgenommen | 90 BPM | 2,667 s | 96,000 s | 36 | ja |
| `song-r26-4` „Hub“ | abgenommen | 120 BPM | 2,000 s | 96,000 s | 48 | ja |
| `song-r27-3-c` „Markt“ | abgenommen | 120 BPM | 2,000 s | 96,000 s | 48 | ja |
| `boss-r43` | im Spiel (Bosskampf, `musik-boss-r43.ogg`, seit #1226) | 120 BPM | 2,000 s | 84,000 s | 42 | ja, 3 704 400 Frames; geschleift wird in Abschnitten (siehe Abschnitt 3) |
| Kampfstück „Jagd im Ascheregen“ (`musik-jagd.ogg`) | im Spiel (eigenes Stück im Kampf, seit #1208) | 120 BPM | 2,000 s | 80,000 s | 40 | ja |

Anmerkungen:

- `musik-hauptmenue` und `musik-katakomben` (`tools/audio/musik_erzeugen.py`) zählen „60 Schläge/min“ und setzen Akkorde auf Blöcke von 16 Schlägen. Ob ein Takt 4 Schläge hat, sagt das Skript nicht. Die Länge geht in 4-s-Takten auf, aber auch in 1-s-Schlägen; der Takt ist **nicht belegt**.
- `musik-haendler` (`tools/audio/musik_boss_haendler.py`) setzt seine Stimmen in Sekunden ohne Tempo. Die 40 s gehen rechnerisch in 4-s-Takten auf, das ist aber Zufall der runden Länge, kein Raster.
- Die abgenommenen Stücke liegen nur auf dem Branch der Soundtrack-Probe (PR #910, Ordner `design/proben/audio/soundtrack-beat-907/`), noch nicht auf `main`.
- Die Kampfmusik ist ein **eigenes Stück** („Jagd im Ascheregen“, eingebaut mit #1208), keine Schicht: Tempo und Länge sind von den Katakomben unabhängig. Die zuvor eingebaute Schicht „Nachtwache“ hat der Mensch abgelehnt; sie liegt in `design/archiv/`.

## 2. Schichten

**Stand 2026-12-26 (#1208):** Die Kampfmusik ist keine Schicht, sondern ein eigenes Stück (siehe [Wiki](../wiki/musik.md)). Der folgende Abschnitt beschreibt den früheren Entwurf; keine Datei im Spiel nutzt ihn.

**Schichten-Paar:** Die Ebenen-Musik besteht aus zwei Dateien gleicher Länge auf demselben Raster: Grundschicht (heute `musik-katakomben`) und Kampf-Schicht. Beide laufen **immer**, vom Anfang der Ebene an, Frame für Frame gemeinsam. Ohne Kampf ist die Kampf-Schicht stumm (Lautstärke 0), sie läuft aber mit. Dadurch kann sie jederzeit passend einsetzen, ohne gesucht oder neu gestartet zu werden.

**Ablauf eines Kampfes:**

1. Core meldet „Kampf beginnt“ (Regel siehe unten).
2. Core legt den Beginn auf die erste Taktgrenze mindestens V Ticks später (Regel 2 aus Abschnitt 1); dort blendet Game die Kampf-Schicht über einen Takt von 0 auf ihre Lautstärke.
3. Core meldet „Kampf vorbei“.
4. Core legt das Ausblenden ebenso auf eine Taktgrenze mit Vorlauf; Game blendet die Kampf-Schicht dort über einen Takt aus. Vorschlag: frühestens zwei Takte nach dem letzten Kampf-Ereignis, damit kurze Pausen im Kampf die Schicht nicht flackern lassen.

**Wann ist Kampf?** Das entscheidet Core aus dem Spielzustand, nicht Game. Vorschlag: Kampf ist, solange irgendein Gegner einen Spieler bemerkt hat (verfolgt oder angreift); vorbei ist er, wenn das seit einer Nachlaufzeit nicht mehr so ist. Die Nachlaufzeit steht in `assets/balance.json` (Ticks). Ob „bemerkt“ der richtige Auslöser ist oder erst der erste Treffer, ist eine Entscheidung (Liste am Ende).

## 3. Abschnitte (Bossmusik)

### Schnittplan für `boss-r43` (gilt seit #1226)

Urteile des Menschen in #1206: Runde 4 lehnte die eigens gebauten Abschnitte ab („Das ist kompletter müll. Können wir nicht einfach den ursprünglichen sound nehmen und das Problem technisch lösen?“). Am 2026-12-16 hörte er in Runde 5 `runde5/hoer-12-original-geschnitten.ogg`, das Original nur an Taktgrenzen geschnitten, und urteilte: „Passt so“.

Die Abschnitte sind reine Schnitte der unveränderten Datei an Taktgrenzen (120 BPM, Takt 2 s = 88 200 Frames bei 44,1 kHz; das abgenommene Stück hat 34 Takte, seit #1591 folgen dahinter die Takte 35–42: Takte 25–32 ohne Pumpe, gebaut von `design/proben/audio/bossmusik-1591/bauen.py`). Im Spiel liegt **eine Datei** (`assets/audio/musik-boss-r43.ogg`, Takte 1–33 sample-gleich mit der Fassung davor; in Takt 34 weichen die letzten Millisekunden um höchstens 0,0042 ab, weil dahinter jetzt Takt 35 folgt); die Abschnitte sind Sprungmarken in `MusicPieces.BossR43`, der Mischer spielt sie aus der dekodierten Datei. `tools/audio/boss_abschnitte.py` prüft samplegenau, dass jeder Abschnitt auf Taktgrenzen liegt und die Abschnitte aneinandergehängt das Stück ergeben. `tools/audio/mitschnitt.ps1` rendert den Ablauf (Weltplan → `MusicPlanAdapter` → `MixRenderer`) offline als WAV samt Zeitmarken-Datei, ohne etwas abzuspielen; `tools/audio/naht_pruefen.py` misst daran Pegel, Sprung und Lücke jeder Naht (Issue #1254).

| Abschnitt | Takte | Zeit in der Datei | Folge |
|---|---|---|---|
| Phase 1 | 1–8 | 0–16 s | einmal ganz, dann Percussion |
| Percussion | 35–42 | 68–84 s | einmal (16 s), dann Phase-1-Schleife; wie die Takte 25–32, aber ohne Pumpe (#1254, #1591: Pumpe und Riser erst ab Phase 2) |
| Phase-1-Schleife | 3–8 | 4–16 s | einmal (12 s), dann Percussion; so wechseln beide ab, bis Gorm auf die Spannungs-Schwelle fällt; Ausgang an jeder Taktgrenze |
| Riser | 9–16 | 16–32 s | genau einmal, 16 s, dann Drop |
| Drop | 17–24 | 32–48 s | einmal, dann Phase-2-Schleife; Gorm wechselt im ersten Tick des Drops die Phase |
| Phase-2-Schleife | 25–32 | 48–64 s | sich selbst, bis Gorm fällt |
| Ausklang | 33–34 | 64–68 s | Ende, danach das ältere Boss-Stück `musik-boss` im Bossraum (#1254) |

Spannungs-Schleife und Einstiegstakt entfallen. Ob die Nähte der Schleifen (Takt 8 → 3, Takt 32 → 25) im Spiel gut klingen, beurteilt der Mensch beim Spieltest; die Probe in Runde 5 enthielt beide Nähte je einmal.

### Früherer Schnittplan (überholt seit 2026-12-16)

Die Zeiten stammen aus den Bau-Skripten (`runde31/bauen_r31.py`: 120 BPM, 2,0-s-Takt, 34 Takte; `runde42/bauen_r42.py`: Riser von 16 s bis 32 s, Drop bei 32 s, Trommelpause 30–32 s, Hallfahne des Chors bis 41 s; `runde38/bauen_r38.py`: Schlussakkord ab Takt 33, Ausblenden ab 64,5 s; `runde43/bauen_r43.py`: r42-a mit lauterem Chor). Takte zählen ab 1.

| Abschnitt | Takte | Zeit in der Datei | Inhalt | Folge |
|---|---|---|---|---|
| Einstieg (neu, Vorschlag) | 1 neuer Takt | – | ein Takt mit Schlag auf die Eins für den Wechsel aus dem Vorraum (Abschnitt 5); ohne Vorraum entfällt er | Phase-1-Schleife |
| Phase-1-Schleife | 1–8 | 0–16 s | volles Phase-1-Stück ohne Chor | sich selbst, bis Core „Spannung“ sagt; Ausgang an jeder Taktgrenze |
| Spannungs-Abschnitt (neu) | 1 oder 2 neue Takte, aus dem Stoff von Takt 15–16 | um 28–32 s | Chor auf dem Höhepunkt, ausgedünnte Trommeln; schleift | sich selbst, bis Core „Drop“ sagt; Ausgang **nach jedem Schlag** |
| Drop | 17–24 | 32–48 s | Einsatz Phase 2 mit Hallfahne des Chors bis 41 s | Phase-2-Schleife |
| Phase-2-Schleife | 25–32 | 48–64 s | Phase 2 ohne Chor | sich selbst, bis Gorm fällt |
| Ausklang | 33–34 | 64–68 s | Schlussakkord und Ausblenden | Ende (Stille) |

Wichtig für den Schnitt:

- **Nicht aus der fertigen OGG schneiden, sondern aus dem Bau-Skript ausspielen.** Hall und Ausklingen eines Abschnitts reichen in den nächsten hinein; beim harten Schnitt wären sie abgeschnitten, und eine Schleife hätte an der Naht einen Sprung. Das Bau-Skript rendert jeden Abschnitt mit seiner Hallfahne und legt die Fahne einer Schleife auf ihren eigenen Anfang (wie `musik_pruefen.py` es für die heutigen Schleifen prüft).
- **Ob die Phase-1-Schleife (Takte 1–8) und die Phase-2-Schleife (Takte 25–32) nahtlos schleifen, ist nicht belegt.** Das Stück wurde als ein Durchlauf gebaut. Der Audiodesigner prüft es beim Schnitt; der Mensch hört die Nähte ab.
- Der **Spannungs-Abschnitt** ist kein bloßer Ausschnitt: Takt 15–16 schwellen noch an, eine Schleife daraus hätte an der Naht einen Pegelsprung. Er wird als eigene Schleife gebaut, die auf dem Höhepunkt stehen bleibt (gleicher Pegel am Anfang und am Ende). Vorschlag: ein Einstiegstakt, in dem der Chor aus der Phase-1-Schleife heraus anschwillt, dann die Schleife. Auch der Einstiegstakt braucht einen Ausgang in den Drop nach jedem Schlag, weil der Phasenwechsel in ihn fallen kann.
- **Ausgang nach jedem Schlag:** Der Drop beginnt mit seinem ersten Takt auf dem Schlag, an dem Gorm wechselt, egal an welcher Stelle der Spannungs-Schleife das ist. Dafür darf die Schleife auf keinem Schlag einen Klang haben, der beim Abbrechen hörbar abreißt (etwa ein über den Schlag gebundener Ton ohne Ausklang), oder Game blendet sie beim Ausgang kurz aus (Vorschlag: 20 ms), während der Drop voll einsetzt. Ob das gut klingt, ist **nicht belegt**; der Audiodesigner prüft es beim Bau mit einer Probe, in der der Drop nach jedem der vier Schläge einsetzt, der Mensch hört sie ab.
- Der lange Riser (Takt 9–16) wird nicht mehr gebraucht; er bleibt im Bau-Skript als Option.
- Nach dem Drop zählt Core das Raster **ab dem Drop neu**: Takt 1 des Drops liegt auf dem Wechsel-Schlag, alle späteren Taktgrenzen (Phase-2-Schleife, Ausklang) zählen ab dort.
- `boss-r43` beginnt heute direkt mit der Phase-1-Schleife (10 ms Einblenden). Ein eigener Einstieg lohnt nur für den Wechsel aus dem Vorraum (Abschnitt 5).

### Wer entscheidet was

Core führt für die Bossmusik einen **Abschnitts-Plan**: welcher Abschnitt an welchem Tick beginnt. Core rechnet den Tick selbst aus seinem Raster: erste Taktgrenze, die mindestens V Ticks nach dem auslösenden Tick liegt. Damit kennt Game jeden Wechsel, bevor es die Frames dieses Ticks in den Puffer schreibt (Abschnitt 6, *Vorlauf*). Game spielt nach diesem Plan; es entscheidet keinen Wechsel selbst. Die Folge-Spalte der Tabelle sagt, was ohne neuen Eintrag kommt.

Phase 1 und die Phase-1-Schleife dürfen an jeder Taktgrenze in den Riser wechseln, nicht nur an ihrem Ende; sonst wartet der Riser bis zu 16 s. Ob der Einstieg in den Riser nach jedem Takt musikalisch passt (Harmonie, Phrase), ist **nicht belegt**; das beurteilt der Mensch beim Spieltest.

## 4. Die zweite Phase auslösen

Bis #1226 fiel Gorm bei halber Lebensenergie (`phase2Health` 0,5 von `maxHealth` 3600) in Phase 2. Seit #1226 gibt es `phase2Health` nicht mehr; der Phasenwechsel (`Gorm.BeginPhase2`: `IsInPhase2`, Angriff abbrechen, 2,0 s brüllen, `GormRoared`) kommt allein aus der Musik.

### Entscheidung vom 2026-12-16: Das Spiel wartet auf die Musik

Nach dem Urteil „Passt so“ zu Runde 5 (#1206, Schnittplan in Abschnitt 3) gilt, vorläufig von der Leitung gesetzt bis zum Spieltest:

1. **Schwelle:** Fällt Gorms Lebensenergie auf `music.tensionHealth` (0,67 von `maxHealth`, bis #1251 0,75, bis #1229 0,6), legt Core den Riser auf die erste Taktgrenze der Bossmusik mindestens V Ticks später. Fällt die Schwelle, bevor das Boss-Stück begonnen hat (Überblendung aus den Katakomben), zählt Core ab dem Beginn des Stücks.
2. **Riser genau einmal:** Der Riser läuft 8 Takte, 16 s, und schleift nie. Gorm kämpft währenddessen normal und nimmt Schaden.
3. **Phasenwechsel auf dem Drop:** Gorm wechselt die Phase in dem Tick, in dem der Drop beginnt (16 s nach dem Beginn des Risers), unabhängig von seiner Lebensenergie.
4. **Gorm fällt im Riser oder im Drop:** Der Ausklang beginnt an der ersten Taktgrenze mindestens V Ticks nach seinem Tod. Ein Drop, der noch mindestens V Ticks voraus liegt, wird gestrichen; liegt er näher, bleibt er im Plan (er kann schon im Puffer stehen), eine Phase 2 gibt es nicht. Nach dem Ausklang ist es im Bossraum still; die Ebenen-Musik kehrt zurück, sobald kein Spieler mehr im Bossraum steht (#1219).
5. **Großer Treffer:** Fällt die Schwelle erst kurz vor seinem Tod (ein Treffer über die Schwelle bis zum Tod), gibt es keinen Riser, nur den Ausklang.
6. **Ohne Bossmusik** (etwa ein Test ohne Boss-Stück): Gorm wechselt V Ticks plus Riser-Länge nach der Schwelle (vorläufig).

Die Wartezeit von der Schwelle bis zur zweiten Phase (16 s plus bis zu einem Takt) beurteilt der Mensch beim Spieltest.

### Überholt: Spannungs-Abschnitt und Phasenwechsel auf dem Schlag (Entscheidung vom 2026-12-15)

Der Mensch hatte am 2026-12-15 entschieden („Oder lässt sich ein zwischenpart bauen, der je nach timing auf gorm wartet“, „Wie du empfielst“):

1. **Schwelle:** Fällt Gorms Lebensenergie auf die Spannungs-Schwelle (Wert in `assets/balance.json`, Vorschlag 0,6 von `maxHealth`), legt Core den Spannungs-Abschnitt auf die **erste Taktgrenze mindestens V Ticks später** (Tick B). Am Spiel ändert sich dabei nichts.
2. **Spannung hält:** Der Spannungs-Abschnitt schleift, bis Gorm die Phase wechselt. Wie lange das dauert, hängt vom Spieler ab (wenige Sekunden bis über eine Minute, im Koop kürzer); die Musik wartet, nicht das Spiel.
3. **Phasenwechsel rastet ein:** Erreicht Gorm 50 % in Tick T, wechselt er nicht sofort, sondern im **ersten Schlag-Tick P ≥ T + V** seines Rasters. Mit V = 14 wartet er bei 120 BPM mindestens 14 und höchstens 43 Ticks (0,23 bis 0,72 s); ohne Vorlauf wären es 0 bis 29 Ticks (bis 0,48 s) gewesen. Die längere Wartezeit ist eine Folge der Entscheidung des Menschen und des Puffers, nicht gewählt; der Mensch beurteilt sie beim Spielen (Abschnitt 8). Bis P bleibt Gorm in Phase 1, greift weiter an und nimmt Schaden wie bisher.
4. **Drop auf P:** In Tick P geschieht alles, was heute bei 50 % geschieht (`IsInPhase2`, Angriff abbrechen, Brüllen 2,0 s, `GormRoared`), und der Drop beginnt auf genau diesem Tick.
5. Das lange Brüllen und die Frage nach Schaden während des Brüllens entfallen.

**Randfälle (Vorschläge):**

- **50 % erreicht, bevor die Spannung begonnen hat:** Das passiert bei einem großen Treffer über beide Schwellen, aber auch, wenn die 60 % kurz vor einer Taktgrenze fallen und die 50 % vor dem geplanten Spannungs-Tick B (bis V Ticks plus ein Takt später). Ist P < B, streicht Core den Spannungs-Eintrag, und der Drop beginnt auf P direkt aus der Phase-1-Schleife; ist P ≥ B, läuft die Spannung von B bis P (dann fällt P oft in den Einstiegstakt). Das Streichen ist sicher: B liegt dann hinter P und damit hinter T + V, Game hat dafür noch nichts geschrieben. Die Phase-1-Schleife und der Einstiegstakt brauchen daher wie die Spannungs-Schleife einen Ausgang nach jedem Schlag in den Drop (prüft der Audiodesigner, **nicht belegt**). Die Alternative, Gorm bis zur Taktgrenze warten zu lassen (bis 2 s), widerspräche Punkt 3.
- **Gorm fällt vor P:** Stirbt Gorm in Tick D vor P, gibt es keine Phase 2. Für die Musik zählt D, nicht T (Regel in Abschnitt 6, *Einträge streichen oder ändern*):
  - **P ≥ D + V:** Der Drop ist noch nicht geschrieben; Core streicht ihn und legt den Ausklang auf die erste Taktgrenze mindestens V Ticks nach D.
  - **P < D + V:** Der Drop kann schon im Puffer stehen; er bleibt im Plan. Der Ausklang folgt an der ersten Taktgrenze mindestens V Ticks nach D, gezählt im Raster des Drops (das ab P neu zählt). Beispiel: T = 1000, P = 1043, D = 1040; der Drop setzt in 1043 ein, der Ausklang in 1163. Im Spiel beginnt keine Phase 2, die Musik spielt den Drop einen Takt lang an und geht dann in den Ausklang. Ob das gut klingt, ist **nicht belegt** (Hörprobe in Issue 3).
- **Koop:** Alles hängt nur am Spielzustand und am Tick; jeder Rechner kommt auf dasselbe P.

### Verworfene Wege

- **(a) Langer Riser ab einer Schwelle**, Drop auf die Taktgrenze nach dem Phasenwechsel: Der 16-s-Riser endet fast nie zum Phasenwechsel, weil die Zeit von 60 % bis 50 % vom Spieler abhängt. Die Halteschleife, die das retten müsste, ist im Grunde der gewählte Spannungs-Abschnitt.
- **(b) Gorm brüllt, bis ein kurzer Riser endet:** Drop sicher auf dem Wechsel, aber mehrere Sekunden ohne Angriff und die offene Frage, ob Gorm dabei Schaden nimmt. Der Mensch hat zuerst „Gorm wartet auf den drop“ gewählt und dann durch den Spannungs-Abschnitt ersetzt.
- **(c) Kurzer Riser erst nach dem Phasenwechsel:** Spiel unverändert, aber der Drop kommt erst Sekunden nach dem Wechsel und läutet ihn nicht ein.

## 5. Übergänge zwischen Räumen

Zwei Arten von Übergang:

- **Überblenden auf dem Raster:** Das neue Stück beginnt an einer Taktgrenze des alten mit seinem ersten Takt; das alte blendet über einen Takt aus. Geht nur zwischen Stücken mit Raster; klingt gut, wenn die Tempi gleich oder verwandt sind.
- **Freies Überblenden** (wie heute): Das alte Stück blendet aus (`MusicFadeOutSeconds` 1,5 s), das neue beginnt von vorn und blendet ein (`MusicFadeInSeconds` 3 s). Für Stücke ohne Raster und für Wechsel, bei denen ohnehin ein Schnitt im Bild ist (Laden, Tod).

| Wechsel | Was gilt | Warum |
|---|---|---|
| Titel → Katakomben | frei überblenden (wie heute) | Zwischen Titel und Ebene liegt ein Ladeschnitt; ein Musik-Schnitt fällt dort nicht auf. |
| Katakomben ↔ Kampf | eigenes Stück: in den Kampf V Ticks nach dem Beginn, ohne Takt, 1 s; zurück auf der Taktgrenze des Kampfstücks, 4 s | der Kampf wartet nicht; Werte in `balance.json` |
| Katakomben → Händler | frei überblenden, aber Beginn an einer Taktgrenze der Katakomben (mit Vorlauf) | Der Händler hat kein Raster; der Start auf der Taktgrenze verhindert nur, dass die Katakomben mitten im Takt abreißen. |
| Händler → Katakomben | frei überblenden; die Katakomben (beide Schichten) beginnen von vorn | wie heute; Fortsetzen an der alten Stelle wäre möglich, bringt aber nichts Hörbares |
| Katakomben → Boss-Vorraum (`musik-boss`, 96 BPM) | auf dem Raster überblenden: Vorraum beginnt an einer Taktgrenze der Katakomben, Katakomben blenden über einen Takt aus | Der Mensch will `musik-boss` im Vorraum („Läuft in der Jetzigen form im Vorraum“). Ob das Spiel einen Vorraum als eigenen Bereich kennt, ist offen (siehe Liste). |
| Boss-Vorraum → Bosskampf (`boss-r43`, 120 BPM) | Schnitt an der Taktgrenze mit Einsatz: an der ersten Taktgrenze von `musik-boss` mindestens V Ticks nach dem Auslöser beginnt der Einstieg von `boss-r43`, `musik-boss` endet dort mit einem Takt Ausblenden | Der Mensch will, dass es „in eine intensivere … Version über[geht]“. Das Tempo wechselt (96 → 120), ein gleitender Übergang ist nicht möglich; ein Wechsel auf der Eins mit dem Schließen der Tür klingt gewollt. Vorschlag: Das Bau-Skript gibt dem Einstieg einen Schlag auf die Eins. |
| Bosskampf → Sieg | Ausklang an der ersten Taktgrenze mindestens V Ticks nach Gorms Tod, danach das ältere Stück `musik-boss` (Überblendung über einen Takt des Ausklangs, #1254); die Ebenen-Musik kehrt erst beim Hinausgehen aus Bossraum und Vorraum über einen Takt des älteren Stücks zurück | Der Schlussakkord von `boss-r43` ist schon gebaut. |
| Tod / Rückkehr zum Titel | frei überblenden (wie heute) | Schnitt im Bild |

**Stand der Umsetzung (Issue #1209, 2026-12-16):** Der Kern in Core (`MusicConductor`, `WorldMusic`) setzt die Zeilen um, soweit das Spiel ihre Auslöser kennt; die Tests dazu stehen in `MusicPlanTests`, `MusicTransitionsTests`, `MusicDirectorTests` und `MusicInTheWorldTests`. Offen sind nur Zeilen, die an anderen Issues hängen: Katakomben ↔ Kampf ist mit #1208 eingebaut (`CombatWatch` hängt an `WorldMusic`, die Welt meldet dazu, ob ein Gegner hinter einem Spieler her ist; Tests in `CombatPieceTests`), die Händler-Zeilen auf den Händler-Raum (#197, es gibt noch kein Ereignis dafür), die Vorraum-Zeilen auf #1210, und die Rückkehr der Ebenen-Musik nach dem Sieg (#1219, inzwischen umgesetzt: `WorldMusic` wünscht die Katakomben wieder, sobald der Ausklang vorbei ist und kein Spieler mehr im Bossraum steht; Tests in `MusicAfterTheBossTests`). Für Bosskampf → Sieg gilt in Core: Der Ausklang liegt auf einer Taktgrenze; ist er vorbei und steht kein Spieler mehr im Bossraum, kommen die Katakomben zurück, sonst bleibt es still. Im Spiel hört man den Ausklang und die Stille heute nicht, denn `SoundPlayer` spielt mit `MusicPieces.Table`, dort hat der Boss keine Abschnitte, und `MusicPlanAdapter` wirft die Abschnittswechsel weg. Heute läuft die alte Bossmusik nach Gorms Tod im Raum weiter, bis #1226 (schließt #1206) das Boss-Stück bringt; nach dem Hinausgehen kommen die Katakomben über einen Takt überblendet zurück. Die Händler-Wechsel prüft der Test über den Wunsch `MusicTrack.Merchant` direkt am `MusicConductor`.

Ein **kurzes Übergangsstück** (eigene Datei zwischen zwei Stücken) braucht nach diesem Plan kein Wechsel. Kommt eines dazu, ist es ein weiterer Abschnitt mit Folge in der Tabelle.

## 6. Aufteilung Core und Game

**Core entscheidet, Game spielt** (ADR 0003: alles, was das Spiel verändert, kommt als Eingabe in den Tick; Klang folgt Ereignissen aus Core).

**Core:**

- Die **Stück-Tabelle** (Abschnitt 1) mit Abschnitten und Folge-Abschnitten, als Tabelle, nicht als Zweige in einer Methode.
- Der **Musik-Wunsch** wächst: Stück, Lautstärke je Schicht, Abschnitts-Plan (Abschnitt und Start-Tick). `MusicMixer` und `RunMusic` bleiben die Stellen, die aus Ereignissen den Wunsch bilden; neue Ereignisse (Kampf beginnt/endet, Spannung, Drop, Gorm fällt) kommen als Einträge in die bestehende Ereignis-Tabelle.
- Die **Musik-Uhr** (unten) im Spielzustand, ohne Zufall und ohne `static`.
- Werte in `assets/balance.json`: Nachlaufzeit des Kampfes, Spannungs-Schwelle, Einblend- und Ausblend-Längen in Takten.

**Game:**

- Ein **eigener Musik-Mischer**: ein einziger Raylib-`AudioStream`, den Game Block für Block selbst füllt. Er dekodiert die Abschnitte beim Laden in den Speicher (`LoadWave`, `LoadWaveSamples`; etwa 0,35 MB je Sekunde Stereo, also rund 24 MB für `boss-r43` und 45 MB für das Katakomben-Paar), mischt die Schichten selbst und hängt Abschnitte auf den Frame genau aneinander.
- Die heutigen Raylib-`Music`-Streams bleiben für Geräusch-Schleifen (`SoundLoops`), dort stört weder Versatz noch Lücke.
- Puffer: Vorschlag 4096 Frames je Teilpuffer (zwei Teilpuffer, zusammen 186 ms).

### Welche Uhr den Schlag vorgibt

**Core ist die einzige Uhr.** Gezählt wird `GameWorld.Ticks`: Der Zähler steigt nur in Ticks, die wirklich laufen (in der Pause kehrt `GameWorld.Tick` vorher zurück). Core speichert für das laufende Stück den **Start-Tick S** und für jeden Abschnitt seinen Start-Tick. Taktgrenzen liegen bei S + k × Takt-Ticks, Schläge bei S + k × Schlag-Ticks (bei 120 BPM 120 und 30). Core liest nie die Wiedergabe-Position, und keine Spielregel wartet auf Game. Damit hält ADR 0003: Im Koop rechnet jeder Rechner aus demselben Zustand denselben Schlag.

**Game folgt Core.** Ein Tick dauert bei 44 100 Hz genau 735 Frames (bei 48 000 Hz genau 800). Game rechnet in jedem Bild die **Soll-Position** des Mischers: (aktueller Tick − S) × 735 Frames, dazu der Bruchteil des angebrochenen Ticks (`TickAccumulator.Alpha`). Beim Füllen eines Blocks vergleicht es, wo es nach seinem eigenen Zählen weiterschreiben würde, mit der Soll-Position für den Zeitpunkt, an dem dieser Block hörbar wird (Soll-Position plus die Frames, die noch im Puffer warten). Liegt die Abweichung über einer Toleranz (Vorschlag 20 ms = 882 Frames), springt Game an der nächsten Schlag-Grenze (bei 96 BPM an der nächsten Taktgrenze, siehe unten) auf die Soll-Position, mit einer kurzen Überblendung (Vorschlag 5 ms). Kleinere Abweichungen bleiben stehen; so springt die Musik nicht bei jedem Ruckeln.

**Vorlauf V.** Was Game in den `AudioStream` geschrieben hat, lässt sich nicht zurücknehmen; im Puffer stehen bis zu zwei Teilpuffer, 2 × 4096 = 8192 Frames (186 ms, 11,1 Ticks). Würde Core einen Wechsel erst in seinem eigenen Tick melden, lägen dahinter schon bis zu 186 ms des alten Abschnitts im Puffer: Der Drop käme zu spät, oder die Nachführung schnitte seinen Einsatz ab. Deshalb gilt für **jeden** Wechsel (Stück, Abschnitt, Schicht ein und aus, Ausklang): Ein Wechsel, den Tick T auslöst, liegt frühestens in Tick T + V. Herleitung des Vorschlags: 12 Ticks decken den Puffer (8192 / 735 = 11,1, aufgerundet), dazu 2 Ticks Reserve; zusammen **V = 14 Ticks = 0,23 s**. Von der Reserve geht bis zu 1 Tick daran, dass Game die Meldung erst nach dem Tick im nächsten Bild liest (und an `Alpha`). Für die **Latenz des Geräts** (der Puffer von miniaudio hinter dem `AudioStream`) bleibt etwa 1 Tick, 17 ms; ob das reicht, ist **nicht belegt**, die Latenz hat niemand gemessen. V steht in `assets/balance.json`, damit Core und Tests denselben Wert haben; Issue 2 misst, ob er reicht, und passt ihn mit der Puffergröße an (kleinere Teilpuffer erlauben ein kleineres V). Core ändert oder streicht einen Eintrag des Abschnitts-Plans nur, wenn er mindestens V Ticks nach dem Tick liegt, in dem Core ihn ändern will; neue Einträge liegen immer bei T + V oder später.

**Einträge streichen oder ändern.** Maßgeblich ist immer der Tick der Änderung, nicht der Tick, in dem der Eintrag geplant wurde. Liegt ein Eintrag näher als V, bleibt er stehen, und Core plant die Gegenbewegung als neuen Eintrag mit eigenem Vorlauf. Alle Stellen, an denen das vorkommt:

| Fall | Tick der Änderung | Liegt der Eintrag ≥ V voraus | Liegt er näher als V |
|---|---|---|---|
| Riser, wenn Gorm vor seinem Beginn fällt | D (Tod) | Riser und Drop streichen, Ausklang ab D + V | Riser bleibt, Ausklang an der ersten Taktgrenze ab D + V |
| Drop, wenn Gorm im Riser fällt | D (Tod) | Drop streichen, Ausklang ab D + V | Drop bleibt, Ausklang ab D + V; keine Phase 2 (Abschnitt 4) |
| Kampf-Schicht: Ausblenden geplant, Kampf beginnt neu | Tick des neuen Kampfes | Ausblenden streichen, Schicht bleibt laut | Ausblenden läuft, Einblenden an der nächsten Taktgrenze ab Tick + V |
| Kampf-Schicht: Einblenden geplant, Kampf ist schon vorbei | Ende des Kampfes | Einblenden streichen, Schicht bleibt aus | Einblenden läuft, Ausblenden an der nächsten Taktgrenze ab Tick + V |
| Stück-Wechsel auf dem Raster geplant (etwa Katakomben → Händler), Spieler kehrt um | Tick der Umkehr | Wechsel streichen, altes Stück läuft weiter | Wechsel läuft, Rückwechsel als neuer Eintrag ab Tick + V |
| Boss-Vorraum → Bosskampf geplant, Spieler verlässt den Vorraum vorher | Tick des Verlassens | wie Stück-Wechsel | wie Stück-Wechsel |
| Tod des Spielers, Rückkehr zum Titel, Laden (freies Überblenden) | Tick des Ereignisses | Core streicht nichts: Das alte Stück spielt seinen Plan weiter und wird über `SetAudioStreamVolume` in 1,5 s ausgeblendet; danach ist es aus | dasselbe; ein schon geschriebener Wechsel ist leise mit zu hören |
| Raumwechsel aus einem Stück ohne Raster (Händler → Katakomben; Katakomben → Händler steht oben auf dem Raster) | Tick des Raumwechsels | wie Tod: nichts streichen, ausblenden | wie Tod |
| Pause | – | Core tickt nicht, ändert also nichts | – |

Der Koop ändert daran nichts: Alle Fälle hängen nur an Ticks des Spielzustands.

**Vorlauf und Nachführung passen zusammen**, weil beide nur Frames betreffen, die noch nicht geschrieben sind: Game schreibt jeden Block nach dem Plan, den es beim Schreiben kennt, und setzt einen geplanten Wechsel auf den Frame, der dem Tick des Wechsels entspricht. Ein Nachführ-Sprung wird ebenfalls erst für eine künftige Schlag-Grenze im nächsten Block geschrieben. Fallen beide auf dieselbe Grenze, schreibt Game den neuen Abschnitt gleich an der nachgeführten Position. Ausnahme: Liegt die Musik nach einer Stockung um mehr als V hinter Core, ist ein Wechsel-Tick schon vorbei, wenn Game ihn schreibt; dann setzt der neue Abschnitt verspätet oder mit abgeschnittenem Anfang ein. Das fällt in das Fenster ohne Zusage (unten).

**Weitere Stellen, an denen Geschriebenes im Puffer steht:**

- **Lautstärke im Mischer** (Ein- und Ausblenden einer Schicht) steckt in den geschriebenen Abtastwerten und wirkt bis zu 186 ms später. Für Schicht-Wechsel deckt das der Vorlauf ab.
- **Lautstärke des ganzen Stücks** (leiser im Menü, Ausblenden beim freien Überblenden, Tod, Rückkehr zum Titel) soll sofort wirken. Game setzt sie mit `SetAudioStreamVolume`; diese Lautstärke wendet Raylib beim Mischen an, nicht beim Schreiben. Gemessen (Abschnitt 7, Versuch 4): Sie wirkt im nächsten Aufruf des Geräte-Mischers, 0 bis 0,0 ms im Mitschnitt. **Wichtig, korrigiert mit #1205:** Das gilt nur für **das ganze Musik-Stück zugleich**. Es gibt einen einzigen Strom für alle Stücke; blendete man damit beim Stück-Wechsel das alte Stück aus, würde das neue mit ausgeblendet. Die Überblendung zwischen zwei Stücken rechnet deshalb der Mischer selbst in die Abtastwerte (Gleichlauf-Überblendung, höchstens so lang wie das Stück davor spielt); `SetAudioStreamVolume` bleibt für Lautstärke-Einstellung, Stumm und das Ausblenden der gesamten Musik.
- **Pause:** Der Puffer hält beim Anhalten seinen Inhalt (siehe unten); nichts ist zurückzunehmen.
- **Stück-Ende ohne Wechsel** (Ausblenden beim freien Überblenden): Die geschriebenen Frames des alten Stücks spielen aus, während `SetAudioStreamVolume` es ausblendet; dafür braucht es keinen Vorlauf.

**Bei 96 BPM** (`musik-boss` im Vorraum) liegt ein Schlag nicht auf einem Frame: 0,625 s sind 27 562,5 Frames bei 44,1 kHz. Dort springt die Nachführung an der Taktgrenze (110 250 Frames, 150 Ticks), nicht am Schlag. Auf Schläge reagiert das Vorraum-Stück nicht.

Die vier Abläufe:

- **Startpunkt des Boss-Stücks:** Core legt S selbst fest. Beim Wechsel aus dem Vorraum ist S die erste Taktgrenze von `musik-boss` nach Core-Zählung, die mindestens V Ticks nach dem Auslöser liegt (das Vorraum-Stück hat 150 Ticks je Takt und damit ebenfalls einen Start-Tick in Core); ohne Vorraum ist S der Tick, in dem der Bosskampf beginnt, plus V (harter Schnitt mit dem Einstiegs-Takt, 0,23 s nach Beginn des Kampfes). Game kennt S also mindestens V Ticks vorher und schreibt den Anfang des Stücks auf den Frame, der S entspricht; dort ist die Soll-Position 0. Was danach noch abweicht (Gerät, Stockung), holt die Nachführung oben ein.
- **Stockung:** Beide Richtungen kommen vor. Hängt das Bild, verwirft `TickAccumulator` alles über 5 Ticks je Bild (nach 300 ms Hänger läuft Core nur rund 83 ms weiter); dann liegt **Core hinter der Musik**, wenn die Musik weiterlief. Läuft der Puffer leer (gemessen: 300 ms Stockung → 162 bis 255 ms Aussetzer), spielt die Musik danach verzögert weiter; dann liegt **die Musik hinter Core**. Wie beides zusammen ausgeht, hängt davon ab, wie lang der Hänger ist und ob die Soundkarte in dieser Zeit noch Puffer hatte; nach einem Hänger von 300 ms verliert Core rund 217 ms und die Musik 162 bis 255 ms, der Unterschied läge rechnerisch zwischen 55 ms (Core hinten) und 38 ms (Musik hinten). Das ist **nicht belegt**: Die beiden Zahlen stammen aus getrennten Rechnungen, die Messung hat Core-Ticks und Mischer nicht zusammen laufen lassen. In beiden Fällen gilt: Game springt an der nächsten Schlag-Grenze auf Core. Musik vor Core heißt, Game springt zurück und spielt die übersprungenen Frames noch einmal; Musik hinter Core heißt, Game springt vor und lässt Frames aus.
- **`--speed`** (Testwerkzeug aus Issue #1032): Core läuft schneller als die echte Zeit, die Musik nicht. Die Nachführung springt dann bei jeder Schlag-Grenze, die Musik klingt zerhackt. Das ist für ein Testwerkzeug hinnehmbar; Vorschlag: Bei `--speed` ungleich 1 spielt Game die Musik ohne Nachführung oder gar nicht. Für `--speed` gibt es keine Zusage.
- **Pause im Esc-Menü:** Core tickt nicht (`GameWorld.Tick` kehrt bei `Paused` vorher zurück, `Ticks` steht), und Game hält den Mischer an, wie es heute den `Music`-Stream anhält (`MusicMix.Paused`). Beim Weiterspielen laufen beide vom selben Stand weiter; die Blöcke, die beim Anhalten im Puffer standen, spielen zuerst. Gemessen (Abschnitt 7, Versuch 3): `PauseAudioStream` hält den Puffer verlustfrei, die Musik geht an derselben Stelle weiter (0 Sprünge im Mitschnitt). Wenn nicht, holt die Nachführung es ein. Im Koop steht die Welt erst, wenn alle pausieren; solange einer weiterspielt, läuft die Musik weiter (leiser, wie heute im Menü).

**Was zugesichert ist und was nicht:**

- **Zugesichert, durch Tests in Core prüfbar:** Riser, Drop und Ausklang beginnen genau auf einer Taktgrenze des Core-Rasters, der Phasenwechsel im selben Tick wie der Drop, und jeder Wechsel liegt mindestens V Ticks nach seinem Auslöser. Das hängt nicht an der Wiedergabe und ist auf jedem Rechner gleich.
- **Ziel, nicht belegt:** Ein Wechsel setzt mit seinem Anfang ein, wenn V den tatsächlichen Pufferstand deckt (Issue 2 misst das). Nach dem Nachführen liegt der hörbare Schlag höchstens um die Toleranz (Vorschlag 20 ms) plus die Unsicherheit, wann ein Block wirklich hörbar wird, neben dem Core-Schlag. Diese Unsicherheit ist höchstens ein Teilpuffer (4096 Frames = 93 ms) plus die Latenz des Geräts, die niemand gemessen hat. Kleinere Teilpuffer verkleinern sie, erhöhen aber die Gefahr von Aussetzern; beides misst die Game-Sitzung beim Einbau.
- **Ohne Zusage:** der Zeitraum zwischen einer Stockung und der nächsten Sprung-Grenze (Schlag, bei 96 BPM Takt: bis 0,5 s bei 120 BPM, bis 2,5 s bei 96 BPM, jeweils bis zu 186 ms mehr, weil der Sprung erst im nächsten ungeschriebenen Block liegt), ein Wechsel in diesem Zeitraum, wenn die Musik um mehr als V hinter Core liegt, und `--speed`.

## 7. Messung: Was kann Raylib?

**Aufbau** (Ordner `design/proben/audio/musik-architektur-1202/`, nicht Teil der Solution): ein kleines C#-Programm mit Raylib-cs 8.1.0 (dieselbe Fassung wie das Spiel, kein neues Paket). Es öffnet kein Fenster, setzt die Gesamtlautstärke auf 0 und schneidet mit `AttachAudioMixedProcessor` den gemischten Ausgang mit, bevor die Gesamtlautstärke wirkt. Hörbar war nichts. Die Testsignale erzeugt es selbst (WAV, dazu OGG über ffmpeg):

- Klick-Spuren: alle 0,5 s ein kurzer Impuls, eine Datei nur links, eine nur rechts. Der Abstand der Impulse im Mitschnitt ist der Versatz der beiden Streams.
- Abschnitte: 2,0 s gleichbleibender Pegel 0,5 (A) und 0,3 (B). Die Frames mit Stille zwischen A und B sind die Lücke; Frames mit beiden zugleich wären Überlappung.

Je Versuch 10 Durchläufe mit zufälligem Startzeitpunkt (Versuch 3c: 3 Durchläufe), die Hauptschleife läuft wie im Spiel etwa 60-mal je Sekunde. Gerät: 44 100 Hz. Die Zahlen unten stammen aus den zwei Läufen, deren Rohausgabe beiliegt (Lauf 2 und 3, siehe unten). Ein erster Lauf vor einer Korrektur der Auswertung ist nicht gespeichert; seine Zahlen sind nicht nachprüfbar und hier nicht verwendet.

| Versuch | Ergebnis |
|---|---|
| Zwei `Music`-Streams im selben Bild gestartet (WAV / OGG / mit 300 ms Stockung) | meist 0 Frames Versatz, aber in 5 von 60 Durchläufen genau 441 Frames = **10 ms**. Deutung (nicht geprüft): Das Gerät mischt zwischen den beiden `PlayMusicStream`-Aufrufen einen Block. |
| Zweiter `Music`-Stream später zugeschaltet, per `SeekMusicStream` auf die Position des ersten | **1,97 bis 21,97 ms** Versatz, je Durchlauf anders (Lauf 2: 2,31 bis 21,63 ms, Lauf 3: 1,97 bis 21,97 ms) |
| Abschnitt an Abschnitt mit zwei `Music`-Streams, B startet, wenn A fertig ist | **140 bis 170 ms** Stille (WAV und OGG gleich) |
| dasselbe, B startet, wenn `GetMusicTimePlayed(A)` das Ende erreicht | in 15 von 20 Durchläufen startete B nicht (gemessen ist nur das); sonst 130 ms Stille. Deutung (nicht geprüft): A meldet sein Ende über `GetMusicTimePlayed` nie. |
| Abschnitt an Abschnitt im eigenen `AudioStream` (OGG dekodiert) | **0 Frames** Lücke, 0 Überlappung, in allen 20 Durchläufen |
| dasselbe mit 300 ms Stockung kurz vor der Grenze | 0 Frames Lücke an der Grenze, in allen 20 Durchläufen; die Stockung selbst gibt 7 163 bis 11 259 Frames (162 bis 255 ms) Aussetzer, danach läuft die Musik verzögert weiter |
| Zwei Schichten im eigenen `AudioStream` gemischt, mit 300 ms Stockung | **0 Frames** Versatz, in allen 6 Durchläufen |
| Länge nach dem Dekodieren (OGG, 2-s-Abschnitt) | 88 200 Frames, genau wie geschrieben |

**Ergebnis:** Raylibs `Music`-Streams taugen für ein einzelnes Stück, aber weder für zwei synchrone Schichten (bis 10 ms Versatz, beim Zuschalten bis 22 ms) noch für lückenlose Abschnitte (130 bis 170 ms Stille, oder B startet gar nicht). Der Ausweg ist der eigene Mischer über einen `AudioStream`, ohne neues Paket; er schafft beides auf den Frame genau. Eine Lehre aus dem Versuch: Blöcke, die vor `PlayAudioStream` in den Stream geschrieben wurden, gingen verloren (8192 Frames); erst starten, dann füllen.

Die Rohausgaben stehen in `design/proben/audio/musik-architektur-1202/messung-ausgabe-lauf2.txt` und `messung-ausgabe-lauf3.txt`; alle Zahlen der Tabelle lassen sich dort nachzählen.

### Messung mit dem eigenen Mischer (Issue #1205)

**Aufbau** (Ordner `design/proben/audio/musik-mischer-1205/`, nicht Teil der Solution): Das Programm `mischer-probe` bindet die echten Quellen des Mischers aus `SilverAndAsh.Game` ein (`MusicEngine`, `MixRenderer`, `QueueModel`, `MusicStream`) und spielt sie über den echten `AudioStream`, ohne Fenster, mit Gesamtlautstärke 0 (unhörbar), mitgeschnitten wie in Abschnitt 7 oben mit `AttachAudioMixedProcessor`. Je Aufruf des Prozessors werden Uhrzeit und Frame-Zahl vermerkt. Die Core-Uhr ist eine Stopwatch (60 Ticks/s). Rohausgabe: `design/proben/audio/musik-mischer-1205/messung.txt`. Gerät: wie im ersten Lauf; der Prozessor lief mit 441 Frames je Aufruf und im Schnitt 44 156 bis 44 200 Frames je Sekunde.

| Frage | Ergebnis |
|---|---|
| Schichten ohne Versatz (Klick in Basis links, in Schicht rechts, 6 s) | Strom mit 44 100 Hz: 13 Klickpaare, Versatz **0 bis 0 Frames**. Strom mit 48 000 Hz: 12 Klickpaare, **0 bis 0 Frames** |
| Pufferstand beim Lesen der Meldung „eine Hälfte ist frei“ (Frames im Strom, Hauptschleife mit `Thread.Sleep(16)`, nach den zwei ersten Blöcken) | 44 100 Hz: **2 408 bis 3 696**, Mittel 3 017 (66 Blöcke); 48 000 Hz: **2 517 bis 4 330**, Mittel 3 535 (71 Blöcke). Die Annahme „4 096 hinter jedem Block“ stimmt also nicht genau; deshalb zählt `QueueModel` jetzt (Frames geschrieben minus Frames, die das Gerät seit dem Start nach der Uhr gespielt hat) statt zu raten |
| Puffergröße | 2 × 4 096 Frames = 8 192 Frames = 186 ms bei 44,1 kHz (Rechnung, nicht Messung): Mehr als 8 192 Frames können nie vor dem Hörer liegen |
| Reicht V = 14 Ticks? | Der früheste noch ungeschriebene Frame liegt höchstens 8 192 Frames vor dem Gerät: 11,1 Ticks bei 44,1 kHz, 10,2 Ticks bei 48 kHz (Rechnung). V = 14 Ticks deckt also den Strom-Puffer. **Offen, braucht Gerät:** die Latenz des Geräts hinter dem Mitschnitt (Treiberpuffer, Wandler); der Mitschnitt endet vor dem Treiber |
| Stockung 300 ms nach 3 s, Nachführen **an** | 1 Sprung bei 44 100 Hz (1 bei 48 000 Hz); Versatz Hörzeit minus Soll vor der Stockung 492,9 ms, nach dem Aufholen 491,4 ms: **−1,5 ms** Unterschied (48 000 Hz: −2,4 ms). Der gleichbleibende Betrag von rund 493 ms liegt nahe an einem halben Klick-Abstand (500 ms); Deutung, nicht geprüft: ein Klick des Anfangs wurde in der Auswertung nicht gezählt. Nur der Unterschied zwischen vorher und nachher zählt |
| Stockung 300 ms nach 3 s, Nachführen **aus** | 0 Sprünge; Versatz wächst um **192,0 ms** (44 100 Hz) und **192,5 ms** (48 000 Hz): die Musik bleibt um den Aussetzer hinter der Uhr |
| Toleranz (Vorschlag 20 ms = 882 Frames) | In Tests belegt: Abweichungen innerhalb der Toleranz werden nicht nachgeführt (0 Sprünge), größere springen auf die nächste Taktgrenze mit 5 ms Überblendung |
| 48 000 Hz | Der Strom mit 48 000 Hz läuft (Raylib wandelt auf die Geräte-Rate um, Prozessor-Rate blieb bei rund 44,2 kHz); Schichten 0 Frames Versatz, Nachführen wie bei 44 100 Hz (1 Sprung). **Offen, braucht Gerät:** ob ein Gerät mit echter Rate von 48 000 Hz anders mischt (der Prozessor lief hier immer mit rund 44,2 kHz); der Mischer rechnet mit 800 Frames je Tick bei 48 000 Hz |
| Pause 1 s (`PauseAudioStream`, Mischer wird in der Pause nicht gefragt) | 0 Sprünge im Sägezahn: Der Puffer bleibt erhalten, die Musik geht an derselben Stelle weiter |
| `SetAudioStreamVolume(0)` bei laufendem Strom, 10 Versuche | wirkt im selben Aufruf des Prozessors: **0,0 bis 0,0 ms** im Mitschnitt (Stille 0,0 bis 0,0 ms). Hardware-Latenz dahinter: offen, braucht Gerät |

**Zum Mischer in der Praxis:** Er läuft im Spiel mit dem Plan, den `MusicPlanAdapter` aus `MusicConductor` und `MusicScore` baut; die Rechnung (Segmente, Überblendungen, Sprünge) ist reine Arithmetik auf Abtastwerten und steht in den Tests `MusicEngineTests`, `MusicPlanAdapterTests` und `QueueModelTests`, jeweils mit Gegenprobe (Abschnitt „Wie testen“ im Pull Request). Ein Stück, das nur wenige Ticks lang geplant ist, weil der Spieler im Vorlauf umkehrt (beobachtet: 4 Ticks), wird nur so lange überblendet, wie es spielt; das dritte Stück schneidet keine halbe Blende ab.

**Regel für den Stückwechsel am Strom (MusicDirector):** Ein anderes Stück startet nie bei hörbarer Lautstärke des alten; das alte blendet an seiner Stelle aus, dann startet das neue aus der Stille – auch bei neuem Lauf während des Ausblendens nach dem Bosskampf. Zwischen Titel, Lauf, Endbild und Menü startet der Strom nur neu, wenn der Mischer ein neues Stück beginnt; im Lauf wechseln Stücke und Abschnitte über den Plan, ohne dass der Strom anhält.

**Weiterhin nicht belegt:** die Latenz des Geräts hinter dem Mitschnitt, wie der Mischer mit echter Musik klingt (die Messung nutzt Testsignale; die Leitung kann nicht hören), ob die Schleifen von `boss-r43` nahtlos sind, wie viel Rechenzeit das Mischen im Spiel kostet, und ein Gerät mit echter Rate von 48 000 Hz.

## 8. Offene Entscheidungen für den Menschen

1. **Wann ist „Kampf“?** Umgesetzt mit #1208 wie vorgeschlagen, vorläufig bis zum Spieltest: sobald ein Gegner einen Spieler bemerkt hat, bis eine Nachlaufzeit ohne Gegner-Aufmerksamkeit vergangen ist. Alternative: erst ab dem ersten Treffer.
2. **Boss-Vorraum:** Soll `musik-boss` in einem eigenen Vorraum laufen (wie im Urteil gewünscht)? Dann braucht das Spiel einen Vorraum als Bereich, das ist ein eigenes Issue.
3. **Tempo der Kampf-Schicht:** erledigt, die Kampfmusik ist ein eigenes Stück (#1208).

Beim Spielen beurteilt der Mensch außerdem (vorläufig gesetzt von der Leitung, kein Entscheid vor dem Einbau nötig):

- die Spannungs-Schwelle (67 %, Balancing-Wert);
- die Wartezeit bis zum Phasenwechsel: 16 s Riser plus bis zu einem Takt ab der Schwelle (seit #1226, Abschnitt 4).

## 9. Vorschlag für die Einbau-Issues

In dieser Reihenfolge; 2 und 3 können parallel laufen, weil sie verschiedene Dateien anfassen.

1. **Core: Stück-Tabelle, Musik-Uhr und Musik-Wunsch mit Schichten und Abschnitts-Plan.** Tabelle der Stücke mit Raster und Abschnitten, Start-Tick je Stück und Abschnitt, Vorlauf V aus `balance.json` für jeden Wechsel, Wunsch um Schicht-Lautstärken und Abschnitts-Plan erweitert, Ereignisse für Kampf beginnt/endet. Tests treiben den Wunsch tickweise, auch über eine Pause, und prüfen, dass kein Plan-Eintrag näher als V am auslösenden Tick liegt und keiner geändert wird, der näher als V liegt. Risikoklasse mittel.
2. **Game: eigener Musik-Mischer über `AudioStream`, der Core folgt.** Ersetzt den einen `Music`-Stream im `SoundPlayer` für die Musik; dekodiert beim Laden, mischt Schichten, spielt den Abschnitts-Plan lückenlos ab und führt die Position nach Core-Ticks nach (Abschnitt 6). **Umgesetzt mit #1205** (Zahlen im Abschnitt „Messung mit dem eigenen Mischer“): Misst dabei Toleranz, Puffergröße, den Pufferstand beim Lesen einer Meldung und die Latenz des Geräts (reicht V?), ob `SetAudioStreamVolume` sofort wirkt, und den Versatz nach einer Stockung, und trägt die Zahlen hier nach. Prüft die Prüfsummen wie heute (`audio.sha256`). Risikoklasse mittel.
3. **Audio: `boss-r43` in Abschnitte schneiden und den Spannungs-Abschnitt bauen.** (Überholt: Mit #1226 wird das Original an Taktgrenzen geschnitten, ohne Spannungs-Abschnitt; siehe Abschnitt 3 und 4.) Aus den Bau-Skripten ausspielen, mit Hallfahnen; Nähte der Schleifen prüfen; Ausgang in den Drop nach jedem Schlag (aus der Spannungs-Schleife und aus der Phase-1-Schleife). Hörprobe der Nähte und der vier Ausgänge beim Menschen. Eintrag in `assets/HERKUNFT.md`.
4. **Core: Spannungs-Schwelle und Gorms Phasenwechsel auf den Schlag einrasten** (überholt, umgesetzt in geänderter Form mit #1226: Phasenwechsel auf dem Drop)**:** Schwelle in `balance.json`, Phasenwechsel im ersten Schlag-Tick P ≥ T + V (nie ohne Vorlauf), Randfälle aus Abschnitt 4 als eigene Tests: 50 % vor Beginn der Spannung, T genau auf einem Schlag, Tod vor P mit P ≥ D + V (Drop gestrichen) und Tod vor P mit P < D + V (Drop bleibt, Ausklang danach). Für alle Fälle der Tabelle *Einträge streichen oder ändern* prüft ein Test, dass kein Eintrag näher als V gestrichen oder verschoben wird. Risikoklasse hoch (Tick-Reihenfolge des Bosskampfs).
5. **Audio: Kampf-Schicht über der Grundschicht** auf demselben Raster bauen (gehört zu #907), danach einbauen: Kampf-Erkennung in Core, Schicht im Mischer. Hörprobe vor dem Einbau.
6. **Übergänge zwischen Räumen** nach Abschnitt 5, sobald 1 und 2 gemergt sind; der Boss-Vorraum nur, wenn der Mensch ihn will.

**Stand der Umsetzung (Issue #1254, 2026-12-19):** Der Percussion-Abschnitt (seit #1591 Takte 35–42, vorher 25–32) wechselt sich in Phase 1 mit der Phase-1-Schleife ab; Riser und Drop beginnen aus beiden Abschnitten an der nächsten Taktgrenze mindestens V Ticks später. Nach dem Ausklang spielt statt der Stille das ältere Stück `musik-boss` (`MusicTrack.Antechamber`, Lautstärke 1, ohne Abschnitte); es läuft auch im Vorraum beim Teleporter (`RoomKind.Antechamber`, die Zellen der Tür dorthin zählen mit) und im Bossraum vor dem Kampf. Katakomben → Vorraum überblendet über einen Katakomben-Takt (240 Ticks), Vorraum/Bossraum → Katakomben über einen Takt des älteren Stücks (150 Ticks), Ausklang → älteres Stück über einen Takt von `boss-r43` (120 Ticks). Der Wechsel zum Boss-Stück beim Kampfbeginn liegt auf einer Taktgrenze des älteren Stücks. `MusicPlanAdapter` plant die kreisförmige Abschnittsfolge (Phase 1 ↔ Percussion) bis zu einem Horizont von 30 Minuten; danach läuft der letzte Abschnitt als Schleife. Tests: `MusicOfTheRoomsTests`, `BossMusicTests`, `MusicAfterTheBossTests`, `MusicPlanAdapterTests`. Ohne Pumpe liegt die Percussion etwa 0,3 dB über Phase 1 (#1591, vorher mit Pumpe etwa 2 dB). Ob die Nähte gut klingen, beurteilt der Mensch.
